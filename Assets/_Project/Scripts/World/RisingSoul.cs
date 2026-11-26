using OCoveiro.Core;
using UnityEngine;

namespace OCoveiro.World
{
    /// <summary>
    /// A luz que sobe quando uma âncora é sepultada (efeito local, em cada PC).
    /// Uma luz quente que sobe devagar, cresce e some.
    /// </summary>
    public class RisingSoul : MonoBehaviour
    {
        [SerializeField] private float duration = 4.5f;
        [SerializeField] private float height = 7f;
        [SerializeField] private float peakIntensity = 6f;

        private Light glow;
        private Transform orb;
        private Vector3 start;
        private float time;

        public static RisingSoul Spawn(Vector3 position)
        {
            var go = new GameObject("Alma subindo");
            go.transform.position = position;
            return go.AddComponent<RisingSoul>();
        }

        private void Awake()
        {
            Sfx.Play2D("bell_toll", 0.9f);
            start = transform.position;
            glow = gameObject.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.9f, 0.7f);
            glow.range = 8f;
            glow.intensity = 0f;
            glow.shadows = LightShadows.None;

            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(sphere.GetComponent<Collider>());
            orb = sphere.transform;
            orb.SetParent(transform, false);
            orb.localScale = Vector3.one * 0.25f;
            var renderer = sphere.GetComponent<Renderer>();
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            renderer.material = new Material(shader) { color = new Color(1f, 0.95f, 0.8f) };
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void Update()
        {
            time += Time.deltaTime;
            float t = Mathf.Clamp01(time / duration);
            float rise = Mathf.SmoothStep(0f, 1f, t);
            transform.position = start + Vector3.up * (height * rise) + new Vector3(Mathf.Sin(time * 2f), 0f, Mathf.Cos(time * 1.7f)) * 0.15f;

            float fade = t < 0.2f ? t / 0.2f : 1f - Mathf.Clamp01((t - 0.6f) / 0.4f);
            glow.intensity = peakIntensity * fade;
            orb.localScale = Vector3.one * (0.25f + 0.2f * Mathf.Sin(time * 6f) * 0.2f) * Mathf.Max(0.05f, fade);

            if (time >= duration) Destroy(gameObject);
        }
    }
}
