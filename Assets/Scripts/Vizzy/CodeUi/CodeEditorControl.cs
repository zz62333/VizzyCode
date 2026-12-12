namespace Assets.Scripts.Vizzy.CodeUi
{
    using System;
    using System.Collections.Generic;
    using System.Reflection;
    using System.Text;
    using HarmonyLib;
    using TMPro;
    using UnityEngine;
    using UnityEngine.EventSystems;
    using UnityEngine.UI;

    /// <summary>
    /// The editable part of the VS Code window: line numbers, syntax highlighting,
    /// caret, scrollbar and the TMP input field that actually handles text editing.
    /// The visible text is a rich-text overlay; the input field's own text is kept
    /// transparent so the caret and selection still come from TMP_InputField.
    /// </summary>
    internal sealed class CodeEditorControl : MonoBehaviour
    {
        public const float GutterWidth = 58f;
        private const float ScrollbarWidth = 12f;
        private const float HorizontalScrollbarHeight = 12f;
        private const float TextMarginLeft = 14f;
        private const float TextMarginTop = 8f;
        private const float TextMarginRight = 18f;

        public event Action<string> TextChanged;

        /// <summary>
        /// Called before TMP_InputField handles a key press. Returning true consumes the
        /// event (Tab completion, Ctrl+Space, Ctrl+S, ...). The Harmony patch below uses
        /// this so shortcuts run before the text field inserts the character.
        /// </summary>
        public Func<Event, bool> KeyHandler;

        private static CodeEditorControl _activeInstance;
        private static readonly FieldInfo ScrollPositionField = typeof(TMP_InputField).GetField(
            "m_ScrollPosition",
            BindingFlags.Instance | BindingFlags.NonPublic);
        private static int _lastScrollFrame = -1;

        internal static bool IsCodeInput(TMP_InputField input)
        {
            CodeEditorControl active = _activeInstance;
            return active != null && active._input == input;
        }

        internal static void HandleWheelScroll(TMP_InputField input, float delta)
        {
            CodeEditorControl active = _activeInstance;
            if (active == null || active._input != input)
            {
                return;
            }

            if (_lastScrollFrame == Time.frameCount)
            {
                return;
            }

            _lastScrollFrame = Time.frameCount;
            active.HandleWheelScroll(delta);
        }

        private bool _legacyInputUnavailable;
        private int _clickFrame = -1;

        private void Update()
        {
            TrackPointerDown();

            if (_input == null || _input.textViewport == null || !_input.isFocused ||
                _legacyInputUnavailable || _lastScrollFrame == Time.frameCount)
            {
                return;
            }

            float wheel;
            Vector3 mouse;
            try
            {
                wheel = UnityEngine.Input.mouseScrollDelta.y;
                mouse = UnityEngine.Input.mousePosition;
            }
            catch (Exception)
            {
                _legacyInputUnavailable = true;
                return;
            }

            if (Mathf.Abs(wheel) < 0.01f)
            {
                return;
            }

            Canvas canvas = GetComponentInParent<Canvas>();
            Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.worldCamera
                : null;
            if (!RectTransformUtility.RectangleContainsScreenPoint(
                _input.textViewport,
                mouse,
                camera))
            {
                return;
            }

            _lastScrollFrame = Time.frameCount;
            HandleWheelScroll(wheel);
        }

        /// <summary>
        /// Remembers the scroll position when the mouse goes down inside the code viewport,
        /// so the scroll can be restored if TMP moves the text while placing the caret.
        /// </summary>
        private void TrackPointerDown()
        {
            if (_input == null || _input.textViewport == null || _input.textComponent == null)
            {
                return;
            }

            bool down;
            Vector3 mouse;
            try
            {
                down = UnityEngine.Input.GetMouseButtonDown(0);
                mouse = UnityEngine.Input.mousePosition;
            }
            catch (Exception)
            {
                _legacyInputUnavailable = true;
                return;
            }

            if (!down)
            {
                return;
            }

            Canvas canvas = GetComponentInParent<Canvas>();
            Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.worldCamera
                : null;
            if (!RectTransformUtility.RectangleContainsScreenPoint(_input.textViewport, mouse, camera))
            {
                return;
            }

            _clickFrame = Time.frameCount;
        }

        internal static bool IsPointerClickFrame()
        {
            CodeEditorControl active = _activeInstance;
            return active != null && active._clickFrame >= 0 &&
                Time.frameCount - active._clickFrame <= 2;
        }

        private void HandleWheelScroll(float delta)
        {
            TMP_Text text = _input == null ? null : _input.textComponent;
            if (text == null || _input.textViewport == null)
            {
                return;
            }

            float viewportHeight = _input.textViewport.rect.height;
            float scrollable = text.preferredHeight - viewportHeight;
            if (scrollable <= 0.5f)
            {
                return;
            }

            float lineHeight = GetLineHeight(text);
            float lines = GetScrollSensitivity();
            float position = Mathf.Clamp01(
                text.rectTransform.anchoredPosition.y / scrollable);
            position -= delta * (lineHeight * lines / scrollable);
            position = Mathf.Clamp01(position);

            text.rectTransform.anchoredPosition = new Vector2(
                text.rectTransform.anchoredPosition.x,
                scrollable * position);

            if (ScrollPositionField != null)
            {
                try
                {
                    ScrollPositionField.SetValue(_input, position);
                }
                catch (Exception)
                {
                }
            }

            if (_scrollbar != null)
            {
                _updatingVerticalScrollbar = true;
                _scrollbar.value = position;
                _updatingVerticalScrollbar = false;
            }
        }

        private void OnVerticalScrollbarValueChanged(float value)
        {
            if (_updatingVerticalScrollbar || _input == null || _input.textComponent == null ||
                _input.textViewport == null)
            {
                return;
            }

            TMP_Text text = _input.textComponent;
            float viewportHeight = _input.textViewport.rect.height;
            float scrollable = Mathf.Max(0f, text.preferredHeight - viewportHeight);
            Vector2 position = text.rectTransform.anchoredPosition;
            position.y = scrollable * Mathf.Clamp01(value);
            text.rectTransform.anchoredPosition = position;
            AssignCaretPositioning();

            if (ScrollPositionField != null)
            {
                try
                {
                    ScrollPositionField.SetValue(_input, Mathf.Clamp01(value));
                }
                catch (Exception)
                {
                }
            }
        }


        public static bool TryHandleKey(TMP_InputField input, Event evt)
        {
            CodeEditorControl active = _activeInstance;
            if (active == null || active._input != input || active.KeyHandler == null)
            {
                return false;
            }

            return active.KeyHandler(evt);
        }

        private TMP_InputField _input;
        private RectTransform _syntaxLayer;
        private RectTransform _lineNumberLayer;
        private readonly List<TMP_Text> _lineNumberLabels = new List<TMP_Text>();
        private readonly List<float> _lineTops = new List<float>();
        private int _lineTopsCount = -1;
        private int _lineTopsVersion = -1;
        private Image _currentLine;
        private Scrollbar _scrollbar;
        private Scrollbar _horizontalScrollbar;
        private Image _scrollbarTrack;
        private bool _updatingHorizontalScrollbar;
        private bool _updatingVerticalScrollbar;
        private readonly List<TMP_Text> _syntaxLines = new List<TMP_Text>();
        private string[] _highlightedLines = new string[0];
        private int _syntaxVersion;
        private int _syntaxAppliedVersion = -1;
        private int _syntaxFirstLine = -1;
        private int _syntaxLastLine = -1;
        private float _syntaxScrollY = float.NaN;
        private float _syntaxViewportHeight = -1f;
        private TMP_FontAsset _syntaxFont;
        private float _syntaxFontSize;
        private float _syntaxLineSpacing;
        private Vector4 _syntaxMargin;
        private int _pendingCaret = -1;
        private int _pendingCaretFrame = -1;
        private RectTransform _caretRect;
        private readonly List<int> _lineStarts = new List<int>();
        private float _horizontalScrollable;
        private string _lastHighlighted;
        private int _lineCount = -1;
        private int _lastCaret = -1;
        private int _lastLine = -1;
        private float _lastViewportHeight = -1f;
        private bool _suppress;
        private bool _pendingTextChange;
        private bool _initialized;
        private bool _renderSyncHooked;
        private TMP_FontAsset _font;
        private float _fontSize = 15f;

        public TMP_InputField Input
        {
            get { return _input; }
        }

        public bool IsFocused
        {
            get { return _input != null && _input.isFocused; }
        }

        public string Text
        {
            get { return _input == null ? string.Empty : _input.text; }
        }

        public int CaretPosition
        {
            get { return _input == null ? 0 : _input.caretPosition; }
        }

        public void Initialize(TMP_FontAsset font, float fontSize)
        {
            _font = font;
            _fontSize = fontSize;
            _syntaxFont = font;
            _syntaxFontSize = fontSize;
            _syntaxMargin = new Vector4(TextMarginLeft, TextMarginTop, TextMarginRight, 0f);

            Image background = gameObject.GetComponent<Image>();
            if (background == null)
            {
                background = gameObject.AddComponent<Image>();
            }

            background.color = VsCodeTheme.EditorBackground;
            background.sprite = null;
            background.raycastTarget = true;

            RectMask2D mask = gameObject.GetComponent<RectMask2D>();
            if (mask == null)
            {
                gameObject.AddComponent<RectMask2D>();
            }

            CreateCurrentLine();
            CreateLineNumbers();
            CreateInput();
            CreateScrollbar();
            CreateHorizontalScrollbar();
            _activeInstance = this;
            _initialized = true;
            HookRenderSync();
        }

        private void OnDestroy()
        {
            UnhookRenderSync();

            if (_activeInstance == this)
            {
                _activeInstance = null;
            }
        }

        /// <summary>
        /// TMP_InputField scrolls its text while a selection extends past the viewport
        /// (GenerateHightlight -> AdjustRectTransformRelativeToViewport) during the canvas
        /// update, which happens after LateUpdate. Reading the text position in LateUpdate
        /// therefore left the syntax overlay, line numbers and current-line highlight one
        /// frame behind, which showed up as flicker when more than a screenful of lines was
        /// selected. Syncing from Canvas.willRenderCanvases runs after that update.
        /// </summary>
        private void HookRenderSync()
        {
            if (_renderSyncHooked)
            {
                return;
            }

            // Touch the registry first so its PerformUpdate subscription (which rebuilds the
            // TMP input field) is registered before this handler.
            if (CanvasUpdateRegistry.instance == null)
            {
                return;
            }

            Canvas.willRenderCanvases += SyncAfterCanvasUpdate;
            _renderSyncHooked = true;
        }

        private void UnhookRenderSync()
        {
            if (!_renderSyncHooked)
            {
                return;
            }

            _renderSyncHooked = false;
            Canvas.willRenderCanvases -= SyncAfterCanvasUpdate;
        }

        private void SyncAfterCanvasUpdate()
        {
            if (!_initialized)
            {
                return;
            }

            SyncLayers();
            UpdateCaretVisuals();
        }

        private void CreateCurrentLine()
        {
            _currentLine = UiFactory.CreateImage(transform, "Current Line", VsCodeTheme.CurrentLine);
            RectTransform rect = _currentLine.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -TextMarginTop);
            rect.sizeDelta = new Vector2(0f, 20f);
        }

        private void CreateLineNumbers()
        {
            _lineNumberLayer = UiFactory.CreateRect("Line Numbers", transform);
            _lineNumberLayer.anchorMin = new Vector2(0f, 1f);
            _lineNumberLayer.anchorMax = new Vector2(0f, 1f);
            // Left pivot: the layer is a fixed-width gutter starting at x=0. With a
            // centered pivot its left half (and the tens digit of 10+) sat off-screen.
            _lineNumberLayer.pivot = new Vector2(0f, 1f);
            _lineNumberLayer.anchoredPosition = Vector2.zero;
            _lineNumberLayer.sizeDelta = new Vector2(GutterWidth, 0f);
        }

        /// <summary>
        /// One TMP label per visible line. A single multiline text would use the digit
        /// font's uniform line height, while code lines with fallback (Chinese) glyphs can
        /// be taller, which made the gutter drift against the code near the bottom.
        /// </summary>
        private TMP_Text EnsureLineNumberLabel(int index)
        {
            while (_lineNumberLabels.Count <= index)
            {
                TMP_Text label = UiFactory.CreateText(
                    _lineNumberLayer,
                    "Line Number " + _lineNumberLabels.Count,
                    string.Empty,
                    _font,
                    _fontSize,
                    VsCodeTheme.GutterText,
                    TextAlignmentOptions.TopRight,
                    false);
                label.enableWordWrapping = false;
                label.overflowMode = TextOverflowModes.Overflow;
                label.raycastTarget = false;
                label.margin = Vector4.zero;

                RectTransform rect = label.rectTransform;
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0f, 1f);
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = new Vector2(GutterWidth - 10f, 1f);
                _lineNumberLabels.Add(label);
            }

            return _lineNumberLabels[index];
        }

        private void CreateInput()
        {
            RectTransform rect = UiFactory.CreateRect("Editor", transform);
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.offsetMin = new Vector2(GutterWidth, HorizontalScrollbarHeight + 2f);
            rect.offsetMax = new Vector2(-(ScrollbarWidth + 4f), 0f);

            _input = UiFactory.CreateInputField(
                rect,
                "Code Input",
                _font,
                _fontSize,
                true,
                string.Empty,
                Color.clear,
                Color.clear,
                VsCodeTheme.TextFaint,
                0f,
                0f,
                false);

            RectTransform inputRect = _input.GetComponent<RectTransform>();
            inputRect.anchorMin = Vector2.zero;
            inputRect.anchorMax = Vector2.one;
            inputRect.offsetMin = Vector2.zero;
            inputRect.offsetMax = Vector2.zero;

            TMP_Text text = _input.textComponent;
            text.color = new Color(0f, 0f, 0f, 0f);
            text.alignment = TextAlignmentOptions.TopLeft;
            text.verticalAlignment = VerticalAlignmentOptions.Top;
            text.enableWordWrapping = false;
            text.margin = new Vector4(TextMarginLeft, TextMarginTop, TextMarginRight, 0f);

            if (_input.placeholder != null)
            {
                TMP_Text placeholder = _input.placeholder as TMP_Text;
                if (placeholder != null)
                {
                    placeholder.color = VsCodeTheme.WithAlpha(VsCodeTheme.TextFaint, 0.7f);
                    placeholder.margin = new Vector4(TextMarginLeft, TextMarginTop, 0f, 0f);
                }
            }

            _input.onValueChanged.AddListener(HandleInputChanged);

            RectTransform viewport = _input.textViewport;
            _syntaxLayer = UiFactory.CreateRect("Syntax Layer", viewport);
            _syntaxLayer.anchorMin = new Vector2(0f, 1f);
            _syntaxLayer.anchorMax = new Vector2(1f, 1f);
            _syntaxLayer.pivot = new Vector2(0.5f, 1f);
            _syntaxLayer.anchoredPosition = Vector2.zero;
            _syntaxLayer.sizeDelta = Vector2.zero;
        }

        private void CreateScrollbar()
        {
            RectTransform track = UiFactory.CreateRect("Scrollbar", transform);
            track.anchorMin = new Vector2(1f, 0f);
            track.anchorMax = new Vector2(1f, 1f);
            track.pivot = new Vector2(1f, 0.5f);
            track.offsetMin = new Vector2(-(ScrollbarWidth + 2f), HorizontalScrollbarHeight + 2f);
            track.offsetMax = new Vector2(-2f, -2f);

            _scrollbarTrack = track.gameObject.AddComponent<Image>();
            _scrollbarTrack.color = new Color(0f, 0f, 0f, 0.16f);
            _scrollbarTrack.raycastTarget = true;

            RectTransform handle = UiFactory.CreateRect("Handle", track);
            handle.anchorMin = Vector2.zero;
            handle.anchorMax = Vector2.one;
            handle.offsetMin = Vector2.zero;
            handle.offsetMax = Vector2.zero;

            Image handleImage = handle.gameObject.AddComponent<Image>();
            handleImage.color = VsCodeTheme.ScrollbarHandle;
            handleImage.raycastTarget = true;

            HoverTint hover = handle.gameObject.AddComponent<HoverTint>();
            hover.Target = handleImage;
            hover.NormalColor = VsCodeTheme.ScrollbarHandle;
            hover.HoverColor = VsCodeTheme.ScrollbarHandleHover;

            _scrollbar = track.gameObject.AddComponent<Scrollbar>();
            _scrollbar.handleRect = handle;
            _scrollbar.targetGraphic = handleImage;
            _scrollbar.direction = Scrollbar.Direction.TopToBottom;
            _scrollbar.size = 0.3f;
            _scrollbar.value = 0f;
            _scrollbar.onValueChanged.AddListener(OnVerticalScrollbarValueChanged);

            if (_input != null)
            {
                // TMP_InputField is not given the scrollbar: its scrollbar listener uses
                // GetScrollPositionRelativeToViewport(), which assumes a different text /
                // viewport layout and snapped the text by almost a full page on click.
                // The scrollbar is still shown and dragged, but this control owns the
                // scroll position.
                _input.scrollSensitivity = 0f;
            }
        }

        private void CreateHorizontalScrollbar()
        {
            RectTransform track = UiFactory.CreateRect("Horizontal Scrollbar", transform);
            track.anchorMin = new Vector2(0f, 0f);
            track.anchorMax = new Vector2(1f, 0f);
            track.pivot = new Vector2(0.5f, 0f);
            track.offsetMin = new Vector2(GutterWidth, 2f);
            track.offsetMax = new Vector2(-(ScrollbarWidth + 4f), HorizontalScrollbarHeight);

            Image background = track.gameObject.AddComponent<Image>();
            background.color = new Color(1f, 1f, 1f, 0.08f);
            background.sprite = null;
            background.raycastTarget = true;

            RectTransform handle = UiFactory.CreateRect("Handle", track);
            handle.anchorMin = Vector2.zero;
            handle.anchorMax = Vector2.one;
            handle.offsetMin = new Vector2(1f, 1f);
            handle.offsetMax = new Vector2(-1f, -1f);

            Image handleImage = handle.gameObject.AddComponent<Image>();
            handleImage.color = VsCodeTheme.ScrollbarHandle;
            handleImage.sprite = null;
            handleImage.raycastTarget = true;

            HoverTint hover = handle.gameObject.AddComponent<HoverTint>();
            hover.Target = handleImage;
            hover.NormalColor = VsCodeTheme.ScrollbarHandle;
            hover.HoverColor = VsCodeTheme.ScrollbarHandleHover;

            _horizontalScrollbar = track.gameObject.AddComponent<Scrollbar>();
            _horizontalScrollbar.handleRect = handle;
            _horizontalScrollbar.targetGraphic = handleImage;
            _horizontalScrollbar.direction = Scrollbar.Direction.LeftToRight;
            _horizontalScrollbar.size = 0.3f;
            _horizontalScrollbar.value = 0f;
            _horizontalScrollbar.onValueChanged.AddListener(OnHorizontalScroll);
        }

        private void OnHorizontalScroll(float value)
        {
            if (_updatingHorizontalScrollbar || _input == null || _input.textComponent == null)
            {
                return;
            }

            TMP_Text text = _input.textComponent;
            float scrollable = GetHorizontalScrollable(text);
            Vector2 position = text.rectTransform.anchoredPosition;
            position.x = -scrollable * Mathf.Clamp01(value);
            text.rectTransform.anchoredPosition = position;
            AssignCaretPositioning();
        }

        private void AssignCaretPositioning()
        {
            try
            {
                MethodInfo method = typeof(TMP_InputField).GetMethod(
                    "AssignPositioningIfNeeded",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                if (method != null)
                {
                    method.Invoke(_input, null);
                }
            }
            catch (Exception)
            {
            }
        }

        private float GetHorizontalScrollable(TMP_Text text)
        {
            if (text == null || _input == null || _input.textViewport == null)
            {
                return 0f;
            }

            int maxLineCharacters = 0;
            int currentLineCharacters = 0;
            string value = text.text ?? string.Empty;
            for (int i = 0; i < value.Length; i++)
            {
                if (value[i] == '\n')
                {
                    maxLineCharacters = Mathf.Max(maxLineCharacters, currentLineCharacters);
                    currentLineCharacters = 0;
                }
                else
                {
                    currentLineCharacters++;
                }
            }

            maxLineCharacters = Mathf.Max(maxLineCharacters, currentLineCharacters);
            float viewportWidth = _input.textViewport.rect.width;
            float estimated = maxLineCharacters * text.fontSize * 0.6f +
                text.margin.x + text.margin.z;

            // text.preferredWidth makes TMP lay out the whole document again, which is one
            // of the most expensive calls available. When the longest line clearly fits the
            // viewport there is nothing to scroll, so skip it; this runs on every keystroke.
            if (estimated + text.fontSize <= viewportWidth)
            {
                return 0f;
            }

            float contentWidth = Mathf.Max(text.preferredWidth, estimated - text.margin.x - text.margin.z) +
                text.margin.x + text.margin.z;
            return Mathf.Max(0f, contentWidth - viewportWidth);
        }

        private void UpdateVerticalScrollbar(TMP_Text text)
        {
            if (_scrollbar == null || text == null || _input == null || _input.textViewport == null)
            {
                return;
            }

            float viewportHeight = _input.textViewport.rect.height;
            float scrollable = Mathf.Max(0f, text.preferredHeight - viewportHeight);
            if (scrollable <= 0.5f)
            {
                return;
            }

            float value = Mathf.Clamp01(text.rectTransform.anchoredPosition.y / scrollable);
            if (Mathf.Abs(_scrollbar.value - value) > 0.001f)
            {
                _updatingVerticalScrollbar = true;
                _scrollbar.value = value;
                _updatingVerticalScrollbar = false;
            }
        }

        private void UpdateHorizontalScrollbar(TMP_Text text)
        {
            if (_horizontalScrollbar == null || text == null || _input == null ||
                _input.textViewport == null)
            {
                return;
            }

            float scrollable = _horizontalScrollable;
            bool needed = scrollable > 0.5f;
            if (_horizontalScrollbar.gameObject.activeSelf != needed)
            {
                _horizontalScrollbar.gameObject.SetActive(needed);
            }

            if (!needed)
            {
                Vector2 position = text.rectTransform.anchoredPosition;
                if (!Mathf.Approximately(position.x, 0f))
                {
                    position.x = 0f;
                    text.rectTransform.anchoredPosition = position;
                    AssignCaretPositioning();
                }

                return;
            }

            float viewportWidth = _input.textViewport.rect.width;
            float contentWidth = viewportWidth + scrollable;
            float size = Mathf.Clamp(viewportWidth / contentWidth, 0.15f, 1f);
            float value = Mathf.Clamp01(-text.rectTransform.anchoredPosition.x / scrollable);
            if (!Mathf.Approximately(_horizontalScrollbar.size, size) ||
                !Mathf.Approximately(_horizontalScrollbar.value, value))
            {
                _updatingHorizontalScrollbar = true;
                _horizontalScrollbar.size = size;
                _horizontalScrollbar.value = value;
                _updatingHorizontalScrollbar = false;
            }
        }

        private float GetScrollSensitivity()
        {
            // TMP_InputField interprets scrollSensitivity as "how many lines per
            // wheel notch" (it divides by the visual line count), not as pixels.
            try
            {
                ModSettings settings = ModSettings.Instance;
                if (settings != null && settings.EditorScrollLines != null)
                {
                    return Mathf.Clamp(settings.EditorScrollLines.Value, 1f, 10f);
                }
            }
            catch (Exception)
            {
            }

            return 3f;
        }

        public void SetText(string value)
        {
            if (_input == null)
            {
                return;
            }

            _suppress = true;
            _input.text = value ?? string.Empty;
            _suppress = false;

            _lastHighlighted = null;
            _lineCount = -1;
            _pendingTextChange = false;
            RefreshLayout(true);
        }

        public void RefreshLayout(bool resetScroll)
        {
            if (_input == null || _input.textComponent == null)
            {
                return;
            }

            _input.scrollSensitivity = 0f;

            TMP_Text text = _input.textComponent;
            text.ForceMeshUpdate();
            RebuildLineStarts(Text);

            float lineHeight = GetLineHeight(text);
            float viewportHeight = _input.textViewport == null ? 0f : _input.textViewport.rect.height;

            Vector4 margin = text.margin;
            margin.w = Mathf.Max(0f, viewportHeight - lineHeight);
            text.margin = margin;

            RectTransform rect = text.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(0f, Mathf.Max(text.preferredHeight, 1f));

            if (resetScroll || _input.textViewport == null ||
                text.preferredHeight <= _input.textViewport.rect.height)
            {
                rect.anchoredPosition = new Vector2(
                    resetScroll ? 0f : rect.anchoredPosition.x,
                    0f);
            }

            Vector2 position = rect.anchoredPosition;
            float scrollable = Mathf.Max(0f, text.preferredHeight - viewportHeight);
            position.y = Mathf.Clamp(position.y, 0f, scrollable);
            rect.anchoredPosition = position;

            if (_scrollbar != null)
            {
                _scrollbar.size = Mathf.Clamp01(viewportHeight / Mathf.Max(text.preferredHeight, 1f));
            }

            if (resetScroll && _scrollbar != null)
            {
                // 0 is the top for a top-to-bottom scrollbar. Setting 1 here used to make
                // TMP scroll the text to the bottom of the file.
                _updatingVerticalScrollbar = true;
                _scrollbar.value = 0f;
                _updatingVerticalScrollbar = false;
            }

            EnsureLineMetrics(text);
            EnsureSyntaxPool();
            UpdateHighlight(Text);
            SyncLayers();
            _horizontalScrollable = GetHorizontalScrollable(text);
            UpdateHorizontalScrollbar(text);

            if (_scrollbar != null)
            {
                int lines = text.textInfo == null ? 1 : Mathf.Max(1, text.textInfo.lineCount);
                float textHeight = _lineTopsCount > 0
                    ? _lineTops[_lineTopsCount]
                    : lines * lineHeight;
                bool needScrollbar = textHeight + text.margin.y > viewportHeight + 0.5f;
                if (_scrollbar.gameObject.activeSelf != needScrollbar)
                {
                    _scrollbar.gameObject.SetActive(needScrollbar);
                }
            }
        }

        public void Focus()
        {
            if (_input == null)
            {
                return;
            }

            int caret = _pendingCaret >= 0 && Time.frameCount - _pendingCaretFrame <= 2
                ? _pendingCaret
                : _input.caretPosition;
            _pendingCaret = -1;
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(_input.gameObject);
            }

            _input.ActivateInputField();
            _input.caretPosition = Mathf.Clamp(caret, 0, _input.text.Length);
            _input.selectionAnchorPosition = _input.caretPosition;
            _input.selectionFocusPosition = _input.caretPosition;
        }

        public void GetLineColumn(out int line, out int column)
        {
            line = 1;
            column = 1;

            // The dialog reads the caret line in its own LateUpdate, which may run before
            // this component's LateUpdate, so apply a pending change first.
            FlushPendingTextChange();

            if (_input == null || string.IsNullOrEmpty(_input.text))
            {
                return;
            }

            string text = _input.text;
            int caret = Mathf.Clamp(_input.caretPosition, 0, text.Length);
            if (_lineStarts.Count == 0)
            {
                RebuildLineStarts(text);
            }

            int lineIndex = LineIndexAt(caret);
            line = lineIndex + 1;
            column = caret - _lineStarts[lineIndex] + 1;
        }

        private void RebuildLineStarts(string code)
        {
            _lineStarts.Clear();
            _lineStarts.Add(0);
            if (string.IsNullOrEmpty(code))
            {
                return;
            }

            for (int i = 0; i < code.Length; i++)
            {
                if (code[i] == '\n')
                {
                    _lineStarts.Add(i + 1);
                }
            }
        }

        private int LineIndexAt(int position)
        {
            int low = 0;
            int high = _lineStarts.Count - 1;
            while (low < high)
            {
                int middle = (low + high + 1) / 2;
                if (_lineStarts[middle] <= position)
                {
                    low = middle;
                }
                else
                {
                    high = middle - 1;
                }
            }

            return low;
        }

        public string GetCurrentToken(out int start)
        {
            start = 0;
            if (_input == null)
            {
                return string.Empty;
            }

            string text = _input.text ?? string.Empty;
            int caret = Mathf.Clamp(_input.caretPosition, 0, text.Length);
            start = caret;

            while (start > 0)
            {
                char c = text[start - 1];
                if (!char.IsLetterOrDigit(c) && c != '_' && c != '.')
                {
                    break;
                }

                start--;
            }

            return text.Substring(start, caret - start);
        }

        public void ReplaceRange(int start, int end, string insert, bool notifyChange)
        {
            if (_input == null)
            {
                return;
            }

            string text = _input.text ?? string.Empty;
            start = Mathf.Clamp(start, 0, text.Length);
            end = Mathf.Clamp(end, start, text.Length);

            string updated = text.Substring(0, start) + (insert ?? string.Empty) + text.Substring(end);
            ApplyTextAndCaret(updated, start + (insert == null ? 0 : insert.Length));

            if (notifyChange)
            {
                RaiseTextChanged();
            }
        }

        public void InsertAtCaret(string insert)
        {
            if (_input == null)
            {
                return;
            }

            int anchor = _input.selectionAnchorPosition;
            int focus = _input.selectionFocusPosition;
            int start = Mathf.Min(anchor, focus);
            int end = Mathf.Max(anchor, focus);
            if (start == end)
            {
                start = _input.caretPosition;
                end = start;
            }

            ReplaceRange(start, end, insert, true);
        }

        /// <summary>
        /// Inserts pasted text as a single edit. TMP_InputField.Append(string) inserts the
        /// clipboard one character at a time, rebuilding the text, calling onValueChanged
        /// and updating the label for every character; a 1000-line paste therefore takes
        /// minutes. The Harmony patch at the bottom of this file routes Ctrl+V here.
        /// </summary>
        internal static bool InsertPastedText(TMP_InputField input, string text)
        {
            CodeEditorControl active = _activeInstance;
            if (active == null || active._input != input || input == null || input.readOnly)
            {
                return false;
            }

            return active.PasteText(text);
        }

        internal bool PasteText(string text)
        {
            if (_input == null || string.IsNullOrEmpty(text))
            {
                return false;
            }

            string normalized = NormalizePastedText(text);
            int anchor = _input.selectionAnchorPosition;
            int focus = _input.selectionFocusPosition;
            int start = Mathf.Min(anchor, focus);
            int end = Mathf.Max(anchor, focus);
            if (start == end)
            {
                start = _input.caretPosition;
                end = start;
            }

            ReplaceRange(start, end, normalized, true);
            return true;
        }

        /// <summary>
        /// Normalizes clipboard line endings to '\n' and expands tabs exactly like
        /// <see cref="HandleInputChanged"/> does, so pasted code matches typed code.
        /// </summary>
        private static string NormalizePastedText(string text)
        {
            StringBuilder builder = new StringBuilder(text.Length + 16);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\0')
                {
                    continue;
                }

                if (c == '\r')
                {
                    builder.Append('\n');
                    if (i + 1 < text.Length && text[i + 1] == '\n')
                    {
                        i++;
                    }

                    continue;
                }

                if (c == '\t')
                {
                    builder.Append("    ");
                    continue;
                }

                builder.Append(c);
            }

            return builder.ToString();
        }

        public void MoveCaretTo(int index)
        {
            if (_input == null)
            {
                return;
            }

            int position = Mathf.Clamp(index, 0, _input.text.Length);
            _input.caretPosition = position;
            _input.selectionAnchorPosition = position;
            _input.selectionFocusPosition = position;
            Focus();
        }

        private void ApplyTextAndCaret(string text, int caret)
        {
            _suppress = true;
            _input.text = text;
            caret = Mathf.Clamp(caret, 0, text.Length);
            _input.caretPosition = caret;
            _input.selectionAnchorPosition = caret;
            _input.selectionFocusPosition = caret;
            _pendingCaret = caret;
            _pendingCaretFrame = Time.frameCount;
            _suppress = false;

            // Setting caretPosition only flags the caret as dirty; it does not request a
            // geometry rebuild. Force one so the caret is redrawn at the new position
            // instead of staying where the previous character was.
            _input.ForceLabelUpdate();

            _lastHighlighted = null;
            _lineCount = -1;
            _pendingTextChange = false;
            RefreshLayout(false);
        }

        private void RaiseTextChanged()
        {
            Action<string> handler = TextChanged;
            if (handler != null)
            {
                handler(Text);
            }
        }

        private void HandleInputChanged(string value)
        {
            if (_suppress)
            {
                return;
            }

            if (!string.IsNullOrEmpty(value) && value.IndexOf('\t') >= 0)
            {
                int caret = _input.caretPosition;
                StringBuilder builder = new StringBuilder(value.Length + 8);
                int newCaret = 0;
                for (int i = 0; i < value.Length; i++)
                {
                    if (value[i] == '\t')
                    {
                        builder.Append("    ");
                        // The caret can still sit on the tab itself when TMP invokes
                        // onValueChanged, so count the tab for i == caret as well. Otherwise
                        // the caret ends up before the four spaces it just inserted.
                        if (i <= caret)
                        {
                            newCaret += 4;
                        }
                    }
                    else
                    {
                        builder.Append(value[i]);
                        if (i < caret)
                        {
                            newCaret++;
                        }
                    }
                }

                ApplyTextAndCaret(builder.ToString(), newCaret);
                RaiseTextChanged();
                return;
            }

            // Do the document-sized work (line splitting, highlighting, TMP layout) once
            // per frame in LateUpdate instead of here. TMP_InputField.Append(string)
            // inserts a paste character by character and calls onValueChanged for every
            // character, so doing the work here made a 1000-line paste quadratic: the
            // whole file was re-highlighted and re-measured a few thousand times.
            _pendingTextChange = true;
        }

        /// <summary>
        /// Applies the text change collected by <see cref="HandleInputChanged"/> (or by an
        /// <see cref="ApplyTextAndCaret"/> that deferred its layout) once per frame.
        /// </summary>
        private void FlushPendingTextChange()
        {
            if (!_pendingTextChange || _input == null)
            {
                return;
            }

            _pendingTextChange = false;
            _lastHighlighted = null;

            string value = _input.text ?? string.Empty;

            // A normal keystroke inside a line does not change the text height, so the
            // layout (margin, rect height, line numbers) can be left alone. Rebuilding the
            // whole TMP mesh on every key is what made long expressions feel laggy.
            RebuildLineStarts(value);
            if (_lineStarts.Count == _lineCount)
            {
                UpdateHighlight(value);
                if (_input.textComponent != null)
                {
                    _horizontalScrollable = GetHorizontalScrollable(_input.textComponent);
                }
            }
            else
            {
                RefreshLayout(false);
            }

            RaiseTextChanged();
        }

        private void UpdateHighlight(string code)
        {
            if (_syntaxLayer == null || code == _lastHighlighted)
            {
                return;
            }

            _lastHighlighted = code;
            _highlightedLines = CSharpHighlighter.HighlightLines(code);
            _syntaxVersion++;
            UpdateVisibleSyntaxLines();
        }

        /// <summary>
        /// Caches the top Y of every TMP line. TMP line heights are not always uniform
        /// (fallback glyphs such as Chinese comments can be taller), so the old
        /// "lineIndex * firstLineHeight" math drifted toward the bottom of the file.
        /// </summary>
        private void RefreshLineMetrics(TMP_Text text)
        {
            TMP_TextInfo info = text == null ? null : text.textInfo;
            int count = info != null && info.lineCount > 0 ? info.lineCount : 1;
            _lineCount = count;

            while (_lineTops.Count < count + 1)
            {
                _lineTops.Add(0f);
            }

            if (_lineTops.Count > count + 1)
            {
                _lineTops.RemoveRange(count + 1, _lineTops.Count - (count + 1));
            }

            float fallback = GetLineHeight(text);
            float y = 0f;
            for (int i = 0; i < count; i++)
            {
                _lineTops[i] = y;
                float height = info != null && i < info.lineCount
                    ? info.lineInfo[i].lineHeight
                    : fallback;
                y += Mathf.Max(1f, height);
            }

            _lineTops[count] = y;
            _lineTopsCount = count;
            _lineTopsVersion = _syntaxVersion;
        }

        private void EnsureLineMetrics(TMP_Text text)
        {
            TMP_TextInfo info = text == null ? null : text.textInfo;
            int count = info != null ? info.lineCount : 0;
            if (_lineTopsCount <= 0 || _lineTopsVersion != _syntaxVersion ||
                (count > 0 && count != _lineTopsCount))
            {
                RefreshLineMetrics(text);
            }
        }

        private int FindLineIndex(float y)
        {
            int low = 0;
            int high = _lineTopsCount - 1;
            int result = 0;
            while (low <= high)
            {
                int middle = (low + high) / 2;
                if (_lineTops[middle] <= y)
                {
                    result = middle;
                    low = middle + 1;
                }
                else
                {
                    high = middle - 1;
                }
            }

            return result;
        }

        private void UpdateVisibleLineNumbers(TMP_Text source)
        {
            if (_lineNumberLayer == null || _input == null || _input.textViewport == null ||
                source == null || _lineTopsCount <= 0)
            {
                return;
            }

            float viewportHeight = _input.textViewport.rect.height;
            if (viewportHeight <= 1f)
            {
                return;
            }

            float marginTop = source.margin.y;
            float scroll = Mathf.Max(0f, source.rectTransform.anchoredPosition.y);
            int first = Mathf.Max(0, FindLineIndex(scroll - marginTop) - 1);
            int last = Mathf.Min(
                _lineTopsCount - 1,
                FindLineIndex(scroll - marginTop + viewportHeight) + 2);

            int used = 0;
            for (int line = first; line <= last; line++)
            {
                TMP_Text label = EnsureLineNumberLabel(used);
                if (label.font != source.font) label.font = source.font;
                if (!Mathf.Approximately(label.fontSize, source.fontSize))
                {
                    label.fontSize = source.fontSize;
                }

                if (!Mathf.Approximately(label.lineSpacing, source.lineSpacing))
                {
                    label.lineSpacing = source.lineSpacing;
                }

                string number = (line + 1).ToString();
                if (label.text != number)
                {
                    label.text = number;
                }

                float top = _lineTops[line];
                float bottom = line + 1 < _lineTops.Count
                    ? _lineTops[line + 1]
                    : top + GetLineHeight(source);
                RectTransform rect = label.rectTransform;
                Vector2 position = new Vector2(0f, -(marginTop + top));
                if (rect.anchoredPosition != position)
                {
                    rect.anchoredPosition = position;
                }

                Vector2 size = new Vector2(GutterWidth - 10f, Mathf.Max(1f, bottom - top));
                if (rect.sizeDelta != size)
                {
                    rect.sizeDelta = size;
                }

                if (!label.gameObject.activeSelf)
                {
                    label.gameObject.SetActive(true);
                }

                used++;
            }

            for (int i = used; i < _lineNumberLabels.Count; i++)
            {
                TMP_Text label = _lineNumberLabels[i];
                if (label != null && label.gameObject.activeSelf)
                {
                    label.gameObject.SetActive(false);
                }
            }
        }

        private static float GetLineHeight(TMP_Text text)
        {
            if (text == null)
            {
                return 20f;
            }

            if (text.textInfo != null && text.textInfo.lineCount > 0)
            {
                return Mathf.Max(1f, text.textInfo.lineInfo[0].lineHeight);
            }

            return Mathf.Max(1f, text.fontSize * 1.2f * (1f + text.lineSpacing));
        }

        private void LateUpdate()
        {
            if (!_initialized)
            {
                return;
            }

            FlushPendingTextChange();

            if (_input != null && _input.textViewport != null)
            {
                float viewportHeight = _input.textViewport.rect.height;
                if (viewportHeight > 1f && Mathf.Abs(viewportHeight - _lastViewportHeight) > 0.5f)
                {
                    _lastViewportHeight = viewportHeight;
                    // Keep the current scroll position when only the viewport height
                    // changed (opening the dialog, resizing); resetting it scrolled the
                    // text away from the line being edited.
                    RefreshLayout(false);
                }
            }

            UpdateHorizontalScrollbar(_input == null ? null : _input.textComponent);
            UpdateVerticalScrollbar(_input == null ? null : _input.textComponent);
            EnsureSyntaxPool();

            EnsureCaretOnTop();
            SyncCaretTransform();
        }

        /// <summary>
        /// Keeps the caret RectTransform glued to the input text RectTransform. TMP normally
        /// does this from its own LateUpdate, but with the scrollbar detached from the input
        /// field that sync can be skipped, leaving the caret one half-text-height away from
        /// the clicked line. Copying the text transform here is idempotent.
        /// </summary>
        private void SyncCaretTransform()
        {
            if (_input == null || _input.textViewport == null || _input.textComponent == null)
            {
                return;
            }

            if (_caretRect == null && _input.textViewport != null)
            {
                _caretRect = _input.textViewport.Find("Caret") as RectTransform;
            }

            RectTransform caretRect = _caretRect;
            if (caretRect == null)
            {
                return;
            }
            RectTransform textRect = _input.textComponent.rectTransform;
            if (caretRect.anchorMin != textRect.anchorMin) caretRect.anchorMin = textRect.anchorMin;
            if (caretRect.anchorMax != textRect.anchorMax) caretRect.anchorMax = textRect.anchorMax;
            if (caretRect.pivot != textRect.pivot) caretRect.pivot = textRect.pivot;
            if (caretRect.localPosition != textRect.localPosition) caretRect.localPosition = textRect.localPosition;
            if (caretRect.anchoredPosition != textRect.anchoredPosition)
            {
                caretRect.anchoredPosition = textRect.anchoredPosition;
            }

            if (caretRect.sizeDelta != textRect.sizeDelta) caretRect.sizeDelta = textRect.sizeDelta;
            if (caretRect.localScale != textRect.localScale) caretRect.localScale = textRect.localScale;
            if (caretRect.localRotation != textRect.localRotation) caretRect.localRotation = textRect.localRotation;
        }

        private void UpdateCaretVisuals()
        {
            if (_input == null || _input.textComponent == null)
            {
                return;
            }

            int caret = _input.caretPosition;
            if (caret != _lastCaret)
            {
                _lastCaret = caret;
                string text = _input.text ?? string.Empty;
                int caretIndex = Mathf.Clamp(caret, 0, text.Length);
                _lastLine = _lineStarts.Count > 0 ? LineIndexAt(caretIndex) : 0;
            }

            TMP_Text source = _input.textComponent;
            EnsureLineMetrics(source);
            int line = Mathf.Clamp(_lastLine, 0, Mathf.Max(0, _lineTopsCount - 1));
            float top = line < _lineTopsCount ? _lineTops[line] : 0f;
            float lineHeight = line + 1 < _lineTops.Count
                ? Mathf.Max(1f, _lineTops[line + 1] - _lineTops[line])
                : GetLineHeight(source);
            float lineTop = source.rectTransform.anchoredPosition.y - source.margin.y - top;

            RectTransform rect = _currentLine.rectTransform;
            Vector2 position = new Vector2(0f, lineTop);
            if (rect.anchoredPosition != position)
            {
                rect.anchoredPosition = position;
            }

            Vector2 size = new Vector2(0f, lineHeight);
            if (rect.sizeDelta != size)
            {
                rect.sizeDelta = size;
            }
        }

        private void SyncLayers()
        {
            if (_input == null || _input.textComponent == null || _syntaxLayer == null ||
                _lineNumberLayer == null)
            {
                return;
            }

            TMP_Text source = _input.textComponent;
            RectTransform sourceRect = source.rectTransform;
            RectTransform syntaxRect = _syntaxLayer;

            EnsureLineMetrics(source);

            if (syntaxRect.anchorMin != sourceRect.anchorMin) syntaxRect.anchorMin = sourceRect.anchorMin;
            if (syntaxRect.anchorMax != sourceRect.anchorMax) syntaxRect.anchorMax = sourceRect.anchorMax;
            if (syntaxRect.pivot != sourceRect.pivot) syntaxRect.pivot = sourceRect.pivot;
            if (syntaxRect.anchoredPosition != sourceRect.anchoredPosition)
            {
                syntaxRect.anchoredPosition = sourceRect.anchoredPosition;
            }

            if (syntaxRect.sizeDelta != sourceRect.sizeDelta) syntaxRect.sizeDelta = sourceRect.sizeDelta;
            if (syntaxRect.localScale != sourceRect.localScale) syntaxRect.localScale = sourceRect.localScale;
            if (syntaxRect.localRotation != sourceRect.localRotation) syntaxRect.localRotation = sourceRect.localRotation;

            if (_syntaxFont != source.font ||
                !Mathf.Approximately(_syntaxFontSize, source.fontSize) ||
                !Mathf.Approximately(_syntaxLineSpacing, source.lineSpacing) ||
                _syntaxMargin != source.margin)
            {
                _syntaxFont = source.font;
                _syntaxFontSize = source.fontSize;
                _syntaxLineSpacing = source.lineSpacing;
                _syntaxMargin = source.margin;
                ApplySyntaxStyle();
                _syntaxAppliedVersion = -1;
            }

            Vector2 lineNumberPosition = new Vector2(0f, sourceRect.anchoredPosition.y);
            if (_lineNumberLayer.anchoredPosition != lineNumberPosition)
            {
                _lineNumberLayer.anchoredPosition = lineNumberPosition;
            }

            UpdateVisibleLineNumbers(source);
            UpdateVisibleSyntaxLines();
        }

        private void ApplySyntaxStyle()
        {
            for (int i = 0; i < _syntaxLines.Count; i++)
            {
                TMP_Text line = _syntaxLines[i];
                if (line == null)
                {
                    continue;
                }

                line.font = _syntaxFont;
                line.fontSize = _syntaxFontSize;
                line.lineSpacing = _syntaxLineSpacing;
            }
        }

        private TMP_Text EnsureSyntaxLine(int index)
        {
            while (_syntaxLines.Count <= index)
            {
                TMP_Text line = UiFactory.CreateText(
                    _syntaxLayer,
                    "Syntax Line " + _syntaxLines.Count,
                    string.Empty,
                    _syntaxFont,
                    _syntaxFontSize,
                    VsCodeTheme.CodeText,
                    TextAlignmentOptions.TopLeft,
                    false);
                line.richText = true;
                line.enableWordWrapping = false;
                line.overflowMode = TextOverflowModes.Overflow;
                line.raycastTarget = false;
                line.lineSpacing = _syntaxLineSpacing;
                line.margin = Vector4.zero;

                RectTransform rect = line.rectTransform;
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(1f, 1f);
                rect.pivot = new Vector2(0.5f, 1f);
                rect.anchoredPosition = new Vector2(0f, 0f);
                rect.sizeDelta = new Vector2(0f, 1f);
                _syntaxLines.Add(line);
            }

            return _syntaxLines[index];
        }

        /// <summary>
        /// Renders only the lines that intersect the viewport (plus a small buffer). This is
        /// the VS Code-style virtualization: the number of live TMP objects is bounded by
        /// the visible line count instead of the file length.
        /// </summary>
        private void UpdateVisibleSyntaxLines()
        {
            if (_input == null || _input.textComponent == null || _syntaxLayer == null ||
                _input.textViewport == null)
            {
                return;
            }

            TMP_Text source = _input.textComponent;
            Rect viewport = _input.textViewport.rect;
            float viewportHeight = viewport.height;
            if (viewportHeight <= 1f)
            {
                return;
            }

            float scroll = source.rectTransform.anchoredPosition.y;
            float marginTop = source.margin.y;

            EnsureLineMetrics(source);

            if (_syntaxAppliedVersion == _syntaxVersion &&
                Mathf.Approximately(_syntaxViewportHeight, viewportHeight) &&
                Mathf.Approximately(_syntaxScrollY, scroll))
            {
                return;
            }

            int totalLines = _lineTopsCount;
            if (totalLines <= 0 && _highlightedLines.Length > 0)
            {
                totalLines = _highlightedLines.Length;
            }

            if (totalLines <= 0)
            {
                HideSyntaxLines(0);
                _syntaxAppliedVersion = _syntaxVersion;
                _syntaxViewportHeight = viewportHeight;
                _syntaxScrollY = scroll;
                return;
            }

            int first = Mathf.Max(0, FindLineIndex(scroll - marginTop) - 1);
            int last = Mathf.Min(
                totalLines - 1,
                FindLineIndex(scroll - marginTop + viewportHeight) + 2);
            first = Mathf.Clamp(first, 0, totalLines - 1);
            last = Mathf.Clamp(last, first, totalLines - 1);

            int firstLineIndex = first;
            int lineCount = last - first + 1;
            for (int i = 0; i < lineCount; i++)
            {
                int sourceLine = firstLineIndex + i;
                TMP_Text line = EnsureSyntaxLine(i);
                string highlightedText = sourceLine < _highlightedLines.Length
                    ? _highlightedLines[sourceLine]
                    : string.Empty;

                if (line.text != highlightedText)
                {
                    line.text = highlightedText;
                }

                RectTransform rect = line.rectTransform;
                float y = -(marginTop + _lineTops[sourceLine]);
                if (!Mathf.Approximately(rect.anchoredPosition.y, y))
                {
                    rect.anchoredPosition = new Vector2(0f, y);
                }

                if (rect.offsetMin.x != source.margin.x || rect.offsetMax.x != -source.margin.z)
                {
                    rect.offsetMin = new Vector2(source.margin.x, rect.offsetMin.y);
                    rect.offsetMax = new Vector2(-source.margin.z, rect.offsetMax.y);
                }

                if (!line.gameObject.activeSelf)
                {
                    line.gameObject.SetActive(true);
                }
            }

            HideSyntaxLines(lineCount);
            _syntaxAppliedVersion = _syntaxVersion;
            _syntaxViewportHeight = viewportHeight;
            _syntaxScrollY = scroll;
            _syntaxFirstLine = firstLineIndex;
            _syntaxLastLine = last;
        }

        private void HideSyntaxLines(int start)
        {
            for (int i = start; i < _syntaxLines.Count; i++)
            {
                TMP_Text line = _syntaxLines[i];
                if (line != null && line.gameObject.activeSelf)
                {
                    line.gameObject.SetActive(false);
                }
            }
        }

        private void EnsureSyntaxPool()
        {
            if (_syntaxLayer == null || _input == null || _input.textComponent == null ||
                _input.textViewport == null)
            {
                return;
            }

            float lineHeight = GetLineHeight(_input.textComponent);
            int needed = Mathf.CeilToInt(_input.textViewport.rect.height / Mathf.Max(1f, lineHeight)) + 4;
            for (int i = _syntaxLines.Count; i < needed; i++)
            {
                EnsureSyntaxLine(i);
            }
        }

        private void EnsureCaretOnTop()
        {
            if (_input == null || _input.textViewport == null)
            {
                return;
            }

            if (_caretRect == null)
            {
                _caretRect = _input.textViewport.Find("Caret") as RectTransform;
            }

            if (_caretRect != null &&
                _caretRect.GetSiblingIndex() != _input.textViewport.childCount - 1)
            {
                _caretRect.SetAsLastSibling();
            }
        }

        /// <summary>
        /// True when the caret rectangle TMP is about to reveal is already at least
        /// partially inside the viewport. TMP_InputField otherwise moves the whole text to
        /// keep the caret fully visible, which made a plain click scroll the clicked line
        /// down to the bottom of the editor.
        /// </summary>
        internal static bool IsCaretRectangleVisible(
            TMP_InputField input,
            Vector2 caretPosition,
            float height)
        {
            if (input == null || input.textViewport == null || input.textComponent == null)
            {
                return false;
            }

            RectTransform textRect = input.textComponent.rectTransform;
            Rect viewportRect = input.textViewport.rect;

            float top = caretPosition.y + textRect.localPosition.y;
            float bottom = top - height;
            float left = caretPosition.x + textRect.localPosition.x;

            bool vertical = top <= viewportRect.yMax + 0.5f && bottom >= viewportRect.yMin - 0.5f;
            bool horizontal = left >= viewportRect.xMin - 0.5f && left <= viewportRect.xMax + 0.5f;
            return vertical && horizontal;
        }
    }

    /// <summary>
    /// Intercepts keys before TMP_InputField processes them. This is required for Tab
    /// completion, Ctrl+Space, Ctrl+S and Ctrl+Enter: once the input field sees those
    /// keys it would insert a tab, a space, an "s" or a newline into the source.
    /// </summary>
    [HarmonyPatch(typeof(TMP_InputField), "KeyPressed")]
    internal static class TmpInputFieldKeyPatch
    {
        private static bool Prefix(TMP_InputField __instance, Event evt)
        {
            if (evt == null || evt.type != EventType.KeyDown)
            {
                return true;
            }

            return !CodeEditorControl.TryHandleKey(__instance, evt);
        }
    }

    [HarmonyPatch(typeof(TMP_InputField), "OnScroll")]
    internal static class TmpInputFieldScrollPatch
    {
        private static bool Prefix(TMP_InputField __instance, PointerEventData eventData)
        {
            if (!CodeEditorControl.IsCodeInput(__instance) || eventData == null)
            {
                return true;
            }

            CodeEditorControl.HandleWheelScroll(__instance, eventData.scrollDelta.y);
            return false;
        }
    }

    /// <summary>
    /// Stops TMP_InputField from moving the text when the caret/selection end is already
    /// visible. Without this, placing the caret with the mouse scrolled the whole editor
    /// so the clicked line ended up at the bottom edge of the viewport.
    /// </summary>
    [HarmonyPatch(typeof(TMP_InputField), "AdjustRectTransformRelativeToViewport")]
    internal static class TmpInputFieldCaretScrollPatch
    {
        /// <summary>
        /// Skips the patch when the game ships a different TMP_InputField without this
        /// method, so a TMP change cannot break the rest of the mod patches.
        /// </summary>
        [HarmonyPrepare]
        private static bool Prepare()
        {
            return AccessTools.Method(
                typeof(TMP_InputField),
                "AdjustRectTransformRelativeToViewport") != null;
        }

        private static bool Prefix(TMP_InputField __instance, Vector2 startPosition, float height)
        {
            if (!CodeEditorControl.IsCodeInput(__instance))
            {
                return true;
            }

            // Placing the caret with the mouse must not scroll the text; the editor owns
            // the scroll position and keeps the caret RectTransform glued to the text.
            if (CodeEditorControl.IsPointerClickFrame())
            {
                return false;
            }

            return !CodeEditorControl.IsCaretRectangleVisible(__instance, startPosition, height);
        }
    }

    /// <summary>
    /// TMP_InputField implements paste with Append(string), which inserts the clipboard one
    /// character at a time: every character rebuilds the whole text string, raises
    /// onValueChanged and refreshes the label, so a 1000-line paste is quadratic work and
    /// freezes the game. For the code editor the clipboard is inserted with one edit.
    /// </summary>
    [HarmonyPatch(typeof(TMP_InputField), "Append", new Type[] { typeof(string) })]
    internal static class TmpInputFieldPastePatch
    {
        /// <summary>
        /// Skips the patch when the shipped TMP has no Append(string) overload, so a TMP
        /// change cannot break the rest of the mod patches.
        /// </summary>
        [HarmonyPrepare]
        private static bool Prepare()
        {
            return AccessTools.Method(
                typeof(TMP_InputField),
                "Append",
                new Type[] { typeof(string) }) != null;
        }

        private static bool Prefix(TMP_InputField __instance, string input)
        {
            if (string.IsNullOrEmpty(input) || input.Length < 2)
            {
                return true;
            }

            return !CodeEditorControl.InsertPastedText(__instance, input);
        }
    }
}
