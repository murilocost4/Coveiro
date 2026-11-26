using System.Collections;
using OCoveiro.Core;
using OCoveiro.Player;
using UnityEngine;

namespace OCoveiro.World
{
    /// <summary>
    /// Algo para examinar (túmulo, bilhete, objeto). Mostra um texto só para quem examinou.
    /// Usado para as pistas do twist e para lore. Não precisa de rede.
    /// </summary>
    public class Inscription : MonoBehaviour, IInteractable
    {
        [SerializeField] private string prompt = "Examinar";
        [SerializeField] private string speaker = "";
        [TextArea(1, 3)]
        [SerializeField] private string[] lines = { "..." };
        [SerializeField] private float secondsPerLine = 3.5f;
        [SerializeField] private float range = 2f;

        private float busyUntil;

        private void OnEnable() => Interactables.Register(this);
        private void OnDisable() => Interactables.Unregister(this);

        public Vector3 InteractionPoint => transform.position;
        public float InteractionRange => range;
        public float HoldTime => 0f;
        public string Prompt => prompt;

        public bool CanInteract(PlayerInteractor who, out string reason)
        {
            reason = null;
            return Time.time >= busyUntil && (who.Life == null || !who.Life.IsDowned);
        }

        public void Interact(PlayerInteractor who)
        {
            busyUntil = Time.time + lines.Length * secondsPerLine;
            StartCoroutine(Read());
        }

        private IEnumerator Read()
        {
            foreach (string line in lines)
            {
                GameEvents.RaiseDialogue(speaker, line, secondsPerLine);
                yield return new WaitForSeconds(secondsPerLine);
            }
        }
    }
}
