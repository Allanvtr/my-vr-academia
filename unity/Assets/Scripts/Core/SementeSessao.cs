using System;
using UnityEngine;

/// <summary>
/// Semente única da sessão, usada por todo sorteio da plateia (quem aparece, quem pergunta,
/// gestos, cochichos e mãos levantadas).
/// Ordem de escolha: semente da configuração, semente derivada do OperationId ou, sem nenhum
/// dos dois, uma semente aleatória. O valor vai para o log, para poder repetir a sessão.
/// </summary>
public static class SementeSessao
{
    private static int valor;
    private static bool definida = false;

    public static int Valor
    {
        get
        {
            if (!definida)
                Definir(AndroidIntentReader.GetConfig());

            return valor;
        }
    }

    /// <summary>
    /// Cria um gerador próprio para cada uso. Com canais separados, um sorteio a mais
    /// em um lugar não muda o resultado dos outros.
    /// </summary>
    public static System.Random Criar(string canal) => new(Hash($"{Valor}:{canal}"));

    private static void Definir(GameConfig config)
    {
        string origem;

        if (config.Semente != 0)
        {
            valor = config.Semente;
            origem = "configuração";
        }
        else if (config.OperationId.HasValue)
        {
            valor = Hash(config.OperationId.Value.ToString());
            origem = "OperationId";
        }
        else
        {
            valor = Hash(Guid.NewGuid().ToString());
            origem = "aleatória";
        }

        definida = true;
        Debug.Log($"[SEMENTE] {valor} ({origem})");
    }

    // FNV-1a. O string.GetHashCode do .NET pode mudar entre execuções e plataformas.
    private static int Hash(string texto)
    {
        unchecked
        {
            uint hash = 2166136261;

            foreach (char c in texto)
                hash = (hash ^ c) * 16777619;

            return (int)(hash & 0x7FFFFFFF);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reiniciar() => definida = false;
}
