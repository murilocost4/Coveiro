using System.Collections.Generic;
using OCoveiro.Player;
using OCoveiro.World;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace OCoveiro.UI
{
    /// <summary>
    /// Minimapa no canto superior direito: planta da cena (paredes e obstáculos), os jogadores,
    /// os altares e o objetivo atual. Quando o objetivo está fora do mapa, uma seta na borda aponta para ele.
    ///
    /// A planta é gerada ao entrar em cada cena: um raio de cima para baixo a cada meio metro do chão;
    /// se bate em algo alto (parede, túmulo, móvel), é obstáculo. Nada é desenhado à mão, então
    /// qualquer cena nova ganha minimapa sozinha. O mapa gira junto com a câmera isométrica.
    /// </summary>
    public class Minimap : MonoBehaviour
    {
        private const float CellSize = 0.5f;       // metros por pixel da planta
        private const float PixelsPerMeter = 5.5f;  // zoom do minimapa na tela
        private const float Size = 250f;

        private static readonly Color Floor = new Color(0.36f, 0.31f, 0.24f, 1f);
        private static readonly Color Wall = new Color(0.09f, 0.08f, 0.07f, 1f);
        private static readonly Color Edge = new Color(0.62f, 0.52f, 0.36f, 1f);
        private static readonly Color SelfColor = new Color(1f, 0.85f, 0.45f);
        private static readonly Color PartnerColor = new Color(0.55f, 0.85f, 1f);
        private static readonly Color AltarColor = new Color(1f, 0.6f, 0.25f);
        private static readonly Color GoalColor = new Color(1f, 0.25f, 0.2f);

        private RectTransform frame;
        private RectTransform mapRect;
        private RawImage mapImage;
        private Texture2D texture;
        private Bounds area;
        private bool sceneChanged = true; // gerar a planta de novo (cena nova)
        private float retryAt;

        private RectTransform selfMarker;
        private RectTransform partnerMarker;
        private RectTransform goalMarker;
        private RectTransform goalArrow;
        private readonly List<RectTransform> altarMarkers = new List<RectTransform>();

        private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
        private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;
        private void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, LoadSceneMode mode) => sceneChanged = true;

        public void Build(Transform parent)
        {
            frame = UiKit.Anchored(parent, "Minimapa", new Vector2(1f, 1f), new Vector2(-28f, -28f), new Vector2(Size, Size));
            var border = UiKit.AddImage(frame, new Color(0f, 0f, 0f, 0.75f));
            border.raycastTarget = false;

            var window = UiKit.Fill(frame, "Janela");
            window.offsetMin = new Vector2(4f, 4f);
            window.offsetMax = new Vector2(-4f, -4f);
            var windowImage = window.gameObject.AddComponent<Image>();
            windowImage.color = Wall;
            window.gameObject.AddComponent<Mask>().showMaskGraphic = true;

            mapRect = UiKit.Rect(window, "Planta");
            mapRect.anchorMin = mapRect.anchorMax = new Vector2(0.5f, 0.5f);
            mapImage = mapRect.gameObject.AddComponent<RawImage>();
            mapImage.raycastTarget = false;

            partnerMarker = Dot(mapRect, "Parceiro", PartnerColor, 9f);
            selfMarker = Arrow(mapRect, "Você", SelfColor);
            goalMarker = Diamond(mapRect, "Objetivo", GoalColor, 14f);

            goalArrow = Diamond(window, "Seta do objetivo", GoalColor, 12f);
            goalArrow.anchorMin = goalArrow.anchorMax = new Vector2(0.5f, 0.5f); // coordenadas a partir do centro
            frame.gameObject.SetActive(false);
        }

        /// <summary>Chamado pelo HUD a cada quadro (só quando há um jogador local).</summary>
        public void Tick(PlayerAppearance local, PlayerAppearance partner, Objective objective)
        {
            if (sceneChanged && Time.unscaledTime >= retryAt) Generate();
            frame.gameObject.SetActive(texture != null);
            if (texture == null || local == null) return;

            // Centraliza no jogador e gira para "cima" ser a frente da câmera.
            Vector2 self = ToMap(local.transform.position);
            mapRect.pivot = new Vector2(self.x / mapRect.sizeDelta.x, self.y / mapRect.sizeDelta.y);
            mapRect.anchoredPosition = Vector2.zero;
            float cameraYaw = Camera.main != null ? Camera.main.transform.eulerAngles.y : 45f;
            mapRect.localRotation = Quaternion.Euler(0f, 0f, cameraYaw);
            Quaternion upright = Quaternion.Euler(0f, 0f, -cameraYaw);

            Place(selfMarker, self);
            selfMarker.localRotation = Quaternion.Euler(0f, 0f, -local.transform.eulerAngles.y);

            partnerMarker.gameObject.SetActive(partner != null);
            if (partner != null) Place(partnerMarker, ToMap(partner.transform.position));

            for (int i = 0; i < altarMarkers.Count && i < VigilAltar.All.Count; i++)
                if (VigilAltar.All[i] != null) Place(altarMarkers[i], ToMap(VigilAltar.All[i].transform.position));

            goalMarker.gameObject.SetActive(objective.HasTarget);
            goalArrow.gameObject.SetActive(false);
            if (!objective.HasTarget) return;

            Place(goalMarker, ToMap(objective.Target));
            goalMarker.localRotation = upright * Quaternion.Euler(0f, 0f, 45f);
            float pulse = 1f + Mathf.Sin(Time.unscaledTime * 5f) * 0.15f;
            goalMarker.localScale = Vector3.one * pulse;

            // Fora da janela: esconde o losango e mostra uma seta na borda apontando para ele.
            var window = (RectTransform)goalArrow.parent;
            Vector2 inWindow = window.InverseTransformPoint(goalMarker.position);
            float half = window.rect.width * 0.5f - 10f;
            if (Mathf.Abs(inWindow.x) <= half && Mathf.Abs(inWindow.y) <= half) return;

            goalMarker.gameObject.SetActive(false);
            goalArrow.gameObject.SetActive(true);
            float scale = half / Mathf.Max(Mathf.Abs(inWindow.x), Mathf.Abs(inWindow.y));
            goalArrow.anchoredPosition = inWindow * scale;
            goalArrow.localRotation = Quaternion.Euler(0f, 0f, 45f);
            goalArrow.localScale = Vector3.one * pulse;
        }

        // ================================================================ planta da cena

        private void Generate()
        {
            var ground = GameObject.Find("Chao");
            if (ground == null || !ground.TryGetComponent(out Renderer groundRenderer))
            {
                retryAt = Time.unscaledTime + 1f; // a cena ainda está carregando
                if (texture != null) Destroy(texture);
                texture = null;
                return;
            }

            sceneChanged = false;
            area = groundRenderer.bounds;
            int width = Mathf.CeilToInt(area.size.x / CellSize);
            int height = Mathf.CeilToInt(area.size.z / CellSize);
            var solid = new bool[width, height];

            for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                {
                    var origin = new Vector3(area.min.x + (x + 0.5f) * CellSize, 25f, area.min.z + (y + 0.5f) * CellSize);
                    if (!Physics.Raycast(origin, Vector3.down, out var hit, 50f, Physics.AllLayers, QueryTriggerInteraction.Ignore)) continue;
                    if (hit.collider.GetComponentInParent<NetworkObject>() != null) continue; // jogadores e inimigos não são parede
                    solid[x, y] = hit.point.y > 0.45f;
                }

            if (texture != null) Destroy(texture);
            texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[width * height];
            for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                {
                    Color color = Floor;
                    if (solid[x, y])
                    {
                        bool border = (x > 0 && !solid[x - 1, y]) || (x < width - 1 && !solid[x + 1, y]) ||
                                      (y > 0 && !solid[x, y - 1]) || (y < height - 1 && !solid[x, y + 1]);
                        color = border ? Edge : Wall;
                    }
                    else
                    {
                        float grain = Mathf.PerlinNoise(x * 0.15f, y * 0.15f) * 0.08f;
                        color = new Color(color.r + grain, color.g + grain, color.b + grain, 1f);
                    }
                    pixels[y * width + x] = color;
                }
            texture.SetPixels(pixels);
            texture.Apply();

            mapImage.texture = texture;
            mapRect.sizeDelta = new Vector2(area.size.x * PixelsPerMeter, area.size.z * PixelsPerMeter);

            foreach (var marker in altarMarkers) Destroy(marker.gameObject);
            altarMarkers.Clear();
            foreach (var altar in VigilAltar.All)
            {
                var marker = Dot(mapRect, "Altar", AltarColor, 8f);
                marker.SetSiblingIndex(0); // embaixo dos jogadores e do objetivo
                altarMarkers.Add(marker);
            }
        }

        private Vector2 ToMap(Vector3 world) =>
            new Vector2((world.x - area.min.x) * PixelsPerMeter, (world.z - area.min.z) * PixelsPerMeter);

        private static void Place(RectTransform marker, Vector2 mapPosition) => marker.anchoredPosition = mapPosition;

        // ================================================================ marcadores

        private static RectTransform Marker(RectTransform parent, string name, Color color, float size)
        {
            var rect = UiKit.Rect(parent, name);
            rect.anchorMin = rect.anchorMax = Vector2.zero; // coordenadas da planta (canto inferior esquerdo)
            rect.sizeDelta = new Vector2(size, size);
            UiKit.AddImage(rect, color);
            return rect;
        }

        private static RectTransform Dot(RectTransform parent, string name, Color color, float size) => Marker(parent, name, color, size);

        private static RectTransform Diamond(RectTransform parent, string name, Color color, float size)
        {
            var rect = Marker(parent, name, color, size);
            rect.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var outline = rect.gameObject.AddComponent<Outline>();
            outline.effectColor = Color.black;
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            return rect;
        }

        /// <summary>Você: um quadrado com uma "ponta" para a frente.</summary>
        private static RectTransform Arrow(RectTransform parent, string name, Color color)
        {
            var body = Marker(parent, name, color, 11f);
            var outline = body.gameObject.AddComponent<Outline>();
            outline.effectColor = Color.black;
            var tip = UiKit.Rect(body, "Ponta");
            tip.anchorMin = tip.anchorMax = new Vector2(0.5f, 1f);
            tip.anchoredPosition = new Vector2(0f, 3f);
            tip.sizeDelta = new Vector2(5f, 7f);
            UiKit.AddImage(tip, color);
            return body;
        }
    }
}
