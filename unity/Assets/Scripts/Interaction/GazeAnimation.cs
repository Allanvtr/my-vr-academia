using UnityEngine;

public class GazeAnimation : MonoBehaviour
{
    public Transform pontoOlhar;

    private int perguntaIndex = -1;
    private Animator animator;

    private bool maoLevantada = false;
    private bool perguntaRespondida = false;

    public int PerguntaIndex => perguntaIndex;
    public bool MaoLevantada => maoLevantada;
    public bool PerguntaRespondida => perguntaRespondida;
    public Transform PontoOlhar => pontoOlhar != null ? pontoOlhar : transform;

    private void Awake()
    {
        // Todo personagem da plateia olha para o apresentador e se move sutilmente.
        // Se os componentes já foram adicionados no editor, mantém a configuração de lá.
        if (!TryGetComponent<NpcGaze>(out _))
            gameObject.AddComponent<NpcGaze>();

        if (!TryGetComponent<NpcIdle>(out _))
            gameObject.AddComponent<NpcIdle>();
    }

    private void Start()
    {
        animator = GetComponentInChildren<Animator>();
        if (animator == null)
            Debug.LogError($"Animator não encontrado em {name}!");
    }

    public void DefinirPergunta(int index)
    {
        perguntaIndex = index;
        perguntaRespondida = false;
        maoLevantada = false;
        Debug.Log($"[GAZE] {name} recebeu a pergunta {index}");
    }

    public void LevantarMao()
    {
        if (perguntaRespondida || perguntaIndex < 0) return;
        maoLevantada = true;
        animator.SetTrigger("PlayAnim");
        Debug.Log($"[GAZE] {name} levantou a mão. Pergunta: {perguntaIndex}");
    }

    public void BaixarMao()
    {
        maoLevantada = false;
        animator.SetTrigger("BaixarMao");
        Debug.Log($"[GAZE] {name} baixou a mão.");
    }

    public void MarcarComoRespondida()
    {
        perguntaRespondida = true;
        maoLevantada = false;
    }

    public bool TemPergunta() => perguntaIndex >= 0 && !perguntaRespondida;
}