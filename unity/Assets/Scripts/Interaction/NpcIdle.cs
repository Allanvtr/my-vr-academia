using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Movimentos sutis de plateia gerados por código, somados à pose do Animator:
/// respiração, balanço do tronco, mudanças de postura, acenos de cabeça e
/// olhadas rápidas para outros pontos da sala.
/// Cada NPC sorteia frequências, fases e intervalos próprios, para que a plateia
/// não se mova em sincronia.
/// Roda antes do <see cref="NpcGaze"/>, para que o olhar seja calculado já com o tronco no lugar.
/// </summary>
[DefaultExecutionOrder(-10)]
[DisallowMultipleComponent]
public class NpcIdle : MonoBehaviour
{
    [Header("Ossos do tronco (preenchidos automaticamente se vazios)")]
    public Transform tronco;
    public Transform peito;

    [Header("Respiração")]
    public Vector2 respiracoesPorMinuto = new(12f, 16f);
    [Range(0f, 5f)] public float amplitudeRespiracao = 1.2f;

    [Header("Balanço")]
    [Range(0f, 5f)] public float amplitudeBalanco = 3f;
    public float velocidadeBalanco = 0.15f;

    [Header("Postura")]
    public Vector2 intervaloPostura = new(8f, 20f);
    [Range(0f, 10f)] public float inclinacaoFrenteMaxima = 4f;
    [Range(0f, 10f)] public float inclinacaoLadoMaxima = 2.5f;
    public float transicaoPostura = 2.5f;

    [Header("Movimento contínuo (o que nunca para)")]
    public Vector2 amplitudeDerivaCabeca = new(4f, 2.5f); // x = giro lateral, y = inclinação (graus)
    public float velocidadeDerivaCabeca = 0.35f;
    [Range(0f, 5f)] public float amplitudeOmbros = 1.5f;
    [Range(0f, 8f)] public float amplitudeMaos = 3f;
    [Range(0f, 3f)] public float amplitudeBalancoRapido = 0.5f;

    [Header("Aceno de cabeça")]
    public Vector2 intervaloAceno = new(6f, 20f);
    public Vector2 amplitudeAceno = new(6f, 10f);
    public float duracaoAceno = 0.6f;

    [Header("Negação (balançar a cabeça)")]
    // Mais rara que o aceno. Para testar mais rápido, algo como (20, 40).
    public Vector2 intervaloNegacao = new(120f, 300f);
    [Range(0f, 30f)] public float amplitudeNegacao = 12f;
    public float duracaoNegacao = 0.55f;
    public Vector2Int repeticoesNegacao = new(2, 4);

    [Header("Olhar em volta")]
    public Vector2 intervaloOlharEmVolta = new(12f, 30f);
    public Vector2 duracaoOlharEmVolta = new(1f, 3f);

    [Header("Mão levantada")]
    [Range(0f, 1f)] public float pesoComMaoLevantada = 0.3f;

    [Header("Aleatoriedade")]
    public int semente = 0; // 0 = usa a semente da sessão

    private System.Random rng;
    private NpcGaze gaze;
    private GazeAnimation gazeAnimation;

    private OssoRotacao ossoTronco;
    private OssoRotacao ossoPeito;
    private OssoRotacao ossoOmbroD, ossoOmbroE, ossoMaoD, ossoMaoE;
    private float[] sementesRuido;

    private float frequenciaRespiracao;
    private float faseRespiracao;
    private float ruidoX;
    private float ruidoY;

    private Vector2 posturaAtual;
    private Vector2 posturaAlvo;
    private Vector2 posturaVelocidade;
    private float proximaPostura;

    private float proximoAceno;
    private float inicioAceno = -1f;
    private float amplitudeAcenoAtual;
    private int repeticoesAceno;

    private float proximaNegacao;
    private float inicioNegacao = -1f;
    private int repeticoesNegacaoAtual;

    private float proximoOlharEmVolta;
    private float fimOlharEmVolta = -1f;

    private float peso = 1f;
    private float pesoVelocidade;

    // Controlados por outros scripts (ex.: NpcCochicho).
    private bool emConversa = false;
    private float giroTroncoAlvo = 0f;
    private float giroTroncoAtual = 0f;
    private float giroTroncoVelocidade;

    /// <summary>
    /// Enquanto verdadeiro, o NPC não inicia acenos nem olhadas próprias,
    /// deixando a cabeça livre para quem o controla.
    /// </summary>
    public bool EmConversa
    {
        get => emConversa;
        set
        {
            if (value == emConversa) return;
            emConversa = value;

            if (gaze != null)
            {
                gaze.AcenoGraus = 0f;
                gaze.NegacaoGraus = 0f;
                if (fimOlharEmVolta >= 0f) gaze.VoltarAoApresentador();
            }

            inicioAceno = -1f;
            inicioNegacao = -1f;
            proximaNegacao = Time.time + Sortear(intervaloNegacao);
            fimOlharEmVolta = -1f;

            float agora = Time.time;
            proximoAceno = agora + Sortear(intervaloAceno);
            proximoOlharEmVolta = agora + Sortear(intervaloOlharEmVolta);
        }
    }

    /// <summary>
    /// Giro extra do tronco em graus (positivo = para a direita do NPC), aplicado com suavização.
    /// </summary>
    public float GiroTroncoGraus
    {
        get => giroTroncoAlvo;
        set => giroTroncoAlvo = value;
    }

    private void Start()
    {
        rng = semente != 0 ? new System.Random(semente) : SementeSessao.Criar($"idle:{name}");

        gaze = GetComponent<NpcGaze>();
        gazeAnimation = GetComponent<GazeAnimation>();

        if (tronco == null)
            tronco = OssoRotacao.BuscarFilho(transform, "spine_01.x");

        if (peito == null)
            peito = OssoRotacao.BuscarFilho(transform, "spine_02.x");

        ossoTronco = tronco != null ? new OssoRotacao(tronco) : null;
        ossoPeito = peito != null ? new OssoRotacao(peito) : null;

        if (ossoTronco == null && ossoPeito == null)
            Debug.LogWarning($"[IDLE] {name}: ossos do tronco não encontrados. Só os movimentos de cabeça vão funcionar.");

        ossoOmbroD = CriarOsso("shoulder.r");
        ossoOmbroE = CriarOsso("shoulder.l");
        ossoMaoD = CriarOsso("hand.r");
        ossoMaoE = CriarOsso("hand.l");

        sementesRuido = new float[16];
        for (int i = 0; i < sementesRuido.Length; i++)
            sementesRuido[i] = Sortear(0f, 1000f);

        frequenciaRespiracao = Sortear(respiracoesPorMinuto) / 60f;
        faseRespiracao = Sortear(0f, Mathf.PI * 2f);
        ruidoX = Sortear(0f, 1000f);
        ruidoY = Sortear(0f, 1000f);

        float agora = Time.time;
        proximaPostura = agora + Sortear(intervaloPostura);
        proximoAceno = agora + Sortear(intervaloAceno);
        proximaNegacao = agora + Sortear(intervaloNegacao);
        proximoOlharEmVolta = agora + Sortear(intervaloOlharEmVolta);
    }

    private void Update()
    {
        float agora = Time.time;

        bool maoLevantada = gazeAnimation != null && gazeAnimation.MaoLevantada;
        peso = Mathf.SmoothDamp(peso, maoLevantada ? pesoComMaoLevantada : 1f, ref pesoVelocidade, 0.3f);

        AtualizarPostura(agora);

        if (gaze != null)
            gaze.DerivaGraus = new Vector2(
                (Ruido(10, velocidadeDerivaCabeca) * 0.7f + Ruido(11, velocidadeDerivaCabeca * 2.3f) * 0.3f) * amplitudeDerivaCabeca.x,
                (Ruido(12, velocidadeDerivaCabeca) * 0.7f + Ruido(13, velocidadeDerivaCabeca * 2.3f) * 0.3f) * amplitudeDerivaCabeca.y);
        giroTroncoAtual = Mathf.SmoothDamp(giroTroncoAtual, giroTroncoAlvo, ref giroTroncoVelocidade, 0.4f);

        if (gaze != null && gaze.enabled && !emConversa)
        {
            AtualizarAceno(agora, maoLevantada);
            AtualizarNegacao(agora, maoLevantada);
            AtualizarOlharEmVolta(agora, maoLevantada);
        }
    }

    private void LateUpdate()
    {
        if (ossoTronco == null && ossoPeito == null)
            return;

        Vector3 frente, cima, direita;
        if (gaze == null || !gaze.TentarObterEixos(out frente, out cima, out direita))
        {
            frente = transform.forward;
            cima = transform.up;
            direita = transform.right;
        }

        float t = Time.time;

        float respiracao = Mathf.Sin(t * frequenciaRespiracao * Mathf.PI * 2f + faseRespiracao) * amplitudeRespiracao;

        float balancoYaw = (Mathf.PerlinNoise(ruidoX + t * velocidadeBalanco, 0f) - 0.5f) * 2f * amplitudeBalanco
                         + Ruido(0, 0.3f) * amplitudeBalancoRapido;
        float balancoRoll = (Mathf.PerlinNoise(0f, ruidoY + t * velocidadeBalanco) - 0.5f) * 2f * amplitudeBalanco
                          + Ruido(1, 0.25f) * amplitudeBalancoRapido;

        // Metade da postura e do balanço em cada osso do tronco; a respiração fica no peito.
        float pitchBase = posturaAtual.x * 0.5f;
        float rollBase = (posturaAtual.y + balancoRoll) * 0.5f;
        float yawBase = balancoYaw * 0.5f * peso + giroTroncoAtual * 0.5f;

        ossoTronco?.Aplicar(Desvio(yawBase, pitchBase * peso, rollBase * peso, frente, cima, direita));
        ossoPeito?.Aplicar(Desvio(yawBase, (pitchBase + respiracao) * peso, rollBase * peso, frente, cima, direita));

        // Ombros sobem um pouco com a respiração e derivam; as mãos nunca ficam congeladas.
        float ombroResp = respiracao * 0.6f;
        ossoOmbroD?.Aplicar(Desvio(Ruido(2, 0.2f) * amplitudeOmbros * peso, 0f, (-ombroResp + Ruido(3, 0.2f) * amplitudeOmbros * 0.5f) * peso, frente, cima, direita));
        ossoOmbroE?.Aplicar(Desvio(Ruido(4, 0.2f) * amplitudeOmbros * peso, 0f, (ombroResp + Ruido(5, 0.2f) * amplitudeOmbros * 0.5f) * peso, frente, cima, direita));
        ossoMaoD?.Aplicar(Desvio(Ruido(6, 0.3f) * amplitudeMaos * peso, Ruido(7, 0.25f) * amplitudeMaos * peso, 0f, frente, cima, direita));
        ossoMaoE?.Aplicar(Desvio(Ruido(8, 0.3f) * amplitudeMaos * peso, Ruido(9, 0.25f) * amplitudeMaos * peso, 0f, frente, cima, direita));
    }

    private OssoRotacao CriarOsso(string nome)
    {
        Transform osso = OssoRotacao.BuscarFilho(transform, nome);
        return osso != null ? new OssoRotacao(osso) : null;
    }

    /// <summary>Ruído suave contínuo entre -1 e 1, próprio de cada NPC.</summary>
    private float Ruido(int canal, float velocidade)
    {
        float n = Mathf.PerlinNoise(sementesRuido[canal] + Time.time * velocidade, sementesRuido[canal] * 0.37f);
        return Mathf.Clamp((n - 0.5f) * 2.4f, -1f, 1f);
    }

    private static Quaternion Desvio(float yaw, float pitchFrente, float roll, Vector3 frente, Vector3 cima, Vector3 direita)
    {
        // pitchFrente positivo inclina o tronco para a frente.
        return Quaternion.AngleAxis(yaw, cima)
             * Quaternion.AngleAxis(pitchFrente, direita)
             * Quaternion.AngleAxis(roll, frente);
    }

    private void AtualizarPostura(float agora)
    {
        if (agora >= proximaPostura)
        {
            posturaAlvo = new Vector2(
                Sortear(-inclinacaoFrenteMaxima * 0.5f, inclinacaoFrenteMaxima),
                Sortear(-inclinacaoLadoMaxima, inclinacaoLadoMaxima)
            );
            proximaPostura = agora + Sortear(intervaloPostura);
        }

        posturaAtual = Vector2.SmoothDamp(posturaAtual, posturaAlvo, ref posturaVelocidade, transicaoPostura);
    }

    private void AtualizarAceno(float agora, bool maoLevantada)
    {
        if (inicioAceno < 0f)
        {
            if (agora < proximoAceno || maoLevantada || fimOlharEmVolta >= 0f || inicioNegacao >= 0f)
                return;

            int repeticoes = rng.Next(1, 3);
            if (!PodeIniciar(GestoPlateia.Aceno, duracaoAceno * repeticoes))
            {
                proximoAceno = agora + Sortear(1f, 3f);
                return;
            }

            inicioAceno = agora;
            amplitudeAcenoAtual = Sortear(amplitudeAceno);
            repeticoesAceno = repeticoes;
        }

        float decorrido = agora - inicioAceno;
        float duracaoTotal = duracaoAceno * repeticoesAceno;

        if (decorrido >= duracaoTotal)
        {
            gaze.AcenoGraus = 0f;
            inicioAceno = -1f;
            proximoAceno = agora + Sortear(intervaloAceno);
            return;
        }

        float fase = (decorrido % duracaoAceno) / duracaoAceno;

        // Começa e termina com velocidade zero, e cada repetição é menor que a anterior.
        float curva = (1f - Mathf.Cos(fase * Mathf.PI * 2f)) * 0.5f;
        float reducao = Mathf.Pow(0.6f, Mathf.Floor(decorrido / duracaoAceno));
        gaze.AcenoGraus = curva * reducao * amplitudeAcenoAtual;
    }

    private void AtualizarNegacao(float agora, bool maoLevantada)
    {
        if (inicioNegacao < 0f)
        {
            if (agora < proximaNegacao || maoLevantada || inicioAceno >= 0f || fimOlharEmVolta >= 0f)
                return;

            int repeticoes = rng.Next(repeticoesNegacao.x, repeticoesNegacao.y + 1);
            if (!PodeIniciar(GestoPlateia.Negacao, duracaoNegacao * repeticoes))
            {
                proximaNegacao = agora + Sortear(5f, 15f);
                return;
            }

            inicioNegacao = agora;
            repeticoesNegacaoAtual = repeticoes;
        }

        float decorrido = agora - inicioNegacao;
        float duracaoTotal = duracaoNegacao * repeticoesNegacaoAtual;

        if (decorrido >= duracaoTotal || maoLevantada)
        {
            gaze.NegacaoGraus = 0f;
            inicioNegacao = -1f;
            proximaNegacao = agora + Sortear(intervaloNegacao);
            return;
        }

        // Balanço de um lado para o outro, com entrada e saída suaves.
        float envelope = Mathf.Sin(decorrido / duracaoTotal * Mathf.PI);
        gaze.NegacaoGraus = Mathf.Sin(decorrido / duracaoNegacao * Mathf.PI * 2f) * amplitudeNegacao * envelope;
    }

    private void AtualizarOlharEmVolta(float agora, bool maoLevantada)
    {
        if (fimOlharEmVolta >= 0f)
        {
            if (agora >= fimOlharEmVolta || maoLevantada)
            {
                gaze.VoltarAoApresentador();
                fimOlharEmVolta = -1f;
                proximoOlharEmVolta = agora + Sortear(intervaloOlharEmVolta);
            }
            return;
        }

        if (agora < proximoOlharEmVolta || maoLevantada || inicioAceno >= 0f || inicioNegacao >= 0f)
            return;

        float duracao = Sortear(duracaoOlharEmVolta);
        if (!PodeIniciar(GestoPlateia.OlharEmVolta, duracao))
        {
            proximoOlharEmVolta = agora + Sortear(1f, 4f);
            return;
        }

        gaze.OlharPara(EscolherPontoParaOlhar());
        fimOlharEmVolta = agora + duracao;
    }

    private static bool PodeIniciar(GestoPlateia gesto, float duracao)
    {
        CoordenadorPlateia coordenador = CoordenadorPlateia.Instancia;
        return coordenador == null || coordenador.TentarIniciarGesto(gesto, duracao);
    }

    private Vector3 EscolherPontoParaOlhar()
    {
        // Metade das vezes olha para um colega; nas outras, para um ponto qualquer à frente.
        if (rng.NextDouble() < 0.5)
        {
            List<GazeAnimation> colegas = CoordenadorPlateia.AlunosAtivos();
            colegas.Remove(gazeAnimation);

            if (colegas.Count > 0)
                return colegas[rng.Next(colegas.Count)].PontoOlhar.position;
        }

        Vector3 frente = transform.forward, cima = transform.up, direita = transform.right;
        gaze?.TentarObterEixos(out frente, out cima, out direita);

        Vector3 origem = gaze != null && gaze.cabeca != null ? gaze.cabeca.position : transform.position;
        return origem
             + frente * 3f
             + direita * Sortear(-2.5f, 2.5f)
             + cima * Sortear(-1.2f, 0.6f);
    }

    private float Sortear(Vector2 intervalo) => Sortear(intervalo.x, intervalo.y);

    private float Sortear(float minimo, float maximo) => minimo + (float)rng.NextDouble() * (maximo - minimo);
}
