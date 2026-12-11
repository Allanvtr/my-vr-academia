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
    [Tooltip("Osso da cabeça. Se vazio, procura 'head.x' na hierarquia.")]
    public Transform cabeca;

    [Tooltip("Osso do pescoço. Se vazio, procura 'neck.x' na hierarquia.")]
    public Transform pescoco;

    [Tooltip("Para onde olhar. Se vazio, usa a câmera do jogador.")]
    public Transform alvo;

    [Header("Limites")]
    [Range(0f, 90f)] public float yawMaximo = 60f;
    [Range(0f, 60f)] public float pitchMaximo = 25f;

    [Tooltip("Se o alvo estiver mais para o lado do que isso, o NPC volta a olhar para frente.")]
    [Range(0f, 180f)] public float anguloDesistir = 110f;

    [Header("Movimento")]
    [Tooltip("Tempo aproximado (s) para a cabeça alcançar o alvo.")]
    public float suavizacao = 0.35f;

    [Tooltip("Fração da rotação feita pelo pescoço; o resto fica com a cabeça.")]
    [Range(0f, 1f)] public float parcelaPescoco = 0.35f;

    [Tooltip("Intensidade do olhar (0 = desligado, 1 = olha direto para o alvo).")]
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

    private void Start()
    {
        if (cabeca == null)
            cabeca = BuscarFilho(transform, "head.x");

        if (pescoco == null)
            pescoco = BuscarFilho(transform, "neck.x");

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
        if (alvo == null)
        {
            alvo = EncontrarCamera();
            if (alvo == null) return;
        }

        if (!frenteDetectada)
            DetectarFrente();

        Vector3 frente = transform.forward * sinalFrente;
        Vector3 cima = transform.up;
        Vector3 direita = Vector3.Cross(cima, frente);

        Vector3 direcao = alvo.position - cabeca.position;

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

        ossoCabeca.Aplicar(Desvio(yawAtual * (1f - parcela), pitchAtual * (1f - parcela), cima, direita));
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

    private static Transform BuscarFilho(Transform raiz, string nome)
    {
        if (raiz.name == nome)
            return raiz;

        foreach (Transform filho in raiz)
        {
            Transform encontrado = BuscarFilho(filho, nome);
            if (encontrado != null)
                return encontrado;
        }

        return null;
    }

    /// <summary>
    /// Aplica um desvio sobre a pose do Animator. Se o Animator não animar
    /// este osso, reaproveita a pose base guardada para não acumular rotação.
    /// </summary>
    private class OssoRotacao
    {
        private readonly Transform osso;
        private Quaternion poseBaseLocal;
        private Quaternion ultimaAplicadaLocal;
        private bool aplicouAntes = false;

        public OssoRotacao(Transform osso)
        {
            this.osso = osso;
            poseBaseLocal = osso.localRotation;
        }

        public void Aplicar(Quaternion desvioMundo)
        {
            bool animatorEscreveu = !aplicouAntes || osso.localRotation != ultimaAplicadaLocal;

            if (animatorEscreveu)
                poseBaseLocal = osso.localRotation;
            else
                osso.localRotation = poseBaseLocal;

            osso.rotation = desvioMundo * osso.rotation;

            ultimaAplicadaLocal = osso.localRotation;
            aplicouAntes = true;
        }
    }
}
