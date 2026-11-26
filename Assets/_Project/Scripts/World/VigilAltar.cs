using System.Collections.Generic;
using OCoveiro.AI;
using OCoveiro.Core;
using OCoveiro.Player;
using UnityEngine;

namespace OCoveiro.World
{
    /// <summary>
    /// Altar de Vigília (o "checkpoint"). Descansar nele: vida, frascos, óleo e stamina cheios,
    /// o parceiro caído levanta, os mortos-vivos voltam aos seus postos e o progresso é salvo.
    /// Se os dois caírem, despertam no último altar em que descansaram.
    ///
    /// É um objeto comum da cena (sem NetworkObject): a interação é pedida ao host pelo
    /// PlayerInteractor de quem apertou, e o estado "altar ativo" vive no CheckpointManager.
    /// </summary>
    public class VigilAltar : MonoBehaviour, IInteractable
    {
        private static readonly List<VigilAltar> all = new List<VigilAltar>();

        [Tooltip("Identificador único do altar (é o que vai para o save). Não repetir.")]
        [SerializeField] private int altarId;
        [SerializeField] private string displayName = "Altar de Vigília";
        [Tooltip("Onde os jogadores começam um jogo novo.")]
        [SerializeField] private bool isStartAltar;

        [Header("Interação")]
        [SerializeField] private float range = 2.4f;
        [Tooltip("Não dá para descansar com inimigos acordados neste raio.")]
        [SerializeField] private float enemyCheckRadius = 12f;

        [Header("Visual")]
        [SerializeField] private Light flame;
        [SerializeField] private float activeIntensity = 4f;
        [SerializeField] private float idleIntensity = 0.6f;
        [SerializeField] private Color activeColor = new Color(1f, 0.66f, 0.32f);
        [SerializeField] private Color idleColor = new Color(0.55f, 0.6f, 0.75f);

        private float intensity;
        private float seed;

        public static IReadOnlyList<VigilAltar> All => all;

        public int Id => altarId;
        public string DisplayName => displayName;
        public bool IsStartAltar => isStartAltar;
        public bool IsActive => CheckpointManager.Instance != null && CheckpointManager.Instance.ActiveAltarId == altarId;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => all.Clear();

        public static VigilAltar Find(int id)
        {
            foreach (var altar in all)
                if (altar != null && altar.altarId == id) return altar;
            return null;
        }

        /// <summary>O altar marcado como inicial; senão o de menor id.</summary>
        public static VigilAltar StartAltar
        {
            get
            {
                VigilAltar best = null;
                foreach (var altar in all)
                {
                    if (altar == null) continue;
                    if (altar.isStartAltar) return altar;
                    if (best == null || altar.altarId < best.altarId) best = altar;
                }
                return best;
            }
        }

        private void OnEnable()
        {
            all.Add(this);
            Interactables.Register(this);
            seed = Random.value * 100f;
        }

        private void OnDisable()
        {
            all.Remove(this);
            Interactables.Unregister(this);
        }

        /// <summary>Onde cada jogador aparece ao despertar: na frente do altar, lado a lado.</summary>
        public Vector3 SpawnPoint(int index)
        {
            Vector3 side = transform.right * (index == 0 ? -0.9f : 0.9f);
            return transform.position + transform.forward * 2f + side;
        }

        public Quaternion SpawnRotation => Quaternion.LookRotation(Vector3.ProjectOnPlane(transform.forward, Vector3.up), Vector3.up);

        /// <summary>Algum inimigo acordado (alerta, perseguindo, atacando) por perto?</summary>
        public bool EnemiesNearby()
        {
            foreach (var enemy in EnemyBrain.All)
            {
                if (enemy == null) continue;
                var state = enemy.StateId;
                if (state != EnemyStateId.Alert && state != EnemyStateId.Chase && state != EnemyStateId.Attack) continue;
                if (enemy.PlanarDistanceTo(transform.position) <= enemyCheckRadius) return true;
            }
            return false;
        }

        // ================================================================ interagível

        public Vector3 InteractionPoint => transform.position;
        public float InteractionRange => range;
        public float HoldTime => 0f;
        public string Prompt => IsActive ? $"Descansar · {displayName}" : $"Acender o altar · {displayName}";

        public bool CanInteract(PlayerInteractor who, out string reason)
        {
            reason = null;
            if (who.Life != null && who.Life.IsDowned) return false;
            if (EnemiesNearby())
            {
                reason = "Inimigos por perto";
                return false;
            }
            return true;
        }

        public void Interact(PlayerInteractor who) => who.RequestRest(altarId);

        // ================================================================ visual

        private void Update()
        {
            if (flame == null) return;
            bool active = IsActive;
            float target = active ? activeIntensity : idleIntensity;
            intensity = Mathf.MoveTowards(intensity, target, Time.deltaTime * 6f);
            float noise = Mathf.PerlinNoise(seed, Time.time * 6f) - 0.5f;
            flame.intensity = intensity * (1f + noise * 0.25f);
            flame.color = Color.Lerp(flame.color, active ? activeColor : idleColor, Time.deltaTime * 3f);
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.7f, 0.3f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, range);
            Gizmos.DrawWireSphere(SpawnPoint(0), 0.3f);
            Gizmos.DrawWireSphere(SpawnPoint(1), 0.3f);
        }
    }
}
