using System.Collections.Generic;
using OCoveiro.Player;
using UnityEngine;

namespace OCoveiro.Core
{
    /// <summary>
    /// Algo com que o jogador interage apertando (ou segurando) o botão de interagir:
    /// altar de vigília, parceiro caído e, nas próximas etapas, túmulos do rito, portas, alavancas...
    /// </summary>
    public interface IInteractable
    {
        Vector3 InteractionPoint { get; }
        float InteractionRange { get; }
        /// <summary>0 = basta apertar; acima de 0 = segundos segurando.</summary>
        float HoldTime { get; }
        /// <summary>Texto da ação (ex.: "Descansar no altar").</summary>
        string Prompt { get; }

        /// <summary>
        /// Roda no PC de quem vai interagir. false + reason = aparece na tela, mas bloqueado
        /// (ex.: "Inimigos por perto"); false + reason vazio = nem aparece.
        /// </summary>
        bool CanInteract(PlayerInteractor who, out string reason);

        /// <summary>Roda no PC de quem interagiu. Quem muda o mundo é o host (via RPC no PlayerInteractor).</summary>
        void Interact(PlayerInteractor who);
    }

    /// <summary>Lista de tudo que é interagível na cena (cada um se registra ao ligar).</summary>
    public static class Interactables
    {
        private static readonly List<IInteractable> all = new List<IInteractable>();

        public static IReadOnlyList<IInteractable> All => all;

        public static void Register(IInteractable item)
        {
            if (item != null && !all.Contains(item)) all.Add(item);
        }

        public static void Unregister(IInteractable item) => all.Remove(item);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => all.Clear();
    }
}
