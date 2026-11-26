using Unity.Netcode;
using UnityEngine;

namespace OCoveiro.Network
{
    /// <summary>
    /// Registra no NetworkManager os prefabs que nascem DURANTE a partida (ex.: os Espectros
    /// "filhos" que a Viúva invoca). Host e convidado precisam ter a mesma lista antes de conectar,
    /// senão o convidado não sabe montar o objeto que o host criou.
    /// (Objetos que já estão na cena não precisam disto.)
    /// </summary>
    [RequireComponent(typeof(NetworkManager))]
    public class NetworkPrefabRegistrar : MonoBehaviour
    {
        [SerializeField] private GameObject[] prefabs;

        /// <summary>Já está na lista padrão do Netcode (DefaultNetworkPrefabs) ou foi registrado antes?</summary>
        private static bool IsKnown(NetworkManager networkManager, GameObject prefab)
        {
            var prefabs = networkManager.NetworkConfig.Prefabs;
            foreach (var entry in prefabs.Prefabs)
                if (entry.Prefab == prefab) return true;
            foreach (var list in prefabs.NetworkPrefabsLists)
            {
                if (list == null) continue;
                foreach (var entry in list.PrefabList)
                    if (entry.Prefab == prefab) return true;
            }
            return false;
        }

        private void Awake()
        {
            var networkManager = GetComponent<NetworkManager>();
            if (prefabs == null) return;

            foreach (var prefab in prefabs)
            {
                if (prefab == null || prefab.GetComponent<NetworkObject>() == null) continue;
                if (!IsKnown(networkManager, prefab)) networkManager.AddNetworkPrefab(prefab);
            }
        }
    }
}
