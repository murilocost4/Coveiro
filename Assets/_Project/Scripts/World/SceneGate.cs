using System.Collections.Generic;
using OCoveiro.Core;
using OCoveiro.Player;
using UnityEngine;

namespace OCoveiro.World
{
    /// <summary>
    /// Passagem para outra cena (portão do cemitério, escada da cripta...). Qualquer jogador aperta E;
    /// o HOST troca a cena para os dois ao mesmo tempo (NetworkSceneManager) e, na cena nova,
    /// os jogadores aparecem no portão que leva de volta. Pode exigir um marco do progresso
    /// (ex.: a cripta só abre depois da Viúva).
    /// </summary>
    public class SceneGate : MonoBehaviour, IInteractable
    {
        private static readonly List<SceneGate> all = new List<SceneGate>();
        private static string arrivalFrom;

        [Tooltip("Nome da cena de destino (precisa estar na lista da build).")]
        [SerializeField] private string targetScene = "Area1_CasaDaViuva";
        [SerializeField] private string prompt = "Ir para a Casa da Viúva";
        [Tooltip("Marco necessário (ver Progress). Vazio = sempre aberto.")]
        [SerializeField] private string requiredFlag = "";
        [SerializeField] private string lockedReason = "Fechado";
        [SerializeField] private float range = 2.5f;
        [Tooltip("Onde os jogadores aparecem ao chegar por aqui (frente do portão).")]
        [SerializeField] private float arrivalDistance = 2.5f;

        public string TargetScene => targetScene;
        public int Id => Animator.StringToHash(targetScene);
        public bool IsOpen => string.IsNullOrEmpty(requiredFlag) || Progress.Has(requiredFlag);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            all.Clear();
            arrivalFrom = null;
        }

        public static SceneGate Find(int id)
        {
            foreach (var gate in all)
                if (gate != null && gate.Id == id) return gate;
            return null;
        }

        /// <summary>O portão desta cena que leva para a cena indicada (ou null).</summary>
        public static SceneGate FindByTarget(string sceneName)
        {
            foreach (var gate in all)
                if (gate != null && gate.targetScene == sceneName) return gate;
            return null;
        }

        /// <summary>Host: anota de onde a dupla está vindo (para chegar no portão certo).</summary>
        public static void MarkDeparture(string fromScene) => arrivalFrom = fromScene;

        /// <summary>O portão desta cena que leva de volta à cena de onde a dupla veio.</summary>
        public static SceneGate ArrivalGate
        {
            get
            {
                if (string.IsNullOrEmpty(arrivalFrom)) return null;
                foreach (var gate in all)
                    if (gate != null && gate.targetScene == arrivalFrom) return gate;
                return null;
            }
        }

        public static void ClearArrival() => arrivalFrom = null;

        private void OnEnable()
        {
            all.Add(this);
            Interactables.Register(this);
        }

        private void OnDisable()
        {
            all.Remove(this);
            Interactables.Unregister(this);
        }

        public Vector3 ArrivalPoint(int slot)
        {
            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, forward) * (slot == 0 ? -0.9f : 0.9f);
            return transform.position + forward * arrivalDistance + side;
        }

        public Quaternion ArrivalRotation => Quaternion.LookRotation(Vector3.ProjectOnPlane(transform.forward, Vector3.up));

        // ================================================================ interagível

        public Vector3 InteractionPoint => transform.position;
        public float InteractionRange => range;
        public float HoldTime => 0f;
        public string Prompt => prompt;

        public bool CanInteract(PlayerInteractor who, out string reason)
        {
            reason = null;
            if (who.Life != null && who.Life.IsDowned) return false;
            if (!IsOpen)
            {
                reason = lockedReason;
                return false;
            }
            if (OCoveiro.AI.BossBase.Engaged != null)
            {
                reason = "Não agora";
                return false;
            }
            return true;
        }

        public void Interact(PlayerInteractor who) => who.RequestStory(StoryAction.Travel, Id);

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, range);
            Gizmos.DrawLine(transform.position, ArrivalPoint(0));
        }
    }
}
