using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// De tempos em tempos, escolhe dois alunos vizinhos da mesma fileira para "cochichar":
/// os dois se viram um para o outro, fazem pequenos acenos e voltam a olhar para o apresentador.
/// Se o apresentador olhar para o par, a conversa é interrompida.
/// Criado automaticamente quando a cena tem pelo menos dois alunos.
/// </summary>
[DisallowMultipleComponent]
public class NpcCochicho : MonoBehaviour
{
    public bool ativo = true;

    [Header("Frequência")]
    // Para testar mais rápido, algo como (8, 14).
    public Vector2 intervalo = new(60f, 120f);
    public Vector2 duracao = new(2f, 4f);

    [Header("Vizinhos")]
    public float distanciaMaxima = 1.6f;
    public float toleranciaFileira = 0.5f;

    [Header("Corpo")]
    public float giroTronco = 12f;
    public float atrasoResposta = 0.5f;
    public Vector2 amplitudeAceno = new(3f, 5f);

    [Header("Perguntas")]
    public float esperaAposPergunta = 8f;

    [Header("Ser pego")]
    [Range(1f, 20f)] public float anguloOlharApresentador = 8f;
    public float tempoParaSerPego = 0.4f;

    public int semente = 0; // 0 = usa a semente da sessão

    private class Participante
    {
        public GazeAnimation aluno;
        public NpcGaze gaze;
        public NpcIdle idle;
        public GazeAnimation parceiro;
        public float inicio;
        public float fim;
        public float faseAceno;
        public bool entrou;
        public bool saiu;
    }

    private System.Random rng;
    private Transform cameraApresentador;
    private readonly List<Participante> par = new();
    private float proximoCochicho;
    private float ultimaPergunta = -999f;
    private float tempoSendoOlhado;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CriarAutomaticamente()
    {
        if (FindFirstObjectByType<NpcCochicho>() != null) return;
        if (FindObjectsByType<GazeAnimation>(FindObjectsSortMode.None).Length < 2) return;

        new GameObject("NpcCochicho").AddComponent<NpcCochicho>();
    }

    private void Start()
    {
        rng = semente != 0 ? new System.Random(semente) : SementeSessao.Criar("cochicho");
        proximoCochicho = Time.time + Sortear(intervalo);
    }

    private void Update()
    {
        float agora = Time.time;
        List<GazeAnimation> alunos = CoordenadorPlateia.AlunosAtivos();

        if (PerguntaEmAndamento())
            ultimaPergunta = agora;

        foreach (GazeAnimation a in alunos)
        {
            if (a.MaoLevantada)
                ultimaPergunta = agora;
        }

        if (par.Count > 0)
        {
            AtualizarConversa(agora);
            return;
        }

        if (!ativo || agora < proximoCochicho)
            return;

        if (agora - ultimaPergunta < esperaAposPergunta || !IniciarConversa(alunos, agora))
            proximoCochicho = agora + 1f; // tenta de novo em breve
    }

    private bool IniciarConversa(List<GazeAnimation> alunos, float agora)
    {
        List<GazeAnimation> livres = new();
        foreach (GazeAnimation a in alunos)
        {
            if (!a.MaoLevantada && a.GetComponent<NpcGaze>() != null)
                livres.Add(a);
        }

        // Ordem aleatória para não favorecer ninguém.
        for (int i = livres.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (livres[i], livres[j]) = (livres[j], livres[i]);
        }

        foreach (GazeAnimation iniciador in livres)
        {
            GazeAnimation vizinho = EncontrarVizinho(iniciador, livres);
            if (vizinho == null) continue;

            float d = Sortear(duracao);
            par.Add(CriarParticipante(iniciador, vizinho, agora, agora + d));
            par.Add(CriarParticipante(vizinho, iniciador, agora + atrasoResposta, agora + d + Sortear(0.3f, 0.6f)));
            tempoSendoOlhado = 0f;
            return true;
        }

        return false;
    }

    private GazeAnimation EncontrarVizinho(GazeAnimation aluno, List<GazeAnimation> candidatos)
    {
        NpcGaze gaze = aluno.GetComponent<NpcGaze>();
        if (!gaze.TentarObterEixos(out Vector3 frente, out _, out _))
            return null;

        GazeAnimation melhor = null;
        float menor = distanciaMaxima;

        foreach (GazeAnimation outro in candidatos)
        {
            if (outro == aluno) continue;

            Vector3 delta = outro.transform.position - aluno.transform.position;
            if (Mathf.Abs(Vector3.Dot(delta, frente)) > toleranciaFileira) continue; // outra fileira

            float distancia = delta.magnitude;
            if (distancia < menor)
            {
                menor = distancia;
                melhor = outro;
            }
        }

        return melhor;
    }

    private Participante CriarParticipante(GazeAnimation aluno, GazeAnimation parceiro, float inicio, float fim)
    {
        return new Participante
        {
            aluno = aluno,
            gaze = aluno.GetComponent<NpcGaze>(),
            idle = aluno.GetComponent<NpcIdle>(),
            parceiro = parceiro,
            inicio = inicio,
            fim = fim,
            faseAceno = Sortear(0f, Mathf.PI * 2f)
        };
    }

    private void AtualizarConversa(float agora)
    {
        bool interromper = !ativo || PerguntaEmAndamento();

        foreach (Participante p in par)
        {
            if (p.aluno == null || !p.aluno.isActiveAndEnabled || p.aluno.MaoLevantada)
                interromper = true;
        }

        if (FoiPego())
            interromper = true;

        if (interromper)
        {
            // Encerra já, com uma pequena diferença entre os dois.
            float atraso = 0f;
            foreach (Participante p in par)
            {
                if (!p.saiu) p.fim = Mathf.Min(p.fim, agora + atraso);
                atraso += Sortear(0.1f, 0.3f);
            }
        }

        bool todosSairam = true;

        foreach (Participante p in par)
        {
            if (p.saiu) continue;

            if (agora >= p.fim)
            {
                Sair(p);
                continue;
            }

            todosSairam = false;

            if (!p.entrou && agora >= p.inicio)
                Entrar(p);

            if (p.entrou && p.gaze != null)
            {
                p.gaze.OlharPara(p.parceiro.PontoOlhar.position);

                // Acenos curtos e irregulares, como quem fala baixo.
                float t = agora - p.inicio;
                float onda = Mathf.Sin(t * 5f + p.faseAceno) * Mathf.PerlinNoise(t * 0.8f, p.faseAceno);
                p.gaze.AcenoGraus = Mathf.Max(0f, onda) * amplitudeAceno.y;
            }
        }

        if (todosSairam)
        {
            par.Clear();
            proximoCochicho = agora + Sortear(intervalo);
        }
    }

    private void Entrar(Participante p)
    {
        p.entrou = true;
        if (p.idle != null)
        {
            p.idle.EmConversa = true;
            p.idle.GiroTroncoGraus = LadoDoParceiro(p) * giroTronco;
        }
    }

    private void Sair(Participante p)
    {
        p.saiu = true;
        if (p.gaze != null)
        {
            p.gaze.AcenoGraus = 0f;
            p.gaze.VoltarAoApresentador();
        }

        if (p.idle != null)
        {
            p.idle.GiroTroncoGraus = 0f;
            p.idle.EmConversa = false;
        }
    }

    private float LadoDoParceiro(Participante p)
    {
        if (p.gaze == null || !p.gaze.TentarObterEixos(out _, out _, out Vector3 direita))
            return 0f;

        Vector3 delta = p.parceiro.transform.position - p.aluno.transform.position;
        return Vector3.Dot(delta, direita) >= 0f ? 1f : -1f;
    }

    private static bool PerguntaEmAndamento() =>
        CoordenadorPlateia.Instancia != null && CoordenadorPlateia.Instancia.PerguntaEmAndamento;

    private bool FoiPego()
    {
        if (cameraApresentador == null)
        {
            GazeManager gm = FindFirstObjectByType<GazeManager>();
            if (gm != null && gm.cam != null) cameraApresentador = gm.cam.transform;
            else if (Camera.main != null) cameraApresentador = Camera.main.transform;
            else return false;
        }

        bool olhando = false;
        foreach (Participante p in par)
        {
            if (!p.entrou || p.saiu) continue;
            Vector3 direcao = p.aluno.PontoOlhar.position - cameraApresentador.position;
            if (Vector3.Angle(cameraApresentador.forward, direcao) < anguloOlharApresentador)
                olhando = true;
        }

        tempoSendoOlhado = olhando ? tempoSendoOlhado + Time.deltaTime : 0f;
        return tempoSendoOlhado >= tempoParaSerPego;
    }

    private void OnDisable()
    {
        foreach (Participante p in par)
        {
            if (!p.saiu && p.aluno != null) Sair(p);
        }
        par.Clear();
    }

    private float Sortear(Vector2 intervalo) => Sortear(intervalo.x, intervalo.y);

    private float Sortear(float minimo, float maximo) => minimo + (float)rng.NextDouble() * (maximo - minimo);
}
