using UnityEngine;

/// <summary>
/// Aplica um desvio de rotação sobre a pose que o Animator definiu para um osso.
/// Se o Animator não animar o osso, reaproveita a pose base guardada para que
/// os desvios não se acumulem de um frame para o outro.
/// Cada osso deve ser controlado por uma única instância desta classe.
/// </summary>
public class OssoRotacao
{
    private readonly Transform osso;
    private Quaternion poseBaseLocal;
    private Quaternion ultimaAplicadaLocal;
    private bool aplicouAntes = false;

    public Transform Osso => osso;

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

    /// <summary>
    /// Procura um osso pelo nome em toda a hierarquia abaixo de <paramref name="raiz"/>.
    /// </summary>
    public static Transform BuscarFilho(Transform raiz, string nome)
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
}
