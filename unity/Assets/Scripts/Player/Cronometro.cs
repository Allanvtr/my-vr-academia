using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Contagem regressiva da sessão, mostrada em um painel na parede: tempo e uma barra que esvazia.
/// O painel é montado em volta do texto da cena, na posição dele.
/// </summary>
public class Cronometro : MonoBehaviour
{
    public TextMeshProUGUI texto;

    [Header("Painel (unidades da cena)")]
    public Vector2 tamanho = new(1.9f, 0.85f);
    public Vector2 deslocamento = Vector2.zero; // em relação à posição do texto
    public float tamanhoDosNumeros = 0.55f;

    [Header("Cores")]
    public Color corDoPainel = new(0.07f, 0.09f, 0.12f, 0.94f);
    public Color corNormal = Color.white;

    // As cores de alerta podem aumentar a ansiedade de quem apresenta:
    // mantenha igual para todos os participantes do estudo.
    public bool usarCoresDeAlerta = true;
    public float segundosDeAtencao = 60f;
    public float segundosDeUrgencia = 10f;
    public Color corDeAtencao = new(1f, 0.76f, 0.15f);
    public Color corDeUrgencia = new(1f, 0.32f, 0.28f);

    private float tempo;
    private float total;
    private bool rodando = false;
    private int segundosMostrados = -1;

    private Image barra;
    private Sprite arredondado;

    void Awake()
    {
        MontarPainel();
    }

    void Update()
    {
        if (rodando)
        {
            tempo -= Time.deltaTime;

            if (tempo <= 0f)
            {
                tempo = 0f;
                rodando = false;
            }
        }

        AtualizarPainel();
    }

    void OnDestroy()
    {
        if (arredondado != null)
        {
            Destroy(arredondado.texture);
            Destroy(arredondado);
        }
    }

    private void AtualizarPainel()
    {
        int restantes = Mathf.CeilToInt(tempo);

        if (restantes != segundosMostrados)
        {
            segundosMostrados = restantes;
            texto.text = string.Format("{0:00}:{1:00}", restantes / 60, restantes % 60);
        }

        Color cor = CorDoTempo();
        texto.color = cor;

        if (barra != null)
        {
            barra.color = cor;
            barra.rectTransform.anchorMax = new Vector2(total > 0f ? Mathf.Clamp01(tempo / total) : 0f, 1f);
            barra.enabled = tempo > 0f;
        }
    }

    private Color CorDoTempo()
    {
        if (!usarCoresDeAlerta || total <= 0f) return corNormal;
        if (tempo <= segundosDeUrgencia) return corDeUrgencia;

        if (total > segundosDeAtencao && tempo <= segundosDeAtencao) return corDeAtencao;

        return corNormal;
    }

    private void MontarPainel()
    {
        if (texto == null) return;

        arredondado = CriarSpriteArredondado();

        RectTransform original = texto.rectTransform;
        RectTransform painel = CriarImagem("PainelCronometro", original.parent, corDoPainel).rectTransform;
        painel.anchorMin = original.anchorMin;
        painel.anchorMax = original.anchorMax;
        painel.pivot = new Vector2(0.5f, 0.5f);
        painel.sizeDelta = tamanho;
        painel.anchoredPosition3D = original.anchoredPosition3D + (Vector3)deslocamento;
        painel.localRotation = original.localRotation;

        original.SetParent(painel, false);
        Ancorar(original, new Vector2(0f, 0.2f), new Vector2(1f, 0.95f));
        Configurar(texto, tamanhoDosNumeros);

        Image trilho = CriarImagem("Trilho", painel, new Color(1f, 1f, 1f, 0.15f));
        Ancorar(trilho.rectTransform, new Vector2(0.07f, 0.07f), new Vector2(0.93f, 0.13f));

        barra = CriarImagem("Barra", trilho.transform, corNormal);
        barra.sprite = null; // retângulo simples: não deforma ao encolher
        Ancorar(barra.rectTransform, Vector2.zero, Vector2.one);
    }

    private Image CriarImagem(string nome, Transform pai, Color cor)
    {
        GameObject objeto = new(nome, typeof(RectTransform), typeof(Image));
        objeto.layer = pai.gameObject.layer;
        objeto.transform.SetParent(pai, false);

        Image imagem = objeto.GetComponent<Image>();
        imagem.sprite = arredondado;
        imagem.type = Image.Type.Sliced;
        imagem.color = cor;
        imagem.raycastTarget = false;
        return imagem;
    }

    private static void Configurar(TextMeshProUGUI alvo, float tamanhoDaFonte)
    {
        alvo.fontSize = tamanhoDaFonte;
        alvo.enableAutoSizing = false;
        alvo.enableWordWrapping = false;
        alvo.overflowMode = TextOverflowModes.Overflow;
        alvo.alignment = TextAlignmentOptions.Center;
        alvo.raycastTarget = false;
    }

    private static void Ancorar(RectTransform alvo, Vector2 minimo, Vector2 maximo)
    {
        alvo.anchorMin = minimo;
        alvo.anchorMax = maximo;
        alvo.pivot = new Vector2(0.5f, 0.5f);
        alvo.offsetMin = Vector2.zero;
        alvo.offsetMax = Vector2.zero;
        alvo.localScale = Vector3.one;
        alvo.localRotation = Quaternion.identity;
        alvo.anchoredPosition3D = Vector3.zero;
    }

    /// <summary>Retângulo de cantos arredondados gerado em código, para não depender de imagem.</summary>
    private static Sprite CriarSpriteArredondado()
    {
        const int lado = 64;
        const float raio = 31f;
        const float raioNaCena = 0.09f;

        Texture2D textura = new(lado, lado, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };

        for (int y = 0; y < lado; y++)
        {
            for (int x = 0; x < lado; x++)
            {
                float dx = Mathf.Max(raio - (x + 0.5f), (x + 0.5f) - (lado - raio), 0f);
                float dy = Mathf.Max(raio - (y + 0.5f), (y + 0.5f) - (lado - raio), 0f);
                float alfa = Mathf.Clamp01(raio - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                textura.SetPixel(x, y, new Color(1f, 1f, 1f, alfa));
            }
        }

        textura.Apply();

        // No canvas (100 pixels por unidade), esta densidade faz o canto medir raioNaCena.
        float pixelsPorUnidade = raio * 100f / raioNaCena;
        return Sprite.Create(textura, new Rect(0, 0, lado, lado), new Vector2(0.5f, 0.5f),
            pixelsPorUnidade, 0, SpriteMeshType.FullRect, Vector4.one * raio);
    }

    /// <summary>Mostra no editor onde o painel vai aparecer, sem precisar dar Play.</summary>
    void OnDrawGizmosSelected()
    {
        if (texto == null || Application.isPlaying) return;

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(texto.transform.position + (Vector3)deslocamento, new Vector3(tamanho.x, tamanho.y, 0.01f));
    }

    public void Parar()
    {
        rodando = false;
    }

    public void Resetar(float time)
    {
        tempo = Mathf.Max(0f, time);
        total = tempo;
        rodando = true;
    }

    public void SetTime(float time)
    {
        Resetar(time);
    }

    public float GetTime()
    {
        return tempo;
    }

    public bool Terminou()
    {
        return tempo <= 0f;
    }

    public bool EstaRodando()
    {
        return rodando;
    }
}
