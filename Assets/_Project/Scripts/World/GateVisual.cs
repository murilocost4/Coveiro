using UnityEngine;

namespace OCoveiro.World
{
    /// <summary>
    /// Mostra um portão aberto ou fechado conforme o progresso (ex.: a grade da cripta).
    /// Quando abre, uma luz pulsa por cima para chamar a atenção.
    /// </summary>
    public class GateVisual : MonoBehaviour
    {
        [SerializeField] private SceneGate gate;
        [SerializeField] private GameObject closedVisual;
        [SerializeField] private GameObject openVisual;
        [SerializeField] private Light glow;
        [SerializeField] private float glowIntensity = 2.5f;

        private void Update()
        {
            if (gate == null) return;
            bool open = gate.IsOpen;
            if (closedVisual != null && closedVisual.activeSelf == open) closedVisual.SetActive(!open);
            if (openVisual != null && openVisual.activeSelf != open) openVisual.SetActive(open);
            if (glow != null) glow.intensity = open ? glowIntensity * (0.75f + 0.25f * Mathf.Sin(Time.time * 2.5f)) : 0f;
        }
    }
}
