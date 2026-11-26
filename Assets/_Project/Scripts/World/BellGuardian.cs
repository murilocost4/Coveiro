using OCoveiro.Core;
using OCoveiro.Player;
using UnityEngine;

namespace OCoveiro.World
{
    /// <summary>
    /// O Guardião do Sino, na capela. Conversa conforme o progresso da dupla:
    /// apresenta a história (Ato I), oferece o upgrade depois de cada chefe e aponta o caminho.
    /// O que ele fala é decidido no host (StoryDirector) e aparece para os dois.
    /// </summary>
    public class BellGuardian : MonoBehaviour, IInteractable
    {
        private const string Speaker = "Guardião do Sino";

        [SerializeField] private float range = 2.8f;
        [SerializeField] private Transform body;
        [SerializeField] private float bobHeight = 0.18f;

        private Vector3 bodyStart;

        public static BellGuardian Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        private void OnEnable()
        {
            Instance = this;
            Interactables.Register(this);
            if (body != null) bodyStart = body.localPosition;
        }

        private void OnDisable()
        {
            if (Instance == this) Instance = null;
            Interactables.Unregister(this);
        }

        private void Update()
        {
            if (body != null) body.localPosition = bodyStart + Vector3.up * (Mathf.Sin(Time.time * 1.3f) * bobHeight);
        }

        // ================================================================ interagível

        public Vector3 InteractionPoint => transform.position;
        public float InteractionRange => range;
        public float HoldTime => 0f;
        public string Prompt => Progress.Has(Progress.AnchorWidow) && !Progress.Has(Progress.ChoiceWidow)
            ? "Falar com o Guardião (recompensa)"
            : "Falar com o Guardião";

        public bool CanInteract(PlayerInteractor who, out string reason)
        {
            reason = null;
            return who.Life == null || !who.Life.IsDowned;
        }

        public void Interact(PlayerInteractor who) => who.RequestStory(StoryAction.Talk, 0);

        // ================================================================ falas (host)

        public void SpeakServer(StoryDirector director)
        {
            var checkpoint = CheckpointManager.Instance;
            if (checkpoint == null) return;

            if (!checkpoint.HasFlag(Progress.IntroSeen))
            {
                director.SayServer(Speaker, new[]
                {
                    "Coveiro... você acordou. O Sino da Vigília está mudo.",
                    "Desde que ele rachou, quem morre em Vaelmor não parte mais.",
                    "As almas se agarram ao que perderam. Algumas, com tanta força, que prendem todas as outras.",
                    "Âncoras. Desfaça as âncoras, e o sino voltará a soar.",
                    "A primeira está na casa da viúva, depois do portão do cemitério. Leve a pá. E a lanterna.",
                }, true, transform.position);
                checkpoint.SetFlag(Progress.IntroSeen);
                return;
            }

            if (checkpoint.HasFlag(Progress.AnchorWidow) && !checkpoint.HasFlag(Progress.ChoiceWidow))
            {
                float talk = director.SayServer(Speaker, new[]
                {
                    "A viúva descansa. Sinto o sino mais leve.",
                    "A Ordem deixou bênçãos guardadas. Escolha uma.",
                });
                director.OfferChoiceServer("Uma bênção da Ordem",
                    new[] { "Pá Consagrada", "Lanterna de Vigília" },
                    new[] { "+30% de dano com a pá", "+40 de óleo e luz mais larga" },
                    new[] { Progress.UpgradeShovel, Progress.UpgradeLantern },
                    Progress.ChoiceWidow, talk);
                return;
            }

            if (checkpoint.HasFlag(Progress.AnchorWidow))
            {
                director.SayServer(Speaker, new[]
                {
                    "A escada sob a capela se abriu.",
                    "O sino ainda não soa. O que falta está lá embaixo...",
                    "...e acho que você sabe disso, coveiro.",
                });
                return;
            }

            director.SayServer(Speaker, new[]
            {
                "A casa da viúva fica depois do portão do cemitério.",
                "Os Espectros só aparecem sob a luz. Não economize óleo à toa... nem gaste demais.",
            });
        }
    }
}
