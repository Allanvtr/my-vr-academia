using UnityEngine;

/// <summary>
/// Toca o ruído de fundo da sala em loop, com volume definido pelo nível de ruído (0 a 10, vindo do app).
/// Nível 0 é silêncio; nível 10 é o volume máximo. O volume cai enquanto uma pergunta toca,
/// para que ela continue audível.
/// </summary>
[DisallowMultipleComponent]
public class RuidoSala : MonoBehaviour
{
    public const int NivelMaximo = 10;

    public static RuidoSala Instancia { get; private set; }

    [Header("Som")]
    public AudioClip ruido;

    [Header("Volume")]
    [Range(0f, 1f)] private float volumeMaximo = 0.5f;

    // Volume do nível 1, em decibéis em relação ao nível 10. O nível 0 é silêncio.
    [Range(-60f, -10f)] private float decibeisNivelMinimo = -15f;

    [Header("Durante as perguntas")]
    // Fração do volume mantida enquanto a pergunta toca.
    [Range(0f, 1f)] public float fatorDuranteAPergunta = 0.3f;
    public float segundosDeTransicao = 0.5f;

    // -1 usa o nível da configuração do app.
    public int nivelNoEditor = -1;

    private AudioSource fonte;
    private float volumeDoNivel;
    private float fatorAtual = 1f;
    private bool pergunta;

    public int NivelAtual { get; private set; }

    private void Awake()
    {
        Instancia = this;
    }

    private void Start()
    {
        fonte = gameObject.AddComponent<AudioSource>();
        fonte.clip = ruido;
        fonte.loop = true;
        fonte.playOnAwake = false;
        fonte.spatialBlend = 0f; // som de ambiente, sem posição
        fonte.priority = 200;

        int nivel = nivelNoEditor >= 0 ? nivelNoEditor : AndroidIntentReader.GetConfig().Ruido;
        Aplicar(nivel);

        if (ruido == null)
            Debug.LogWarning("[RUIDO] Nenhum áudio configurado.");
    }

    private void OnDestroy()
    {
        if (Instancia == this)
            Instancia = null;
    }

    private void Update()
    {
        if (fonte == null) return;

        float alvo = pergunta ? fatorDuranteAPergunta : 1f;
        float passo = segundosDeTransicao > 0f ? Time.unscaledDeltaTime / segundosDeTransicao : 1f;
        fatorAtual = Mathf.MoveTowards(fatorAtual, alvo, passo);

        fonte.volume = volumeDoNivel * fatorAtual;
    }

    /// <summary>
    /// Volume do nível 0 a 10. Escala em decibéis, porque o ouvido percebe volume de forma logarítmica.
    /// </summary>
    public float VolumeDoNivel(int nivel)
    {
        if (nivel <= 0) return 0f;

        float t = (Mathf.Clamp(nivel, 1, NivelMaximo) - 1) / (float)(NivelMaximo - 1);
        float decibeis = Mathf.Lerp(decibeisNivelMinimo, 0f, t);
        return volumeMaximo * Mathf.Pow(10f, decibeis / 20f);
    }

    public void Aplicar(int nivel)
    {
        nivel = Mathf.Clamp(nivel, 0, NivelMaximo);
        NivelAtual = nivel;
        volumeDoNivel = VolumeDoNivel(nivel);

        if (fonte == null) return;

        fonte.volume = volumeDoNivel * fatorAtual;

        if (nivel > 0 && ruido != null)
        {
            if (!fonte.isPlaying) fonte.Play();
        }
        else
        {
            fonte.Stop();
        }

        Debug.Log($"[RUIDO] Nível {nivel}/{NivelMaximo} → volume {volumeDoNivel:0.000}");
    }

    /// <summary>Abaixa o ruído enquanto uma pergunta toca e o devolve ao terminar.</summary>
    public void DefinirPergunta(bool tocando)
    {
        pergunta = tocando;
    }
}
