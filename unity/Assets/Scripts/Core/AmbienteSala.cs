using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Aplica o nível de brilho da sala (0 a 10, vindo do app) a todas as fontes de luz da cena:
/// as luzes, a luz ambiente, o reflexo e o céu. Nível 10 mantém a sala como foi montada;
/// nível 0 deixa a sala no mínimo definido em <see cref="fatorMinimo"/>.
/// Criado automaticamente na cena da plateia.
/// </summary>
[DisallowMultipleComponent]
public class AmbienteSala : MonoBehaviour
{
    public const int NivelMaximo = 10;

    [Header("Brilho")]
    [Range(0.02f, 1f)] private float fatorMinimo = 0.5f;

    public int nivelNoEditor = -1; // -1 = usa o nível da configuração do app

    [Header("Luminárias")]
    // As lâmpadas (objetos "lampada*") brilham na proporção da luz da sala.
    // 1 deixa a lâmpada branca no nível 10; mais que 1 só importa com pós-processamento.
    [Range(0f, 2f)] public float emissaoDasLuminarias = 1f;

    private readonly Dictionary<Light, float> intensidadesOriginais = new();
    private float ambienteOriginal;
    private float reflexoOriginal;
    private Material ceu;
    private float exposicaoOriginal;
    private readonly List<Material> luminarias = new();

    public int NivelAtual { get; private set; } = NivelMaximo;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CriarAutomaticamente()
    {
        if (FindFirstObjectByType<AmbienteSala>() != null) return;
        if (FindFirstObjectByType<GazeAnimation>() == null) return; // só na cena da plateia

        new GameObject("AmbienteSala").AddComponent<AmbienteSala>();
    }

    private void Start()
    {
        GuardarOriginais();

        int nivel = nivelNoEditor >= 0 ? nivelNoEditor : AndroidIntentReader.GetConfig().Brilho;
        Aplicar(nivel);
    }

    private void OnDestroy()
    {
        // Devolve o céu original, para não vazar o material copiado.
        if (ceu != null)
            Destroy(ceu);

        foreach (Material material in luminarias)
        {
            if (material != null)
                Destroy(material);
        }
    }

    /// <summary>
    /// Fator de luz do nível 0 a 10. A curva é exponencial: cada passo multiplica a luz pelo mesmo valor,
    /// o que se aproxima de passos iguais para o olho, ao contrário de uma curva linear.
    /// </summary>
    public float FatorDoNivel(int nivel)
    {
        float t = Mathf.Clamp01(nivel / (float)NivelMaximo);
        return Mathf.Pow(fatorMinimo, 1f - t);
    }

    public void Aplicar(int nivel)
    {
        nivel = Mathf.Clamp(nivel, 0, NivelMaximo);
        float fator = FatorDoNivel(nivel);
        NivelAtual = nivel;

        foreach (KeyValuePair<Light, float> par in intensidadesOriginais)
        {
            if (par.Key != null)
                par.Key.intensity = par.Value * fator;
        }

        RenderSettings.ambientIntensity = ambienteOriginal * fator;
        RenderSettings.reflectionIntensity = reflexoOriginal * fator;

        if (ceu != null)
            ceu.SetFloat("_Exposure", exposicaoOriginal * fator);

        Color emissao = Color.white * (emissaoDasLuminarias * fator);
        foreach (Material material in luminarias)
        {
            if (material != null)
                material.SetColor("_EmissionColor", emissao);
        }

        // A luz ambiente vem do céu e só é recalculada sob pedido.
        DynamicGI.UpdateEnvironment();

        Debug.Log($"[SALA] Brilho {nivel}/{NivelMaximo} → luz x{fator:0.00}");
    }

    private void GuardarOriginais()
    {
        foreach (Light luz in FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            intensidadesOriginais[luz] = luz.intensity;

        // Cada lâmpada ganha uma cópia do material, para o asset do projeto não mudar.
        foreach (Renderer renderer in FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!renderer.gameObject.name.StartsWith("lampada")) continue;

            Material copia = renderer.material;
            copia.EnableKeyword("_EMISSION");
            copia.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            luminarias.Add(copia);
        }

        ambienteOriginal = RenderSettings.ambientIntensity;
        reflexoOriginal = RenderSettings.reflectionIntensity;

        // O material do céu é um asset compartilhado. Altera-se uma cópia, para não
        // mudar o arquivo no editor.
        if (RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_Exposure"))
        {
            ceu = new Material(RenderSettings.skybox);
            exposicaoOriginal = ceu.GetFloat("_Exposure");
            RenderSettings.skybox = ceu;
        }
    }

    /// <summary>
    /// Mede a luminância média da imagem da câmera em cada nível e escreve a tabela no Console.
    /// Use no editor, em Play: clique com o botão direito no componente e escolha "Calibrar".
    /// </summary>
    [ContextMenu("Calibrar")]
    private void Calibrar() => StartCoroutine(CalibrarCoroutine());

    private IEnumerator CalibrarCoroutine()
    {
        Camera camera = FindFirstObjectByType<Camera>();
        if (camera == null)
        {
            Debug.LogError("[SALA] Calibração: nenhuma câmera na cena.");
            yield break;
        }

        int nivelOriginal = NivelAtual;
        RenderTexture anterior = camera.targetTexture;
        RenderTexture rt = RenderTexture.GetTemporary(128, 128, 24);
        Texture2D leitura = new(rt.width, rt.height, TextureFormat.RGBA32, false);

        System.Text.StringBuilder tabela = new("[SALA] Calibração (luminância média, 0 a 1, em espaço linear)\nnível | fator | luminância | relativa ao nível 10\n");
        float referencia = 0f;
        float[] medias = new float[NivelMaximo + 1];

        for (int nivel = NivelMaximo; nivel >= 0; nivel--)
        {
            Aplicar(nivel);
            yield return null; // a luz ambiente precisa de um quadro para atualizar

            camera.targetTexture = rt;
            camera.Render();

            RenderTexture ativa = RenderTexture.active;
            RenderTexture.active = rt;
            leitura.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            leitura.Apply();
            RenderTexture.active = ativa;

            medias[nivel] = LuminanciaMedia(leitura);
            if (nivel == NivelMaximo) referencia = Mathf.Max(medias[nivel], 1e-6f);
        }

        for (int nivel = 0; nivel <= NivelMaximo; nivel++)
            tabela.AppendLine($"{nivel,5} | {FatorDoNivel(nivel):0.000} | {medias[nivel]:0.0000} | {medias[nivel] / referencia * 100f:0}%");

        Debug.Log(tabela.ToString());

        camera.targetTexture = anterior;
        RenderTexture.ReleaseTemporary(rt);
        Destroy(leitura);
        Aplicar(nivelOriginal);
    }

    private static float LuminanciaMedia(Texture2D textura)
    {
        Color32[] pixels = textura.GetPixels32();
        double soma = 0;

        foreach (Color32 p in pixels)
        {
            Color linear = ((Color)p).linear;
            soma += 0.2126 * linear.r + 0.7152 * linear.g + 0.0722 * linear.b; // Rec. 709
        }

        return (float)(soma / pixels.Length);
    }
}
