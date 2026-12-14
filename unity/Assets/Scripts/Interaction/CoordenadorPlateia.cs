using System.Collections.Generic;
using UnityEngine;

public enum GestoPlateia
{
    Aceno,
    Negacao,
    OlharEmVolta
}

/// <summary>
/// Coordena a plateia para que ela não aja em bloco:
/// espalha as mãos levantadas no tempo, limita quantos alunos fazem o mesmo gesto juntos
/// e faz os colegas olharem para quem está perguntando.
/// Criado automaticamente quando a cena tem alunos.
/// </summary>
[DisallowMultipleComponent]
public class CoordenadorPlateia : MonoBehaviour
{
    public static CoordenadorPlateia Instancia { get; private set; }

    [Header("Mãos levantadas")]
    public float atrasoPrimeiraMao = 0.3f;
    public float segundosPorMao = 0.6f;
    public float janelaMaxima = 4f;

    [Header("Limite de gestos simultâneos")]
    public int maximoAcenos = 3;
    public int maximoNegacoes = 1;
    public int maximoOlharesEmVolta = 3;
    public float intervaloMinimoMesmoGesto = 0.4f;

    [Header("Olhar para quem pergunta")]
    public float raioVizinhos = 3f;
    [Range(0f, 1f)] public float chanceVizinho = 0.8f;
    [Range(0f, 1f)] public float chanceDistante = 0.3f;
    public Vector2 atrasoOlhar = new(0.4f, 1.2f);
    public Vector2 duracaoOlhar = new(2f, 5f);
    [Range(0f, 180f)] public float anguloMaximoOlhar = 100f;

    private class MaoPendente
    {
        public GazeAnimation aluno;
        public float quando;
    }

    private class Ouvinte
    {
        public NpcGaze gaze;
        public NpcIdle idle;
        public float inicio;
        public float fim;
        public bool olhando;
    }

    private class ControleGesto
    {
        public readonly List<float> terminos = new();
        public float ultimoInicio = -999f;
    }

    private System.Random rng;
    private readonly List<MaoPendente> maosPendentes = new();
    private readonly List<Ouvinte> ouvintes = new();
    private readonly Dictionary<GestoPlateia, ControleGesto> gestos = new();
    private GazeAnimation quemPergunta;

    public bool PerguntaEmAndamento { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CriarAutomaticamente()
    {
        if (Instancia != null) return;
        if (FindFirstObjectByType<GazeAnimation>() == null) return;

        new GameObject("CoordenadorPlateia").AddComponent<CoordenadorPlateia>();
    }

    private void Awake()
    {
        Instancia = this;
        rng = SementeSessao.Criar("coordenador");
    }

    private void OnDestroy()
    {
        if (Instancia == this)
            Instancia = null;
    }

    /// <summary>
    /// Agenda as mãos para subirem uma a uma. Quem já está com a mão levantada é ignorado.
    /// </summary>
    public void LevantarMaos(List<GazeAnimation> alunos)
    {
        maosPendentes.Clear();

        List<GazeAnimation> fila = alunos.FindAll(a => !a.MaoLevantada);
        Embaralhar(fila);

        float janela = Mathf.Min(janelaMaxima, fila.Count * segundosPorMao);

        for (int i = 0; i < fila.Count; i++)
        {
            // A primeira mão sobe logo, para o apresentador não ficar esperando.
            float atraso = atrasoPrimeiraMao + (i == 0 ? 0f : Sortear(0.2f, Mathf.Max(0.2f, janela)));
            maosPendentes.Add(new MaoPendente { aluno = fila[i], quando = Time.time + atraso });
        }
    }

    /// <summary>
    /// Pede permissão para iniciar um gesto. Retorna false se já há alunos demais fazendo o mesmo.
    /// </summary>
    public bool TentarIniciarGesto(GestoPlateia gesto, float duracao)
    {
        if (!gestos.TryGetValue(gesto, out ControleGesto controle))
            gestos[gesto] = controle = new ControleGesto();

        float agora = Time.time;
        controle.terminos.RemoveAll(fim => fim <= agora);

        if (controle.terminos.Count >= Maximo(gesto) || agora - controle.ultimoInicio < intervaloMinimoMesmoGesto)
            return false;

        controle.terminos.Add(agora + duracao);
        controle.ultimoInicio = agora;
        return true;
    }

    /// <summary>
    /// Um aluno começou a perguntar: quem ainda ia levantar a mão desiste nesta rodada,
    /// e parte dos colegas olha para ele.
    /// </summary>
    public void IniciarPergunta(GazeAnimation aluno)
    {
        maosPendentes.Clear();
        LiberarOuvintes();

        quemPergunta = aluno;
        PerguntaEmAndamento = true;

        // Quem pergunta mantém o olhar no apresentador, sem gestos próprios.
        if (aluno.TryGetComponent(out NpcIdle idlePergunta))
            idlePergunta.EmConversa = true;

        foreach (GazeAnimation colega in AlunosAtivos())
        {
            if (colega == aluno || !colega.TryGetComponent(out NpcGaze gaze))
                continue;

            Vector3 delta = aluno.transform.position - colega.transform.position;

            // Não vira para quem está atrás.
            if (!gaze.TentarObterEixos(out Vector3 frente, out _, out _) || Vector3.Angle(frente, delta) > anguloMaximoOlhar)
                continue;

            float chance = delta.magnitude <= raioVizinhos ? chanceVizinho : chanceDistante;
            if (rng.NextDouble() >= chance)
                continue;

            float inicio = Time.time + Sortear(atrasoOlhar.x, atrasoOlhar.y);
            ouvintes.Add(new Ouvinte
            {
                gaze = gaze,
                idle = colega.GetComponent<NpcIdle>(),
                inicio = inicio,
                fim = inicio + Sortear(duracaoOlhar.x, duracaoOlhar.y)
            });
        }
    }

    /// <summary>
    /// A pergunta terminou: os colegas voltam a olhar para o apresentador, cada um no seu tempo.
    /// </summary>
    public void EncerrarPergunta()
    {
        if (quemPergunta != null && quemPergunta.TryGetComponent(out NpcIdle idle))
            idle.EmConversa = false;

        quemPergunta = null;
        PerguntaEmAndamento = false;

        ouvintes.RemoveAll(o => !o.olhando);
        foreach (Ouvinte o in ouvintes)
            o.fim = Mathf.Min(o.fim, Time.time + Sortear(0f, 0.8f));
    }

    private void Update()
    {
        float agora = Time.time;

        for (int i = maosPendentes.Count - 1; i >= 0; i--)
        {
            MaoPendente mao = maosPendentes[i];
            if (agora < mao.quando) continue;

            maosPendentes.RemoveAt(i);
            if (mao.aluno != null && mao.aluno.isActiveAndEnabled && !mao.aluno.MaoLevantada)
                mao.aluno.LevantarMao();
        }

        for (int i = ouvintes.Count - 1; i >= 0; i--)
        {
            Ouvinte o = ouvintes[i];

            if (o.gaze == null || agora >= o.fim)
            {
                Liberar(o);
                ouvintes.RemoveAt(i);
                continue;
            }

            if (agora < o.inicio || quemPergunta == null) continue;

            o.olhando = true;
            if (o.idle != null) o.idle.EmConversa = true;
            o.gaze.OlharPara(quemPergunta.PontoOlhar.position);
        }
    }

    private void LiberarOuvintes()
    {
        foreach (Ouvinte o in ouvintes)
            Liberar(o);

        ouvintes.Clear();
    }

    private static void Liberar(Ouvinte o)
    {
        if (!o.olhando) return;
        if (o.gaze != null) o.gaze.VoltarAoApresentador();
        if (o.idle != null) o.idle.EmConversa = false;
    }

    private int Maximo(GestoPlateia gesto) => gesto switch
    {
        GestoPlateia.Aceno => maximoAcenos,
        GestoPlateia.Negacao => maximoNegacoes,
        _ => maximoOlharesEmVolta
    };

    /// <summary>
    /// Alunos ativos em ordem alfabética. A busca da Unity não garante ordem,
    /// e o sorteio só se repete se a lista vier sempre igual.
    /// </summary>
    public static List<GazeAnimation> AlunosAtivos()
    {
        List<GazeAnimation> alunos = new();
        foreach (GazeAnimation a in FindObjectsByType<GazeAnimation>(FindObjectsSortMode.None))
        {
            if (a.isActiveAndEnabled)
                alunos.Add(a);
        }

        alunos.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        return alunos;
    }

    private void Embaralhar(List<GazeAnimation> lista)
    {
        lista.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

        for (int i = lista.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (lista[i], lista[j]) = (lista[j], lista[i]);
        }
    }

    private float Sortear(float minimo, float maximo) => minimo + (float)rng.NextDouble() * (maximo - minimo);
}
