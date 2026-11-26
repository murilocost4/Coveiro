using UnityEngine;
using UnityEngine.UI;

namespace OCoveiro.UI
{
    /// <summary>
    /// Peças de interface (uGUI) montadas por código: retângulos, textos e barras.
    /// Toda a UI do jogo é criada assim, então não existe prefab de UI para quebrar ou esquecer no Git.
    /// </summary>
    public static class UiKit
    {
        public static readonly Color Ink = new Color(0.93f, 0.88f, 0.78f);
        public static readonly Color Quiet = new Color(0.62f, 0.57f, 0.5f);
        public static readonly Color Ember = new Color(1f, 0.62f, 0.28f);
        public static readonly Color Blood = new Color(0.72f, 0.12f, 0.1f);
        public static readonly Color Panel = new Color(0.06f, 0.055f, 0.05f, 0.82f);
        public static readonly Color BarBack = new Color(0f, 0f, 0f, 0.6f);

        private static Font font;
        public static Font Font => font != null ? font : font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        public static Canvas CreateCanvas(Transform parent, string name, int order)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        public static RectTransform Rect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>Retângulo preso a um canto/ponto da tela (anchor = pivot), com tamanho fixo.</summary>
        public static RectTransform Anchored(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = Rect(parent, name);
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        public static RectTransform Fill(Transform parent, string name)
        {
            var rect = Rect(parent, name);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        public static Image AddImage(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static Text AddText(RectTransform rect, string text, int size, Color color,
                                TextAnchor alignment = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal)
        {
            var label = rect.gameObject.AddComponent<Text>();
            label.font = Font;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.fontStyle = style;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            var shadow = rect.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
            return label;
        }

        public static Bar MakeBar(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            var root = Anchored(parent, name, anchor, position, size);
            AddImage(root, BarBack);
            var trail = Fill(root, "Rastro");
            trail.offsetMin = new Vector2(2f, 2f);
            trail.offsetMax = new Vector2(-2f, -2f);
            var fill = Fill(root, "Valor");
            fill.offsetMin = trail.offsetMin;
            fill.offsetMax = trail.offsetMax;
            var labelRect = Fill(root, "Texto");
            labelRect.offsetMin = new Vector2(8f, 0f);
            labelRect.offsetMax = new Vector2(-8f, 0f);

            int fontSize = Mathf.Clamp(Mathf.RoundToInt(size.y * 0.75f), 12, 20);
            return new Bar(root, AddImage(fill, color), AddImage(trail, new Color(1f, 0.9f, 0.75f, 0.55f)),
                           AddText(labelRect, string.Empty, fontSize, Ink, TextAnchor.MiddleRight));
        }
    }

    /// <summary>
    /// Barra com "rastro": ao perder vida, a parte perdida fica clara por um instante e desce devagar
    /// (dá para ler quanto dano o golpe causou).
    /// </summary>
    public class Bar
    {
        private const float TrailDelay = 0.45f;
        private const float TrailSpeed = 0.9f;

        public readonly RectTransform Root;
        public readonly Image FillImage;
        public readonly Text Label;
        private readonly Image trail;
        private float value = -1f;
        private float trailValue;
        private float trailHoldUntil;

        public Bar(RectTransform root, Image fill, Image trail, Text label)
        {
            Root = root;
            FillImage = fill;
            this.trail = trail;
            Label = label;
        }

        public void Set(float normalized)
        {
            normalized = Mathf.Clamp01(normalized);
            if (value < 0f) trailValue = normalized; // primeira vez: sem rastro

            if (normalized < value) trailHoldUntil = Time.unscaledTime + TrailDelay;
            value = normalized;

            if (trailValue < value) trailValue = value;
            else if (Time.unscaledTime >= trailHoldUntil)
                trailValue = Mathf.MoveTowards(trailValue, value, TrailSpeed * Time.unscaledDeltaTime);

            SetWidth(FillImage.rectTransform, value);
            SetWidth(trail.rectTransform, trailValue);
        }

        private static void SetWidth(RectTransform rect, float amount)
        {
            var max = rect.anchorMax;
            max.x = amount;
            rect.anchorMax = max;
        }
    }
}
