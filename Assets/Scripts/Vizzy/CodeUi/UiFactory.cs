namespace Assets.Scripts.Vizzy.CodeUi
{
    using System;
    using TMPro;
    using UnityEngine;
    using UnityEngine.EventSystems;
    using UnityEngine.UI;

    /// <summary>
    /// Small helpers for building the flat, rectangular UI that VS Code uses. The
    /// game's XML UI is great for game-styled dialogs, but a code editor needs precise
    /// pixel control, so the chrome is assembled in code.
    /// </summary>
    internal static class UiFactory
    {
        /// <summary>
        /// Multiplier applied to all UI text. The code editor itself passes its own font
        /// size and disables this multiplier so it is not applied twice.
        /// </summary>
        public static float FontScale = 1f;

        public static RectTransform CreateRect(string name, Transform parent)
        {
            GameObject gameObject = new GameObject(name, typeof(RectTransform));
            RectTransform rectTransform = gameObject.GetComponent<RectTransform>();
            rectTransform.SetParent(parent, false);
            rectTransform.localScale = Vector3.one;
            rectTransform.anchorMin = Vector2.zero;
            rectTransform.anchorMax = Vector2.one;
            rectTransform.offsetMin = Vector2.zero;
            rectTransform.offsetMax = Vector2.zero;
            return rectTransform;
        }

        public static Image CreateImage(Transform parent, string name, Color color, bool raycastTarget = false)
        {
            RectTransform rectTransform = CreateRect(name, parent);
            Image image = rectTransform.gameObject.AddComponent<Image>();
            image.color = color;
            image.sprite = null;
            image.type = Image.Type.Simple;
            image.raycastTarget = raycastTarget;
            return image;
        }

        public static TextMeshProUGUI CreateText(
            Transform parent,
            string name,
            string text,
            TMP_FontAsset font,
            float fontSize,
            Color color,
            TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft,
            bool scaleFont = true)
        {
            RectTransform rectTransform = CreateRect(name, parent);
            TextMeshProUGUI label = rectTransform.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = scaleFont ? fontSize * FontScale : fontSize;
            label.color = color;
            label.alignment = alignment;
            label.raycastTarget = false;
            label.enableWordWrapping = false;
            label.overflowMode = TextOverflowModes.Overflow;
            label.text = text;
            return label;
        }

        public static Button CreateButton(
            Transform parent,
            string name,
            string label,
            TMP_FontAsset font,
            float fontSize,
            Color background,
            Color backgroundHover,
            Color textColor,
            Action onClick)
        {
            RectTransform rectTransform = CreateRect(name, parent);
            Image image = rectTransform.gameObject.AddComponent<Image>();
            image.color = background;
            image.sprite = null;
            image.type = Image.Type.Simple;
            image.raycastTarget = true;

            Button button = rectTransform.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            if (onClick != null)
            {
                button.onClick.AddListener(() => onClick());
            }

            HoverTint hover = rectTransform.gameObject.AddComponent<HoverTint>();
            hover.Target = image;
            hover.NormalColor = background;
            hover.HoverColor = backgroundHover;

            TextMeshProUGUI text = CreateText(
                rectTransform,
                "Label",
                label,
                font,
                fontSize,
                textColor,
                TextAlignmentOptions.Center);
            // English labels need more room at large code font settings.
            text.fontSizeMax = text.fontSize;
            text.fontSizeMin = Mathf.Min(10f, text.fontSize);
            text.enableAutoSizing = true;
            text.overflowMode = TextOverflowModes.Ellipsis;
            RectTransform labelRect = text.rectTransform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(8f, 0f);
            labelRect.offsetMax = new Vector2(-8f, 0f);

            return button;
        }

        /// <summary>
        /// Builds a TMP input field with the same hierarchy the game's XML layout
        /// handler creates ("Text Area" with a RectMask2D, "Text" and "Placeholder").
        /// </summary>
        public static TMP_InputField CreateInputField(
            Transform parent,
            string name,
            TMP_FontAsset font,
            float fontSize,
            bool multiline,
            string placeholderText,
            Color backgroundColor,
            Color textColor,
            Color placeholderColor,
            float horizontalPadding = 8f,
            float verticalPadding = 5f,
            bool scaleFont = true)
        {
            RectTransform root = CreateRect(name, parent);
            Image background = root.gameObject.AddComponent<Image>();
            background.color = backgroundColor;
            background.sprite = null;
            background.type = Image.Type.Simple;
            background.raycastTarget = true;

            RectTransform area = CreateRect("Text Area", root);
            area.anchorMin = Vector2.zero;
            area.anchorMax = Vector2.one;
            area.offsetMin = new Vector2(horizontalPadding, verticalPadding);
            area.offsetMax = new Vector2(-horizontalPadding, -verticalPadding);
            area.gameObject.AddComponent<RectMask2D>();

            TextMeshProUGUI text = CreateText(
                area,
                "Text",
                string.Empty,
                font,
                fontSize,
                textColor,
                multiline ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.Left,
                scaleFont);
            text.enableWordWrapping = false;
            text.margin = new Vector4(0f, 0f, 0f, 0f);
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = Vector2.zero;
            text.rectTransform.offsetMax = Vector2.zero;

            TextMeshProUGUI placeholder = CreateText(
                area,
                "Placeholder",
                placeholderText,
                font,
                fontSize,
                placeholderColor,
                multiline ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.Left,
                scaleFont);
            placeholder.enableWordWrapping = multiline;
            placeholder.margin = new Vector4(0f, 0f, 0f, 0f);
            placeholder.rectTransform.anchorMin = Vector2.zero;
            placeholder.rectTransform.anchorMax = Vector2.one;
            placeholder.rectTransform.offsetMin = Vector2.zero;
            placeholder.rectTransform.offsetMax = Vector2.zero;

            TMP_InputField input = root.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = area;
            input.textComponent = text;
            input.placeholder = placeholder;
            input.lineType = multiline
                ? TMP_InputField.LineType.MultiLineNewline
                : TMP_InputField.LineType.SingleLine;
            input.contentType = TMP_InputField.ContentType.Standard;
            input.characterLimit = 0;
            input.richText = false;
            input.caretWidth = multiline ? 2 : 1;
            input.customCaretColor = true;
            input.caretColor = VsCodeTheme.Caret;
            input.selectionColor = VsCodeTheme.Selection;
            input.scrollSensitivity = 24f;
            input.navigation = new Navigation { mode = Navigation.Mode.None };
            input.onFocusSelectAll = false;
            if (!multiline)
            {
                Outline border = root.gameObject.AddComponent<Outline>();
                border.effectDistance = new Vector2(1f, -1f);
                border.effectColor = VsCodeTheme.StrongBorder;
                input.onSelect.AddListener(_ => border.effectColor = VsCodeTheme.Accent);
                input.onDeselect.AddListener(_ => border.effectColor = VsCodeTheme.StrongBorder);
            }
            input.SendMessage("OnEnable", SendMessageOptions.DontRequireReceiver);

            text.color = textColor;
            text.fontStyle = FontStyles.Normal;
            text.rectTransform.localScale = Vector3.one;
            return input;
        }

        public static void SetOffsets(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.offsetMin = min;
            rect.offsetMax = max;
        }
    }

    internal sealed class ScrollWheelHandler : MonoBehaviour, IScrollHandler
    {
        public Action<float> Scrolled;

        public void OnScroll(PointerEventData eventData)
        {
            Scrolled?.Invoke(eventData.scrollDelta.y);
        }
    }

    // Unity deselects the input on pointer-down, even with navigation disabled.
    internal sealed class ScrollbarInputFocus : MonoBehaviour, IPointerUpHandler
    {
        public TMP_InputField Input;

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left && Input != null && Input.isActiveAndEnabled)
            {
                Input.ActivateInputField();
            }
        }
    }

    internal sealed class HoverTint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Image Target;
        public Color NormalColor;
        public Color HoverColor;
        public Action<bool> HoverChanged;

        public void OnPointerEnter(PointerEventData eventData)
        {
            Apply(true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            Apply(false);
        }

        private void OnDisable()
        {
            Apply(false);
        }

        private void Apply(bool hover)
        {
            if (Target == null)
            {
                return;
            }

            Target.color = hover ? HoverColor : NormalColor;
            HoverChanged?.Invoke(hover);
        }
    }
}
