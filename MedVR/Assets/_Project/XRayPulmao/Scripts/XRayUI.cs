using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MedTotemGames.MedFraturaRaioX
{
    /// <summary>Estilo visual compartilhado pelos elementos de UI criados em código.</summary>
    [Serializable]
    public class XRayUIStyle
    {
        public TMP_FontAsset font;
        [Tooltip("Sprite fatiado (9-slice) para painéis e botões arredondados. Vazio = retângulo.")]
        public Sprite roundedSprite;
        [Tooltip("Quanto maior, menor o raio dos cantos.")]
        public float roundedPixelsPerUnitMultiplier = 6f;
        public Color accentColor = new Color(0.851f, 0.922f, 0.086f, 1f);
        public Color accentTextColor = new Color(0.08f, 0.09f, 0.09f, 1f);
        public Color panelColor = new Color(0.113f, 0.113f, 0.113f, 1f);
        public Color secondaryButtonColor = new Color(0.22f, 0.24f, 0.25f, 1f);
        public Color secondaryTextColor = Color.white;
        public Color textColor = Color.white;
        public Color correctColor = new Color(0.18f, 0.85f, 0.55f, 1f);
        public Color wrongColor = new Color(0.93f, 0.26f, 0.26f, 1f);
    }

    /// <summary>Fábrica de elementos de UI (retângulos, textos, botões e sliders).</summary>
    public static class XRayUI
    {
        public static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent != null ? parent.gameObject.layer : 5;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        public static void Stretch(RectTransform rt, float left = 0f, float right = 0f, float top = 0f, float bottom = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        /// <summary>Faixa horizontal (largura total menos margens) ancorada pelo topo ou pela base.</summary>
        public static void Band(RectTransform rt, bool fromTop, float distance, float height, float sideMargin)
        {
            float y = fromTop ? 1f : 0f;
            rt.anchorMin = new Vector2(0f, y);
            rt.anchorMax = new Vector2(1f, y);
            rt.pivot = new Vector2(0.5f, fromTop ? 1f : 0f);
            rt.sizeDelta = new Vector2(-sideMargin * 2f, height);
            rt.anchoredPosition = new Vector2(0f, fromTop ? -distance : distance);
        }

        public static Image CreateImage(string name, Transform parent, Color color, XRayUIStyle style, bool rounded)
        {
            RectTransform rt = CreateRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            if (rounded && style != null && style.roundedSprite != null)
            {
                img.sprite = style.roundedSprite;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = style.roundedPixelsPerUnitMultiplier;
            }
            return img;
        }

        public static TextMeshProUGUI CreateText(string name, Transform parent, string text, float size, Color color,
            XRayUIStyle style, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            RectTransform rt = CreateRect(name, parent);
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (style != null && style.font != null) tmp.font = style.font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = Mathf.Max(10f, size * 0.4f);
            tmp.fontSizeMax = size;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            return tmp;
        }

        public static Button CreateButton(string name, Transform parent, string label, float fontSize,
            Color background, Color textColor, XRayUIStyle style, UnityAction onClick, out TextMeshProUGUI labelText)
        {
            Image img = CreateImage(name, parent, background, style, true);
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(0.92f, 0.92f, 0.92f, 1f);
            cb.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            cb.disabledColor = new Color(1f, 1f, 1f, 0.35f);
            btn.colors = cb;

            labelText = CreateText("Label", img.transform, label, fontSize, textColor, style);
            Stretch(labelText.rectTransform, 12f, 12f, 6f, 6f);

            img.gameObject.AddComponent<XRayButtonPunch>();
            if (onClick != null) btn.onClick.AddListener(onClick);
            return btn;
        }

        public static Slider CreateSlider(string name, Transform parent, string label, float min, float max, float value,
            XRayUIStyle style, UnityAction<float> onChanged)
        {
            RectTransform root = CreateRect(name, parent);

            TextMeshProUGUI title = CreateText("Label", root, label, 30f, style.textColor, style, TextAlignmentOptions.Left);
            title.rectTransform.anchorMin = new Vector2(0f, 0.55f);
            title.rectTransform.anchorMax = new Vector2(1f, 1f);
            title.rectTransform.offsetMin = new Vector2(8f, 0f);
            title.rectTransform.offsetMax = Vector2.zero;

            RectTransform sliderRt = CreateRect("Slider", root);
            sliderRt.anchorMin = new Vector2(0f, 0f);
            sliderRt.anchorMax = new Vector2(1f, 0.55f);
            sliderRt.offsetMin = new Vector2(20f, 0f);
            sliderRt.offsetMax = new Vector2(-20f, 0f);

            // Barra em formato de pílula com altura fixa; o preenchimento vai da borda esquerda da barra até a
            // borda direita do handle, então nunca fica mais estreito que a própria altura (sem "afinar" nas pontas).
            const float barHeight = 24f;
            const float handleSize = 48f;
            float half = handleSize * 0.5f;

            Image bg = CreateImage("Background", sliderRt, style.secondaryButtonColor, style, true);
            SetPill(bg, barHeight);
            bg.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            bg.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            bg.rectTransform.offsetMin = new Vector2(-half, -barHeight * 0.5f);
            bg.rectTransform.offsetMax = new Vector2(half, barHeight * 0.5f);

            RectTransform fillArea = CreateRect("Fill Area", sliderRt);
            fillArea.anchorMin = new Vector2(0f, 0.5f);
            fillArea.anchorMax = new Vector2(1f, 0.5f);
            fillArea.offsetMin = new Vector2(0f, -barHeight * 0.5f);
            fillArea.offsetMax = new Vector2(0f, barHeight * 0.5f);
            Image fill = CreateImage("Fill", fillArea, style.accentColor, style, true);
            SetPill(fill, barHeight);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = new Vector2(0f, 1f);
            fill.rectTransform.offsetMin = new Vector2(-half, 0f);
            fill.rectTransform.offsetMax = new Vector2(half, 0f);

            RectTransform handleArea = CreateRect("Handle Slide Area", sliderRt);
            Stretch(handleArea);
            Image handle = CreateImage("Handle", handleArea, Color.white, style, true);
            SetPill(handle, handleSize);
            handle.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            handle.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            handle.rectTransform.sizeDelta = new Vector2(handleSize, handleSize);

            var slider = sliderRt.gameObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = min;
            slider.maxValue = max;
            slider.SetValueWithoutNotify(value);
            if (onChanged != null) slider.onValueChanged.AddListener(onChanged);
            return slider;
        }

        // Ajusta o 9-slice para que o raio dos cantos seja metade da altura (pílula/círculo).
        private static void SetPill(Image img, float height)
        {
            if (img.sprite == null || img.type != Image.Type.Sliced) return;
            float border = Mathf.Max(img.sprite.border.y, img.sprite.border.w);
            if (border <= 0f) return;
            float spritePxPerCanvasUnit = img.sprite.pixelsPerUnit / 100f;
            img.pixelsPerUnitMultiplier = border / (height * 0.5f) / spritePxPerCanvasUnit;
        }

        public static CanvasGroup AddCanvasGroup(Component c)
        {
            CanvasGroup cg = c.GetComponent<CanvasGroup>();
            return cg != null ? cg : c.gameObject.AddComponent<CanvasGroup>();
        }
    }
}
