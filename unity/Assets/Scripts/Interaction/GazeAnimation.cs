using UnityEngine;

public class GazeAnimation : MonoBehaviour
{
    public Transform pontoOlhar;

    private Animator animator;

    private bool maoLevantada = false;
    private int perguntasFeitas = 0;

    public bool MaoLevantada => maoLevantada;
    public int PerguntasFeitas => perguntasFeitas;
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

    public void LevantarMao()
    {
        if (maoLevantada) return;

        maoLevantada = true;
        animator.ResetTrigger("BaixarMao");
        animator.SetTrigger("PlayAnim");
        Debug.Log($"[GAZE] {name} levantou a mão.");
    }

    public void BaixarMao()
    {
        // Sem a mão levantada, o trigger ficaria pendente e abaixaria a mão na próxima vez.
        if (!maoLevantada) return;

        maoLevantada = false;
        animator.ResetTrigger("PlayAnim");
        animator.SetTrigger("BaixarMao");
        Debug.Log($"[GAZE] {name} baixou a mão.");
    }

    /// <summary>
    /// O aluno fez uma pergunta. Ele pode voltar a perguntar se sobrarem perguntas.
    /// </summary>
    public void RegistrarPergunta()
    {
        perguntasFeitas++;
        BaixarMao();
    }
}