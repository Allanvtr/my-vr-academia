using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

public class GameManager : MonoBehaviour
{
    [SerializeField]
    private Cronometro cronometro;

    [SerializeField]
    private AudioSource audioSource;

    [SerializeField]
    private float tempoResposta = 5f;

    private readonly BackendService backend = new();

    public SignalRService signalR = new();

    private GameConfig config;

    private List<AudioClip> perguntas = new();

    // Perguntas ainda não feitas, na ordem recebida do backend.
    // Cada pergunta vai para o aluno que o apresentador escolher na rodada,
    // então o tamanho do público não precisa bater com o número de perguntas.
    private readonly Queue<int> perguntasRestantes = new();

    private System.Random rngPerguntas;

    // As perguntas podem chegar pelo status ou pelo SignalR; só a primeira vale.
    private bool perguntasRecebidas = false;

    private bool esperandoPergunta = false;
    private bool processandoPergunta = false;

    async void Start()
    {
        rngPerguntas = SementeSessao.Criar("perguntas");

        config = AndroidIntentReader.GetConfig();

        Debug.Log($"OperationId: {config.OperationId}");
        Debug.Log($"Tempo: {config.Tempo}");
        Debug.Log($"Fase: {config.Fase}");

        if (config.Tempo <= 0)
        {
            cronometro.SetTime(10);
        }
        else
        {
            cronometro.SetTime(config.Tempo);
        }

        // Sem apresentação não há operação no backend: a sessão não tem perguntas.
        if (!config.OperationId.HasValue)
        {
            Debug.Log("[CONEXAO] Sem operação: a sessão não terá perguntas.");
            return;
        }

        StatusResponse status = null;

        try
        {
            status = await backend.BuscarStatus(config.OperationId);

            Debug.Log(
                $"[CONEXAO] Status: {status.status}"
            );
        }
        catch (Exception ex)
        {
            Debug.LogError(
                "[CONEXAO] Erro Requisição " + ex.Message
            );
        }

        signalR.AudioGenerated += OnAudioGenerated;

        if (status?.status == "Completed")
        {
            Debug.Log(
                $"[REQUISICAO] ID: {status.operationId}, " +
                $"Status: {status.status}"
            );

            await ReceberUmaVez(status.audioUrl);
        }
        else
        {
            Debug.Log("[CONEXAO] Indo para SignalR");

            await signalR.ConnectAsync(config.OperationId);

            await VerificarStatusAposConectar();
        }
    }

    /// <summary>
    /// O backend pode terminar antes de a conexão com o SignalR ficar pronta, e o aviso se perderia.
    /// Depois de conectar, consulta o status mais uma vez.
    /// </summary>
    private async Task VerificarStatusAposConectar()
    {
        try
        {
            StatusResponse status = await backend.BuscarStatus(config.OperationId);

            Debug.Log($"[CONEXAO] Status após conectar: {status.status}");

            if (status.status == "Completed")
                await ReceberUmaVez(status.audioUrl);
        }
        catch (Exception ex)
        {
            Debug.LogError("[CONEXAO] Erro ao consultar o status após conectar: " + ex.Message);
        }
    }

    private async void OnAudioGenerated(List<string> audios)
    {
        await ReceberUmaVez(audios);
    }

    private async Task ReceberUmaVez(List<string> audios)
    {
        if (perguntasRecebidas)
            return;

        perguntasRecebidas = true;

        await ReceberPerguntas(audios);

        IniciarFluxoPerguntas();
    }

    private async Task ReceberPerguntas(List<string> audios)
    {
        perguntas.Clear();
        perguntasRestantes.Clear();

        for (int i = 0; i < audios.Count; i++)
        {
            Debug.Log(
                $"[AUDIO] Baixando pergunta {i}: {audios[i]}"
            );

            AudioClip clip =
                await backend.DownloadAudio(audios[i]);

            perguntas.Add(clip);
            perguntasRestantes.Enqueue(i);

            Debug.Log(
                $"[AUDIO] Pergunta {i} baixada"
            );
        }

        Debug.Log(
            $"[AUDIO] Total de perguntas: {perguntas.Count}"
        );
    }

    private void IniciarFluxoPerguntas()
    {
        Debug.Log("[GAME] Perguntas prontas.");

        // A apresentação continua normalmente.
        // Quando o cronômetro chegar a zero,
        // o Update() iniciará as perguntas.
    }

    private void Update()
    {
        if (processandoPergunta)
            return;

        if (esperandoPergunta)
            return;

        if (perguntasRestantes.Count == 0)
            return;

        if (cronometro.Terminou())
        {
            AtivarProximaRodada();
        }
    }

    private void AtivarProximaRodada()
    {
        esperandoPergunta = true;

        Debug.Log("[GAME] Tempo acabou!");
        Debug.Log("[GAME] Personagens levantando a mão...");

        List<GazeAnimation> alunos = CoordenadorPlateia.AlunosAtivos();

        if (alunos.Count == 0)
        {
            Debug.LogWarning("[GAME] Nenhum aluno na plateia para fazer as perguntas.");
            FinalizarPerguntas();
            return;
        }

        // Levanta a mão quem for preciso para haver uma mão por pergunta restante,
        // sem passar do tamanho da plateia.
        int maosDesejadas = Mathf.Min(perguntasRestantes.Count, alunos.Count);
        List<GazeAnimation> novos = EscolherQuemLevanta(alunos, maosDesejadas);

        Debug.Log($"[GAME] Perguntas restantes: {perguntasRestantes.Count}. Novas mãos: {novos.Count}");

        if (CoordenadorPlateia.Instancia != null)
        {
            CoordenadorPlateia.Instancia.LevantarMaos(novos);
            return;
        }

        foreach (GazeAnimation personagem in novos)
            personagem.LevantarMao();
    }

    /// <summary>
    /// Escolhe quem levanta a mão. Dá preferência a quem perguntou menos vezes;
    /// o empate é decidido pela semente da sessão.
    /// </summary>
    private List<GazeAnimation> EscolherQuemLevanta(List<GazeAnimation> alunos, int maosDesejadas)
    {
        List<GazeAnimation> disponiveis = new();
        int jaLevantadas = 0;

        foreach (GazeAnimation aluno in alunos)
        {
            if (aluno.MaoLevantada) jaLevantadas++;
            else disponiveis.Add(aluno);
        }

        for (int i = disponiveis.Count - 1; i > 0; i--)
        {
            int j = rngPerguntas.Next(i + 1);
            (disponiveis[i], disponiveis[j]) = (disponiveis[j], disponiveis[i]);
        }

        // Ordenação estável: mantém o embaralhamento dentro de cada grupo.
        List<GazeAnimation> ordenados = new();
        int maximo = 0;
        foreach (GazeAnimation a in disponiveis) maximo = Mathf.Max(maximo, a.PerguntasFeitas);
        for (int feitas = 0; feitas <= maximo; feitas++)
            ordenados.AddRange(disponiveis.FindAll(a => a.PerguntasFeitas == feitas));

        int quantidade = Mathf.Clamp(maosDesejadas - jaLevantadas, 0, ordenados.Count);
        return ordenados.GetRange(0, quantidade);
    }

    /// <summary>
    /// Se sobraram mais mãos levantadas do que perguntas, algumas abaixam.
    /// </summary>
    private void AjustarMaosLevantadas()
    {
        List<GazeAnimation> levantadas = CoordenadorPlateia.AlunosAtivos().FindAll(a => a.MaoLevantada);

        for (int i = levantadas.Count - 1; i > 0; i--)
        {
            int j = rngPerguntas.Next(i + 1);
            (levantadas[i], levantadas[j]) = (levantadas[j], levantadas[i]);
        }

        for (int i = perguntasRestantes.Count; i < levantadas.Count; i++)
            levantadas[i].BaixarMao();
    }

    public async void SelecionarPersonagem(GazeAnimation personagem)
    {
        if (processandoPergunta)
            return;

        if (!esperandoPergunta)
            return;

        if (!personagem.MaoLevantada)
            return;

        if (perguntasRestantes.Count == 0)
            return;

        int index = perguntasRestantes.Dequeue();

        processandoPergunta = true;
        esperandoPergunta = false;

        Debug.Log($"[GAME] Personagem selecionado: {personagem.name}");
        Debug.Log($"[GAME] Pergunta {index}. Restantes: {perguntasRestantes.Count}");

        personagem.RegistrarPergunta();
        AjustarMaosLevantadas();

        AudioClip audio = perguntas[index];

        if (CoordenadorPlateia.Instancia != null)
            CoordenadorPlateia.Instancia.IniciarPergunta(personagem);

        await TocarAudio(audio);

        if (CoordenadorPlateia.Instancia != null)
            CoordenadorPlateia.Instancia.EncerrarPergunta();

        if (perguntasRestantes.Count == 0)
        {
            FinalizarPerguntas();
            return;
        }

        Debug.Log(
            "[GAME] Iniciando tempo de resposta: 20 segundos"
        );

        cronometro.Resetar(tempoResposta);

        processandoPergunta = false;
    }

    private async Task TocarAudio(AudioClip audio)
    {
        if (audio == null)
        {
            Debug.LogError("[AUDIO] AudioClip nulo!");
            return;
        }

        if (RuidoSala.Instancia != null)
            RuidoSala.Instancia.DefinirPergunta(true);

        audioSource.clip = audio;
        audioSource.Play();

        Debug.Log("[AUDIO] Tocando pergunta...");

        while (audioSource.isPlaying)
        {
            await Task.Yield();
        }

        if (RuidoSala.Instancia != null)
            RuidoSala.Instancia.DefinirPergunta(false);

        Debug.Log("[AUDIO] Pergunta terminou.");
    }

    private void FinalizarPerguntas()
    {
        Debug.Log("[GAME] Não existem mais perguntas.");

        foreach (GazeAnimation aluno in CoordenadorPlateia.AlunosAtivos())
            aluno.BaixarMao();

        cronometro.Parar();

        processandoPergunta = false;
        esperandoPergunta = false;

        _ = signalR.Disconnect();
    }
}