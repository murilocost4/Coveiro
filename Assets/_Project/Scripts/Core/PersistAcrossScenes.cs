using System.Collections.Generic;
using UnityEngine;

namespace OCoveiro.Core
{
    /// <summary>
    /// Faz um objeto sobreviver à troca de cena (rede, menu, HUD) sem duplicar:
    /// toda cena tem a sua cópia (para dar Play direto em qualquer uma no editor), mas se já
    /// existe uma vinda da cena anterior, a nova se desliga e some antes de inicializar.
    /// Roda antes de todos os outros scripts (ordem de execução -10000).
    /// </summary>
    [DefaultExecutionOrder(-10000)]
    public class PersistAcrossScenes : MonoBehaviour
    {
        [Tooltip("Objetos com a mesma chave são o \"mesmo\" objeto em cenas diferentes.")]
        [SerializeField] private string key = "objeto";

        private static readonly Dictionary<string, GameObject> alive = new Dictionary<string, GameObject>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => alive.Clear();

        private void Awake()
        {
            if (alive.TryGetValue(key, out var existing) && existing != null && existing != gameObject)
            {
                gameObject.SetActive(false); // impede os outros componentes de inicializarem
                Destroy(gameObject);
                return;
            }

            alive[key] = gameObject;
            if (transform.parent != null) transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
        }

        private void OnDestroy()
        {
            if (alive.TryGetValue(key, out var existing) && existing == gameObject) alive.Remove(key);
        }
    }
}
