using OCoveiro.AI;
using OCoveiro.Core;
using OCoveiro.Player;
using UnityEngine;

namespace OCoveiro.World
{
    /// <summary>
    /// A corda do sino, na cripta. Só aparece depois que a Sombra do Coveiro é vencida.
    /// Tocar é o último gesto do jogo (o StoryDirector faz o final para os dois PCs).
    /// </summary>
    public class BellRope : MonoBehaviour, IInteractable
    {
        [SerializeField] private GameObject visual;
        [SerializeField] private Light glow;
        [SerializeField] private float range = 2.5f;

        public static BellRope Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        /// <summary>A Sombra já foi vencida (em todos os PCs, pelo estado sincronizado do chefe).</summary>
        public bool IsReady
        {
            get
            {
                foreach (var boss in BossBase.All)
                    if (boss is ShadowBoss && boss.IsLaid) return true;
                return false;
            }
        }

        private void OnEnable()
        {
            Instance = this;
            Interactables.Register(this);
        }

        private void OnDisable()
        {
            if (Instance == this) Instance = null;
            Interactables.Unregister(this);
        }

        private void Update()
        {
            bool ready = IsReady;
            if (visual != null && visual.activeSelf != ready) visual.SetActive(ready);
            if (glow != null) glow.intensity = ready ? 2.2f + Mathf.Sin(Time.time * 2f) * 0.6f : 0f;
        }

        public Vector3 InteractionPoint => transform.position;
        public float InteractionRange => range;
        public float HoldTime => 1.5f; // segurar: é uma decisão
        public string Prompt => "Tocar o sino";

        public bool CanInteract(PlayerInteractor who, out string reason)
        {
            reason = null;
            return IsReady && (who.Life == null || !who.Life.IsDowned);
        }

        public void Interact(PlayerInteractor who) => who.RequestStory(StoryAction.RingBell, 0);
    }
}
