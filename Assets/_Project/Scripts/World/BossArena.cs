using OCoveiro.AI;
using UnityEngine;

namespace OCoveiro.World
{
    /// <summary>
    /// A sala do chefe (o quarto do filho, no caso da Viúva). Objeto comum da cena, igual nos dois PCs:
    /// - Limites da sala (o chefe nunca sai dela; entrar acorda o chefe).
    /// - Névoa na porta: fecha enquanto a luta acontece.
    /// - Velas: o grito da Viúva apaga todas por alguns segundos.
    /// - Túmulo: aparece quando a âncora é sepultada.
    /// Tudo aqui só LÊ o estado do chefe (que é sincronizado pela rede).
    /// </summary>
    public class BossArena : MonoBehaviour
    {
        [SerializeField] private BossBase boss;
        [Tooltip("Tamanho da sala (caixa centrada neste objeto).")]
        [SerializeField] private Vector3 size = new Vector3(16f, 4f, 14f);
        [Tooltip("Onde o parceiro que ficou de fora aparece quando a luta começa.")]
        [SerializeField] private Transform entryPoint;
        [Tooltip("Névoa da porta (collider + visual). Ligada durante a luta.")]
        [SerializeField] private GameObject gate;
        [SerializeField] private Light[] candles;
        [SerializeField] private Transform[] summonPoints;
        [Tooltip("Aparece quando o chefe é sepultado.")]
        [SerializeField] private GameObject tomb;

        private float[] baseIntensity;
        private float candlesOutUntil = -1f;

        public BossBase Boss => boss;
        public Transform[] SummonPoints => summonPoints;
        public Vector3 EntryPoint => entryPoint != null ? entryPoint.position : transform.position;

        private void Awake()
        {
            if (boss == null) boss = GetComponentInChildren<BossBase>();
            baseIntensity = new float[candles != null ? candles.Length : 0];
            for (int i = 0; i < baseIntensity.Length; i++)
                baseIntensity[i] = candles[i] != null ? candles[i].intensity : 0f;
        }

        /// <summary>O ponto está dentro da sala? (no chão; altura ignorada)</summary>
        public bool Contains(Vector3 point, float margin = 0f)
        {
            Vector3 local = transform.InverseTransformPoint(point);
            return Mathf.Abs(local.x) <= size.x * 0.5f - margin && Mathf.Abs(local.z) <= size.z * 0.5f - margin;
        }

        /// <summary>Puxa um ponto para dentro da sala (com folga das paredes).</summary>
        public Vector3 Clamp(Vector3 point, float margin)
        {
            Vector3 local = transform.InverseTransformPoint(point);
            local.x = Mathf.Clamp(local.x, -size.x * 0.5f + margin, size.x * 0.5f - margin);
            local.z = Mathf.Clamp(local.z, -size.z * 0.5f + margin, size.z * 0.5f - margin);
            Vector3 world = transform.TransformPoint(local);
            world.y = point.y;
            return world;
        }

        /// <summary>Em cada PC: apaga as velas por alguns segundos (grito da Viúva).</summary>
        public void Extinguish(float seconds) => candlesOutUntil = Time.time + seconds;

        public void Relight()
        {
            candlesOutUntil = -1f;
            if (!darkened) return;
            darkened = false;
            for (int i = 0; i < moons.Length; i++)
                if (moons[i] != null) moons[i].intensity = moonIntensity[i];
            RenderSettings.ambientSkyColor = ambient[0];
            RenderSettings.ambientEquatorColor = ambient[1];
            RenderSettings.ambientGroundColor = ambient[2];
        }

        /// <summary>
        /// Em cada PC: escuridão até o fim da luta (fase 2 da Sombra). Apaga as velas e quase toda a
        /// luz de fora; sobra a luz das lanternas.
        /// </summary>
        public void Darken()
        {
            candlesOutUntil = float.MaxValue;
            if (darkened) return;
            darkened = true;

            var lights = FindObjectsByType<Light>();
            var found = new System.Collections.Generic.List<Light>();
            foreach (var l in lights)
                if (l.type == LightType.Directional) found.Add(l);
            moons = found.ToArray();
            moonIntensity = new float[moons.Length];
            for (int i = 0; i < moons.Length; i++)
            {
                moonIntensity[i] = moons[i].intensity;
                moons[i].intensity *= 0.08f;
            }

            ambient = new[] { RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor };
            RenderSettings.ambientSkyColor = ambient[0] * 0.25f;
            RenderSettings.ambientEquatorColor = ambient[1] * 0.25f;
            RenderSettings.ambientGroundColor = ambient[2] * 0.25f;
        }

        private bool darkened;
        private Light[] moons = new Light[0];
        private float[] moonIntensity = new float[0];
        private Color[] ambient = new Color[3];

        private void OnDestroy() => Relight(); // a luz do ambiente é global: devolve ao sair da cena

        private void Update()
        {
            bool engaged = boss != null && boss.IsEngaged;
            if (gate != null && gate.activeSelf != engaged) gate.SetActive(engaged);
            if (tomb != null && boss != null && tomb.activeSelf != boss.IsLaid) tomb.SetActive(boss.IsLaid);

            if (candles == null) return;
            bool dark = Time.time < candlesOutUntil;
            for (int i = 0; i < candles.Length; i++)
            {
                var candle = candles[i];
                if (candle == null) continue;
                float flicker = 1f + (Mathf.PerlinNoise(i * 7.3f, Time.time * 5f) - 0.5f) * 0.3f;
                float target = dark ? 0f : baseIntensity[i] * flicker;
                // Apagam de uma vez (sopro); voltam devagar.
                candle.intensity = dark ? Mathf.MoveTowards(candle.intensity, 0f, Time.deltaTime * 30f)
                                        : Mathf.MoveTowards(candle.intensity, target, Time.deltaTime * 2f);
            }
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.8f, 0.3f, 0.3f, 0.5f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.up * size.y * 0.5f, size);
        }
    }
}
