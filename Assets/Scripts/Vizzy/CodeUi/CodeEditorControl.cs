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
    internal sealed partial class CodeEditorControl : MonoBehaviour
    {
        public const float GutterWidth = 74f;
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

        /// <summary>
        /// Extra key handler for auxiliary TMP inputs owned by the dialog (find/replace).
        /// TMP_InputField.Workaround: TmpInputFieldKeyPatch calls this for inputs that are
        /// not the code editor so Enter/Escape/F3 can be handled before TMP submits them.
        /// </summary>
        public static Func<TMP_InputField, Event, bool> AuxKeyHandler;

        private static CodeEditorControl _activeInstance;
        private static readonly FieldInfo ScrollPositionField = typeof(TMP_InputField).GetField(
            "m_ScrollPosition",
            BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo ForceRectAdjustmentField = typeof(TMP_InputField).GetField(
            "m_forceRectTransformAdjustment",
            BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo LastKeyBackspaceField = typeof(TMP_InputField).GetField(
            "m_isLastKeyBackspace",
            BindingFlags.Instance | BindingFlags.NonPublic);
        private static int _lastScrollFrame = -1;
        private static int _controlStateFrame = -1;
        private static bool _controlShortcutHeld;

        internal static bool IsCodeInput(TMP_InputField input)
        {
            CodeEditorControl active = _activeInstance;
            return active != null && active._input == input;
        }

        /// <summary>
        /// Characters TMP must not insert for the code input: tabs/newlines are managed by
        /// the editor itself, and any character arriving while Ctrl/Command is held is a
        /// shortcut (completion, save, comment toggle, ...), not text. AltGr (Ctrl+Alt) is
        /// left alone so keyboard layouts that need it can still type punctuation.
        /// </summary>
        internal static bool ShouldBlockTmpChar(TMP_InputField input, char c)
        {
            if (!IsCodeInput(input))
            {
                return false;
            }

            if (c == '\t' || c == '\n' || c == '\r' || c == '\u0003')
            {
                return true;
            }

            return IsControlShortcutHeld();
        }

        // Pointer events can still arrive when the legacy input backend is disabled.
        private static bool IsKeyHeld(KeyCode key)
        {
            CodeEditorControl active = _activeInstance;
            if (active == null || active._legacyInputUnavailable)
            {
                return false;
            }

            try
            {
                return UnityEngine.Input.GetKey(key);
            }
            catch (InvalidOperationException)
            {
                active._legacyInputUnavailable = true;
                return false;
            }
        }

        private static bool IsControlShortcutHeld()
        {
            int frame = Time.frameCount;
            if (frame != _controlStateFrame)
            {
                _controlStateFrame = frame;
                bool ctrl = IsKeyHeld(KeyCode.LeftControl) || IsKeyHeld(KeyCode.RightControl) ||
                            IsKeyHeld(KeyCode.LeftCommand) || IsKeyHeld(KeyCode.RightCommand);
                bool alt = IsKeyHeld(KeyCode.LeftAlt) || IsKeyHeld(KeyCode.RightAlt);
                _controlShortcutHeld = ctrl && !alt;
            }

            return _controlShortcutHeld;
        }

        internal static void HandleWheelScroll(TMP_InputField input, Vector2 delta)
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
        private int _scrollCaretPosition = -1;
        private bool _scrollCaretMoved;

        /// <summary>
        /// TMP_InputField keeps one-shot "scroll the caret into view" flags
        /// (m_forceRectTransformAdjustment / m_isLastKeyBackspace). Its
        /// AdjustRectTransformRelativeToViewport method clears them, but our Harmony patch
        /// skips that method when the caret is already visible. If the flags stay set, the
        /// next time the user scrolls the caret out of view TMP sees them, snaps the text
        /// back to the caret and the editor jumps to the first line. Consume the flags
        /// whenever we suppress TMP's adjustment or take over scrolling ourselves.
        /// </summary>
        internal static void ClearTmpCaretAdjustmentFlags(TMP_InputField input)
        {
            if (input == null)
            {
                return;
            }

            try
            {
                if (ForceRectAdjustmentField != null)
                {
                    ForceRectAdjustmentField.SetValue(input, false);
                }

                if (LastKeyBackspaceField != null)
                {
                    LastKeyBackspaceField.SetValue(input, false);
                }
            }
            catch (Exception)
            {
            }
        }

        /// <summary>
        /// True after the user has scrolled and the caret has not moved since. While the
        /// caret is unchanged, TMP's "reveal caret" adjustment must not run: otherwise a
        /// scroll (or the delayed focus/caret render after opening) snaps the text back to
        /// the caret line. As soon as the caret moves (typing, arrows, click, selection),
        /// TMP may reveal it normally.
        /// </summary>
        internal static bool ShouldSuppressTmpCaretAdjustment(TMP_InputField input)
        {
            CodeEditorControl active = _activeInstance;
            return active != null &&
                   active._input == input &&
                   active._scrollCaretPosition >= 0 &&
                   !active._scrollCaretMoved &&
                   active._scrollCaretPosition == input.caretPosition;
        }

        private void Update()
        {
            if (_legacyInputUnavailable)
            {
                return;
            }

            TrackPointerDown();

            if (_input == null || _input.textViewport == null || !_input.isFocused ||
                _legacyInputUnavailable || _lastScrollFrame == Time.frameCount)
            {
                return;
            }

            Vector2 wheel;
            Vector3 mouse;
            try
            {
                wheel = UnityEngine.Input.mouseScrollDelta;
                mouse = UnityEngine.Input.mousePosition;
            }
            catch (Exception)
            {
                _legacyInputUnavailable = true;
                return;
            }

            if (wheel.sqrMagnitude < 0.0001f)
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

        /// <summary>
        /// Called after TMP_InputField.OnPointerDown. Clicking in the empty area to the
        /// right of a line must put the caret at the end of that line, not treat the click
        /// as a double-click on the last character (TMP's fallback selects that character,
        /// so typing replaced it instead of appending).
        /// </summary>
        internal static void HandlePointerDownClick(TMP_InputField input, PointerEventData eventData)
        {
            CodeEditorControl active = _activeInstance;
            if (active == null || active._input != input || input == null || eventData == null)
            {
                return;
            }

            if (eventData.button != PointerEventData.InputButton.Left)
            {
                return;
            }

            if (IsKeyHeld(KeyCode.LeftShift) || IsKeyHeld(KeyCode.RightShift))
            {
                // Shift-click extends a selection; keep TMP's selection behavior.
                return;
            }

            if (!active.HandleCodeClick(eventData)) active.FixLineEndPointerClick(eventData);
        }

        private void FixLineEndPointerClick(PointerEventData eventData)
        {
            if (_input == null || _input.textComponent == null || _input.textViewport == null)
            {
                return;
            }

            TMP_Text text = _input.textComponent;
            TMP_TextInfo info = text.textInfo;
            if (info == null || info.lineCount <= 0 || info.characterCount <= 0)
            {
                return;
            }

            int line = TMP_TextUtilities.FindNearestLine(
                text,
                eventData.position,
                eventData.pressEventCamera);
            if (line < 0 || line >= info.lineCount)
            {
                return;
            }

            TMP_LineInfo lineInfo = info.lineInfo[line];
            int first = Mathf.Clamp(lineInfo.firstCharacterIndex, 0, info.characterCount - 1);
            int last = Mathf.Clamp(lineInfo.lastCharacterIndex, 0, info.characterCount - 1);
            int lastCharacter = -1;
            for (int i = last; i >= first; i--)
            {
                TMP_CharacterInfo candidate = info.characterInfo[i];
                if (candidate.character != '\n' && candidate.character != '\r')
                {
                    lastCharacter = i;
                    break;
                }
            }

            Vector2 localPoint;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    text.rectTransform,
                    eventData.position,
                    eventData.pressEventCamera,
                    out localPoint))
            {
                return;
            }

            int lineEndIndex;
            if (lastCharacter >= 0)
            {
                TMP_CharacterInfo character = info.characterInfo[lastCharacter];
                if (localPoint.x <= character.topRight.x + 1f)
                {
                    // The click is on the text itself (or its left half); leave TMP's
                    // normal caret/word-selection logic untouched.
                    return;
                }

                lineEndIndex = character.index + Mathf.Max(1, character.stringLength);
            }
            else
            {
                // Empty line: clicking anywhere on it places the caret at its start.
                lineEndIndex = lineInfo.firstCharacterIndex >= info.characterCount
                    ? (text.text ?? string.Empty).Length
                    : info.characterInfo[lineInfo.firstCharacterIndex].index;
            }

            lineEndIndex = Mathf.Clamp(lineEndIndex, 0, (text.text ?? string.Empty).Length);
            bool hasSelection = _input.selectionAnchorPosition != _input.selectionFocusPosition;
            if (!hasSelection && _input.caretPosition == lineEndIndex)
            {
                // TMP already placed a collapsed caret at the end of the line; there is
                // nothing to correct.
                return;
            }

            int sourceIndex = _folding.ToSource(lineEndIndex);
            SelectRange(sourceIndex, sourceIndex);
        }

        private void PreserveScrollUntilCaretMoves()
        {
            ClearTmpCaretAdjustmentFlags(_input);
            _scrollCaretPosition = _input.caretPosition;
            _scrollCaretMoved = false;
        }

        private void HandleWheelScroll(Vector2 delta)
        {
            TMP_Text text = _input == null ? null : _input.textComponent;
            if (text == null || _input.textViewport == null)
            {
                return;
            }

            if (IsKeyHeld(KeyCode.LeftShift) || IsKeyHeld(KeyCode.RightShift))
            {
                // Some drivers already translate Shift+wheel into a horizontal delta.
                if (Mathf.Approximately(delta.x, 0f)) delta.x = -delta.y;
                delta.y = 0f;
            }

            float step = GetLineHeight(text) * _scrollLines;
            Vector2 position = text.rectTransform.anchoredPosition;
            if (delta.x != 0f && _horizontalScrollable > 0.5f)
            {
                OnHorizontalScroll((-position.x + delta.x * step) / _horizontalScrollable);
                UpdateHorizontalScrollbar(text);
            }

            if (delta.y == 0f)
            {
                return;
            }

            float scrollable = text.preferredHeight - _input.textViewport.rect.height;
            if (scrollable > 0.5f)
            {
                OnVerticalScrollbarValueChanged((position.y - delta.y * step) / scrollable);
                UpdateVerticalScrollbar(text);
            }
        }

        private void OnVerticalScrollbarValueChanged(float value)
        {
            if (_input == null || _input.textComponent == null || _input.textViewport == null)
            {
                return;
            }

            PreserveScrollUntilCaretMoves();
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
            if (active != null && active._input == input && active.KeyHandler != null)
            {
                return active.KeyHandler(evt) || active.HandleFoldKey(evt);
            }

            Func<TMP_InputField, Event, bool> aux = AuxKeyHandler;
            return aux != null && aux(input, evt);
        }

        /// <summary>
        /// Captures the pre-edit text and selection before TMP inserts a typed character.
        /// TMP has no undo stack, so this snapshot is the "before" state for the history.
        /// </summary>
        internal static void CaptureBeforeTyping(TMP_InputField input)
        {
            CodeEditorControl active = _activeInstance;
            if (active != null && active._input == input)
            {
                active.CaptureBeforeTmpEdit(true);
            }
        }

        /// <summary>
        /// Captures the pre-edit state for keys that TMP handles itself (Backspace,
        /// Delete, Ctrl+X). Called only after our own key handler declined the key.
        /// </summary>
        internal static void CaptureBeforeKey(TMP_InputField input, Event evt)
        {
            CodeEditorControl active = _activeInstance;
            if (active == null || active._input != input || evt == null)
            {
                return;
            }

            if (evt.keyCode == KeyCode.Backspace || evt.keyCode == KeyCode.Delete)
            {
                active.CaptureBeforeTmpEdit(true);
            }
            else if (evt.keyCode == KeyCode.X && (evt.control || evt.command))
            {
                active.CaptureBeforeTmpEdit(false);
            }
        }

        private TMP_InputField _input;
        private RectTransform _syntaxLayer;
        private RectTransform _lineNumberLayer;
        private readonly List<TMP_Text> _lineNumberLabels = new List<TMP_Text>();
        private readonly List<float> _lineTops = new List<float>();
        private int _lineTopsCount = -1;
        private int _lineTopsVersion = -1;
        private Image _currentLine;
        private bool _highlightBrackets;
        private float _scrollLines;
        private Scrollbar _scrollbar;
        private Scrollbar _horizontalScrollbar;
        private Image _scrollbarTrack;
        private readonly List<TMP_Text> _syntaxLines = new List<TMP_Text>();
        private string[] _highlightedLines = new string[0];
        private int _syntaxVersion;
        private int _syntaxAppliedVersion = -1;
        private int _syntaxFirstLine = -1;
        private int _syntaxLastLine = -1;
        private readonly List<TextMatch> _searchMatches = new List<TextMatch>();
        private int _searchCurrentIndex = -1;
        private int _bracketOpen = -1;
        private int _bracketClose = -1;
        private int _bracketCaret = -1;
        private string _bracketText;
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
        private float _lastViewportWidth = -1f;
        private bool _suppress;
        private bool _pendingTextChange;
        private readonly UndoHistory _history = new UndoHistory();
        private UndoSnapshot _lastKnownState;
        private UndoSnapshot? _pendingBeforeSnapshot;
        private bool _pendingTypingLike;
        private bool _applyingHistory;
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

        public bool CanUndo
        {
            get { return _history.CanUndo; }
        }

        public bool CanRedo
        {
            get { return _history.CanRedo; }
        }

        public string Text
        {
            get { return _folding.Source; }
        }

        public int CaretPosition
        {
            get { return _input == null ? 0 : _folding.ToSource(Mathf.Max(0, _input.caretPosition)); }
        }

        public void Initialize(TMP_FontAsset font, float fontSize)
        {
            ModSettings settings = ModSettings.Instance;
            WordWrap = settings?.WordWrap?.Value ?? true;
            _highlightBrackets = settings?.HighlightBrackets?.Value ?? true;
            SetScrollLines(settings?.EditorScrollLines?.Value ?? 3f);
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

            SetCurrentLineHighlight(settings?.HighlightCurrentLine?.Value ?? true);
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
                rect.sizeDelta = new Vector2(GutterWidth - 22f, 1f);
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
            text.enableWordWrapping = WordWrap;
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

            _input.restoreOriginalTextOnEscape = false;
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
            _scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };
            track.gameObject.AddComponent<ScrollbarInputFocus>().Input = _input;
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
            _horizontalScrollbar.navigation = new Navigation { mode = Navigation.Mode.None };
            track.gameObject.AddComponent<ScrollbarInputFocus>().Input = _input;
            _horizontalScrollbar.handleRect = handle;
            _horizontalScrollbar.targetGraphic = handleImage;
            _horizontalScrollbar.direction = Scrollbar.Direction.LeftToRight;
            _horizontalScrollbar.size = 0.3f;
            _horizontalScrollbar.value = 0f;
            _horizontalScrollbar.onValueChanged.AddListener(OnHorizontalScroll);
        }

        private void OnHorizontalScroll(float value)
        {
            if (_input == null || _input.textComponent == null)
            {
                return;
            }

            PreserveScrollUntilCaretMoves();
            TMP_Text text = _input.textComponent;
            Vector2 position = text.rectTransform.anchoredPosition;
            position.x = -_horizontalScrollable * Mathf.Clamp01(value);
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
            if (WordWrap || text == null || _input == null || _input.textViewport == null)
            {
                return 0f;
            }

            // TMP has already laid out the input. Its line ends include proportional
            // glyphs, fallback fonts and trailing spaces. xAdvance is in text-local
            // coordinates and already includes the left margin.
            TMP_TextInfo info = text.textInfo;
            float left = text.rectTransform.rect.xMin;
            float right = left;
            for (int i = 0; i < info.lineCount; i++)
            {
                TMP_LineInfo line = info.lineInfo[i];
                int last = line.lastCharacterIndex;
                if (last >= 0 && last < info.characterCount)
                {
                    right = Mathf.Max(right, Mathf.Max(line.maxAdvance, info.characterInfo[last].xAdvance));
                }
            }

            float contentWidth = right - left + text.margin.z + _input.caretWidth;
            return Mathf.Max(0f, contentWidth - _input.textViewport.rect.width);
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
                _scrollbar.SetValueWithoutNotify(value);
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

            // The longest line can shrink without changing the document's line count.
            Vector2 position = text.rectTransform.anchoredPosition;
            float x = needed ? Mathf.Clamp(position.x, -scrollable, 0f) : 0f;
            if (!Mathf.Approximately(position.x, x))
            {
                position.x = x;
                text.rectTransform.anchoredPosition = position;
                AssignCaretPositioning();
            }

            if (!needed)
            {
                return;
            }

            float viewportWidth = _input.textViewport.rect.width;
            float contentWidth = viewportWidth + scrollable;
            float size = Mathf.Clamp(viewportWidth / contentWidth, 0.15f, 1f);
            _horizontalScrollbar.size = size;
            _horizontalScrollbar.SetValueWithoutNotify(-x / scrollable);
        }

        public void SetText(string value)
        {
            if (_input == null)
            {
                return;
            }

            _suppress = true;
            _folding.Reset(value);
            _input.text = _folding.Display;
            _pendingCaret = -1;
            _scrollCaretPosition = -1;
            ApplyCaret(0);
            _suppress = false;

            _lastHighlighted = null;
            _lineCount = -1;
            _lastCaret = -1;
            _pendingTextChange = false;
            _searchMatches.Clear();
            _displayMatches.Clear();
            _searchCurrentIndex = -1;
            _bracketOpen = -1;
            _bracketClose = -1;
            _bracketCaret = -1;
            _bracketText = null;
            RefreshLayout(true);
            _history.Reset();
            _pendingBeforeSnapshot = null;
            _pendingTypingLike = false;
            _applyingHistory = false;
            _lastKnownState = CaptureSnapshot();
        }

        public struct ViewState
        {
            public int Anchor;
            public int Focus;
            public Vector2 Scroll;
            public int[] Folds;
        }

        public ViewState CaptureView()
        {
            return new ViewState
            {
                Anchor = SelectionAnchor,
                Focus = SelectionFocus,
                Folds = _folding.Capture(),
                Scroll = _input.textComponent.rectTransform.anchoredPosition
            };
        }

        public void RestoreView(ViewState view)
        {
            if (view.Folds != null || _folding.HasFolds)
            {
                _folding.Reset(Text, view.Folds);
                ApplyProjection(view.Anchor, view.Focus);
            }
            SelectRange(view.Anchor, view.Focus);
            TMP_Text text = _input.textComponent;
            float maxY = Mathf.Max(0f, text.preferredHeight - _input.textViewport.rect.height);
            text.rectTransform.anchoredPosition = new Vector2(
                Mathf.Clamp(view.Scroll.x, -_horizontalScrollable, 0f),
                Mathf.Clamp(view.Scroll.y, 0f, maxY));
            PreserveScrollUntilCaretMoves();
            AssignCaretPositioning();
            SyncLayers();
            _lastKnownState = CaptureSnapshot();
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
                _scrollbar.SetValueWithoutNotify(0f);
            }

            _syntaxAppliedVersion = -1;
            _lineTopsVersion = -1;
            _lastCaret = -1;
            EnsureLineMetrics(text);
            EnsureSyntaxPool();
            UpdateHighlight(_input.text);
            _horizontalScrollable = GetHorizontalScrollable(text);
            UpdateHorizontalScrollbar(text);
            SyncLayers();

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

            int anchor = SelectionAnchor;
            int focus = SelectionFocus;
            bool hasSelection = anchor != focus;
            int caret = _pendingCaret >= 0 && Time.frameCount - _pendingCaretFrame <= 2
                ? _pendingCaret
                : CaretPosition;
            _pendingCaret = -1;
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(_input.gameObject);
            }

            _input.ActivateInputField();
            if (hasSelection)
            {
                SelectRange(anchor, focus);
            }
            else
            {
                ApplyCaret(caret);
            }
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

            string text = Text;
            int caret = Mathf.Clamp(CaretPosition, 0, text.Length);
            if (_lineStarts.Count == 0)
            {
                RebuildLineStarts(text);
            }

            int lineIndex = LineIndexAt(caret);
            line = lineIndex + 1;
            column = caret - _lineStarts[lineIndex] + 1;
        }

        public string GetSelectedText()
        {
            if (_input == null)
            {
                return string.Empty;
            }

            string text = Text;
            int anchor = Mathf.Clamp(SelectionAnchor, 0, text.Length);
            int focus = Mathf.Clamp(SelectionFocus, 0, text.Length);
            int start = Mathf.Min(anchor, focus);
            int end = Mathf.Max(anchor, focus);
            return end > start ? text.Substring(start, end - start) : string.Empty;
        }

        public string GetWordAtCaret()
        {
            if (_input == null)
            {
                return string.Empty;
            }

            string text = Text;
            int caret = Mathf.Clamp(CaretPosition, 0, text.Length);
            int start = caret;
            int end = caret;
            while (start > 0 && IsWordChar(text[start - 1]))
            {
                start--;
            }

            while (end < text.Length && IsWordChar(text[end]))
            {
                end++;
            }

            return end > start ? text.Substring(start, end - start) : string.Empty;
        }

        public int GetIndexForLineColumn(int lineNumber, int column)
        {
            if (_input == null)
            {
                return 0;
            }

            FlushPendingTextChange();
            string text = Text;
            if (_lineStarts.Count == 0)
            {
                RebuildLineStarts(text);
            }

            if (_lineStarts.Count == 0)
            {
                return 0;
            }

            int line = Mathf.Clamp(lineNumber - 1, 0, _lineStarts.Count - 1);
            int start = Mathf.Clamp(_lineStarts[line], 0, text.Length);
            int end = line + 1 < _lineStarts.Count
                ? Mathf.Clamp(_lineStarts[line + 1], start, text.Length)
                : text.Length;
            if (end > start && text[end - 1] == '\n')
            {
                end--;
            }

            int offset = Mathf.Max(0, column - 1);
            return Mathf.Clamp(start + offset, start, end);
        }

        /// <summary>
        /// Moves the caret to a character index, scrolls it into view and focuses the
        /// editor. Used by the Problems panel's clickable errors.
        /// </summary>
        public void JumpToPosition(int index)
        {
            RevealRange(index, index);
        }

        /// <summary>
        /// Selects a range (anchor/focus), scrolls it into view and focuses the editor.
        /// </summary>
        public void RevealRange(int anchor, int focus)
        {
            if (_input == null)
            {
                return;
            }

            FlushPendingTextChange();
            string text = Text;
            anchor = Mathf.Clamp(anchor, 0, text.Length);
            focus = Mathf.Clamp(focus, 0, text.Length);
            if (_lineStarts.Count == 0)
            {
                RebuildLineStarts(text);
            }

            int target = Mathf.Min(anchor, focus);
            RevealHidden(target, Mathf.Max(anchor, focus));
            int display = _folding.ToDisplay(target);
            EnsureLineVisible(RowAt(display));
            EnsureCharacterVisible(display);
            _scrollCaretMoved = true;
            ClearTmpCaretAdjustmentFlags(_input);
            SelectRange(anchor, focus);
            Focus();
        }

        /// <summary>
        /// Scrolls a character into view without changing the caret or focusing the editor.
        /// Used by the find bar while its input field keeps keyboard focus.
        /// </summary>
        public void ScrollToIndex(int index)
        {
            if (_input == null)
            {
                return;
            }

            FlushPendingTextChange();
            string text = Text;
            index = Mathf.Clamp(index, 0, text.Length);
            if (_lineStarts.Count == 0)
            {
                RebuildLineStarts(text);
            }

            RevealHidden(index, index);
            int display = _folding.ToDisplay(index);
            EnsureLineVisible(RowAt(display));
            EnsureCharacterVisible(display);
            PreserveScrollUntilCaretMoves();
        }

        /// <summary>
        /// Updates the highlight ranges used by the find bar. Bumps the syntax version so
        /// the visible syntax lines are rebuilt with &lt;mark&gt; spans.
        /// </summary>
        public void SetSearchHighlights(IList<TextMatch> matches, int currentIndex)
        {
            int count = matches == null ? 0 : matches.Count;
            bool same = count == _searchMatches.Count && currentIndex == _searchCurrentIndex;
            if (same)
            {
                for (int i = 0; i < count; i++)
                {
                    if (_searchMatches[i].Start != matches[i].Start ||
                        _searchMatches[i].Length != matches[i].Length)
                    {
                        same = false;
                        break;
                    }
                }
            }

            if (same)
            {
                return;
            }

            _searchMatches.Clear();
            _displayMatches.Clear();
            for (int i = 0; i < count; i++)
            {
                _searchMatches.Add(matches[i]);
            }

            RemapMatches();
            _searchCurrentIndex = count > 0
                ? Mathf.Clamp(currentIndex, 0, count - 1)
                : -1;
            _syntaxVersion++;
            UpdateVisibleSyntaxLines();
        }

        private static bool IsWordChar(char c)
        {
            return char.IsLetterOrDigit(c) || c == '_';
        }

        private void EnsureLineVisible(int line)
        {
            TMP_Text source = _input == null ? null : _input.textComponent;
            if (source == null || _input.textViewport == null)
            {
                return;
            }

            EnsureLineMetrics(source);
            if (_lineTopsCount <= 0)
            {
                return;
            }

            line = Mathf.Clamp(line, 0, _lineTopsCount - 1);
            float viewportHeight = _input.textViewport.rect.height;
            if (viewportHeight <= 1f)
            {
                return;
            }

            float marginTop = source.margin.y;
            float top = marginTop + (line < _lineTops.Count ? _lineTops[line] : 0f);
            float bottom = marginTop + (line + 1 < _lineTops.Count
                ? _lineTops[line + 1]
                : top + GetLineHeight(source));
            float scroll = Mathf.Max(0f, source.rectTransform.anchoredPosition.y);
            float scrollable = Mathf.Max(0f, source.preferredHeight - viewportHeight);
            float target = scroll;
            const float padding = 6f;
            if (top - padding < scroll)
            {
                target = top - padding;
            }
            else if (bottom + padding > scroll + viewportHeight)
            {
                target = bottom + padding - viewportHeight;
            }

            target = Mathf.Clamp(target, 0f, scrollable);
            if (Mathf.Abs(target - scroll) <= 0.5f)
            {
                return;
            }

            Vector2 position = source.rectTransform.anchoredPosition;
            position.y = target;
            source.rectTransform.anchoredPosition = position;
            AssignCaretPositioning();
            if (_scrollbar != null)
            {
                _scrollbar.SetValueWithoutNotify(scrollable > 0.5f ? Mathf.Clamp01(target / scrollable) : 0f);
            }

            if (ScrollPositionField != null)
            {
                try
                {
                    ScrollPositionField.SetValue(
                        _input,
                        scrollable > 0.5f ? Mathf.Clamp01(target / scrollable) : 0f);
                }
                catch (Exception)
                {
                }
            }
        }

        private void EnsureCharacterVisible(int index)
        {
            TMP_Text source = _input == null ? null : _input.textComponent;
            if (WordWrap || source == null || _input.textViewport == null || source.textInfo == null)
            {
                return;
            }

            TMP_TextInfo info = source.textInfo;
            if (info.characterCount <= 0)
            {
                return;
            }

            string text = _input.text ?? string.Empty;
            index = Mathf.Clamp(index, 0, text.Length);
            int charIndex = -1;
            for (int i = 0; i < info.characterCount; i++)
            {
                TMP_CharacterInfo candidate = info.characterInfo[i];
                int length = Mathf.Max(1, candidate.stringLength);
                if (index >= candidate.index && index < candidate.index + length)
                {
                    charIndex = i;
                    break;
                }
            }

            if (charIndex < 0 && index >= text.Length)
            {
                charIndex = info.characterCount - 1;
            }

            if (charIndex < 0)
            {
                return;
            }

            // Spaces, newline characters and TMP's end-of-input marker have no
            // visible quad. Use their caret positions when navigating a long line.
            TMP_CharacterInfo character = info.characterInfo[charIndex];
            RectTransform textRect = source.rectTransform;
            Rect viewportRect = _input.textViewport.rect;
            float left = textRect.localPosition.x + character.origin;
            float right = textRect.localPosition.x + character.xAdvance;
            float leftLimit = viewportRect.xMin + source.margin.x;
            float rightLimit = viewportRect.xMax - source.margin.z - _input.caretWidth;
            float deltaX = 0f;
            if (left < leftLimit || right - left > rightLimit - leftLimit)
            {
                deltaX = leftLimit - left;
            }
            else if (right > rightLimit)
            {
                deltaX = rightLimit - right;
            }

            if (Mathf.Abs(deltaX) <= 0.5f)
            {
                return;
            }

            Vector2 position = textRect.anchoredPosition;
            float newX = Mathf.Clamp(position.x + deltaX, -_horizontalScrollable, 0f);
            if (Mathf.Abs(newX - position.x) <= 0.5f)
            {
                return;
            }

            position.x = newX;
            textRect.anchoredPosition = position;
            AssignCaretPositioning();
            UpdateHorizontalScrollbar(source);
        }

        private void UpdateBracketHighlight()
        {
            if (!_highlightBrackets || _input == null)
            {
                return;
            }

            string code = _input.text ?? string.Empty;
            int caret = Mathf.Clamp(_input.caretPosition, 0, code.Length);
            if (caret == _bracketCaret && ReferenceEquals(_bracketText, code))
            {
                return;
            }

            _bracketCaret = caret;
            _bracketText = code;
            int open;
            int close;
            if (!CodeBracketMatcher.TryFindMatchingPair(code, caret, out open, out close))
            {
                open = -1;
                close = -1;
            }

            if (open == _bracketOpen && close == _bracketClose)
            {
                return;
            }

            _bracketOpen = open;
            _bracketClose = close;
            _syntaxVersion++;
            UpdateVisibleSyntaxLines();
        }

        private void RebuildLineStarts(string code)
        {
            BuildStarts(_lineStarts, code);
            if (_folding.HasFolds) BuildStarts(_displayStarts, _input.text);
            else
            {
                _displayStarts.Clear();
                _displayStarts.AddRange(_lineStarts);
            }
        }

        private static void BuildStarts(List<int> starts, string code)
        {
            starts.Clear();
            starts.Add(0);
            if (string.IsNullOrEmpty(code))
            {
                return;
            }

            for (int i = 0; i < code.Length; i++)
            {
                if (code[i] == '\n')
                {
                    starts.Add(i + 1);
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

            string text = Text;
            int caret = Mathf.Clamp(CaretPosition, 0, text.Length);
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

        private void CaptureBeforeTmpEdit(bool typingLike)
        {
            if (_applyingHistory || _suppress)
            {
                return;
            }

            if (!_pendingBeforeSnapshot.HasValue)
            {
                _pendingBeforeSnapshot = CaptureSnapshot();
                _pendingTypingLike = typingLike;
            }
            else if (!typingLike)
            {
                _pendingTypingLike = false;
            }
        }

        private UndoSnapshot CaptureSnapshot()
        {
            if (_input == null)
            {
                return new UndoSnapshot(string.Empty, 0, 0);
            }

            string text = Text;
            int anchor = Mathf.Clamp(SelectionAnchor, 0, text.Length);
            int focus = Mathf.Clamp(SelectionFocus, 0, text.Length);
            return new UndoSnapshot(text, anchor, focus);
        }

        private UndoSnapshot ConsumeBeforeSnapshot(bool fallbackTypingLike, out bool typingLike)
        {
            if (_pendingBeforeSnapshot.HasValue)
            {
                UndoSnapshot before = _pendingBeforeSnapshot.Value;
                typingLike = _pendingTypingLike;
                _pendingBeforeSnapshot = null;
                _pendingTypingLike = false;
                return before;
            }

            typingLike = fallbackTypingLike;
            return _lastKnownState;
        }

        private void RecordHistory(UndoSnapshot before, bool typingLike)
        {
            if (_applyingHistory)
            {
                return;
            }

            UndoSnapshot after = CaptureSnapshot();
            _history.Record(before, after, typingLike, Time.unscaledTime);
            _lastKnownState = after;
            _pendingBeforeSnapshot = null;
            _pendingTypingLike = false;
        }

        public void Undo()
        {
            ApplyHistoryStep(true);
        }

        public void Redo()
        {
            ApplyHistoryStep(false);
        }

        public UndoHistoryState CaptureUndoState()
        {
            FlushPendingTextChange();
            return _history.CaptureState();
        }

        public void RestoreUndoState(UndoHistoryState state)
        {
            _history.RestoreState(state);
            _pendingBeforeSnapshot = null;
            _pendingTypingLike = false;
            _lastKnownState = CaptureSnapshot();
        }

        private void ApplyHistoryStep(bool undo)
        {
            if (_input == null || _applyingHistory)
            {
                return;
            }

            FlushPendingTextChange();
            UndoSnapshot current = CaptureSnapshot();
            UndoSnapshot target;
            bool changed = undo
                ? _history.TryUndo(current, out target)
                : _history.TryRedo(current, out target);
            if (!changed)
            {
                return;
            }

            _applyingHistory = true;
            try
            {
                _pendingBeforeSnapshot = null;
                _pendingTypingLike = false;
                RestoreSnapshot(target);
            }
            finally
            {
                _applyingHistory = false;
            }

            _lastKnownState = target;
        }

        private void RestoreSnapshot(UndoSnapshot snapshot)
        {
            if (_input == null)
            {
                return;
            }

            string text = snapshot.Text ?? string.Empty;
            int anchor = Mathf.Clamp(snapshot.Anchor, 0, text.Length);
            int focus = Mathf.Clamp(snapshot.Focus, 0, text.Length);
            _suppress = true;
            try
            {
                _folding.SetSource(text);
                _input.text = _folding.Display;
            }
            finally
            {
                _suppress = false;
            }

            _lastHighlighted = null;
            _lineCount = -1;
            _lastCaret = -1;
            _pendingTextChange = false;
            _pendingCaret = -1;
            _searchMatches.Clear();
            _displayMatches.Clear();
            _searchCurrentIndex = -1;
            _bracketOpen = -1;
            _bracketClose = -1;
            _bracketCaret = -1;
            _bracketText = null;
            // The undo itself moved the caret/selection; allow TMP to reveal it again.
            _scrollCaretMoved = true;
            RefreshLayout(false);
            SelectRange(anchor, focus);
            RaiseTextChanged();
        }

        public void ReplaceRange(int start, int end, string insert, bool notifyChange)
        {
            if (_input == null)
            {
                return;
            }

            UndoSnapshot before = _pendingBeforeSnapshot ?? CaptureSnapshot();
            _pendingBeforeSnapshot = null;
            _pendingTypingLike = false;
            string text = Text;
            start = Mathf.Clamp(start, 0, text.Length);
            end = Mathf.Clamp(end, start, text.Length);

            string updated = text.Substring(0, start) + (insert ?? string.Empty) + text.Substring(end);
            ApplyTextAndCaret(updated, start + (insert == null ? 0 : insert.Length));
            RecordHistory(before, false);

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

            int anchor = SelectionAnchor;
            int focus = SelectionFocus;
            int start = Mathf.Min(anchor, focus);
            int end = Mathf.Max(anchor, focus);
            if (start == end)
            {
                start = CaretPosition;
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
            int anchor = SelectionAnchor;
            int focus = SelectionFocus;
            int start = Mathf.Min(anchor, focus);
            int end = Mathf.Max(anchor, focus);
            if (start == end)
            {
                start = CaretPosition;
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

            int position = Mathf.Clamp(index, 0, Text.Length);
            // This call is an explicit move (line number click, auto-pair); it must win
            // over any pending caret remembered by a preceding replace.
            _pendingCaret = -1;
            ApplyCaret(position);
            Focus();
        }

        /// <summary>
        /// Moves the caret/selection without focusing the input. Used after whole-document
        /// replace so the find/replace input keeps keyboard focus.
        /// </summary>
        public void SetCaretSilently(int index)
        {
            if (_input == null)
            {
                return;
            }

            string text = Text;
            index = Mathf.Clamp(index, 0, text.Length);
            ApplyCaret(index);
            _pendingCaret = -1;
            _input.ForceLabelUpdate();
        }

        /// <summary>
        /// Sets both TMP position systems (caret and string positions). Assigning only
        /// caretPosition leaves the input field's string positions stale until the next
        /// canvas rebuild, so a following TMP edit (or a stale dirty flag) can insert at
        /// the old index, splitting the freshly inserted text.
        /// </summary>
        private void ApplyCaret(int position)
        {
            if (_input == null)
            {
                return;
            }

            string text = Text;
            position = _folding.ToDisplay(Mathf.Clamp(position, 0, text.Length));
            _input.caretPosition = position;
            _input.selectionAnchorPosition = position;
            _input.selectionFocusPosition = position;
            _input.stringPosition = position;
            _input.selectionStringAnchorPosition = position;
            _input.selectionStringFocusPosition = position;
        }

        /// <summary>
        /// Selects a range (anchor/focus) and keeps both TMP position systems in sync.
        /// Used by line-comment toggling so the selected lines remain selected.
        /// </summary>
        public void SelectRange(int anchor, int focus)
        {
            if (_input == null)
            {
                return;
            }

            SetSelection(anchor, focus);
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(_input.gameObject);
            }

            _input.ActivateInputField();
        }

        private void SetSelection(int anchor, int focus)
        {
            anchor = _folding.ToDisplay(Mathf.Clamp(anchor, 0, Text.Length));
            focus = _folding.ToDisplay(Mathf.Clamp(focus, 0, Text.Length));
            _pendingCaret = -1;
            _input.caretPosition = focus;
            _input.selectionAnchorPosition = anchor;
            _input.selectionFocusPosition = focus;
            _input.stringPosition = focus;
            _input.selectionStringAnchorPosition = anchor;
            _input.selectionStringFocusPosition = focus;
            _input.ForceLabelUpdate();
        }

        private void ApplyTextAndCaret(string text, int caret)
        {
            _suppress = true;
            _folding.SetSource(text);
            _input.text = _folding.Display;
            ApplyCaret(caret);
            caret = Mathf.Clamp(caret, 0, text.Length);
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

            int editEnd = _folding.EditDisplay(value ?? string.Empty, _pendingBeforeSnapshot);
            UndoSnapshot before = ConsumeBeforeSnapshot(!IsControlShortcutHeld(), out bool typingLike);
            if (_folding.Display != value)
            {
                // Editing a brace can expand a fold during a native TMP edit.
                _input.SetTextWithoutNotify(_folding.Display);
                ApplyCaret(editEnd);
            }
            value = Text;
            if (!string.IsNullOrEmpty(value) && value.IndexOf('\t') >= 0)
            {
                int caret = CaretPosition;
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
                RecordHistory(before, typingLike);
                RaiseTextChanged();
                return;
            }

            // Do the document-sized work (line splitting, highlighting, TMP layout) once
            // per frame in LateUpdate instead of here. TMP_InputField.Append(string)
            // inserts a paste character by character and calls onValueChanged for every
            // character, so doing the work here made a 1000-line paste quadratic: the
            // whole file was re-highlighted and re-measured a few thousand times.
            RecordHistory(before, typingLike);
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
            RebuildLineStarts(Text);
            if (!WordWrap && !_folding.HasFolds && _lineStarts.Count == _lineCount)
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
            RebuildRows(info, count);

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

                int logical = _rowLines[line];
                bool continuation = line != _firstRows[logical];
                int sourceLine = LineIndexAt(_folding.ToSource(_rowStarts[line]));
                string number = continuation ? string.Empty : (sourceLine + 1).ToString();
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

                Vector2 size = new Vector2(GutterWidth - 22f, Mathf.Max(1f, bottom - top));
                if (rect.sizeDelta != size)
                {
                    rect.sizeDelta = size;
                }

                if (!label.gameObject.activeSelf)
                {
                    label.gameObject.SetActive(true);
                }

                UpdateFoldButton(used, continuation ? -1 : sourceLine, rect);
                used++;
            }

            for (int i = used; i < _lineNumberLabels.Count; i++)
            {
                TMP_Text label = _lineNumberLabels[i];
                if (label != null && label.gameObject.activeSelf)
                {
                    label.gameObject.SetActive(false);
                    _foldButtons[i].Icon.gameObject.SetActive(false);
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
                if (_scrollCaretPosition >= 0 && !_scrollCaretMoved &&
                    _input.caretPosition != _scrollCaretPosition)
                {
                    _scrollCaretMoved = true;
                }

                float viewportHeight = _input.textViewport.rect.height;
                float viewportWidth = _input.textViewport.rect.width;
                if (viewportHeight > 1f && viewportWidth > 1f &&
                    (Mathf.Abs(viewportHeight - _lastViewportHeight) > 0.5f ||
                     Mathf.Abs(viewportWidth - _lastViewportWidth) > 0.5f))
                {
                    _lastViewportHeight = viewportHeight;
                    _lastViewportWidth = viewportWidth;
                    // Keep the current scroll position when only the viewport size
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
            UpdateBracketHighlight();

            // A captured "before" snapshot that was never consumed means the key did not
            // actually change the text (for example Backspace at position 0). Drop it so
            // it cannot leak into the next edit, and keep the fallback snapshot current
            // for any text change that arrives through an unpatched path.
            if (_pendingBeforeSnapshot.HasValue)
            {
                _pendingBeforeSnapshot = null;
                _pendingTypingLike = false;
            }

            if (!_pendingTextChange && !_applyingHistory && _input != null)
            {
                _lastKnownState = CaptureSnapshot();
            }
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
            if (_currentLine == null || _input == null || _input.textComponent == null)
            {
                return;
            }

            int caret = _input.caretPosition;
            if (caret != _lastCaret)
            {
                _lastCaret = caret;
                string text = _input.text ?? string.Empty;
                int caretIndex = Mathf.Clamp(caret, 0, text.Length);
                _lastLine = RowAt(caretIndex);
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
                line.enableWordWrapping = WordWrap;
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

            int firstLineIndex = _rowLines[first];
            int lineCount = _rowLines[last] - firstLineIndex + 1;
            string code = _input.text ?? string.Empty;
            bool hasDecorations = _displayMatches.Count > 0 || _bracketOpen >= 0;
            for (int i = 0; i < lineCount; i++)
            {
                int sourceLine = firstLineIndex + i;
                TMP_Text line = EnsureSyntaxLine(i);
                string highlightedText = sourceLine < _highlightedLines.Length
                    ? _highlightedLines[sourceLine]
                    : string.Empty;

                if (hasDecorations && sourceLine < _displayStarts.Count)
                {
                    int lineStart = _displayStarts[sourceLine];
                    int lineEnd = sourceLine + 1 < _displayStarts.Count
                        ? _displayStarts[sourceLine + 1]
                        : code.Length;
                    lineEnd = Mathf.Min(lineEnd, code.Length);
                    if (lineEnd > lineStart && code[lineEnd - 1] == '\n')
                    {
                        lineEnd--;
                    }

                    string plainLine = lineEnd >= lineStart
                        ? code.Substring(lineStart, lineEnd - lineStart)
                        : string.Empty;
                    highlightedText = CodeEditorDecorations.DecorateLine(
                        highlightedText,
                        plainLine,
                        lineStart,
                        _displayMatches,
                        _searchCurrentIndex,
                        _bracketOpen,
                        _bracketClose);
                }

                if (line.text != highlightedText)
                {
                    line.text = highlightedText;
                }

                RectTransform rect = line.rectTransform;
                float y = -(marginTop + _lineTops[_firstRows[sourceLine]]);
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

            // TMP passes the descender (the bottom of the caret) as startPosition.
            float bottom = caretPosition.y + textRect.localPosition.y;
            float top = bottom + height;
            float left = caretPosition.x + textRect.localPosition.x;

            bool vertical = top <= viewportRect.yMax + 0.5f && bottom >= viewportRect.yMin - 0.5f;
            bool horizontal = left >= viewportRect.xMin - 0.5f &&
                              left + input.caretWidth <= viewportRect.xMax + 0.5f;
            return vertical && horizontal;
        }
    }

    /// <summary>
    /// Corrects TMP's click mapping when the user clicks in the empty area after a line.
    /// TMP's double-click fallback otherwise selects the last character of the line, so
    /// typing immediately after clicking replaced that character instead of appending.
    /// </summary>
    [HarmonyPatch(typeof(TMP_InputField), "OnPointerDown")]
    internal static class TmpInputFieldPointerDownPatch
    {
        [HarmonyPrepare]
        private static bool Prepare()
        {
            return AccessTools.Method(typeof(TMP_InputField), "OnPointerDown") != null;
        }

        private static void Postfix(TMP_InputField __instance, PointerEventData eventData)
        {
            CodeEditorControl.HandlePointerDownClick(__instance, eventData);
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

            bool handled = CodeEditorControl.TryHandleKey(__instance, evt);
            if (!handled)
            {
                // TMP will process Backspace/Delete/Ctrl+X itself; remember the text
                // and selection before it mutates the field so the change can be undone.
                CodeEditorControl.CaptureBeforeKey(__instance, evt);
            }

            return !handled;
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

            CodeEditorControl.HandleWheelScroll(__instance, eventData.scrollDelta);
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
                "AdjustRectTransformRelativeToViewport",
                new[] { typeof(Vector2), typeof(float), typeof(bool) }) != null;
        }

        private static bool Prefix(
            TMP_InputField __instance, Vector2 startPosition, float height, ref bool isCharVisible)
        {
            if (!CodeEditorControl.IsCodeInput(__instance))
            {
                return true;
            }

            // Placing the caret with the mouse must not scroll the text; the editor owns
            // the scroll position and keeps the caret RectTransform glued to the text.
            // Whenever TMP's adjustment is skipped, consume its one-shot flags so a later
            // user scroll cannot trigger a deferred snap back to the caret.
            bool skipAdjustment = CodeEditorControl.IsPointerClickFrame() ||
                                  CodeEditorControl.ShouldSuppressTmpCaretAdjustment(__instance) ||
                                  CodeEditorControl.IsCaretRectangleVisible(
                                      __instance,
                                      startPosition,
                                      height);
            if (skipAdjustment)
            {
                CodeEditorControl.ClearTmpCaretAdjustmentFlags(__instance);
                return false;
            }

            // TMP otherwise refuses to scroll right on whitespace, leaving the
            // caret outside the viewport after End or an indentation edit.
            isCharVisible = true;
            return true;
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

    /// <summary>
    /// The code editor inserts indentation, newlines and Tab indentation itself. If a Tab
    /// or Enter key-down reaches TMP anyway (for example a repeated or duplicated event),
    /// TMP would append a literal tab/newline; that used to add trailing spaces after a
    /// completion and a second newline after an auto-indented Enter. Blocking those
    /// characters for the code input keeps TMP out of the editor's text edits.
    /// </summary>
    [HarmonyPatch(typeof(TMP_InputField), "Append", new Type[] { typeof(char) })]
    internal static class TmpInputFieldAppendCharPatch
    {
        [HarmonyPrepare]
        private static bool Prepare()
        {
            return AccessTools.Method(
                typeof(TMP_InputField),
                "Append",
                new Type[] { typeof(char) }) != null;
        }

        private static bool Prefix(TMP_InputField __instance, char input)
        {
            if (CodeEditorControl.ShouldBlockTmpChar(__instance, input))
            {
                return false;
            }

            CodeEditorControl.CaptureBeforeTyping(__instance);
            return true;
        }
    }

    /// <summary>
    /// Second line of defense for the same Tab issue: Insert(char) is where TMP actually
    /// writes the character. Blocking a tab here covers any path that reaches Insert
    /// without going through the patched Append(char) entry point.
    /// </summary>
    [HarmonyPatch(typeof(TMP_InputField), "Insert", new Type[] { typeof(char) })]
    internal static class TmpInputFieldInsertCharPatch
    {
        [HarmonyPrepare]
        private static bool Prepare()
        {
            return AccessTools.Method(
                typeof(TMP_InputField),
                "Insert",
                new Type[] { typeof(char) }) != null;
        }

        private static bool Prefix(TMP_InputField __instance, char c)
        {
            if (CodeEditorControl.ShouldBlockTmpChar(__instance, c))
            {
                return false;
            }

            CodeEditorControl.CaptureBeforeTyping(__instance);
            return true;
        }
    }
}
