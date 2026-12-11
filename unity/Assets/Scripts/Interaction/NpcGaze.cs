using UnityEngine;

/// <summary>
/// Faz o NPC virar a cabeça (e um pouco o pescoço) na direção do apresentador.
/// A rotação é aplicada no LateUpdate, por cima da pose do Animator,
/// com suavização e limites de ângulo para não parecer robótico.
/// </summary>
[DisallowMultipleComponent]
public class NpcGaze : MonoBehaviour
{
    [Header("Referências (preenchidas automaticamente se vazias)")]
    public Transform cabeca;
    public Transform pescoco;
    public Transform alvo;

    [Header("Limites")]
    [Range(0f, 90f)] public float yawMaximo = 60f;
    [Range(0f, 60f)] public float pitchMaximo = 25f;
    [Range(0f, 180f)] public float anguloDesistir = 110f;

    [Header("Movimento")]
    public float suavizacao = 0.35f;
    [Range(0f, 1f)] public float parcelaPescoco = 0.35f;
    [Range(0f, 1f)] public float peso = 1f;

    private float yawAtual;
    private float pitchAtual;
    private float yawVelocidade;
    private float pitchVelocidade;

    // O modelo pode estar orientado para +Z ou -Z; detectado no primeiro frame.
    private float sinalFrente = 1f;
    private bool frenteDetectada = false;

    private OssoRotacao ossoCabeca;
    private OssoRotacao ossoPescoco;

    // Ajustes vindos de outros scripts (ex.: NpcIdle).
    private bool temAlvoTemporario = false;
    private Vector3 alvoTemporario;
    private float acenoGraus = 0f;
    private float negacaoGraus = 0f;
    private Vector2 derivaGraus = Vector2.zero;

    /// <summary>
    /// Inclinação extra da cabeça para baixo, em graus, somada ao olhar (usada no aceno).
    /// </summary>
    public float AcenoGraus
    {
        get => acenoGraus;
        set => acenoGraus = value;
    }

    /// <summary>
    /// Giro extra da cabeça para o lado, em graus, somado ao olhar (usado na negação).
    /// </summary>
    public float NegacaoGraus
    {
        get => negacaoGraus;
        set => negacaoGraus = value;
    }

    /// <summary>
    /// Deriva contínua da cabeça (x = giro lateral, y = inclinação, positivo = para cima), em graus,
    /// somada ao olhar. Faz o olhar nunca ficar perfeitamente parado.
    /// </summary>
    public Vector2 DerivaGraus
    {
        get => derivaGraus;
        set => derivaGraus = value;
    }

    /// <summary>
    /// Olha para um ponto qualquer em vez do apresentador, até <see cref="VoltarAoApresentador"/>.
    /// </summary>
    public void OlharPara(Vector3 ponto)
    {
        alvoTemporario = ponto;
        temAlvoTemporario = true;
    }

    public void VoltarAoApresentador()
    {
        temAlvoTemporario = false;
    }

    /// <summary>
    /// Eixos do corpo do NPC (frente, cima, direita), já corrigidos para modelos virados para -Z.
    /// Retorna false enquanto o apresentador ainda não foi encontrado.
    /// </summary>
    public bool TentarObterEixos(out Vector3 frente, out Vector3 cima, out Vector3 direita)
    {
        cima = transform.up;
        frente = transform.forward;
        direita = transform.right;

        if (alvo == null)
            alvo = EncontrarCamera();

        if (alvo == null)
            return false;

        if (!frenteDetectada)
            DetectarFrente();

        frente = transform.forward * sinalFrente;
        direita = Vector3.Cross(cima, frente);
        return true;
    }

    private void Start()
    {
        if (cabeca == null)
            cabeca = OssoRotacao.BuscarFilho(transform, "head.x");

        if (pescoco == null)
            pescoco = OssoRotacao.BuscarFilho(transform, "neck.x");

        if (cabeca == null)
        {
            Debug.LogWarning($"[OLHAR] {name}: osso da cabeça não encontrado. Olhar desativado.");
            enabled = false;
            return;
        }

        ossoCabeca = new OssoRotacao(cabeca);
        ossoPescoco = pescoco != null ? new OssoRotacao(pescoco) : null;

        if (alvo == null)
            alvo = EncontrarCamera();
    }

    private void LateUpdate()
    {
        if (!TentarObterEixos(out Vector3 frente, out Vector3 cima, out Vector3 direita))
            return;

        Vector3 pontoAlvo = temAlvoTemporario ? alvoTemporario : alvo.position;
        Vector3 direcao = pontoAlvo - cabeca.position;

        // Ângulos do alvo no referencial do corpo do NPC.
        float x = Vector3.Dot(direcao, direita);
        float y = Vector3.Dot(direcao, cima);
        float z = Vector3.Dot(direcao, frente);

        float yawAlvo = Mathf.Atan2(x, z) * Mathf.Rad2Deg;
        float pitchAlvo = Mathf.Atan2(y, new Vector2(x, z).magnitude) * Mathf.Rad2Deg;

        if (Mathf.Abs(yawAlvo) > anguloDesistir)
        {
            yawAlvo = 0f;
            pitchAlvo = 0f;
        }

        yawAlvo = Mathf.Clamp(yawAlvo, -yawMaximo, yawMaximo) * peso;
        pitchAlvo = Mathf.Clamp(pitchAlvo, -pitchMaximo, pitchMaximo) * peso;

        yawAtual = Mathf.SmoothDampAngle(yawAtual, yawAlvo, ref yawVelocidade, suavizacao);
        pitchAtual = Mathf.SmoothDampAngle(pitchAtual, pitchAlvo, ref pitchVelocidade, suavizacao);

        float parcela = ossoPescoco != null ? parcelaPescoco : 0f;

        if (ossoPescoco != null)
            ossoPescoco.Aplicar(Desvio(yawAtual * parcela, pitchAtual * parcela, cima, direita));

        ossoCabeca.Aplicar(Desvio(yawAtual * (1f - parcela) + negacaoGraus + derivaGraus.x,
                                  pitchAtual * (1f - parcela) - acenoGraus + derivaGraus.y, cima, direita));
    }

    private static Quaternion Desvio(float yaw, float pitch, Vector3 cima, Vector3 direita)
    {
        // Pitch positivo = olhar para cima, que é rotação negativa em torno do eixo direito.
        return Quaternion.AngleAxis(yaw, cima) * Quaternion.AngleAxis(-pitch, direita);
    }

    private void DetectarFrente()
    {
        // A plateia está de frente para o apresentador: se o alvo estiver atrás
        // do eixo +Z do modelo, o modelo está orientado para -Z.
        Vector3 paraAlvo = alvo.position - transform.position;
        sinalFrente = Vector3.Dot(transform.forward, paraAlvo) >= 0f ? 1f : -1f;
        frenteDetectada = true;
    }

    private static Transform EncontrarCamera()
    {
        if (Camera.main != null)
            return Camera.main.transform;

        GazeManager gazeManager = FindFirstObjectByType<GazeManager>();
        if (gazeManager != null && gazeManager.cam != null)
            return gazeManager.cam.transform;

        Camera qualquer = FindFirstObjectByType<Camera>();
        return qualquer != null ? qualquer.transform : null;
    }
}
