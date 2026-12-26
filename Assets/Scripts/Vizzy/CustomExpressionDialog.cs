namespace Assets.Scripts.Vizzy
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Text;
    using System.Text.RegularExpressions;
    using Assets.Scripts.Vizzy.CodeUi;
    using ModApi;
    using ModApi.Craft.Program;
    using ModApi.Craft.Program.Expressions;
    using ModApi.Ui;
    using SFB;
    using TMPro;
    using global::UI.Xml;
    using UnityEngine;
    using UnityEngine.EventSystems;
    using UnityEngine.UI;

    /// <summary>
    /// Full-screen C# expression editor styled after Visual Studio Code: activity bar,
    /// explorer sidebar, editor tabs, breadcrumbs, syntax highlighting, line numbers,
    /// IntelliSense-style completion, a status bar and a problems panel.
    /// </summary>
    public partial class CustomExpressionDialog : MonoBehaviour
    {
        private const string LayoutXml = @"<?xml version='1.0' encoding='utf-8'?>
<XmlLayout xmlns='http://www.w3schools.com'>
  <Include path='Ui/Xml/Styles.xml' />
  <Panel id='panel' class='dialog-background' showAnimation='FadeIn' hideAnimation='FadeOut' animationDuration='0.1'>
    <RectTransform id='window' anchorMin='0.03 0.03' anchorMax='0.97 0.97' />
    <TextMeshPro id='font-probe' active='false' text='' font='{Ui.PrimaryFontPath}' fontSize='16' raycastTarget='false' />
  </Panel>
</XmlLayout>";

        private const float TitleBarHeight = 40f;
        private const float ActivityBarWidth = 46f;
        private const float SidebarWidth = 280f;
        private const float TabBarHeight = 36f;
        private const float BreadcrumbHeight = 24f;
        private const float StatusBarHeight = 26f;
        private const float ProblemsHeight = 180f;
        private const float ProblemRowHeight = 24f;
        private const float DefaultCodeFontSize = 24f;
        private const int MaxSuggestions = 8;
        private const int QuickOpenVisibleRows = 12;
        private const float SearchScrollbarWidth = 11f;

        private static readonly Regex Identifier = new Regex("^[A-Za-z_][A-Za-z0-9_]*$");

        private static readonly Color Transparent = new Color(0f, 0f, 0f, 0f);

        private XmlElement _panel;
        private RectTransform _window;
        private RectTransform _body;
        private RectTransform _activityBar;
        private RectTransform _sidebar;
        private RectTransform _editorGroup;
        private RectTransform _codeHost;
        private RectTransform _problemsPanel;
        private RectTransform _suggestionPanel;
        private RectTransform _tabBar;
        private RectTransform _breadcrumbBar;
        private RectTransform _statusBar;

        private TMP_InputField _nameInput;
        private TMP_InputField _classInput;
        private TMP_InputField _methodInput;
        private TMP_InputField _searchInput;
        private TMP_InputField _searchReplaceInput;
        private Button _searchCurrentButton;
        private Button _searchAllButton;
        private Button _searchMatchCaseButton;
        private Button _searchWholeWordButton;
        private Button _searchReplaceAllButton;
        private CodeEditorControl _editor;

        private ClassRow _activeRow;
        private TextMeshProUGUI _breadcrumbText;
        private TextMeshProUGUI _compileStatusText;
        private string _compileStatusLabel = L.T("未编译", "Not compiled");
        private Color _compileStatusColor = VsCodeTheme.StatusMuted;
        private string _transientStatus;
        private float _transientStatusUntil;
        private TextMeshProUGUI _liveCheckText;
        private Button _autoCompileButton;
        private bool _autoCompile;
        private float _autoCompileDelay;
        private float _draftBackupInterval;
        private bool _autoSuggestions;
        private bool _autoIndent;
        private bool _autoPair;
        private bool _liveCheckDirty;
        private bool _autoCompileDirty;
        private float _liveCheckAt;
        private float _autoCompileAt;
        private string _liveCheckMessage = L.T("实时检查：正常", "Live check OK");
        private Color _liveCheckColor = VsCodeTheme.StatusMuted;
        private TextMeshProUGUI _lineColumnText;
        private TextMeshProUGUI _problemsTitle;
        private RectTransform _problemsList;
        private TextMeshProUGUI _problemBadgeText;
        private TextMeshProUGUI _searchSummary;
        private RectTransform _searchResultsContent;
        private TextMeshProUGUI _suggestionsTitle;
        private TMP_InputField _findInput;
        private TMP_InputField _replaceInput;
        private TextMeshProUGUI _findCountText;
        private RectTransform _findPanel;
        private RectTransform _findReplaceRow;
        private Button _findPrevButton;
        private Button _findNextButton;
        private Button _findCloseButton;
        private Button _findReplaceArrowButton;
        private Button _matchCaseButton;
        private Button _wholeWordButton;
        private Button _replaceButton;
        private Button _replaceAllButton;
        private Func<TMP_InputField, Event, bool> _auxKeyHandler;
        private RectTransform _quickOpenOverlay;
        private RectTransform _quickOpenPanel;
        private TMP_InputField _quickOpenInput;
        private Scrollbar _quickOpenScrollbar;
        private TextMeshProUGUI _quickOpenTitle;
        private TextMeshProUGUI _quickOpenHint;
        private TextMeshProUGUI _templatePreview;
        private Image _problemBadge;
        private Image _compileStatusIcon;

        private Button _compileButton;
        private Button _cancelButton;
        private Button _saveButton;
        private Button _undoButton;
        private Button _redoButton;
        private Button _findButton;
        private ModApi.Ui.MessageDialogScript _confirmDialog;

        private readonly Dictionary<string, GameObject> _sidebarViews = new Dictionary<string, GameObject>();
        private readonly List<ActivityItem> _activityItems = new List<ActivityItem>();
        private readonly List<ExplorerSection> _explorerSections = new List<ExplorerSection>();
        private readonly List<SnippetGroupNode> _snippetGroupRoots = new List<SnippetGroupNode>();
        private readonly List<GameObject> _searchResultRows = new List<GameObject>();
        private readonly List<Button> _suggestionRows = new List<Button>();
        private readonly List<VzSnippet> _suggestions = new List<VzSnippet>();
        private readonly List<TextMatch> _findMatches = new List<TextMatch>();
        private readonly List<GameObject> _problemRows = new List<GameObject>();
        private readonly List<OutlineEntry> _outlineEntries = new List<OutlineEntry>();
        private readonly List<OutlineRowNode> _outlineRowNodes = new List<OutlineRowNode>();
        private readonly List<QuickOpenRow> _quickOpenRows = new List<QuickOpenRow>();
        private readonly List<QuickOpenItem> _quickOpenItems = new List<QuickOpenItem>();
        private readonly List<QuickOpenItem> _quickOpenFiltered = new List<QuickOpenItem>();
        private readonly Dictionary<VZCodeCSharpExpression, ExpressionDraft> _drafts =
            new Dictionary<VZCodeCSharpExpression, ExpressionDraft>();
        private readonly Dictionary<VZCodeCSharpExpression, UndoHistoryState> _undoStates =
            new Dictionary<VZCodeCSharpExpression, UndoHistoryState>();
        private readonly List<ClassRow> _classRows = new List<ClassRow>();

        private RectTransform _explorerView;
        private ExplorerSection _snippetSection;
        private RectTransform _outlineContent;
        private ExplorerSection _outlineSection;
        private RectTransform _classActionsRow;
        private RectTransform _folderRow;
        private RectTransform _explorerDivider;
        private RectTransform _fileRow;
        private Image _folderChevron;
        private bool _folderExpanded = true;
        private ActivityItem _filesActivity;
        private ActivityItem _searchActivity;

        private Canvas _canvas;
        private Camera _uiCamera;

        private Action<string, string, string, string> _onApply;
        private Action<VZCodeCSharpExpression, string, string, string, string> _onApplyDefinition;
        private Func<string, string, string, string, VZCodeCSharpExpression> _onCreateDefinition;
        private Func<VZCodeCSharpExpression, string> _onDeleteDefinition;
        private VZCodeCSharpExpression _expression;
        private FlightProgram _program;

        private const float ClassRowHeight = 28f;
        private const float ClassActionsHeight = 58f;

        private sealed class ExpressionDraft
        {
            public VZCodeCSharpExpression Definition;
            public string Name;
            public string ClassName;
            public string MethodName;
            public string Code;
        }

        private sealed class ClassRow
        {
            public VZCodeCSharpExpression Definition;
            public RectTransform Root;
            public HoverTint Hover;
            public FileTab Tab;
            public TextMeshProUGUI Label;
            public TextMeshProUGUI DirtyDot;
        }

        private sealed class OutlineRowNode
        {
            public RectTransform Root;
            public TextMeshProUGUI Label;
        }

        private enum QuickOpenMode
        {
            QuickOpen,
            Commands,
            Symbols,
            Definitions,
            Templates
        }

        private sealed class QuickOpenItem
        {
            public string Title;
            public string Detail;
            // Rebuilt from the selected template each time the picker opens.
            [NonSerialized] public string Preview;
            public Action Action;
            public bool IsCommand;
        }

        private sealed class QuickOpenRow
        {
            public RectTransform Root;
            public Image Background;
            public HoverTint Hover;
            public Button Button;
            public TextMeshProUGUI Title;
            public TextMeshProUGUI Detail;
        }

        private bool _initialized;
        private bool _initializeRequested;
        private bool _suppressFieldEvents;
        private bool _dirty;
        private bool _findVisible;
        private bool _findReplaceVisible;
        private bool _findMatchCase;
        private bool _findWholeWord;
        private bool _searchAllClasses;
        private bool _searchMatchCase;
        private bool _searchWholeWord;
        private bool _searchDirty;
        private float _searchAt;
        private bool _draftsFileDirty;
        private float _lastDraftAutosaveTime;
        private bool _closedNormally;
        private string _draftScope;
        private bool _suppressFindRefresh;
        private int _findCurrentIndex = -1;
        private bool _navigationCaptured;
        private bool _navigationWasEnabled;
        private int _focusCountdown;
        private string _lastSuggestionToken;
        private string _lastCompiledCode;
        private string _lastCompileError;
        private string _loadedName;
        private string _loadedClass;
        private string _loadedMethod;
        private string _loadedCode;
        private string _lastCompiledClass;
        private int _suggestionIndex;
        private int _suggestionStart;
        private int _suggestionEnd;
        private string _suppressedSuggestionToken;
        private int _suppressedSuggestionCaret = -1;
        private int _lastCompletionFrame = -1;
        private int _lastEnterFrame = -1;
        private bool _outlineDirty;
        private int _outlineCurrentIndex = -1;
        private bool _quickOpenVisible;
        private QuickOpenMode _quickOpenMode;
        private int _quickOpenIndex;
        private int _quickOpenOffset;
        private float _quickOpenWheelRemainder;
        private string _cachedOtherCSharpSource;
        private bool _otherCSharpSourceBuilt;
        private float _findPanelWidth;
        private float _findPanelFindHeight;
        private float _findPanelReplaceHeight;

        /// <summary>
        /// Opens the editor for a new definition (<paramref name="expression"/> null) or an
        /// existing definition. <paramref name="onApplyDefinition"/>, when supplied, applies
        /// an arbitrary definition of the program so the editor can switch classes and save
        /// all pending drafts together.
        /// </summary>
        public static void Show(
            VZCodeCSharpExpression expression,
            Action<string, string, string, string> onApply,
            Transform parent,
            FlightProgram program = null,
            Action<VZCodeCSharpExpression, string, string, string, string> onApplyDefinition = null,
            Func<string, string, string, string, VZCodeCSharpExpression> onCreateDefinition = null,
            Func<VZCodeCSharpExpression, string> onDeleteDefinition = null)
        {
            try
            {
                CustomExpressionDialog dialog =
                    Game.Instance.UserInterface.BuildUserInterfaceFromXml<CustomExpressionDialog>(
                        LayoutXml,
                        "vizzy-vscode-expression-dialog",
                        (d, c) => d.OnLayoutRebuilt((XmlLayout)c.XmlLayout),
                        parent);

                if (dialog != null)
                {
                    dialog.Initialize(
                        expression,
                        onApply,
                        program,
                        onApplyDefinition,
                        onCreateDefinition,
                        onDeleteDefinition);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("[VZCode] Failed to open the C# expression editor: " + ex);
            }
        }

        private void Initialize(
            VZCodeCSharpExpression expression,
            Action<string, string, string, string> onApply,
            FlightProgram program,
            Action<VZCodeCSharpExpression, string, string, string, string> onApplyDefinition,
            Func<string, string, string, string, VZCodeCSharpExpression> onCreateDefinition,
            Func<VZCodeCSharpExpression, string> onDeleteDefinition)
        {
            _expression = expression;
            _onApply = onApply;
            _onApplyDefinition = onApplyDefinition;
            _onCreateDefinition = onCreateDefinition;
            _onDeleteDefinition = onDeleteDefinition;
            _program = program;
            _cachedOtherCSharpSource = null;
            _otherCSharpSourceBuilt = false;
            _initializeRequested = true;
            _draftScope = DraftOwner.GetScope(program);

            if (_initialized) LoadInitialDrafts();
        }

        private void OnLayoutRebuilt(XmlLayout layout)
        {
            if (_initialized || layout == null)
            {
                return;
            }

            _panel = layout.GetElementById("panel");
            XmlElement windowElement = layout.GetElementById("window");
            _window = windowElement == null ? null : windowElement.rectTransform;
            if (_panel == null || _window == null)
            {
                Debug.LogError("[VZCode] The VS Code editor layout could not find its root elements.");
                return;
            }

            _canvas = GetComponentInParent<Canvas>();
            _uiCamera = _canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? _canvas.worldCamera
                : null;

            TMP_Text fontProbe = layout.GetElementById<TMP_Text>("font-probe");
            if (fontProbe != null && fontProbe.font != null)
            {
                VsCodeTheme.SetGameFont(fontProbe.font);
            }

            _windowFrame = _window;
            _window = UiFactory.CreateRect("Workbench", _windowFrame);
            SizeWorkbench();
            BuildWindow();
            RefreshWorkbenchLayout();
            _initialized = true;

            if (_initializeRequested) LoadInitialDrafts();
        }

        // XML layout can finish either before or after Initialize.
        private void LoadInitialDrafts()
        {
            EnsureDataDirectories();
            _drafts.Clear();
            int restored = RestoreDraftsFromDisk();
            ApplyInitialValues(false);
            if (restored > 0)
            {
                MarkDraftsDirty();
                ShowTransientStatus(L.T("已恢复 ", "Restored drafts for ") + restored + L.T(" 个类的草稿。", restored == 1 ? " file." : " files."), VsCodeTheme.StatusWarning, 4.5f);
            }
        }

        private void ApplyInitialValues(bool clearDrafts = true)
        {
            if (clearDrafts)
            {
                _drafts.Clear();
            }

            LoadExpressionState(_expression, true, 4, false);
        }

        /// <summary>
        /// Loads one definition (or its pending draft) into the editor fields. Used both for
        /// the initial load and when switching classes without closing the dialog.
        /// </summary>
        private void LoadExpressionState(
            VZCodeCSharpExpression definition,
            bool showPanel,
            int focusCountdown,
            bool preserveProblems)
        {
            if (_quickOpenVisible)
            {
                _quickOpenVisible = false;
                if (_quickOpenOverlay != null)
                {
                    _quickOpenOverlay.gameObject.SetActive(false);
                }
            }

            _expression = definition;
            _otherCSharpSourceBuilt = false;
            _cachedOtherCSharpSource = null;
            _searchDirty = true;
            ExpressionDraft draft = null;
            if (definition != null)
            {
                _drafts.TryGetValue(definition, out draft);
            }

            string defaultName = VizzyBlockRegistration.CSharpExpressionDefaultName;
            string name = definition == null || string.IsNullOrEmpty(definition.Name) ? defaultName : definition.Name;
            string className = definition == null || string.IsNullOrEmpty(definition.ClassName)
                ? "MyExpression" : definition.ClassName;
            string methodName = definition == null ? "Evaluate" : (definition.MethodName ?? string.Empty);
            string code = definition == null || string.IsNullOrWhiteSpace(definition.Code)
                ? BuildDefaultCode(className, methodName) : definition.Code;

            // A draft is the working copy, not the saved baseline. Undoing a change
            // after switching back to this file must clear the unsaved indicator.
            _loadedName = name;
            _loadedClass = className;
            _loadedMethod = methodName;
            _loadedCode = code;
            if (draft != null)
            {
                name = draft.Name ?? string.Empty;
                className = draft.ClassName ?? string.Empty;
                methodName = draft.MethodName ?? string.Empty;
                code = draft.Code ?? string.Empty;
                _drafts.Remove(definition);
            }

            if (_findPanel != null)
            {
                _findPanel.gameObject.SetActive(false);
                _findReplaceRow.gameObject.SetActive(false);
            }

            _findVisible = false;
            _findReplaceVisible = false;
            _findMatches.Clear();
            _findCurrentIndex = -1;
            if (_findInput != null)
            {
                _findInput.text = string.Empty;
                _replaceInput.text = string.Empty;
            }

            _suppressFieldEvents = true;
            _nameInput.text = name;
            _classInput.text = className;
            _methodInput.text = methodName;
            _editor.SetText(code);
            _suppressFieldEvents = false;
            _statusCaret = -1;
            ScheduleLiveChecks(0.05f);

            UndoHistoryState storedUndo;
            if (definition != null && _undoStates.TryGetValue(definition, out storedUndo))
            {
                _editor.RestoreUndoState(storedUndo);
            }

            CodeEditorControl.ViewState view;
            if (definition != null && _views.TryGetValue(definition, out view))
            {
                _editor.RestoreView(view);
            }

            RefreshOutlineFromCode();
            _dirty = HasChangedFromSaved();
            UpdateUndoRedoButtons();
            RebuildClassRows();
            UpdateFileLabels();
            HideSuggestions();
            SuppressNavigation();

            if (!preserveProblems)
            {
                _lastCompiledCode = null;
                _lastCompileError = null;
                _lastCompiledClass = null;
                UpdateCompileStatus(L.T("未编译", "Not compiled"), VsCodeTheme.StatusMuted);
                HideProblems();
            }
            else if (_problemRows.Count > 0)
            {
                RefreshProblemColors();
            }

            if (showPanel && _panel != null)
            {
                _panel.Show();
            }

            _focusCountdown = focusCountdown;
        }

        /// <summary>
        /// Builds the VS Code chrome. Everything below the XML root is constructed in
        /// code so the layout can be pixel-accurate and flat.
        /// </summary>
        private void BuildWindow()
        {
            ModSettings settings = ModSettings.Instance;
            _autoCompile = (settings?.AutoCompile?.Value ?? true) && !CSharpExpressionCompiler.AutoCompilePaused;
            ReadEditingPreferences(settings);

            Image background = _window.gameObject.GetComponent<Image>();
            if (background == null)
            {
                background = _window.gameObject.AddComponent<Image>();
            }

            background.color = VsCodeTheme.EditorBackground;
            background.sprite = null;
            background.raycastTarget = true;

            UiFactory.FontScale = Mathf.Clamp(
                GetEditorFontSize() / 18f,
                0.8f,
                1.5f);

            BuildTitleBar();
            _body = UiFactory.CreateRect("Body", _window);
            _body.anchorMin = Vector2.zero;
            _body.anchorMax = Vector2.one;
            _body.offsetMin = new Vector2(0f, StatusBarHeight);
            _body.offsetMax = new Vector2(0f, -TitleBarHeight);

            BuildActivityBar();
            BuildSidebar();
            BuildEditorGroup();
            BuildActivityHint();
            BuildReferenceOverlay();
            BuildQuickOpenPanel();
            ShowEditorView();
            HideSuggestions();

            if (_suggestionPanel != null)
            {
                _suggestionPanel.gameObject.SetActive(false);
            }
        }

        private void BuildTitleBar()
        {
            RectTransform titleBar = UiFactory.CreateRect("Title Bar", _window);
            titleBar.anchorMin = new Vector2(0f, 1f);
            titleBar.anchorMax = new Vector2(1f, 1f);
            titleBar.pivot = new Vector2(0.5f, 1f);
            titleBar.offsetMin = new Vector2(0f, -TitleBarHeight);
            titleBar.offsetMax = Vector2.zero;

            Image background = titleBar.gameObject.AddComponent<Image>();
            background.color = VsCodeTheme.TitleBarBackground;
            background.sprite = null;
            background.raycastTarget = true;

            Image logo = UiFactory.CreateImage(titleBar, "Logo", VsCodeTheme.Accent);
            logo.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            logo.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            logo.rectTransform.pivot = new Vector2(0f, 0.5f);
            logo.rectTransform.anchoredPosition = new Vector2(14f, 0f);
            logo.rectTransform.sizeDelta = new Vector2(15f, 15f);

            TextMeshProUGUI logoText = UiFactory.CreateText(
                logo.rectTransform,
                "Logo Text",
                "C#",
                VsCodeTheme.UiFont,
                8f,
                VsCodeTheme.TextBright,
                TextAlignmentOptions.Center);
            logoText.rectTransform.anchorMin = Vector2.zero;
            logoText.rectTransform.anchorMax = Vector2.one;
            logoText.rectTransform.offsetMin = Vector2.zero;
            logoText.rectTransform.offsetMax = Vector2.zero;

            TextMeshProUGUI title = UiFactory.CreateText(
                titleBar,
                "Title",
                L.T("Vizzy 代码", "Vizzy Code"),
                VsCodeTheme.UiFont,
                12f,
                VsCodeTheme.TextPrimary,
                TextAlignmentOptions.Left);
            PlaceLeft(title.rectTransform, 38f, 0f, 140f, TitleBarHeight);

            title.fontStyle = FontStyles.Bold;
            title.fontSize = 15f;
            AddLanguageButton(titleBar);
            _commandCenter = UiFactory.CreateButton(
                titleBar, "Quick Open", L.T("搜索文件、方法和命令     Ctrl+P", "Find files, methods and commands     Ctrl+P"), VsCodeTheme.UiFont,
                10.5f, VsCodeTheme.InputBackground, VsCodeTheme.StrongBorder,
                VsCodeTheme.TextDim, () => OpenQuickOpen(QuickOpenMode.QuickOpen));
            TextMeshProUGUI commandLabel = _commandCenter.GetComponentInChildren<TextMeshProUGUI>(true);
            commandLabel.overflowMode = TextOverflowModes.Ellipsis;
            Image magnifier = UiFactory.CreateImage(_commandCenter.transform, "Search", VsCodeTheme.TextDim);
            magnifier.sprite = VsCodeIcons.Get(VsCodeIcon.Search);
            PlaceLeft(magnifier.rectTransform, 7f, 0f, 18f, 18f);
            commandLabel.rectTransform.offsetMin = new Vector2(28f, 0f);
            commandLabel.rectTransform.offsetMax = new Vector2(-28f, 0f);
            AddInputBorder(_commandCenter.gameObject);

            _compileButton = CreateTitleButton(
                titleBar,
                "Compile Button",
                L.T("编译", "Compile"),
                L.T("编译", "Compile"),
                VsCodeTheme.StrongBorder,
                VsCodeTheme.Scale(VsCodeTheme.StrongBorder, 1.25f),
                176f,
                92f,
                Compile);
            _cancelButton = CreateTitleButton(
                titleBar,
                "Cancel Button",
                L.T("取消", "Cancel"),
                L.T("取消", "Cancel"),
                Transparent,
                VsCodeTheme.HoverBackground,
                96f,
                72f,
                RequestClose);
            _saveButton = CreateTitleButton(
                titleBar,
                "Save Button",
                L.T("保存", "Save"),
                L.T("保存", "Save"),
                VsCodeTheme.Accent,
                VsCodeTheme.AccentHover,
                12f,
                76f,
                Save);
            _redoButton = CreateTitleButton(
                titleBar,
                "Redo Button",
                L.T("重做", "Redo"),
                L.T("重做", "Redo"),
                Transparent,
                VsCodeTheme.HoverBackground,
                276f,
                64f,
                RedoCode);
            _undoButton = CreateTitleButton(
                titleBar,
                "Undo Button",
                L.T("撤销", "Undo"),
                L.T("撤销", "Undo"),
                Transparent,
                VsCodeTheme.HoverBackground,
                348f,
                64f,
                UndoCode);
            _findButton = CreateTitleButton(
                titleBar,
                "Find Button",
                L.T("查找", "Find"),
                L.T("查找", "Find"),
                Transparent,
                VsCodeTheme.HoverBackground,
                420f,
                64f,
                OpenFindFromButton);
        }

        private Button CreateTitleButton(
            Transform parent,
            string name,
            string id,
            string label,
            Color background,
            Color hover,
            float right,
            float width,
            Action action)
        {
            Button button = UiFactory.CreateButton(
                parent,
                name,
                label,
                VsCodeTheme.UiFont,
                11.5f,
                background,
                hover,
                VsCodeTheme.TextBright,
                action);
            RectTransform rect = button.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(1f, 0.5f);
            rect.anchorMax = new Vector2(1f, 0.5f);
            rect.pivot = new Vector2(1f, 0.5f);
            rect.anchoredPosition = new Vector2(-right, 0f);
            rect.sizeDelta = new Vector2(width, 26f);
            return button;
        }

        private void BuildActivityBar()
        {
            _activityBar = UiFactory.CreateRect("Activity Bar", _body);
            _activityBar.anchorMin = new Vector2(0f, 0f);
            _activityBar.anchorMax = new Vector2(0f, 1f);
            _activityBar.pivot = new Vector2(0f, 0.5f);
            _activityBar.offsetMin = Vector2.zero;
            _activityBar.offsetMax = new Vector2(ActivityBarWidth, 0f);

            Image background = _activityBar.gameObject.AddComponent<Image>();
            background.color = VsCodeTheme.ActivityBarBackground;
            background.sprite = null;
            background.raycastTarget = true;

            _filesActivity = AddActivityItem(L.T("资源管理器", "Explorer"), VsCodeIcon.Files, "EXPLORER", ShowEditorView, 0);
            _searchActivity = AddActivityItem(L.T("搜索", "Search"), VsCodeIcon.Search, "SEARCH", ShowSearchView, 1);
            _settingsActivity = AddActivityItem(L.T("设置", "Settings"), VsCodeIcon.Gear, null, () => ShowReference(ReferencePage.Settings), 2);
            _tutorialActivity = AddActivityItem(L.T("教程", "Tutorial"), VsCodeIcon.Book, null, () => ShowReference(ReferencePage.Tutorial), 3);
            _shortcutsActivity = AddActivityItem(L.T("快捷键", "Shortcuts"), VsCodeIcon.Keyboard, null, () => ShowReference(ReferencePage.Shortcuts), 4);
            SelectActivity(_filesActivity);
        }

        private void ShowEditorView()
        {
            _referenceOverlay.gameObject.SetActive(false);

            EnsureSidebarVisible();
            SetSidebarView("EXPLORER");
            SelectActivity(_filesActivity);
            _focusCountdown = 1;
        }

        private void ShowSearchView()
        {
            _referenceOverlay.gameObject.SetActive(false);

            _focusCountdown = 0;
            EnsureSidebarVisible();
            SetSidebarView("SEARCH");
            SelectActivity(_searchActivity);
            RefreshSearchResultsNow();
            if (_searchInput != null)
            {
                _searchInput.ActivateInputField();
            }
        }

        private void EnsureSidebarVisible()
        {
            if (!_sidebar.gameObject.activeSelf)
            {
                SetSidebarVisible(true);
            }
        }

        private ActivityItem AddActivityItem(
            string name,
            VsCodeIcon icon,
            string view,
            Action action,
            int index)
        {
            RectTransform root = UiFactory.CreateRect(name, _activityBar);
            root.anchorMin = new Vector2(0f, 1f);
            root.anchorMax = new Vector2(0f, 1f);
            root.pivot = new Vector2(0f, 1f);
            root.anchoredPosition = new Vector2(3f, -(8f + Mathf.Max(0, index) * 44f));
            root.sizeDelta = new Vector2(40f, 38f);

            Image background = root.gameObject.AddComponent<Image>();
            background.color = Transparent;
            background.sprite = null;
            background.raycastTarget = true;

            Button button = root.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };

            HoverTint hover = root.gameObject.AddComponent<HoverTint>();
            hover.Target = background;
            hover.NormalColor = Transparent;
            hover.HoverColor = VsCodeTheme.HoverBackground;

            Image indicator = UiFactory.CreateImage(root, "Indicator", VsCodeTheme.Accent);
            indicator.rectTransform.anchorMin = new Vector2(0f, 0f);
            indicator.rectTransform.anchorMax = new Vector2(0f, 1f);
            indicator.rectTransform.pivot = new Vector2(0f, 0.5f);
            indicator.rectTransform.anchoredPosition = new Vector2(-3f, 0f);
            indicator.rectTransform.sizeDelta = new Vector2(2f, 0f);
            indicator.gameObject.SetActive(false);

            Image iconImage = UiFactory.CreateImage(root, "Icon", VsCodeTheme.TextMuted);
            iconImage.sprite = VsCodeIcons.Get(icon);
            iconImage.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            iconImage.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            iconImage.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            iconImage.rectTransform.anchoredPosition = Vector2.zero;
            iconImage.rectTransform.sizeDelta = new Vector2(26f, 26f);

            ActivityItem item = new ActivityItem
            {
                Root = root,
                Background = background,
                Icon = iconImage,
                Indicator = indicator,
                View = view,
                Action = action
            };
            _activityItems.Add(item);

            hover.HoverChanged = visible => ShowActivityHint(item, visible);
            button.onClick.AddListener(() =>
            {
                ShowActivityHint(item, false);
                if (item.View != null && _sidebar.gameObject.activeSelf &&
                    _sidebarViews[item.View].activeSelf && !_referenceOverlay.gameObject.activeSelf)
                {
                    ToggleSidebar();
                    return;
                }

                item.Action();
            });

            return item;
        }

        private void SelectActivity(ActivityItem selected)
        {
            foreach (ActivityItem item in _activityItems)
            {
                bool active = item == selected;
                item.Icon.color = active ? VsCodeTheme.TextBright : VsCodeTheme.TextDim;
                item.Indicator.gameObject.SetActive(active);
            }
        }

        private void BuildSidebar()
        {
            _sidebar = UiFactory.CreateRect("Sidebar", _body);
            _sidebar.anchorMin = new Vector2(0f, 0f);
            _sidebar.anchorMax = new Vector2(0f, 1f);
            _sidebar.pivot = new Vector2(0f, 0.5f);
            _sidebar.offsetMin = new Vector2(ActivityBarWidth, 0f);
            _sidebar.offsetMax = new Vector2(ActivityBarWidth + SidebarWidth, 0f);

            Image background = _sidebar.gameObject.AddComponent<Image>();
            background.color = VsCodeTheme.SidebarBackground;
            background.sprite = null;
            background.raycastTarget = true;

            Image border = UiFactory.CreateImage(_sidebar, "Border", VsCodeTheme.PanelBorder);
            border.rectTransform.anchorMin = new Vector2(1f, 0f);
            border.rectTransform.anchorMax = new Vector2(1f, 1f);
            border.rectTransform.pivot = new Vector2(1f, 0.5f);
            border.rectTransform.anchoredPosition = Vector2.zero;
            border.rectTransform.sizeDelta = new Vector2(1f, 0f);

            BuildExplorerView();
            BuildSearchView();
        }

        private RectTransform CreateSidebarView(string name)
        {
            RectTransform view = UiFactory.CreateRect(name, _sidebar);
            view.anchorMin = Vector2.zero;
            view.anchorMax = Vector2.one;
            view.offsetMin = Vector2.zero;
            view.offsetMax = Vector2.zero;
            view.gameObject.SetActive(false);
            _sidebarViews[name] = view.gameObject;
            return view;
        }

        private void BuildExplorerView()
        {
            RectTransform view = CreateSidebarView("EXPLORER");
            view.gameObject.SetActive(true);
            CreateSidebarHeader(view, L.T("资源管理器", "Explorer"));
            view = CreateListViewport(view, 36f, 0f, out _explorerScroll);
            _explorerView = view;

            _folderRow = TopLeft(view, "Folder Row", 0f, 0f, SidebarWidth, 26f);
            Image folderBackground = _folderRow.gameObject.AddComponent<Image>();
            folderBackground.color = Transparent;
            folderBackground.sprite = null;
            folderBackground.raycastTarget = true;

            Button folderButton = _folderRow.gameObject.AddComponent<Button>();
            folderButton.targetGraphic = folderBackground;
            folderButton.transition = Selectable.Transition.None;
            folderButton.navigation = new Navigation { mode = Navigation.Mode.None };
            folderButton.onClick.AddListener(ToggleFolder);

            HoverTint folderHover = _folderRow.gameObject.AddComponent<HoverTint>();
            folderHover.Target = folderBackground;
            folderHover.NormalColor = Transparent;
            folderHover.HoverColor = VsCodeTheme.HoverBackground;

            _folderChevron = UiFactory.CreateImage(_folderRow, "Folder Chevron", VsCodeTheme.TextMuted);
            _folderChevron.sprite = VsCodeIcons.Get(VsCodeIcon.ChevronDown);
            _folderChevron.rectTransform.anchorMin = new Vector2(0f, 1f);
            _folderChevron.rectTransform.anchorMax = new Vector2(0f, 1f);
            _folderChevron.rectTransform.pivot = new Vector2(0f, 1f);
            _folderChevron.rectTransform.anchoredPosition = new Vector2(14f, -7f);
            _folderChevron.rectTransform.sizeDelta = new Vector2(11f, 11f);

            TextMeshProUGUI folderLabel = UiFactory.CreateText(
                _folderRow,
                "Folder Label",
                L.T("C# 表达式", "C# Expressions"),
                VsCodeTheme.UiFont,
                SidebarFont(12f),
                VsCodeTheme.TextPrimary,
                TextAlignmentOptions.Left);
            SetTopLeft(folderLabel.rectTransform, 31f, 0f, SidebarWidth - 45f, 26f);
            folderLabel.fontStyle = FontStyles.Bold;

            _fileRow = TopLeft(view, "Class List", 0f, 26f, SidebarWidth, ClassRowHeight);
            _classActionsRow = TopLeft(_fileRow, "Class Actions", 0f, 0f, SidebarWidth, 56f);
            AddClassActionButton("New Class", L.T("新建", "New"), 0, 0, CreateNewClass);
            AddClassActionButton("New From Template", L.T("模板", "Templates"), 1, 0, OpenTemplatePicker);
            AddClassActionButton("Duplicate Class", L.T("复制", "Copy"), 2, 0, DuplicateCurrentClass);
            AddClassActionButton("Delete Class", L.T("删除", "Delete"), 3, 0, DeleteCurrentClass);
            AddClassActionButton("Import Class", L.T("导入", "Import"), 0, 1, ImportClassFromFile);
            AddClassActionButton("Export Class", L.T("导出", "Export"), 1, 1, ExportCurrentClass);
            AddClassActionButton("Import Folder", L.T("批量导入", "Import folder"), 2, 1, ImportClassesFromFolder);

            _explorerDivider = CreateDivider(view, 89f);

            RectTransform expressionContent;
            CreateExplorerSection(view, L.T("表达式", "Expression"), 138f, out expressionContent);
            _nameInput = CreatePropertyField(expressionContent, 0f, L.T("块名称", "Block name"), L.T("我的 C# 表达式", "My C# Expression"));
            _classInput = CreatePropertyField(expressionContent, 46f, L.T("类名", "Class name"), "MyExpression");
            _methodInput = CreatePropertyField(expressionContent, 92f, L.T("入口方法", "Entry method"), "Evaluate");

            RectTransform outlineContent;
            _outlineSection = CreateExplorerSection(view, L.T("大纲", "Outline"), 0f, out outlineContent);
            _outlineContent = outlineContent;

            RectTransform snippetsContent;
            _snippetSection = CreateExplorerSection(view, L.T("代码片段", "Snippets"), 0f, out snippetsContent);

            _snippetGroupRoots.Clear();
            foreach (VzSnippetGroup group in VzSnippetCatalog.ExplorerGroups)
            {
                _snippetGroupRoots.Add(CreateSnippetGroup(snippetsContent, group, 0));
            }
            RefreshSnippetVisibility();

            _nameInput.onValueChanged.AddListener(value => OnFieldChanged(false));
            _classInput.onValueChanged.AddListener(value => OnFieldChanged(true));
            _methodInput.onValueChanged.AddListener(value => OnFieldChanged(false));

            RelayoutExplorer();
        }

        private ExplorerSection CreateExplorerSection(
            RectTransform parent,
            string title,
            float contentHeight,
            out RectTransform content)
        {
            ExplorerSection section = new ExplorerSection
            {
                Title = title,
                ContentHeight = contentHeight,
                Expanded = true
            };

            RectTransform root = TopLeft(parent, "Section " + title, 0f, 0f, SidebarWidth, 26f + contentHeight);
            section.Root = root;

            RectTransform header = TopLeft(root, "Header", 0f, 0f, SidebarWidth, 26f);
            section.Header = header;

            Image background = header.gameObject.AddComponent<Image>();
            background.color = Transparent;
            background.sprite = null;
            background.raycastTarget = true;

            Button button = header.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => ToggleExplorerSection(section));

            HoverTint hover = header.gameObject.AddComponent<HoverTint>();
            hover.Target = background;
            hover.NormalColor = Transparent;
            hover.HoverColor = VsCodeTheme.HoverBackground;

            Image chevron = UiFactory.CreateImage(header, "Section Chevron", VsCodeTheme.TextMuted);
            chevron.sprite = VsCodeIcons.Get(VsCodeIcon.ChevronDown);
            chevron.rectTransform.anchorMin = new Vector2(0f, 1f);
            chevron.rectTransform.anchorMax = new Vector2(0f, 1f);
            chevron.rectTransform.pivot = new Vector2(0f, 1f);
            chevron.rectTransform.anchoredPosition = new Vector2(14f, -8f);
            chevron.rectTransform.sizeDelta = new Vector2(11f, 11f);
            section.Chevron = chevron;

            TextMeshProUGUI label = UiFactory.CreateText(
                header,
                "Section Label",
                title,
                VsCodeTheme.UiFont,
                SidebarFont(12f),
                VsCodeTheme.TextPrimary,
                TextAlignmentOptions.Left);
            SetTopLeft(label.rectTransform, 31f, 0f, SidebarWidth - 45f, 26f);
            label.fontStyle = FontStyles.Bold;

            content = TopLeft(root, "Content", 0f, 26f, SidebarWidth, contentHeight);
            section.Content = content;
            _explorerSections.Add(section);
            return section;
        }

        private void ToggleExplorerSection(ExplorerSection section)
        {
            section.Expanded = !section.Expanded;
            section.Content.gameObject.SetActive(section.Expanded);
            section.Chevron.sprite = VsCodeIcons.Get(
                section.Expanded ? VsCodeIcon.ChevronDown : VsCodeIcon.ChevronRight);
            RelayoutExplorer();
        }

        private void ToggleFolder()
        {
            _folderExpanded = !_folderExpanded;
            _folderChevron.sprite = VsCodeIcons.Get(
                _folderExpanded ? VsCodeIcon.ChevronDown : VsCodeIcon.ChevronRight);
            RelayoutExplorer();
        }

        private void RelayoutExplorer()
        {
            if (_explorerView == null || _folderRow == null || _fileRow == null)
            {
                return;
            }

            bool expanded = _folderExpanded;
            _fileRow.gameObject.SetActive(expanded);
            if (_explorerDivider != null)
            {
                _explorerDivider.gameObject.SetActive(expanded);
            }

            float classListHeight = Mathf.Max(1, _classRows.Count) * ClassRowHeight;
            float listHeight = classListHeight + ClassActionsHeight;
            if (expanded)
            {
                _fileRow.sizeDelta = new Vector2(SidebarWidth, listHeight);
                if (_classActionsRow != null)
                {
                    _classActionsRow.anchoredPosition = new Vector2(0f, -(classListHeight + 2f));
                }

                if (_explorerDivider != null)
                {
                    _explorerDivider.anchoredPosition = new Vector2(0f, -(26f + listHeight));
                }
            }

            float y = expanded ? 26f + listHeight + 8f : 26f;
            foreach (ExplorerSection section in _explorerSections)
            {
                float height = 26f + (section.Expanded ? section.ContentHeight : 0f);
                section.Root.gameObject.SetActive(true);
                section.Root.anchoredPosition = new Vector2(0f, -y);
                section.Root.sizeDelta = new Vector2(SidebarWidth, height);
                section.Content.gameObject.SetActive(section.Expanded);
                section.Chevron.sprite = VsCodeIcons.Get(
                    section.Expanded ? VsCodeIcon.ChevronDown : VsCodeIcon.ChevronRight);
                section.Content.sizeDelta = new Vector2(SidebarWidth, section.ContentHeight);
                y += height + 4f;
            }

            _explorerView.sizeDelta = new Vector2(0f, y);
        }

        private void AddClassActionButton(
            string name,
            string label,
            int column,
            int row,
            Action action)
        {
            float cellWidth = (SidebarWidth - 24f) / (row == 0 ? 4 : 3);
            Button button = CreateFindButton(
                _classActionsRow,
                name,
                label,
                9f + column * cellWidth,
                -29f * row,
                cellWidth - 3f,
                26f,
                PanelButtonFont(13f),
                action);
            if (action == (Action)DeleteCurrentClass)
            {
                button.GetComponentInChildren<TextMeshProUGUI>(true).color = VsCodeTheme.Error;
            }
        }

        private List<VZCodeCSharpExpression> GetDefinitionList()
        {
            List<VZCodeCSharpExpression> definitions = new List<VZCodeCSharpExpression>();
            if (_program != null)
            {
                foreach (CustomExpression expression in _program.CustomExpressions)
                {
                    VZCodeCSharpExpression csharp = expression as VZCodeCSharpExpression;
                    if (csharp != null && !definitions.Contains(csharp))
                    {
                        definitions.Add(csharp);
                    }
                }
            }

            if (_expression != null && !definitions.Contains(_expression))
            {
                definitions.Insert(0, _expression);
            }

            return definitions;
        }

        private string GetEffectiveClassName(VZCodeCSharpExpression definition)
        {
            if (definition == null)
            {
                return "MyExpression";
            }

            if (ReferenceEquals(definition, _expression) && _classInput != null)
            {
                string typed = NormalizeIdentifier(_classInput.text, null);
                if (typed != null)
                {
                    return typed;
                }
            }

            ExpressionDraft draft;
            if (_drafts.TryGetValue(definition, out draft))
            {
                string draftClass = NormalizeIdentifier(draft.ClassName, null);
                if (draftClass != null)
                {
                    return draftClass;
                }
            }

            return string.IsNullOrEmpty(definition.ClassName)
                ? "MyExpression"
                : definition.ClassName;
        }

        private string GetDefinitionFileName(VZCodeCSharpExpression definition)
        {
            return SanitizeFileName(GetEffectiveClassName(definition)) + ".cs";
        }

        private void RebuildClassRows()
        {
            if (_fileRow == null)
            {
                return;
            }

            List<VZCodeCSharpExpression> definitions = GetDefinitionList();
            if (_expression == null)
            {
                // The legacy single-file dialog has no definition to store a draft against.
                definitions.Clear();
                definitions.Add(null);
            }

            while (_classRows.Count > definitions.Count)
            {
                int last = _classRows.Count - 1;
                ClassRow removed = _classRows[last];
                removed.Root.gameObject.SetActive(false);
                removed.Tab.Root.gameObject.SetActive(false);
                Destroy(removed.Root.gameObject);
                Destroy(removed.Tab.Root.gameObject);
                _classRows.RemoveAt(last);
            }

            _activeRow = null;
            for (int i = 0; i < definitions.Count; i++)
            {
                if (i == _classRows.Count)
                {
                    _classRows.Add(CreateClassRow(i));
                }

                ClassRow row = _classRows[i];
                row.Definition = definitions[i];
                bool current = ReferenceEquals(row.Definition, _expression);
                if (current)
                {
                    _activeRow = row;
                }

                row.Hover.Target.color = row.Hover.NormalColor =
                    current ? VsCodeTheme.SelectedBackground : Transparent;
                row.Label.color = current ? VsCodeTheme.TextBright : VsCodeTheme.TextPrimary;
                row.Label.text = GetDefinitionFileName(row.Definition);
                row.Tab.Label.text = row.Label.text;
                row.Tab.Label.color = current ? VsCodeTheme.TextBright : VsCodeTheme.TextDim;
                row.Tab.Hover.Target.color = row.Tab.Hover.NormalColor =
                    current ? VsCodeTheme.TabActiveBackground : VsCodeTheme.TabInactiveBackground;
                row.Tab.Accent.SetActive(current);
            }

            RefreshClassRowDirtyDots();
            RelayoutExplorer();
            LayoutFileTabs();
            RevealClassRow();
        }

        private ClassRow CreateClassRow(int i)
        {
            ClassRow row = new ClassRow();
            RectTransform root = TopLeft(
                _fileRow,
                "Class Row " + i,
                0f,
                i * ClassRowHeight,
                SidebarWidth,
                ClassRowHeight);

            Image background = root.gameObject.AddComponent<Image>();
            background.color = Transparent;
            background.sprite = null;
            background.raycastTarget = true;

            Button button = root.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => SwitchToDefinition(row.Definition));

            HoverTint hover = root.gameObject.AddComponent<HoverTint>();
            hover.Target = background;
            hover.NormalColor = background.color;
            hover.HoverColor = VsCodeTheme.HoverBackground;

            Image badge = CreateCSharpBadge(root, 22f, 7f, 15f);
            badge.name = "Class Badge";

            TextMeshProUGUI label = UiFactory.CreateText(
                root,
                "Class Name",
                string.Empty,
                VsCodeTheme.UiFont,
                SidebarFont(12.5f),
                VsCodeTheme.TextPrimary,
                TextAlignmentOptions.Left);
            PlaceLeft(label.rectTransform, 44f, 0f, SidebarWidth - 72f, ClassRowHeight);
            label.overflowMode = TextOverflowModes.Ellipsis;

            TextMeshProUGUI dirtyDot = UiFactory.CreateText(
                root,
                "Dirty Dot",
                "●",
                VsCodeTheme.UiFont,
                SidebarFont(10f),
                VsCodeTheme.Accent,
                TextAlignmentOptions.Center);
            PlaceRight(dirtyDot.rectTransform, 12f, 0f, 12f, ClassRowHeight);
            dirtyDot.gameObject.SetActive(false);

            row.Root = root;
            row.Hover = hover;
            row.Label = label;
            row.DirtyDot = dirtyDot;
            row.Tab = CreateFileTab(row);
            return row;
        }

        private void RefreshClassRowDirtyDots()
        {
            for (int i = 0; i < _classRows.Count; i++)
            {
                ClassRow row = _classRows[i];
                bool dirty = (row == _activeRow && _dirty) ||
                    (row.Definition != null && _drafts.ContainsKey(row.Definition));
                row.DirtyDot.gameObject.SetActive(dirty);
                row.Tab.Dirty.SetActive(dirty);
            }
        }

        private bool SwitchToDefinition(VZCodeCSharpExpression definition)
        {
            if (ReferenceEquals(definition, _expression))
            {
                if (_editor != null)
                {
                    _editor.Focus();
                }

                return true;
            }

            if (definition == null || _expression == null)
            {
                return false;
            }

            if (_editor != null)
            {
                _undoStates[_expression] = _editor.CaptureUndoState();
                _views[_expression] = _editor.CaptureView();
            }

            CaptureCurrentDraft();
            MarkDraftsDirty();
            LoadExpressionState(definition, false, 1, true);
            return true;
        }

        private void CaptureCurrentDraft()
        {
            if (_expression == null)
            {
                return;
            }

            string name = _nameInput == null ? string.Empty : _nameInput.text;
            string className = _classInput == null ? string.Empty : _classInput.text;
            string methodName = _methodInput == null ? string.Empty : _methodInput.text;
            string code = _editor == null ? string.Empty : _editor.Text;
            if (!HasChangedFromSaved())
            {
                return;
            }

            ExpressionDraft draft = new ExpressionDraft
            {
                Definition = _expression,
                Name = name,
                ClassName = className,
                MethodName = methodName,
                Code = code
            };
            if (DraftMatchesDefinition(draft, _expression))
            {
                _drafts.Remove(_expression);
            }
            else
            {
                _drafts[_expression] = draft;
            }
        }

        private static bool DraftMatchesDefinition(
            ExpressionDraft draft,
            VZCodeCSharpExpression definition)
        {
            if (draft == null || definition == null)
            {
                return true;
            }

            string defName = string.IsNullOrEmpty(definition.Name)
                ? VizzyBlockRegistration.CSharpExpressionDefaultName
                : definition.Name;
            string defClass = string.IsNullOrEmpty(definition.ClassName)
                ? "MyExpression"
                : definition.ClassName;
            string defMethod = definition.MethodName ?? string.Empty;
            string defCode = string.IsNullOrWhiteSpace(definition.Code)
                ? BuildDefaultCode(defClass, defMethod)
                : definition.Code;
            string draftMethod = string.IsNullOrWhiteSpace(draft.MethodName)
                ? string.Empty
                : (NormalizeIdentifier(draft.MethodName, null) ?? string.Empty);
            return string.Equals(draft.Name ?? string.Empty, defName, StringComparison.Ordinal) &&
                   string.Equals(
                       NormalizeIdentifier(draft.ClassName, "MyExpression"),
                       defClass,
                       StringComparison.Ordinal) &&
                   string.Equals(draftMethod, defMethod, StringComparison.Ordinal) &&
                   string.Equals(draft.Code ?? string.Empty, defCode, StringComparison.Ordinal);
        }

        private bool HasUnsavedChanges()
        {
            return _dirty || _drafts.Count > 0;
        }

        private string GetEffectiveName(VZCodeCSharpExpression definition)
        {
            if (definition == null)
            {
                return string.Empty;
            }

            if (ReferenceEquals(definition, _expression) && _nameInput != null)
            {
                return _nameInput.text ?? string.Empty;
            }

            ExpressionDraft draft;
            if (_drafts.TryGetValue(definition, out draft))
            {
                return draft.Name ?? string.Empty;
            }

            return definition.Name ?? string.Empty;
        }

        private string GetEffectiveMethod(VZCodeCSharpExpression definition)
        {
            if (definition == null)
            {
                return string.Empty;
            }

            if (ReferenceEquals(definition, _expression) && _methodInput != null)
            {
                return _methodInput.text ?? string.Empty;
            }

            ExpressionDraft draft;
            if (_drafts.TryGetValue(definition, out draft))
            {
                return draft.MethodName ?? string.Empty;
            }

            return definition.MethodName ?? string.Empty;
        }

        private string GetEffectiveCode(VZCodeCSharpExpression definition)
        {
            if (definition == null)
            {
                return string.Empty;
            }

            if (ReferenceEquals(definition, _expression) && _editor != null)
            {
                return _editor.Text ?? string.Empty;
            }

            ExpressionDraft draft;
            if (_drafts.TryGetValue(definition, out draft))
            {
                return draft.Code ?? string.Empty;
            }

            return definition.Code ?? string.Empty;
        }

        private string MakeUniqueClassNameLocal(string requested)
        {
            string baseName = NormalizeIdentifier(requested, "MyExpression");
            HashSet<string> used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<VZCodeCSharpExpression> definitions = GetDefinitionList();
            for (int i = 0; i < definitions.Count; i++)
            {
                string name = GetEffectiveClassName(definitions[i]);
                if (!string.IsNullOrEmpty(name))
                {
                    used.Add(name);
                }
            }

            string candidate = baseName;
            int suffix = 2;
            while (used.Contains(candidate))
            {
                candidate = baseName + suffix;
                suffix++;
            }

            return candidate;
        }

        private string MakeUniqueBlockNameLocal(string requested)
        {
            string baseName = VizzyBlockCreateUi.Sanitize(requested);
            if (baseName.Length == 0)
            {
                baseName = L.T("我的 C# 表达式", "My C# Expression");
            }

            // Editor actions generate names without a prompt. Reserve saved names and unsaved edits.
            var used = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
            if (_program != null)
            {
                foreach (CustomExpression expression in _program.CustomExpressions)
                {
                    used.Add(expression.Name);
                }
            }

            foreach (VZCodeCSharpExpression definition in GetDefinitionList())
            {
                used.Add(VizzyBlockCreateUi.Sanitize(GetEffectiveName(definition)));
            }

            string candidate = baseName;
            int suffix = 2;
            while (used.Contains(candidate))
            {
                string ending = " " + suffix++;
                int length = Math.Min(baseName.Length, VizzyBlockCreateUi.MaxNameLength - ending.Length);
                candidate = baseName.Substring(0, length).TrimEnd() + ending;
            }

            return candidate;
        }

        private VZCodeCSharpExpression CreateClassDefinition(
            string blockName,
            string className,
            string methodName,
            string code)
        {
            if (_onCreateDefinition == null)
            {
                ShowTransientStatus(L.T("当前环境不支持新建类。", "Cannot add classes here."), VsCodeTheme.StatusError, 3f);
                return null;
            }

            VZCodeCSharpExpression created;
            try
            {
                created = _onCreateDefinition(blockName, className, methodName, code);
            }
            catch (Exception ex)
            {
                Debug.LogError("[VZCode] Failed to create C# expression: " + ex);
                ShowTransientStatus(L.T("新建类失败：", "Could not create class: ") + ex.Message, VsCodeTheme.StatusError, 4f);
                return null;
            }

            if (created == null)
            {
                ShowTransientStatus(L.T("新建类失败。", "Could not create class."), VsCodeTheme.StatusError, 3f);
            }

            return created;
        }

        private void CreateClassInternal(string blockName, string className, string methodName, string code)
        {
            VZCodeCSharpExpression created = CreateClassDefinition(blockName, className, methodName, code);
            if (created == null) return;

            SwitchToDefinition(created);
            MarkDraftsDirty();
            ShowTransientStatus(
                L.T("已新建类 ", "Created ") + GetEffectiveClassName(created),
                VsCodeTheme.StatusSuccess,
                2.5f);
        }

        private void CreateNewClass()
        {
            string className = MakeUniqueClassNameLocal("MyExpression");
            string blockName = MakeUniqueBlockNameLocal(L.T("我的 C# 表达式", "My C# Expression"));
            string methodName = "Evaluate";
            CreateClassInternal(
                blockName,
                className,
                methodName,
                BuildDefaultCode(className, methodName));
        }

        private void OpenTemplatePicker()
        {
            OpenQuickOpen(QuickOpenMode.Templates);
        }

        private void CreateClassFromTemplate(CodeTemplate template)
        {
            if (template == null)
            {
                return;
            }

            string className = MakeUniqueClassNameLocal(template.SuggestedClassName);
            string blockName = MakeUniqueBlockNameLocal(template.Title);
            string methodName = "Evaluate";
            string code = CodeTemplates.Render(template, className, methodName);
            CreateClassInternal(blockName, className, methodName, code);
        }

        private void DuplicateCurrentClass()
        {
            if (_expression == null || _editor == null)
            {
                return;
            }

            string oldClass = GetIdentifierText(_classInput, "MyExpression");
            string oldBlock = _nameInput == null ? string.Empty : _nameInput.text;
            if (string.IsNullOrEmpty(oldBlock))
            {
                oldBlock = oldClass;
            }

            string newClass = MakeUniqueClassNameLocal(oldClass + "_Copy");
            string newBlock = MakeUniqueBlockNameLocal(oldBlock + L.T(" 副本", " copy"));
            string methodName = _methodInput == null ? string.Empty : _methodInput.text;
            string code = _editor.Text ?? string.Empty;
            if (!string.Equals(oldClass, newClass, StringComparison.Ordinal))
            {
                code = Regex.Replace(
                    code,
                    @"\b" + Regex.Escape(oldClass) + @"\b",
                    newClass);
            }

            CreateClassInternal(newBlock, newClass, methodName, code);
        }

        private static ExtensionFilter[] CSharpFileFilter => new[]
            { new ExtensionFilter(L.T("C# 源文件", "C# source"), "cs") };
        private static readonly Encoding CSharpFileEncoding = new UTF8Encoding(false, true);

        private void RunClassFileDialog(string operation, Action<string> select)
        {
            if (_confirmDialog != null || _editor == null || _expression == null) return;

            HideSuggestions();
            try
            {
                string startFolder = Directory.CreateDirectory(GetDataDirectory()).FullName;
                select(startFolder);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[VZCode] " + operation + L.T("失败：", " failed: ") + ex);
                ShowTransientStatus(operation + L.T("失败：", " failed: ") + ex.Message, VsCodeTheme.StatusError, 4f);
            }
            finally
            {
                if (this != null && _confirmDialog == null) RestoreEditorFocusAfterDialog();
            }
        }

        private void ImportClassFromFile()
        {
            ImportClasses(false);
        }

        private void ImportClassesFromFolder()
        {
            ImportClasses(true);
        }

        private void ImportClasses(bool folder)
        {
            if (_onCreateDefinition == null)
            {
                ShowTransientStatus(L.T("当前打开方式不支持创建类。", "Cannot add classes from this view."), VsCodeTheme.StatusError, 3.5f);
                return;
            }

            RunClassFileDialog(folder ? L.T("批量导入", "Import folder") : L.T("导入", "Import"), startFolder =>
            {
                string[] selection = folder
                    ? StandaloneFileBrowser.OpenFolderPanel(L.T("选择要导入的 C# 文件夹", "Select a folder of C# files"), startFolder, false)
                    : StandaloneFileBrowser.OpenFilePanel(L.T("导入 C# 文件", "Import C# file"), startFolder, CSharpFileFilter, false);
                if (selection == null || selection.Length == 0 || string.IsNullOrWhiteSpace(selection[0])) return;

                if (!folder)
                {
                    if (!IsCSharpFile(selection[0]))
                    {
                        ShowTransientStatus(L.T("请选择 .cs 文件。", "Select a .cs file."), VsCodeTheme.StatusError, 3f);
                        return;
                    }

                    VZCodeCSharpExpression created = ImportClassFile(selection[0]);
                    if (created != null)
                    {
                        SwitchToDefinition(created);
                        ShowTransientStatus(L.T("已导入 ", "Imported ") + GetDefinitionFileName(created), VsCodeTheme.StatusSuccess, 3f);
                    }
                    return;
                }

                ImportFolderContents(selection[0]);
            });
        }

        private void ImportFolderContents(string directory)
        {
            string[] files = Array.FindAll(
                Directory.GetFiles(directory, "*", SearchOption.TopDirectoryOnly), IsCSharpFile);
            if (files.Length == 0)
            {
                ShowTransientStatus(L.T("所选文件夹中没有 .cs 文件。", "No .cs files in this folder."), VsCodeTheme.StatusWarning, 3.5f);
                return;
            }

            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            int imported = 0;
            VZCodeCSharpExpression last = null;
            foreach (string file in files)
            {
                try
                {
                    VZCodeCSharpExpression created = ImportClassFile(file);
                    if (created == null) continue;
                    last = created;
                    imported++;
                }
                catch (Exception ex)
                {
                    Debug.LogWarning(L.T("[VZCode] 跳过 ", "[VZCode] Skipped ") + file + "：" + ex.Message);
                }
            }

            // Each definition is already in the program. Rebuild the editor only once.
            if (last != null) SwitchToDefinition(last);
            int skipped = files.Length - imported;
            ShowTransientStatus(L.T("已导入 ", "Imported ") + imported + L.T(" 个类", imported == 1 ? " class" : " classes") + (skipped > 0 ? L.T("，跳过 ", ", skipped ") + skipped + L.T(" 个", "") : ""),
                skipped > 0 ? VsCodeTheme.StatusWarning : VsCodeTheme.StatusSuccess, 4f);
        }

        private static bool IsCSharpFile(string path)
        {
            return string.Equals(Path.GetExtension(path), ".cs", StringComparison.OrdinalIgnoreCase);
        }

        private VZCodeCSharpExpression ImportClassFile(string file)
        {
            string code = File.ReadAllText(file, CSharpFileEncoding);
            OutlineEntry classEntry;
            OutlineEntry methodEntry;
            FindClassAndMethodEntries(CodeOutline.Parse(code), out classEntry, out methodEntry);
            if (classEntry == null)
            {
                throw new InvalidDataException(Path.GetFileName(file) + L.T(" 中没有找到类定义。", " contains no class definition."));
            }

            string className = MakeUniqueClassNameLocal(classEntry.Name);
            if (!string.Equals(className, classEntry.Name, StringComparison.Ordinal))
            {
                code = Regex.Replace(code, @"\b" + Regex.Escape(classEntry.Name) + @"\b", className);
            }

            return CreateClassDefinition(MakeUniqueBlockNameLocal(className), className,
                methodEntry == null ? string.Empty : methodEntry.Name, code);
        }

        private void ExportCurrentClass()
        {
            RunClassFileDialog(L.T("导出", "Export"), startFolder =>
            {
                string defaultName = SanitizeFileName(GetEffectiveClassName(_expression));
                string path = StandaloneFileBrowser.SaveFilePanel(
                    L.T("导出 C# 文件", "Export C# file"), startFolder, defaultName, CSharpFileFilter);
                if (string.IsNullOrWhiteSpace(path)) return;

                // The Windows save dialog adds .cs and confirms overwrites. If a backend
                // returns a bare name, the appended path was never confirmed by the user.
                string code = _editor.Text ?? string.Empty;
                if (!Path.HasExtension(path))
                {
                    path += ".cs";
                    if (File.Exists(path))
                    {
                        ShowConfirmationDialog(L.T("覆盖已有文件 ", "Overwrite ") + Path.GetFileName(path) + L.T(" 吗？", "?"),
                            L.T("覆盖", "Overwrite"), L.T("取消", "Cancel"), true, () => WriteClassFile(path, code));
                        return;
                    }
                }

                if (!IsCSharpFile(path))
                {
                    ShowTransientStatus(L.T("请使用 .cs 文件扩展名。", "Use the .cs extension."), VsCodeTheme.StatusError, 3f);
                    return;
                }

                WriteClassFile(path, code);
            });
        }

        private void WriteClassFile(string path, string code)
        {
            File.WriteAllText(path, code, CSharpFileEncoding);
            ShowTransientStatus(L.T("已导出 ", "Exported ") + Path.GetFileName(path), VsCodeTheme.StatusSuccess, 3f);
        }

        private void OpenDataFolder()
        {
            try
            {
                OpenFolderInExplorer(GetDataDirectory());
            }
            catch (Exception ex)
            {
                ShowTransientStatus(
                    L.T("打开数据文件夹失败：", "Could not open data folder: ") + ex.Message,
                    VsCodeTheme.StatusError,
                    3.5f);
            }
        }

        private static void OpenFolderInExplorer(string dir)
        {
            Directory.CreateDirectory(dir);
            Application.OpenURL(new Uri(dir).AbsoluteUri);
        }

        private void DeleteCurrentClass()
        {
            if (_onDeleteDefinition == null || _expression == null)
            {
                return;
            }

            List<VZCodeCSharpExpression> definitions = GetDefinitionList();
            if (definitions.Count <= 1)
            {
                ShowTransientStatus(L.T("至少保留一个 C# 表达式。", "Keep at least one C# expression."), VsCodeTheme.StatusError, 3f);
                return;
            }

            string className = GetEffectiveClassName(_expression);
            if (string.IsNullOrEmpty(className))
            {
                className = L.T("当前类", "Current class");
            }

            ShowConfirmationDialog(
                L.T("确定删除类 “", "Delete class “") + className + L.T("” 吗？\n\n", "”?\n\n") +
                L.T("删除会立即从 Vizzy 中移除该类和对应方块（可用 Vizzy 撤销），", "This removes the class and its block immediately. You can undo this in Vizzy. ") +
                L.T("该类未保存的修改也会丢弃。\n若它正被其他类调用，则不会删除。", "Unsaved edits to this class will be lost.\nRemove any calls to it first."),
                L.T("删除", "Delete"),
                L.T("取消", "Cancel"),
                true,
                DeleteCurrentClassNow);
        }

        private void DeleteCurrentClassNow()
        {
            if (_onDeleteDefinition == null || _expression == null)
            {
                return;
            }

            VZCodeCSharpExpression target = _expression;
            string error = _onDeleteDefinition(target);
            if (!string.IsNullOrEmpty(error))
            {
                ShowTransientStatus(error, VsCodeTheme.StatusError, 4f);
                return;
            }

            _drafts.Remove(target);
            _undoStates.Remove(target);
            _views.Remove(target);
            _expression = null;
            List<VZCodeCSharpExpression> remaining = GetDefinitionList();
            if (remaining.Count == 0)
            {
                Close();
                return;
            }

            LoadExpressionState(remaining[0], false, 1, false);
            MarkDraftsDirty();
            ShowTransientStatus(
                L.T("已删除类 ", "Deleted ") + target.ClassName,
                VsCodeTheme.StatusSuccess,
                2.5f);
        }

        private bool ShowConfirmationDialog(
            string message,
            string okayText,
            string cancelText,
            bool danger,
            Action onOkay)
        {
            if (_confirmDialog != null)
            {
                return false;
            }

            ModApi.Ui.MessageDialogScript dialog;
            try
            {
                dialog = Game.Instance.UserInterface.CreateMessageDialog(
                    MessageDialogType.OkayCancel,
                    null);
            }
            catch (Exception ex)
            {
                Debug.LogError("[VZCode] Failed to show confirmation dialog: " + ex);
                ShowTransientStatus(
                    L.T("无法打开确认对话框：", "Could not open confirmation: ") + ex.Message,
                    VsCodeTheme.StatusError,
                    4f);
                return false;
            }

            if (dialog == null)
            {
                return false;
            }

            _confirmDialog = dialog;
            _focusCountdown = 0;
            HideSuggestions();
            dialog.MessageText = message;
            dialog.OkayButtonText = okayText;
            dialog.CancelButtonText = cancelText;
            dialog.UseDangerButtonStyle = danger;
            dialog.OkayClicked += delegate(ModApi.Ui.MessageDialogScript d)
            {
                if (ReferenceEquals(_confirmDialog, d))
                {
                    _confirmDialog = null;
                }

                d.Close();
                if (this != null)
                {
                    try
                    {
                        if (onOkay != null)
                        {
                            onOkay();
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.LogError("[VZCode] Confirmed action failed: " + ex);
                        ShowTransientStatus(
                            L.T("操作失败：", "Action failed: ") + ex.Message,
                            VsCodeTheme.StatusError,
                            4f);
                    }

                    if (this != null)
                    {
                        RestoreEditorFocusAfterDialog();
                    }
                }
            };
            dialog.CancelClicked += delegate(ModApi.Ui.MessageDialogScript d)
            {
                if (ReferenceEquals(_confirmDialog, d))
                {
                    _confirmDialog = null;
                }

                d.Close();
                if (this != null)
                {
                    RestoreEditorFocusAfterDialog();
                }
            };
            dialog.Closed += delegate(IDialog closed)
            {
                if (ReferenceEquals(_confirmDialog, dialog))
                {
                    _confirmDialog = null;
                }
            };
            return true;
        }

        private void RestoreEditorFocusAfterDialog()
        {
            UpdateUndoRedoButtons();
            if (_findVisible)
            {
                FocusAuxInput(
                    _findReplaceVisible ? _replaceInput : _findInput,
                    false);
            }
            else
            {
                _focusCountdown = 1;
            }
        }

        private static void FindClassAndMethodEntries(
            List<OutlineEntry> outline,
            out OutlineEntry classEntry,
            out OutlineEntry methodEntry)
        {
            classEntry = null;
            methodEntry = null;
            for (int i = 0; i < outline.Count; i++)
            {
                if (classEntry == null && outline[i].Kind == OutlineKind.Class)
                {
                    classEntry = outline[i];
                }
                else if (classEntry != null &&
                         methodEntry == null &&
                         outline[i].Kind == OutlineKind.Method &&
                         !string.Equals(
                             outline[i].Name,
                             classEntry.Name,
                             StringComparison.Ordinal))
                {
                    methodEntry = outline[i];
                }
            }
        }

        private void MarkDraftsDirty()
        {
            _draftsFileDirty = true;
        }

        /// <summary>
        /// Keep editor files and telemetry in this mod's own DesignerTools directory.
        /// </summary>
        private static string GetDataDirectory()
        {
            return Path.Combine(
                Application.persistentDataPath,
                "UserData",
                "DesignerTools",
                "VZCode");
        }

        private string GetDraftsFilePath()
        {
            return Path.Combine(GetDataDirectory(), "drafts", _draftScope + ".txt");
        }

        private static string DraftOrigin(VZCodeCSharpExpression definition)
        {
            return EditorDraftStore.Key(definition.Name, definition.ClassName, definition.MethodName, definition.Code);
        }

        private static void EnsureDataDirectories()
        {
            try
            {
                Directory.CreateDirectory(GetDataDirectory());
                Directory.CreateDirectory(GetTelemetryDirectory());
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[VZCode] Failed to create data directories: " + ex.Message);
            }
        }

        private StoredDraft CaptureCurrentStoredDraft()
        {
            if (_expression == null)
            {
                return null;
            }

            string name = _nameInput == null ? string.Empty : _nameInput.text;
            string className = _classInput == null ? string.Empty : _classInput.text;
            string methodName = _methodInput == null ? string.Empty : _methodInput.text;
            string code = _editor == null ? string.Empty : _editor.Text;
            ExpressionDraft probe = new ExpressionDraft
            {
                Definition = _expression,
                Name = name,
                ClassName = className,
                MethodName = methodName,
                Code = code
            };
            if (DraftMatchesDefinition(probe, _expression))
            {
                return null;
            }

            return new StoredDraft
            {
                Origin = DraftOrigin(_expression),
                BlockName = name,
                ClassName = className,
                MethodName = methodName,
                Code = code
            };
        }

        private void SaveDraftsToDisk()
        {
            _draftsFileDirty = false;
            _lastDraftAutosaveTime = Time.unscaledTime;
            if (string.IsNullOrEmpty(_draftScope)) return;
            try
            {
                List<StoredDraft> stored = new List<StoredDraft>();
                StoredDraft current = CaptureCurrentStoredDraft();
                if (current != null)
                {
                    stored.Add(current);
                }

                foreach (KeyValuePair<VZCodeCSharpExpression, ExpressionDraft> pair in _drafts)
                {
                    if (ReferenceEquals(pair.Key, _expression))
                    {
                        continue;
                    }

                    ExpressionDraft draft = pair.Value;
                    if (draft == null || DraftMatchesDefinition(draft, pair.Key))
                    {
                        continue;
                    }

                    stored.Add(new StoredDraft
                    {
                        Origin = DraftOrigin(pair.Key),
                        BlockName = draft.Name,
                        ClassName = draft.ClassName,
                        MethodName = draft.MethodName,
                        Code = draft.Code
                    });
                }

                string path = GetDraftsFilePath();
                if (stored.Count == 0)
                {
                    if (File.Exists(path))
                    {
                        File.Delete(path);
                    }

                    return;
                }

                EditorDraftStore.Write(path, _draftScope, stored);
            }
            catch (Exception ex)
            {
                _draftsFileDirty = true;
                Debug.LogWarning("[VZCode] Failed to save editor drafts: " + ex.Message);
            }
        }

        private void ClearDraftsFile()
        {
            _draftsFileDirty = false;
            if (string.IsNullOrEmpty(_draftScope)) return;
            try
            {
                string path = GetDraftsFilePath();
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception)
            {
            }
        }

        private int RestoreDraftsFromDisk()
        {
            if (string.IsNullOrEmpty(_draftScope)) return 0;
            try
            {
                string path = GetDraftsFilePath();
                if (!File.Exists(path))
                {
                    return 0;
                }

                string text = File.ReadAllText(path, Encoding.UTF8);
                List<StoredDraft> stored = EditorDraftStore.Deserialize(_draftScope, text);
                if (stored.Count == 0)
                {
                    return 0;
                }

                var originals = new Dictionary<string, VZCodeCSharpExpression>(StringComparer.Ordinal);
                foreach (var candidate in GetDefinitionList())
                {
                    string key = DraftOrigin(candidate);
                    // An ambiguous match is unsafe, even within a single program.
                    originals[key] = originals.ContainsKey(key) ? null : candidate;
                }

                int restored = 0;
                foreach (StoredDraft item in stored)
                {
                    VZCodeCSharpExpression definition;
                    if (!originals.TryGetValue(item.Origin, out definition) || definition == null) continue;
                    originals.Remove(item.Origin);
                    ExpressionDraft draft = new ExpressionDraft
                    {
                        Definition = definition,
                        Name = item.BlockName,
                        ClassName = item.ClassName,
                        MethodName = item.MethodName,
                        Code = item.Code
                    };
                    if (DraftMatchesDefinition(draft, definition))
                    {
                        continue;
                    }

                    _drafts[definition] = draft;
                    restored++;
                }

                return restored;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[VZCode] Failed to restore editor drafts: " + ex.Message);
                return 0;
            }
        }

        private void RefreshOutlineFromCode()
        {
            _outlineDirty = false;
            string code = _editor == null ? string.Empty : _editor.Text;
            List<OutlineEntry> parsed = CodeOutline.Parse(code);
            if (parsed.Count == 0)
            {
                string fallbackClass = GetIdentifierText(_classInput, "MyExpression");
                parsed.Add(new OutlineEntry(
                    OutlineKind.Class,
                    fallbackClass,
                    0,
                    code.Length,
                    0,
                    1,
                    1,
                    0));
            }

            bool structural = OutlineStructureMatches(_outlineEntries, parsed);
            _outlineEntries.Clear();
            _outlineEntries.AddRange(parsed);
            if (!structural)
            {
                RebuildOutlineRows();
            }
            else
            {
                UpdateOutlineCurrent();
            }
        }

        private static bool OutlineStructureMatches(
            List<OutlineEntry> current,
            List<OutlineEntry> parsed)
        {
            if (current.Count != parsed.Count)
            {
                return false;
            }

            for (int i = 0; i < current.Count; i++)
            {
                if (current[i].Kind != parsed[i].Kind ||
                    current[i].Depth != parsed[i].Depth ||
                    !string.Equals(current[i].Name, parsed[i].Name, StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }

        private void RebuildOutlineRows()
        {
            if (_outlineContent == null)
            {
                return;
            }

            for (int i = 0; i < _outlineRowNodes.Count; i++)
            {
                OutlineRowNode node = _outlineRowNodes[i];
                if (node.Root != null)
                {
                    node.Root.gameObject.SetActive(false);
                    Destroy(node.Root.gameObject);
                }
            }

            _outlineRowNodes.Clear();
            _outlineCurrentIndex = -1;
            float y = 0f;
            for (int i = 0; i < _outlineEntries.Count; i++)
            {
                OutlineEntry entry = _outlineEntries[i];
                bool isClass = entry.Kind == OutlineKind.Class;
                float indent = Mathf.Min(4, Mathf.Max(0, entry.Depth)) * 12f;
                int capturedIndex = i;
                TextMeshProUGUI label = CreateSymbolRow(
                    _outlineContent,
                    y,
                    isClass ? VsCodeTheme.CodeType : VsCodeTheme.CodeFunction,
                    isClass ? "C" : "M",
                    entry.Name,
                    () => JumpToOutlineEntry(capturedIndex),
                    indent);
                if (label != null)
                {
                    label.overflowMode = TextOverflowModes.Ellipsis;
                }

                _outlineRowNodes.Add(new OutlineRowNode
                {
                    Root = label == null ? null : label.transform.parent as RectTransform,
                    Label = label
                });
                y += 23f;
            }

            float height = _outlineEntries.Count * 23f;
            if (_outlineSection != null)
            {
                _outlineSection.ContentHeight = height;
                if (_outlineSection.Content != null)
                {
                    _outlineSection.Content.sizeDelta = new Vector2(SidebarWidth, height);
                }
            }

            RelayoutExplorer();
            UpdateOutlineCurrent();
        }

        private void UpdateOutlineCurrent()
        {
            int current = -1;
            if (_editor != null && _outlineEntries.Count > 0)
            {
                OutlineEntry entry = CodeOutline.FindMethodAt(_outlineEntries, _editor.CaretPosition);
                if (entry != null)
                {
                    current = _outlineEntries.IndexOf(entry);
                }
            }

            if (current == _outlineCurrentIndex)
            {
                return;
            }

            _outlineCurrentIndex = current;
            for (int i = 0; i < _outlineRowNodes.Count; i++)
            {
                OutlineRowNode node = _outlineRowNodes[i];
                if (node.Label == null)
                {
                    continue;
                }

                bool active = i == current;
                node.Label.color = active ? VsCodeTheme.TextBright : VsCodeTheme.TextPrimary;
                node.Label.fontStyle = active ? FontStyles.Bold : FontStyles.Normal;
            }
        }

        private void JumpToOutlineEntry(int index)
        {
            if (_editor == null || index < 0 || index >= _outlineEntries.Count)
            {
                return;
            }

            OutlineEntry entry = _outlineEntries[index];
            HideSuggestions();
            _editor.JumpToPosition(entry.NameStart);
            _focusCountdown = 1;
        }

        private void UpdateBreadcrumb()
        {
            if (_breadcrumbText == null)
            {
                return;
            }

            string className = GetIdentifierText(_classInput, "MyExpression");
            string fileName = SanitizeFileName(className) + ".cs";
            string currentMethod = _outlineCurrentIndex >= 0 && _outlineCurrentIndex < _outlineEntries.Count
                ? _outlineEntries[_outlineCurrentIndex].Name
                : null;

            string text = L.T("C# 表达式  › ", "C# Expressions  › ") + fileName + "  ›  " + className;
            if (!string.IsNullOrEmpty(currentMethod))
            {
                text += "  ›  " + currentMethod;
            }

            if (!string.Equals(_breadcrumbText.text, text, StringComparison.Ordinal))
            {
                _breadcrumbText.text = text;
            }
        }

        private float SidebarFont(float baseSize)
        {
            return baseSize;
        }

        private void BuildSearchView()
        {
            RectTransform view = CreateSidebarView("SEARCH");
            CreateSidebarHeader(view, L.T("搜索", "Search"));

            float primaryFont = PanelPrimaryFont();
            float secondaryFont = PanelSecondaryFont();
            float smallFont = PanelSmallFont();
            float inputHeight = Mathf.Ceil(primaryFont * 1.55f) + 6f;
            float searchTop = 40f;
            float scopeTop = searchTop + inputHeight + 6f;
            float scopeHeight = 28f;
            float replaceTop = scopeTop + scopeHeight + 6f;
            float replaceHeight = 32f;
            float summaryTop = replaceTop + replaceHeight + 6f;
            float summaryHeight = 22f;
            float resultsTop = summaryTop + summaryHeight + 6f;

            _searchInput = UiFactory.CreateInputField(
                view,
                "Search Input",
                VsCodeTheme.UiFont,
                primaryFont,
                false,
                L.T("搜索当前文件 / 所有类", "Search file or all classes"),
                VsCodeTheme.InputBackground,
                VsCodeTheme.TextPrimary,
                VsCodeTheme.TextFaint,
                8f,
                3f,
                false);
            RectTransform inputRect = _searchInput.GetComponent<RectTransform>();
            SetTopLeft(inputRect, 14f, searchTop, SidebarWidth - 28f, inputHeight);
            _searchInput.onValueChanged.AddListener(OnSearchChanged);

            float buttonFont = PanelButtonFont(Mathf.Min(secondaryFont, 16f));
            _searchCurrentButton = CreateFindButton(
                view,
                "Search Current",
                L.T("当前文件", "This file"),
                14f,
                -scopeTop,
                74f,
                scopeHeight,
                buttonFont,
                () => SetSearchScope(false));
            _searchAllButton = CreateFindButton(
                view,
                "Search All",
                L.T("所有类", "All classes"),
                92f,
                -scopeTop,
                58f,
                scopeHeight,
                buttonFont,
                () => SetSearchScope(true));
            _searchMatchCaseButton = CreateFindButton(
                view,
                "Search Match Case",
                "Aa",
                154f,
                -scopeTop,
                32f,
                scopeHeight,
                buttonFont,
                ToggleSearchMatchCase);
            _searchWholeWordButton = CreateFindButton(
                view,
                "Search Whole Word",
                "W",
                190f,
                -scopeTop,
                32f,
                scopeHeight,
                buttonFont,
                ToggleSearchWholeWord);

            _searchReplaceInput = UiFactory.CreateInputField(
                view,
                "Search Replace Input",
                VsCodeTheme.UiFont,
                Mathf.Clamp(primaryFont * 0.8f, 12f, 20f),
                false,
                L.T("替换为", "Replace with"),
                VsCodeTheme.InputBackground,
                VsCodeTheme.TextPrimary,
                VsCodeTheme.TextFaint,
                8f,
                3f,
                false);
            SetTopLeft(
                _searchReplaceInput.GetComponent<RectTransform>(),
                14f,
                replaceTop,
                148f,
                replaceHeight);
            _searchReplaceAllButton = CreateFindButton(
                view,
                "Search Replace All",
                L.T("全部替换", "Replace all"),
                166f,
                -replaceTop,
                80f,
                replaceHeight,
                PanelButtonFont(Mathf.Clamp(smallFont, 12f, 15.5f)),
                ReplaceAllInSearchScope);

            _searchSummary = UiFactory.CreateText(
                view,
                "Search Summary",
                L.T("输入关键词搜索", "Type to search"),
                VsCodeTheme.UiFont,
                smallFont,
                VsCodeTheme.TextMuted,
                TextAlignmentOptions.Left,
                false);
            SetTopLeft(
                _searchSummary.rectTransform,
                14f,
                summaryTop,
                SidebarWidth - 28f,
                summaryHeight);
            _searchSummary.overflowMode = TextOverflowModes.Ellipsis;

            RectTransform content;
            ScrollRect scroll = CreateScrollArea(view, resultsTop, 10f, out content);
            scroll.inertia = false;
            scroll.viewport.offsetMax = new Vector2(-SearchScrollbarWidth - 2f, -resultsTop);
            scroll.verticalScrollbar = CreateListScrollbar(
                view, resultsTop, 10f, Scrollbar.Direction.BottomToTop, SearchScrollbarWidth);
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            content.gameObject.name = "Search Results";
            _searchResultsContent = content;
            UpdateSearchScopeVisuals();
        }

        private void BuildSourceControlView()
        {
            RectTransform view = CreateSidebarView("SOURCE CONTROL");
            CreateSidebarHeader(view, "SOURCE CONTROL");

            Image icon = UiFactory.CreateImage(view, "Source Control Icon", VsCodeTheme.TextFaint);
            icon.sprite = VsCodeIcons.Get(VsCodeIcon.SourceControl);
            icon.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            icon.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            icon.rectTransform.pivot = new Vector2(0.5f, 1f);
            icon.rectTransform.anchoredPosition = new Vector2(0f, -70f);
            icon.rectTransform.sizeDelta = new Vector2(42f, 42f);

            TextMeshProUGUI label = UiFactory.CreateText(
                view,
                "Source Control Text",
                "No source control providers registered.",
                VsCodeTheme.UiFont,
                11f,
                VsCodeTheme.TextMuted,
                TextAlignmentOptions.Center);
            label.rectTransform.anchorMin = new Vector2(0f, 1f);
            label.rectTransform.anchorMax = new Vector2(1f, 1f);
            label.rectTransform.pivot = new Vector2(0.5f, 1f);
            label.rectTransform.anchoredPosition = new Vector2(0f, -128f);
            label.rectTransform.sizeDelta = new Vector2(-40f, 32f);
            label.enableWordWrapping = true;
        }

        private void BuildApiView()
        {
            RectTransform view = CreateSidebarView("API REFERENCE");
            CreateSidebarHeader(view, "API REFERENCE");

            TextMeshProUGUI hint = UiFactory.CreateText(
                view,
                "Api Hint",
                "Click an entry to insert it at the caret.",
                VsCodeTheme.UiFont,
                9.5f,
                VsCodeTheme.TextMuted,
                TextAlignmentOptions.Left);
            SetTopLeft(hint.rectTransform, 14f, 42f, SidebarWidth - 28f, 18f);

            RectTransform content;
            CreateScrollArea(view, 64f, 8f, out content);
            content.gameObject.name = "Api Entries";

            foreach (VzSnippet snippet in VzApiSnippets.All)
            {
                CreateSnippetRow(content, snippet, false);
            }
        }

        private void CreateSidebarHeader(RectTransform view, string title)
        {
            TextMeshProUGUI label = UiFactory.CreateText(
                view,
                title + " Header",
                title,
                VsCodeTheme.UiFont,
                SidebarFont(11.5f),
                VsCodeTheme.TextPrimary,
                TextAlignmentOptions.Left);
            SetTopLeft(label.rectTransform, 14f, 0f, SidebarWidth - 28f, 35f);

            CreateDivider(view, 35f);
        }

        private TMP_InputField CreatePropertyField(
            RectTransform parent,
            float y,
            string label,
            string placeholder)
        {
            TextMeshProUGUI text = UiFactory.CreateText(
                parent,
                label,
                label,
                VsCodeTheme.UiFont,
                SidebarFont(9.5f),
                VsCodeTheme.TextDim,
                TextAlignmentOptions.TopLeft);
            SetTopLeft(text.rectTransform, 14f, y, SidebarWidth - 28f, 14f);
            text.characterSpacing = 0.5f;

            TMP_InputField input = UiFactory.CreateInputField(
                parent,
                label,
                VsCodeTheme.UiFont,
                PanelButtonFont(Mathf.Clamp(12.5f * UiFactory.FontScale, 13f, 16f)),
                false,
                placeholder,
                VsCodeTheme.InputBackground,
                VsCodeTheme.TextPrimary,
                VsCodeTheme.TextFaint,
                8f,
                2f);
            SetTopLeft(input.GetComponent<RectTransform>(), 14f, y + 16f, SidebarWidth - 28f, 26f);
            return input;
        }

        private TextMeshProUGUI CreateSymbolRow(
            RectTransform parent,
            float y,
            Color color,
            string letter,
            string label,
            Action onClick,
            float indent = 0f)
        {
            RectTransform row = TopLeft(
                parent,
                "Symbol " + label,
                14f + indent,
                y,
                SidebarWidth - 28f - indent,
                21f);
            Image background = row.gameObject.AddComponent<Image>();
            background.color = Transparent;
            background.sprite = null;
            background.raycastTarget = true;

            Button button = row.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            if (onClick != null)
            {
                button.onClick.AddListener(() => onClick());
            }

            HoverTint hover = row.gameObject.AddComponent<HoverTint>();
            hover.Target = background;
            hover.NormalColor = Transparent;
            hover.HoverColor = VsCodeTheme.HoverBackground;

            Image badge = UiFactory.CreateImage(row, "Badge", color);
            badge.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            badge.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            badge.rectTransform.pivot = new Vector2(0f, 0.5f);
            badge.rectTransform.anchoredPosition = new Vector2(4f, 0f);
            badge.rectTransform.sizeDelta = new Vector2(14f, 14f);

            TextMeshProUGUI badgeText = UiFactory.CreateText(
                badge.rectTransform,
                "Badge Letter",
                letter,
                VsCodeTheme.UiFont,
                SidebarFont(8.5f),
                VsCodeTheme.EditorBackground,
                TextAlignmentOptions.Center);
            badgeText.rectTransform.anchorMin = Vector2.zero;
            badgeText.rectTransform.anchorMax = Vector2.one;
            badgeText.rectTransform.offsetMin = Vector2.zero;
            badgeText.rectTransform.offsetMax = Vector2.zero;
            badgeText.fontStyle = FontStyles.Bold;

            TextMeshProUGUI text = UiFactory.CreateText(
                row,
                "Symbol Name",
                label,
                VsCodeTheme.UiFont,
                SidebarFont(12f),
                VsCodeTheme.TextPrimary,
                TextAlignmentOptions.Left);
            PlaceLeft(text.rectTransform, 24f, 0f, SidebarWidth - 70f - indent, 21f);
            return text;
        }

        private SnippetGroupNode CreateSnippetGroup(
            RectTransform parent,
            VzSnippetGroup group,
            int depth)
        {
            SnippetGroupNode node = new SnippetGroupNode
            {
                Group = group,
                Expanded = group.Expanded
            };

            Image chevron;
            node.Header = CreateSnippetHeader(
                parent,
                group.Title,
                () => ToggleSnippetGroup(node),
                depth,
                out chevron);
            node.Chevron = chevron;

            foreach (VzSnippetGroup child in group.Groups)
            {
                node.Groups.Add(CreateSnippetGroup(parent, child, depth + 1));
            }

            return node;
        }

        private void ToggleSnippetGroup(SnippetGroupNode node)
        {
            node.Expanded = !node.Expanded;
            RefreshSnippetVisibility();
            RelayoutExplorer();
        }

        // The explorer owns the only scroll viewport. Position visible snippet rows in
        // the same content as the file list and outline, even when built off-screen.
        private void RefreshSnippetVisibility()
        {
            float y = 0f;
            foreach (SnippetGroupNode group in _snippetGroupRoots)
            {
                LayoutSnippetGroup(group, true, 0, ref y);
            }

            _snippetSection.ContentHeight = y;
        }

        private void LayoutSnippetGroup(SnippetGroupNode node, bool visible, int depth, ref float y)
        {
            node.Header.gameObject.SetActive(visible);
            if (visible)
            {
                float height = depth == 0 ? 26f : 24f;
                SetTopLeft(node.Header, 0f, y, SidebarWidth, height);
                node.Chevron.sprite = VsCodeIcons.Get(
                    node.Expanded ? VsCodeIcon.ChevronDown : VsCodeIcon.ChevronRight);
                y += height;
            }

            bool expanded = visible && node.Expanded;
            // Most categories stay closed. Build their buttons only on first expansion.
            if (expanded && node.Rows.Count == 0)
            {
                RectTransform parent = (RectTransform)node.Header.parent;
                foreach (VzSnippet snippet in node.Group.Snippets)
                {
                    node.Rows.Add(CreateSnippetRow(parent, snippet, true, depth));
                }
            }

            int rowIndex = 0;
            foreach (SnippetGroupNode child in node.Groups)
            {
                while (rowIndex < node.Rows.Count && rowIndex < child.Group.PrecedingSnippetCount)
                {
                    LayoutSnippetRow(node.Rows[rowIndex++], expanded, ref y);
                }

                LayoutSnippetGroup(child, expanded, depth + 1, ref y);
            }

            while (rowIndex < node.Rows.Count)
            {
                LayoutSnippetRow(node.Rows[rowIndex++], expanded, ref y);
            }
        }

        private static void LayoutSnippetRow(RectTransform row, bool visible, ref float y)
        {
            row.gameObject.SetActive(visible);
            if (visible)
            {
                SetTopLeft(row, 0f, y, SidebarWidth, 24f);
                y += 24f;
            }
        }

        private RectTransform CreateSnippetHeader(
            RectTransform parent,
            string title,
            Action onClick,
            int depth,
            out Image chevron)
        {
            RectTransform row = UiFactory.CreateRect("Snippet Header " + title, parent);
            float indent = depth * 12f;
            Image background = row.gameObject.AddComponent<Image>();
            background.color = Transparent;
            background.sprite = null;
            background.raycastTarget = true;

            Button button = row.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            if (onClick != null)
            {
                button.onClick.AddListener(() => onClick());
            }

            HoverTint hover = row.gameObject.AddComponent<HoverTint>();
            hover.Target = background;
            hover.NormalColor = Transparent;
            hover.HoverColor = VsCodeTheme.HoverBackground;

            chevron = UiFactory.CreateImage(row, "Snippet Chevron", VsCodeTheme.TextMuted);
            chevron.sprite = VsCodeIcons.Get(VsCodeIcon.ChevronDown);
            chevron.rectTransform.anchorMin = new Vector2(0f, 1f);
            chevron.rectTransform.anchorMax = new Vector2(0f, 1f);
            chevron.rectTransform.pivot = new Vector2(0f, 1f);
            chevron.rectTransform.anchoredPosition = new Vector2(
                8f + indent,
                depth == 0 ? -7f : -6.5f);
            chevron.rectTransform.sizeDelta = new Vector2(12f, 12f);

            TextMeshProUGUI text = UiFactory.CreateText(
                row,
                "Snippet Header Label",
                title,
                VsCodeTheme.UiFont,
                depth == 0 ? SidebarFont(11.5f) : SidebarFont(10.5f),
                depth == 0 ? VsCodeTheme.TextPrimary : VsCodeTheme.TextMuted,
                TextAlignmentOptions.Left);
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = new Vector2(26f + indent, 0f);
            text.rectTransform.offsetMax = new Vector2(-12f, 0f);
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.fontStyle = FontStyles.Bold;
            return row;
        }

        private RectTransform CreateSnippetRow(
            RectTransform parent,
            VzSnippet snippet,
            bool manual,
            int depth = 0)
        {
            RectTransform row = UiFactory.CreateRect("Snippet " + snippet.Trigger, parent);
            if (!manual)
            {
                LayoutElement layout = row.gameObject.AddComponent<LayoutElement>();
                layout.preferredHeight = layout.minHeight = 24f;
            }

            Image background = row.gameObject.AddComponent<Image>();
            background.color = Transparent;
            background.sprite = null;
            background.raycastTarget = true;

            Button button = row.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => InsertSnippet(snippet));

            HoverTint hover = row.gameObject.AddComponent<HoverTint>();
            hover.Target = background;
            hover.NormalColor = Transparent;
            hover.HoverColor = VsCodeTheme.HoverBackground;

            TextMeshProUGUI text = UiFactory.CreateText(
                row,
                "Snippet Label",
                snippet.Trigger,
                VsCodeTheme.CodeFont,
                SidebarFont(12f),
                VsCodeTheme.CodeVariable,
                TextAlignmentOptions.Left);
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = new Vector2(38f + depth * 12f, 0f);
            text.rectTransform.offsetMax = new Vector2(-12f, 0f);
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.richText = false;
            return row;
        }

        private void BuildEditorGroup()
        {
            _editorGroup = UiFactory.CreateRect("Editor Group", _body);
            _editorGroup.anchorMin = Vector2.zero;
            _editorGroup.anchorMax = Vector2.one;
            _editorGroup.offsetMin = new Vector2(ActivityBarWidth + SidebarWidth, 0f);
            _editorGroup.offsetMax = Vector2.zero;

            Image background = _editorGroup.gameObject.AddComponent<Image>();
            background.color = VsCodeTheme.EditorBackground;
            background.sprite = null;
            background.raycastTarget = true;

            BuildTabBar();
            BuildBreadcrumbs();
            BuildStatusBar();
            BuildProblemsPanel();
            BuildCodeHost();
            StyleStatusToggle(_wrapButton, L.T("自动换行", "Wrap"), _editor.WordWrap);
            BuildSuggestionPanel();
            BuildFindPanel();
        }

        private void BuildTabBar()
        {
            _tabBar = UiFactory.CreateRect("Tab Bar", _editorGroup);
            _tabBar.anchorMin = new Vector2(0f, 1f);
            _tabBar.anchorMax = new Vector2(1f, 1f);
            _tabBar.pivot = new Vector2(0.5f, 1f);
            _tabBar.offsetMin = new Vector2(0f, -TabBarHeight);
            _tabBar.offsetMax = Vector2.zero;

            Image background = _tabBar.gameObject.AddComponent<Image>();
            background.color = VsCodeTheme.TabBarBackground;
            background.sprite = null;
            background.raycastTarget = true;

            BuildFileTabs();
        }

        private void BuildBreadcrumbs()
        {
            _breadcrumbBar = UiFactory.CreateRect("Breadcrumbs", _editorGroup);
            _breadcrumbBar.anchorMin = new Vector2(0f, 1f);
            _breadcrumbBar.anchorMax = new Vector2(1f, 1f);
            _breadcrumbBar.pivot = new Vector2(0.5f, 1f);
            _breadcrumbBar.offsetMin = new Vector2(0f, -TabBarHeight - BreadcrumbHeight);
            _breadcrumbBar.offsetMax = new Vector2(0f, -TabBarHeight);

            _breadcrumbText = UiFactory.CreateText(
                _breadcrumbBar,
                "Breadcrumb Text",
                L.T("C# 表达式  › MyExpression.cs  › MyExpression  › Evaluate", "C# Expressions  › MyExpression.cs  › MyExpression  › Evaluate"),
                VsCodeTheme.UiFont,
                10.5f,
                VsCodeTheme.TextDim,
                TextAlignmentOptions.Left);
            _breadcrumbText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _breadcrumbText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _breadcrumbText.rectTransform.offsetMin = new Vector2(14f, 0f);
            _breadcrumbText.rectTransform.offsetMax = new Vector2(-14f, 0f);
            _breadcrumbText.overflowMode = TextOverflowModes.Ellipsis;
            _breadcrumbText.raycastTarget = true;
            Button symbols = _breadcrumbText.gameObject.AddComponent<Button>();
            symbols.targetGraphic = _breadcrumbText;
            symbols.navigation = new Navigation { mode = Navigation.Mode.None };
            symbols.onClick.AddListener(() => OpenQuickOpen(QuickOpenMode.Symbols));
        }

        private void BuildStatusBar()
        {
            _statusBar = UiFactory.CreateRect("Status Bar", _window);
            _statusBar.anchorMin = new Vector2(0f, 0f);
            _statusBar.anchorMax = new Vector2(1f, 0f);
            _statusBar.pivot = new Vector2(0.5f, 0f);
            _statusBar.offsetMin = Vector2.zero;
            _statusBar.offsetMax = new Vector2(0f, StatusBarHeight);

            Image background = _statusBar.gameObject.AddComponent<Image>();
            background.color = VsCodeTheme.StatusBarBackground;
            background.sprite = null;
            background.raycastTarget = true;

            var runtime = UiFactory.CreateButton(_statusBar, "Runtime Errors", "", VsCodeTheme.UiFont,
                11f, Transparent, VsCodeTheme.SelectedBackground, VsCodeTheme.TextBright,
                () => ShowReference(ReferencePage.Runtime));
            PlaceLeft((RectTransform)runtime.transform, 0f, 0f, 104f, StatusBarHeight);
            _runtimeBadge = runtime.GetComponentInChildren<TMP_Text>();
            _runtimeBadge.fontSizeMax = 14f;

            _compileStatusIcon = UiFactory.CreateImage(_statusBar, "Compile Status Icon", VsCodeTheme.TextMuted);
            _compileStatusIcon.sprite = VsCodeIcons.Get(VsCodeIcon.Check);
            _compileStatusIcon.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            _compileStatusIcon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            _compileStatusIcon.rectTransform.pivot = new Vector2(0f, 0.5f);
            _compileStatusIcon.rectTransform.anchoredPosition = new Vector2(108f, 0f);
            _compileStatusIcon.rectTransform.sizeDelta = new Vector2(15f, 15f);
            _compileStatusIcon.gameObject.SetActive(false);

            _compileStatusText = UiFactory.CreateText(
                _statusBar,
                "Compile Status",
                L.T("未编译", "Not compiled"),
                VsCodeTheme.UiFont,
                10.5f,
                VsCodeTheme.TextBright,
                TextAlignmentOptions.Left);
            _compileStatusText.richText = false;
            _compileStatusText.overflowMode = TextOverflowModes.Ellipsis;
            _compileStatusText.enableWordWrapping = false;

            _liveCheckText = UiFactory.CreateText(
                _statusBar,
                "Live Check",
                L.T("实时检查：正常", "Live check OK"),
                VsCodeTheme.UiFont,
                PanelSmallFont(),
                VsCodeTheme.StatusMuted,
                TextAlignmentOptions.Left,
                false);
            _liveCheckText.richText = false;
            _liveCheckText.overflowMode = TextOverflowModes.Ellipsis;

            _autoCompileButton = CreateFindButton(
                _statusBar,
                "Auto Compile Toggle",
                string.Empty,
                0f,
                0f,
                112f,
                StatusBarHeight,
                PanelButtonFont(Mathf.Min(PanelSmallFont(), 16f)),
                ToggleAutoCompile);
            PlaceRight((RectTransform)_autoCompileButton.transform, 250f, 0f, 112f, StatusBarHeight);
            StyleStatusToggle(_autoCompileButton, L.T("自动编译", "Auto build"), _autoCompile);

            _wrapButton = CreateFindButton(_statusBar, "Word Wrap", string.Empty, 0f, 0f,
                106f, StatusBarHeight, PanelButtonFont(Mathf.Min(PanelSmallFont(), 16f)), ToggleWordWrap);
            PlaceRight((RectTransform)_wrapButton.transform, 366f, 0f, 106f, StatusBarHeight);

            _lineColumnText = UiFactory.CreateText(
                _statusBar,
                "Line Column",
                L.T("行 1, 列 1", "Ln 1, Col 1"),
                VsCodeTheme.UiFont,
                10.5f,
                VsCodeTheme.TextBright,
                TextAlignmentOptions.Right);
            PlaceRight(_lineColumnText.rectTransform, 102f, 0f, 140f, StatusBarHeight);
            _lineColumnText.overflowMode = TextOverflowModes.Ellipsis;
            _lineColumnText.raycastTarget = true;
            Button positionButton = _lineColumnText.gameObject.AddComponent<Button>();
            positionButton.targetGraphic = _lineColumnText;
            positionButton.navigation = new Navigation { mode = Navigation.Mode.None };
            positionButton.onClick.AddListener(GoToLine);

            _problemBadge = UiFactory.CreateImage(_statusBar, "Problem Badge", VsCodeTheme.Hex("#A1260D"));
            _problemBadge.rectTransform.anchorMin = new Vector2(1f, 0.5f);
            _problemBadge.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            _problemBadge.rectTransform.pivot = new Vector2(1f, 0.5f);
            _problemBadge.rectTransform.anchoredPosition = new Vector2(-10f, 0f);
            _problemBadge.rectTransform.sizeDelta = new Vector2(82f, 18f);
            _problemBadge.raycastTarget = true;

            Button badgeButton = _problemBadge.gameObject.AddComponent<Button>();
            badgeButton.targetGraphic = _problemBadge;
            badgeButton.transition = Selectable.Transition.None;
            badgeButton.navigation = new Navigation { mode = Navigation.Mode.None };
            badgeButton.onClick.AddListener(ShowProblemsFromBadge);

            _problemBadgeText = UiFactory.CreateText(
                _problemBadge.rectTransform,
                "Problem Badge Text",
                L.T("1 个错误", "1 error"),
                VsCodeTheme.UiFont,
                9.5f,
                VsCodeTheme.TextBright,
                TextAlignmentOptions.Center);
            _problemBadgeText.rectTransform.anchorMin = Vector2.zero;
            _problemBadgeText.rectTransform.anchorMax = Vector2.one;
            _problemBadgeText.rectTransform.offsetMin = Vector2.zero;
            _problemBadgeText.rectTransform.offsetMax = Vector2.zero;

            _problemBadge.gameObject.SetActive(false);
        }

        private void BuildProblemsPanel()
        {
            _problemsPanel = UiFactory.CreateRect("Problems", _editorGroup);
            _problemsPanel.anchorMin = new Vector2(0f, 0f);
            _problemsPanel.anchorMax = new Vector2(1f, 0f);
            _problemsPanel.pivot = new Vector2(0.5f, 0f);
            _problemsPanel.offsetMin = Vector2.zero;
            _problemsPanel.offsetMax = new Vector2(0f, ProblemsHeight);

            Image background = _problemsPanel.gameObject.AddComponent<Image>();
            background.color = VsCodeTheme.EditorBackground;
            background.sprite = null;
            background.raycastTarget = true;
            _problemsPanel.gameObject.AddComponent<RectMask2D>();

            Image topBorder = UiFactory.CreateImage(_problemsPanel, "Problems Border", VsCodeTheme.StrongBorder);
            topBorder.rectTransform.anchorMin = new Vector2(0f, 1f);
            topBorder.rectTransform.anchorMax = new Vector2(1f, 1f);
            topBorder.rectTransform.pivot = new Vector2(0.5f, 1f);
            topBorder.rectTransform.anchoredPosition = Vector2.zero;
            topBorder.rectTransform.sizeDelta = new Vector2(0f, 1f);

            _problemsTitle = UiFactory.CreateText(
                _problemsPanel,
                "Problems Title",
                L.T("问题", "Problems"),
                VsCodeTheme.UiFont,
                10.5f,
                VsCodeTheme.TextBright,
                TextAlignmentOptions.Left);
            _problemsTitle.rectTransform.anchorMin = new Vector2(0f, 1f);
            _problemsTitle.rectTransform.anchorMax = Vector2.one;
            _problemsTitle.rectTransform.offsetMin = new Vector2(14f, -30f);
            _problemsTitle.rectTransform.offsetMax = new Vector2(-38f, 0f);
            _problemsTitle.overflowMode = TextOverflowModes.Ellipsis;

            Button close = UiFactory.CreateButton(
                _problemsPanel,
                "Problems Close",
                "×",
                VsCodeTheme.UiFont,
                14f,
                Transparent,
                VsCodeTheme.HoverBackground,
                VsCodeTheme.TextPrimary,
                CollapseProblems);
            RectTransform closeRect = close.GetComponent<RectTransform>();
            SetTopLeft(closeRect, 0f, 0f, 32f, 28f);
            closeRect.anchorMin = closeRect.anchorMax = closeRect.pivot = Vector2.one;
            closeRect.anchoredPosition = new Vector2(-6f, 0f);
            _problemsList = CreateListViewport(_problemsPanel, 30f, 5f, out _problemsScroll);
            _problemsScroll.viewport.offsetMin = new Vector2(12f, 5f);
            _problemsScroll.viewport.offsetMax = new Vector2(-14f, -30f);

            _problemsPanel.gameObject.SetActive(false);
        }

        private void BuildCodeHost()
        {
            _codeHost = UiFactory.CreateRect("Code Host", _editorGroup);
            _codeHost.anchorMin = Vector2.zero;
            _codeHost.anchorMax = Vector2.one;
            _codeHost.offsetMin = Vector2.zero;
            _codeHost.offsetMax = new Vector2(0f, -TabBarHeight - BreadcrumbHeight);

            if (_editor != null)
            {
                _editor.transform.SetParent(_codeHost, false);
                return;
            }
            RectTransform editorRect = UiFactory.CreateRect("Editor", _codeHost);
            editorRect.anchorMin = Vector2.zero;
            editorRect.anchorMax = Vector2.one;
            editorRect.offsetMin = Vector2.zero;
            editorRect.offsetMax = Vector2.zero;

            _editor = editorRect.gameObject.AddComponent<CodeEditorControl>();
            _editor.Initialize(VsCodeTheme.CodeFont, GetEditorFontSize());
            _editor.TextChanged += OnEditorTextChanged;
            _editor.KeyHandler = HandleEditorKey;
            _editor.DefinitionRequested = GoToDefinition;
            _editor.ViewChanged = HideSuggestions;
        }

        private void BuildSuggestionPanel()
        {
            _suggestionPanel = UiFactory.CreateRect("Suggestions", _codeHost);
            _suggestionPanel.anchorMin = new Vector2(0f, 1f);
            _suggestionPanel.anchorMax = new Vector2(0f, 1f);
            _suggestionPanel.pivot = new Vector2(0f, 1f);
            _suggestionPanel.anchoredPosition = new Vector2(CodeEditorControl.GutterWidth + 8f, -8f);
            _suggestionPanel.sizeDelta = new Vector2(380f, 120f);

            Image background = _suggestionPanel.gameObject.AddComponent<Image>();
            background.color = VsCodeTheme.SidebarBackground;
            background.sprite = null;
            background.raycastTarget = true;

            Outline outline = _suggestionPanel.gameObject.AddComponent<Outline>();
            outline.effectColor = VsCodeTheme.StrongBorder;
            outline.effectDistance = new Vector2(1f, 1f);

            _suggestionsTitle = UiFactory.CreateText(
                _suggestionPanel,
                "Suggestions Title",
                L.T("代码补全", "Suggestions"),
                VsCodeTheme.UiFont,
                8.5f,
                VsCodeTheme.TextMuted,
                TextAlignmentOptions.Left);
            SetTopLeft(_suggestionsTitle.rectTransform, 10f, 2f, 160f, 20f);
            _suggestionsTitle.overflowMode = TextOverflowModes.Ellipsis;
            _suggestionsTitle.richText = false;

            TextMeshProUGUI hint = UiFactory.CreateText(
                _suggestionPanel,
                "Suggestions Hint",
                L.T("Tab / Enter 插入", "Tab / Enter to insert"),
                VsCodeTheme.UiFont,
                8.5f,
                VsCodeTheme.TextMuted,
                TextAlignmentOptions.Right);
            hint.rectTransform.anchorMin = new Vector2(1f, 1f);
            hint.rectTransform.anchorMax = new Vector2(1f, 1f);
            hint.rectTransform.pivot = new Vector2(1f, 1f);
            hint.rectTransform.anchoredPosition = new Vector2(-10f, -2f);
            hint.rectTransform.sizeDelta = new Vector2(140f, 20f);

            _suggestionPanel.gameObject.SetActive(false);
        }

        private RectTransform CreateFixedScrollArea(
            RectTransform parent,
            float x,
            float y,
            float width,
            float height,
            out ScrollRect scroll)
        {
            RectTransform viewport = TopLeft(parent, "Viewport", x, y, width, height);
            viewport.gameObject.AddComponent<RectMask2D>();
            Image background = viewport.gameObject.AddComponent<Image>();
            background.color = Transparent;
            background.sprite = null;
            background.raycastTarget = true;

            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;

            RectTransform content = UiFactory.CreateRect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0f, 0f);
            scroll.content = content;
            return content;
        }

        private void BuildQuickOpenPanel()
        {
            _quickOpenOverlay = UiFactory.CreateRect("Quick Open Overlay", _window);
            _quickOpenOverlay.anchorMin = Vector2.zero;
            _quickOpenOverlay.anchorMax = Vector2.one;
            _quickOpenOverlay.offsetMin = Vector2.zero;
            _quickOpenOverlay.offsetMax = Vector2.zero;

            Image dim = _quickOpenOverlay.gameObject.AddComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, 0.35f);
            dim.sprite = null;
            dim.raycastTarget = true;

            Button backdrop = _quickOpenOverlay.gameObject.AddComponent<Button>();
            backdrop.targetGraphic = dim;
            backdrop.transition = Selectable.Transition.None;
            backdrop.navigation = new Navigation { mode = Navigation.Mode.None };
            backdrop.onClick.AddListener(() => CloseQuickOpen(true));

            _quickOpenPanel = UiFactory.CreateRect("Quick Open Panel", _quickOpenOverlay);
            _quickOpenPanel.anchorMin = new Vector2(0.5f, 1f);
            _quickOpenPanel.anchorMax = new Vector2(0.5f, 1f);
            _quickOpenPanel.pivot = new Vector2(0.5f, 1f);
            _quickOpenPanel.anchoredPosition = new Vector2(0f, -48f);
            _quickOpenPanel.sizeDelta = new Vector2(780f, 510f);

            Image background = _quickOpenPanel.gameObject.AddComponent<Image>();
            background.color = VsCodeTheme.SidebarBackground;
            background.sprite = null;
            background.raycastTarget = true;

            Outline outline = _quickOpenPanel.gameObject.AddComponent<Outline>();
            outline.effectColor = VsCodeTheme.StrongBorder;
            outline.effectDistance = new Vector2(1f, 1f);

            _quickOpenTitle = UiFactory.CreateText(
                _quickOpenPanel,
                "Quick Open Title",
                L.T("快速打开", "Quick Open"),
                VsCodeTheme.UiFont,
                PanelSecondaryFont(),
                VsCodeTheme.TextMuted,
                TextAlignmentOptions.Left,
                false);
            SetTopLeft(_quickOpenTitle.rectTransform, 14f, 8f, 752f, 24f);
            _quickOpenTitle.overflowMode = TextOverflowModes.Ellipsis;

            float inputHeight = Mathf.Ceil(PanelPrimaryFont() * 1.55f) + 6f;
            _quickOpenInput = UiFactory.CreateInputField(
                _quickOpenPanel,
                "Quick Open Input",
                VsCodeTheme.UiFont,
                PanelPrimaryFont(),
                false,
                L.T("输入类名、方法或命令…", "Type a class, method or command…"),
                VsCodeTheme.InputBackground,
                VsCodeTheme.TextPrimary,
                VsCodeTheme.TextFaint,
                8f,
                4f,
                false);
            SetTopLeft(
                _quickOpenInput.GetComponent<RectTransform>(),
                12f,
                36f,
                756f,
                inputHeight);
            _quickOpenInput.onValueChanged.AddListener(OnQuickOpenQueryChanged);

            float rowTop = 36f + inputHeight + 10f;
            const float rowHeight = 32f;
            const float rowWidth = 764f - SearchScrollbarWidth;
            for (int i = 0; i < QuickOpenVisibleRows; i++)
            {
                RectTransform row = TopLeft(
                    _quickOpenPanel,
                    "Quick Row " + i,
                    8f,
                    rowTop + i * rowHeight,
                    rowWidth,
                    rowHeight);
                Image rowBackground = row.gameObject.AddComponent<Image>();
                rowBackground.color = Transparent;
                rowBackground.sprite = null;
                rowBackground.raycastTarget = true;

                Button button = row.gameObject.AddComponent<Button>();
                button.targetGraphic = rowBackground;
                button.transition = Selectable.Transition.None;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                int rowIndex = i;
                button.onClick.AddListener(() => ActivateQuickOpenRow(rowIndex));

                HoverTint hover = row.gameObject.AddComponent<HoverTint>();
                hover.Target = rowBackground;
                hover.NormalColor = Transparent;
                hover.HoverColor = VsCodeTheme.HoverBackground;
                hover.HoverChanged = entered =>
                {
                    if (!entered || _quickOpenMode != QuickOpenMode.Templates) return;
                    int index = _quickOpenOffset + rowIndex;
                    if (index == _quickOpenIndex || index >= _quickOpenFiltered.Count) return;
                    _quickOpenIndex = index;
                    RefreshQuickOpenRows();
                };

                TextMeshProUGUI title = UiFactory.CreateText(
                    row,
                    "Quick Row Title",
                    string.Empty,
                    VsCodeTheme.UiFont,
                    PanelSecondaryFont(),
                    VsCodeTheme.TextPrimary,
                    TextAlignmentOptions.Left,
                    false);
                PlaceLeft(title.rectTransform, 10f, 0f, 380f, 32f);
                title.overflowMode = TextOverflowModes.Ellipsis;

                TextMeshProUGUI detail = UiFactory.CreateText(
                    row,
                    "Quick Row Detail",
                    string.Empty,
                    VsCodeTheme.UiFont,
                    PanelSmallFont(),
                    VsCodeTheme.TextMuted,
                    TextAlignmentOptions.Right,
                    false);
                PlaceLeft(detail.rectTransform, 396f, 0f, rowWidth - 406f, rowHeight);
                detail.overflowMode = TextOverflowModes.Ellipsis;

                row.gameObject.SetActive(false);
                _quickOpenRows.Add(new QuickOpenRow
                {
                    Root = row,
                    Background = rowBackground,
                    Hover = hover,
                    Button = button,
                    Title = title,
                    Detail = detail
                });
            }

            float rowsBottom = rowTop + QuickOpenVisibleRows * rowHeight;
            _quickOpenPanel.sizeDelta = new Vector2(780f, rowsBottom + 34f);
            _templatePreview = UiFactory.CreateText(
                _quickOpenPanel, "Template Preview", string.Empty, VsCodeTheme.UiFont,
                PanelSmallFont(), VsCodeTheme.TextPrimary, TextAlignmentOptions.Left, false);
            _templatePreview.richText = false;
            _templatePreview.enableWordWrapping = true;
            _templatePreview.enableAutoSizing = true;
            _templatePreview.fontSizeMax = Mathf.Max(14f, PanelSmallFont());
            _templatePreview.fontSizeMin = 11f;
            _templatePreview.paragraphSpacing = 20f;
            _templatePreview.overflowMode = TextOverflowModes.Ellipsis;
            _templatePreview.gameObject.SetActive(false);
            _quickOpenScrollbar = CreateListScrollbar(
                _quickOpenPanel, rowTop, 34f, Scrollbar.Direction.TopToBottom, SearchScrollbarWidth);
            _quickOpenScrollbar.onValueChanged.AddListener(value =>
                ScrollQuickOpenTo(Mathf.RoundToInt(value * (_quickOpenFiltered.Count - QuickOpenVisibleRows))));
            _quickOpenScrollbar.gameObject.AddComponent<ScrollbarInputFocus>().Input = _quickOpenInput;
            _quickOpenPanel.gameObject.AddComponent<ScrollWheelHandler>().Scrolled = ScrollQuickOpen;
            _quickOpenInput.gameObject.AddComponent<ScrollWheelHandler>().Scrolled = ScrollQuickOpen;
            _quickOpenHint = UiFactory.CreateText(
                _quickOpenPanel,
                "Quick Open Hint",
                L.T("↑↓ 选择 · Enter 确认 · Esc 取消", "↑↓ Select · Enter Open · Esc Cancel"),
                VsCodeTheme.UiFont,
                PanelSmallFont(),
                VsCodeTheme.TextMuted,
                TextAlignmentOptions.Left,
                false);
            SetTopLeft(
                _quickOpenHint.rectTransform,
                14f,
                rowsBottom + 4f,
                752f,
                22f);

            _quickOpenOverlay.gameObject.SetActive(false);
        }

        private void BuildFindPanel()
        {
            // Match the configured code font size minus two (clamped), and size the
            // bar/inputs so the larger font is not clipped.
            float editorFont = GetEditorFontSize();
            float findFont = Mathf.Clamp(editorFont - 2f, 11f, 30f);
            float smallFont = Mathf.Clamp(findFont * 0.75f, 10f, 20f);
            float buttonFont = smallFont / Mathf.Max(0.01f, UiFactory.FontScale);
            float inputHeight = Mathf.Ceil(findFont * 1.55f) + 6f;
            const float topPad = 6f;
            const float gap = 4f;
            float inputWidth = Mathf.Clamp(findFont * 11f, 220f, 360f);
            float countWidth = Mathf.Clamp(smallFont * 4.2f, 56f, 90f);
            float toggleWidth = Mathf.Clamp(smallFont * 2.1f, 34f, 48f);
            float replaceButtonWidth = Mathf.Clamp(smallFont * 3.3f + 18f, 72f, 110f);
            float replaceAllWidth = Mathf.Clamp(smallFont * 5.4f + 18f, 104f, 150f);

            float row1Width = 8f + toggleWidth + gap + inputWidth + gap + countWidth + gap +
                              toggleWidth + gap + toggleWidth + gap + toggleWidth + gap +
                              toggleWidth + gap + toggleWidth + 8f;
            float row2Width = 8f + inputWidth + gap + replaceButtonWidth + gap +
                              replaceAllWidth + 8f;
            _findPanelWidth = Mathf.Max(row1Width, row2Width);
            _findPanelFindHeight = topPad + inputHeight + topPad;
            _findPanelReplaceHeight = topPad + inputHeight + gap + inputHeight + topPad;

            _findPanel = UiFactory.CreateRect("Find Panel", _codeHost);
            _findPanel.anchorMin = new Vector2(1f, 1f);
            _findPanel.anchorMax = new Vector2(1f, 1f);
            _findPanel.pivot = new Vector2(1f, 1f);
            _findPanel.anchoredPosition = new Vector2(-24f, -8f);
            _findPanel.sizeDelta = new Vector2(_findPanelWidth, _findPanelFindHeight);

            Image background = _findPanel.gameObject.AddComponent<Image>();
            background.color = VsCodeTheme.SidebarBackground;
            background.sprite = null;
            background.raycastTarget = true;

            Outline outline = _findPanel.gameObject.AddComponent<Outline>();
            outline.effectColor = VsCodeTheme.StrongBorder;
            outline.effectDistance = new Vector2(1f, 1f);

            float x = 8f;
            float rowY = -topPad;
            _findReplaceArrowButton = CreateFindButton(
                _findPanel,
                "Replace Toggle",
                "▶",
                x,
                rowY,
                toggleWidth,
                inputHeight,
                buttonFont,
                ToggleFindReplace);
            x += toggleWidth + gap;

            _findInput = UiFactory.CreateInputField(
                _findPanel,
                "Find Input",
                VsCodeTheme.UiFont,
                findFont,
                false,
                L.T("查找当前文件", "Find in file"),
                VsCodeTheme.InputBackground,
                VsCodeTheme.TextPrimary,
                VsCodeTheme.TextMuted,
                8f,
                3f,
                false);
            RectTransform findRect = _findInput.GetComponent<RectTransform>();
            PlaceTopLeft(findRect, x, rowY, inputWidth, inputHeight);
            _findInput.onValueChanged.AddListener(OnFindQueryChanged);
            x += inputWidth + gap;

            _findCountText = UiFactory.CreateText(
                _findPanel,
                "Find Count",
                "0/0",
                VsCodeTheme.UiFont,
                smallFont,
                VsCodeTheme.TextMuted,
                TextAlignmentOptions.Left,
                false);
            PlaceTopLeft(_findCountText.rectTransform, x, rowY, countWidth, inputHeight);
            x += countWidth + gap;

            _matchCaseButton = CreateFindButton(
                _findPanel,
                "Match Case",
                "Aa",
                x,
                rowY,
                toggleWidth,
                inputHeight,
                buttonFont,
                ToggleMatchCase);
            x += toggleWidth + gap;
            _wholeWordButton = CreateFindButton(
                _findPanel,
                "Whole Word",
                "W",
                x,
                rowY,
                toggleWidth,
                inputHeight,
                buttonFont,
                ToggleWholeWord);
            x += toggleWidth + gap;
            _findPrevButton = CreateFindButton(
                _findPanel,
                "Find Previous",
                "↑",
                x,
                rowY,
                toggleWidth,
                inputHeight,
                buttonFont,
                () =>
                {
                    FindStep(-1);
                    FocusAuxInput(_findInput, false);
                });
            x += toggleWidth + gap;
            _findNextButton = CreateFindButton(
                _findPanel,
                "Find Next",
                "↓",
                x,
                rowY,
                toggleWidth,
                inputHeight,
                buttonFont,
                () =>
                {
                    FindStep(1);
                    FocusAuxInput(_findInput, false);
                });
            x += toggleWidth + gap;
            _findCloseButton = CreateFindButton(
                _findPanel,
                "Find Close",
                "×",
                x,
                rowY,
                toggleWidth,
                inputHeight,
                buttonFont,
                () => CloseFind(true));

            _findReplaceRow = UiFactory.CreateRect("Replace Row", _findPanel);
            _findReplaceRow.anchorMin = new Vector2(0f, 1f);
            _findReplaceRow.anchorMax = new Vector2(0f, 1f);
            _findReplaceRow.pivot = new Vector2(0f, 1f);
            _findReplaceRow.anchoredPosition = new Vector2(
                0f,
                -(topPad + inputHeight + gap));
            _findReplaceRow.sizeDelta = new Vector2(_findPanelWidth, inputHeight);

            _replaceInput = UiFactory.CreateInputField(
                _findReplaceRow,
                "Replace Input",
                VsCodeTheme.UiFont,
                findFont,
                false,
                L.T("替换为", "Replace with"),
                VsCodeTheme.InputBackground,
                VsCodeTheme.TextPrimary,
                VsCodeTheme.TextMuted,
                8f,
                3f,
                false);
            RectTransform replaceRect = _replaceInput.GetComponent<RectTransform>();
            PlaceTopLeft(replaceRect, 8f, 0f, inputWidth, inputHeight);
            float replaceX = 8f + inputWidth + gap;
            _replaceButton = CreateFindButton(
                _findReplaceRow,
                "Replace",
                L.T("替换", "Replace"),
                replaceX,
                0f,
                replaceButtonWidth,
                inputHeight,
                buttonFont,
                ReplaceCurrentMatch);
            replaceX += replaceButtonWidth + gap;
            _replaceAllButton = CreateFindButton(
                _findReplaceRow,
                "Replace All",
                L.T("全部替换", "Replace all"),
                replaceX,
                0f,
                replaceAllWidth,
                inputHeight,
                buttonFont,
                ReplaceAllMatches);

            _findReplaceRow.gameObject.SetActive(false);
            _findPanel.gameObject.SetActive(false);
            SetFindToggleVisual(_matchCaseButton, false);
            SetFindToggleVisual(_wholeWordButton, false);
            UpdateFindReplaceArrow();
            _auxKeyHandler = HandleAuxKey;
            CodeEditorControl.AuxKeyHandler = _auxKeyHandler;
        }

        private Button CreateFindButton(
            Transform parent,
            string name,
            string label,
            float x,
            float y,
            float width,
            float height,
            float fontSize,
            Action action)
        {
            Button button = UiFactory.CreateButton(
                parent,
                name,
                label,
                VsCodeTheme.UiFont,
                fontSize,
                Transparent,
                VsCodeTheme.HoverBackground,
                VsCodeTheme.TextPrimary,
                action);
            RectTransform rect = button.GetComponent<RectTransform>();
            PlaceTopLeft(rect, x, y, width, height);
            TextMeshProUGUI text = button.GetComponentInChildren<TextMeshProUGUI>(true);
            if (text != null)
            {
                text.rectTransform.offsetMin = new Vector2(2f, 0f);
                text.rectTransform.offsetMax = new Vector2(-2f, 0f);
            }

            return button;
        }

        private static void PlaceTopLeft(
            RectTransform rect,
            float x,
            float y,
            float width,
            float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private bool HandleAuxKey(TMP_InputField input, Event evt)
        {
            if (input == _shortcutFilter)
            {
                if (evt != null && evt.type == EventType.KeyDown && evt.keyCode == KeyCode.Escape &&
                    _confirmDialog == null && string.IsNullOrEmpty(Input.compositionString))
                {
                    CloseReference();
                    return true;
                }
                return false;
            }

            // The TMP patch is shared with the game. Only claim keys from our own fields.
            if (input != _quickOpenInput && input != _findInput && input != _replaceInput &&
                input != _searchInput && input != _searchReplaceInput && input != _nameInput &&
                input != _classInput && input != _methodInput)
            {
                return false;
            }

            if (_confirmDialog != null || _referenceOverlay.gameObject.activeSelf)
            {
                return true;
            }

            if (evt == null || evt.type != EventType.KeyDown)
            {
                return false;
            }

            if (!string.IsNullOrEmpty(Input.compositionString))
            {
                return false;
            }

            bool ctrl = evt.control || evt.command;
            if (_quickOpenVisible && input == _quickOpenInput)
            {
                if (evt.keyCode == KeyCode.Escape)
                {
                    CloseQuickOpen(true);
                    return true;
                }

                if (evt.keyCode == KeyCode.UpArrow)
                {
                    MoveQuickOpen(-1);
                    return true;
                }

                if (evt.keyCode == KeyCode.DownArrow)
                {
                    MoveQuickOpen(1);
                    return true;
                }

                if (evt.keyCode == KeyCode.Tab)
                {
                    MoveQuickOpen(evt.shift ? -1 : 1);
                    return true;
                }

                if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
                {
                    ActivateQuickOpenSelection();
                    return true;
                }

                if (ctrl)
                {
                    if (evt.keyCode == KeyCode.A ||
                        evt.keyCode == KeyCode.C ||
                        evt.keyCode == KeyCode.V ||
                        evt.keyCode == KeyCode.X ||
                        evt.keyCode == KeyCode.Backspace ||
                        evt.keyCode == KeyCode.Delete)
                    {
                        return false;
                    }

                    if (evt.keyCode == KeyCode.P)
                    {
                        OpenQuickOpen(_quickOpenMode == QuickOpenMode.Commands
                            ? QuickOpenMode.QuickOpen
                            : QuickOpenMode.Commands);
                        return true;
                    }

                    if (evt.keyCode == KeyCode.F)
                    {
                        bool global = evt.shift;
                        CloseQuickOpen(false);
                        if (global)
                        {
                            OpenGlobalSearch();
                        }
                        else
                        {
                            OpenFind(false);
                        }

                        return true;
                    }

                    return true;
                }

                return false;
            }

            if (HandleWorkbenchShortcut(evt))
            {
                return true;
            }

            bool isFind = input == _findInput;
            bool isReplace = input == _replaceInput;
            if (!isFind && !isReplace)
            {
                return false;
            }

            if (ctrl && evt.keyCode == KeyCode.F)
            {
                if (evt.shift)
                {
                    OpenGlobalSearch();
                    return true;
                }

                OpenFind(false);
                return true;
            }

            if (ctrl && evt.keyCode == KeyCode.P)
            {
                OpenQuickOpen(evt.shift
                    ? QuickOpenMode.Commands
                    : QuickOpenMode.QuickOpen);
                return true;
            }

            if (ctrl)
            {
                if (evt.keyCode == KeyCode.S)
                {
                    HideSuggestions();
                    Save();
                    return true;
                }

                if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
                {
                    Compile();
                    return true;
                }

                // Let TMP handle its native clipboard/selection shortcuts; consume other
                // Ctrl chords so TMP does not append their control character.
                if (evt.keyCode == KeyCode.A ||
                    evt.keyCode == KeyCode.C ||
                    evt.keyCode == KeyCode.V ||
                    evt.keyCode == KeyCode.X ||
                    evt.keyCode == KeyCode.Backspace ||
                    evt.keyCode == KeyCode.Delete)
                {
                    return false;
                }

                return true;
            }

            if (evt.keyCode == KeyCode.Escape)
            {
                CloseFind(true);
                return true;
            }

            if (evt.keyCode == KeyCode.F3)
            {
                FindStep(evt.shift ? -1 : 1);
                return true;
            }

            if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
            {
                if (isFind)
                {
                    FindStep(evt.shift ? -1 : 1);
                }
                else if (evt.shift)
                {
                    FindStep(-1);
                }
                else
                {
                    ReplaceCurrentMatch();
                }

                return true;
            }

            return false;
        }

        private void OpenQuickOpen(QuickOpenMode mode, List<QuickOpenItem> choices = null)
        {
            if (_quickOpenOverlay == null || _confirmDialog != null)
            {
                return;
            }

            HideSuggestions();
            _focusCountdown = 0;
            _quickOpenMode = mode;
            _quickOpenVisible = true;
            _quickOpenOverlay.gameObject.SetActive(true);
            _quickOpenOverlay.SetAsLastSibling();
            _quickOpenTitle.text = mode == QuickOpenMode.Templates
                ? L.T("从模板新建类", "New class from template")
                : (mode == QuickOpenMode.Commands ? L.T("命令面板", "Command Palette") : L.T("快速打开", "Quick Open"));
            TextMeshProUGUI placeholder = _quickOpenInput.placeholder as TextMeshProUGUI;
            if (placeholder != null)
            {
                placeholder.text = mode == QuickOpenMode.Templates
                    ? L.T("搜索模板名称或用途…", "Search templates by name or purpose…")
                    : (mode == QuickOpenMode.Commands
                        ? L.T("输入命令…", "Type a command…")
                        : L.T("输入类名、方法或命令…", "Type a class, method or command…"));
            }

            if (mode == QuickOpenMode.Symbols)
            {
                _quickOpenTitle.text = L.T("转到符号 · ", "Go to Symbol · ") + GetIdentifierText(_classInput, "MyExpression") + ".cs";
                if (placeholder != null)
                {
                    placeholder.text = L.T("输入当前文件的类名或方法名…", "Type a class or method in this file…");
                }
            }

            if (_referenceOverlay.gameObject.activeSelf)
            {
                _referenceOverlay.gameObject.SetActive(false);
                RestoreActivity();
            }

            if (mode == QuickOpenMode.Definitions)
            {
                _quickOpenTitle.text = L.T("选择要跳转的定义", "Choose a definition");
                if (placeholder != null) placeholder.text = L.T("筛选文件或声明…", "Filter files or declarations…");
                _quickOpenItems.Clear();
                _quickOpenItems.AddRange(choices);
            }
            else
            {
                BuildQuickOpenItems(mode);
            }
            _quickOpenInput.SetTextWithoutNotify(string.Empty);
            FilterQuickOpenItems();
            FocusAuxInput(_quickOpenInput, true);
        }

        private void CloseQuickOpen(bool focusEditor)
        {
            if (!_quickOpenVisible)
            {
                return;
            }

            _quickOpenVisible = false;
            if (_quickOpenOverlay != null)
            {
                _quickOpenOverlay.gameObject.SetActive(false);
            }

            if (!focusEditor)
            {
                return;
            }

            if (_findVisible)
            {
                FocusAuxInput(_findReplaceVisible ? _replaceInput : _findInput, false);
            }
            else if (_editor != null)
            {
                _editor.Focus();
                _focusCountdown = 1;
            }
        }

        private void OnQuickOpenQueryChanged(string value)
        {
            if (!_quickOpenVisible)
            {
                return;
            }

            FilterQuickOpenItems();
        }

        private void BuildQuickOpenItems(QuickOpenMode mode)
        {
            _quickOpenItems.Clear();
            if (mode == QuickOpenMode.Templates)
            {
                var templates = CodeTemplates.All;
                for (int i = 0; i < templates.Length; i++)
                {
                    CodeTemplate template = templates[i];
                    _quickOpenItems.Add(new QuickOpenItem
                    {
                        Title = template.Title,
                        Detail = template.Description,
                        Preview = template.Usage + "\n" + template.Result,
                        Action = () => CreateClassFromTemplate(template)
                    });
                }

                return;
            }

            if (mode == QuickOpenMode.Symbols)
            {
                // Parse on request as the last keystroke can still be pending in TMP.
                foreach (OutlineEntry entry in CodeOutline.Parse(_editor.Text))
                {
                    int position = entry.NameStart;
                    _quickOpenItems.Add(new QuickOpenItem
                    {
                        Title = entry.Name,
                        Detail = (entry.Kind == OutlineKind.Class ? L.T("类型", "Type") : L.T("方法", "Method")) + L.T(" · 第 ", " · Line ") + entry.Line + L.T(" 行", ""),
                        Action = () => _editor.JumpToPosition(position)
                    });
                }

                return;
            }

            if (mode == QuickOpenMode.QuickOpen)
            {
                List<VZCodeCSharpExpression> definitions = GetDefinitionList();
                for (int d = 0; d < definitions.Count; d++)
                {
                    VZCodeCSharpExpression definition = definitions[d];
                    string className = GetEffectiveClassName(definition);
                    VZCodeCSharpExpression capturedDefinition = definition;
                    _quickOpenItems.Add(new QuickOpenItem
                    {
                        Title = className + ".cs",
                        Detail = L.T("类", "Class"),
                        Action = () => OpenQuickOpenTarget(capturedDefinition, -1)
                    });

                    List<OutlineEntry> outline = CodeOutline.Parse(GetEffectiveCode(definition));
                    for (int m = 0; m < outline.Count; m++)
                    {
                        OutlineEntry entry = outline[m];
                        if (entry.Kind != OutlineKind.Method)
                        {
                            continue;
                        }

                        int position = entry.NameStart;
                        _quickOpenItems.Add(new QuickOpenItem
                        {
                            Title = entry.Name,
                            Detail = className + L.T(" › 方法", " › Method"),
                            Action = () => OpenQuickOpenTarget(capturedDefinition, position)
                        });
                    }
                }
            }

            AddQuickOpenCommand(L.T("新建类", "New class"), CreateNewClass);
            AddQuickOpenCommand(L.T("从模板新建类…", "New class from template…"), OpenTemplatePicker);
            AddQuickOpenCommand(L.T("复制当前类", "Duplicate current class"), DuplicateCurrentClass);
            AddQuickOpenCommand(L.T("从 C# 文件导入类", "Import class from C# file"), ImportClassFromFile);
            AddQuickOpenCommand(L.T("导出当前类为 C# 文件", "Export class as C# file"), ExportCurrentClass);
            AddQuickOpenCommand(L.T("从文件夹批量导入 C# 文件", "Import C# files from folder"), ImportClassesFromFolder);
            AddQuickOpenCommand(L.T("打开 VZCode 数据文件夹", "Open VZCode data folder"), OpenDataFolder);
            AddQuickOpenCommand(L.T("删除当前类", "Delete current class"), DeleteCurrentClass);
            AddQuickOpenCommand(L.T("格式化文档（Shift+Alt+F）", "Format document (Shift+Alt+F)"), FormatDocument);
            AddQuickOpenCommand(L.T("查找（Ctrl+F）", "Find (Ctrl+F)"), () => OpenFind(false));
            AddQuickOpenCommand(L.T("替换（Ctrl+H）", "Replace (Ctrl+H)"), () => OpenFind(true));
            AddQuickOpenCommand(L.T("显示或隐藏侧栏（Ctrl+B）", "Toggle sidebar (Ctrl+B)"), ToggleSidebar);
            AddQuickOpenCommand(L.T("资源管理器（Ctrl+Shift+E）", "Explorer (Ctrl+Shift+E)"), ShowEditorView);
            AddQuickOpenCommand(L.T("查看运行时错误", "Show runtime errors"), () => ShowReference(ReferencePage.Runtime));
            AddQuickOpenCommand(L.T("切换问题面板（Ctrl+Shift+M）", "Toggle problems (Ctrl+Shift+M)"), ShowProblemsFromBadge);
            AddQuickOpenCommand(L.T("全局搜索（Ctrl+Shift+F）", "Search all files (Ctrl+Shift+F)"), OpenGlobalSearch);
            AddQuickOpenCommand(L.T("转到当前文件的符号（Ctrl+Shift+O）", "Go to symbol in file (Ctrl+Shift+O)"), () => OpenQuickOpen(QuickOpenMode.Symbols));
            AddQuickOpenCommand(L.T("跳转到行（Ctrl+G）", "Go to line (Ctrl+G)"), GoToLine);
            AddQuickOpenCommand(L.T("跳转到定义（F12 / Ctrl+单击）", "Go to definition (F12 / Ctrl+click)"), () => GoToDefinition(_editor.CaretPosition));
            AddQuickOpenCommand(L.T("切换自动换行（Alt+Z）", "Toggle word wrap (Alt+Z)"), ToggleWordWrap);
            AddQuickOpenCommand(L.T("折叠当前代码块（Ctrl+Shift+[）", "Fold block (Ctrl+Shift+[)"), () => FoldCurrent(true));
            AddQuickOpenCommand(L.T("展开当前代码块（Ctrl+Shift+]）", "Unfold block (Ctrl+Shift+])"), () => FoldCurrent(false));
            AddQuickOpenCommand(L.T("展开全部代码块", "Unfold all blocks"), _editor.ExpandAll);
            AddQuickOpenCommand(L.T("切换自动编译", "Toggle automatic compilation"), ToggleAutoCompile);
            AddQuickOpenCommand(L.T("编辑器设置", "Editor settings"), () => ShowReference(ReferencePage.Settings));
            AddQuickOpenCommand(L.T("查看教程", "Open tutorial"), () => ShowReference(ReferencePage.Tutorial));
            AddQuickOpenCommand(L.T("查看快捷键（F1）", "Keyboard shortcuts (F1)"), () => ShowReference(ReferencePage.Shortcuts));
            AddQuickOpenCommand(L.T("编译（Ctrl+Enter）", "Compile (Ctrl+Enter)"), Compile);
            AddQuickOpenCommand(L.T("保存（Ctrl+S）", "Save (Ctrl+S)"), Save);
        }

        private void AddQuickOpenCommand(string title, Action action)
        {
            _quickOpenItems.Add(new QuickOpenItem
            {
                Title = title,
                Detail = L.T("命令", "Command"),
                Action = action,
                IsCommand = true
            });
        }

        private void FilterQuickOpenItems()
        {
            _quickOpenIndex = 0;
            _quickOpenOffset = 0;
            _quickOpenWheelRemainder = 0f;
            string query = _quickOpenInput == null
                ? string.Empty
                : (_quickOpenInput.text ?? string.Empty).Trim();
            bool commandsOnly = _quickOpenMode == QuickOpenMode.QuickOpen && query.StartsWith(">", StringComparison.Ordinal);
            if (commandsOnly)
            {
                query = query.Substring(1).TrimStart();
            }

            _quickOpenFiltered.Clear();
            if (query.Length == 0 && !commandsOnly)
            {
                _quickOpenFiltered.AddRange(_quickOpenItems);
            }
            else
            {
                List<QuickOpenItem> prefix = new List<QuickOpenItem>();
                List<QuickOpenItem> contains = new List<QuickOpenItem>();
                for (int i = 0; i < _quickOpenItems.Count; i++)
                {
                    QuickOpenItem item = _quickOpenItems[i];
                    if (commandsOnly && !item.IsCommand)
                    {
                        continue;
                    }

                    string title = item.Title ?? string.Empty;
                    string detail = item.Detail ?? string.Empty;
                    if (title.StartsWith(query, StringComparison.OrdinalIgnoreCase))
                    {
                        prefix.Add(item);
                    }
                    else if (title.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                             detail.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                             (item.Preview != null && item.Preview.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0))
                    {
                        contains.Add(item);
                    }
                }

                _quickOpenFiltered.AddRange(prefix);
                _quickOpenFiltered.AddRange(contains);
            }

            int count = _quickOpenFiltered.Count;
            int maxOffset = count - QuickOpenVisibleRows;
            _quickOpenScrollbar.gameObject.SetActive(maxOffset > 0);
            _quickOpenScrollbar.SetValueWithoutNotify(0f);
            if (maxOffset > 0)
            {
                _quickOpenScrollbar.numberOfSteps = maxOffset + 1;
                _quickOpenScrollbar.size = Mathf.Max(0.05f, QuickOpenVisibleRows / (float)count);
            }

            RefreshQuickOpenRows();
        }

        private void ScrollQuickOpen(float delta)
        {
            _quickOpenWheelRemainder -= delta * 3f;
            int rows = (int)_quickOpenWheelRemainder;
            _quickOpenWheelRemainder -= rows;
            ScrollQuickOpenTo(_quickOpenOffset + rows);
        }

        private void ScrollQuickOpenTo(int offset)
        {
            int maxOffset = _quickOpenFiltered.Count - QuickOpenVisibleRows;
            if (maxOffset <= 0)
            {
                return;
            }

            offset = Mathf.Clamp(offset, 0, maxOffset);
            if (offset == _quickOpenOffset)
            {
                return;
            }

            // Keep Enter tied to a visible item when the old selection leaves the list.
            _quickOpenOffset = offset;
            _quickOpenIndex = Mathf.Clamp(_quickOpenIndex, offset, offset + QuickOpenVisibleRows - 1);
            RefreshQuickOpenRows();
        }

        private void RefreshQuickOpenRows()
        {
            int count = _quickOpenFiltered.Count;
            int maxOffset = count - QuickOpenVisibleRows;
            if (maxOffset > 0)
            {
                // Keyboard navigation only scrolls when it crosses the visible rows.
                _quickOpenOffset = Mathf.Clamp(_quickOpenOffset,
                    _quickOpenIndex - QuickOpenVisibleRows + 1, _quickOpenIndex);
                _quickOpenScrollbar.SetValueWithoutNotify(_quickOpenOffset / (float)maxOffset);
            }

            for (int i = 0; i < _quickOpenRows.Count; i++)
            {
                QuickOpenRow row = _quickOpenRows[i];
                int itemIndex = _quickOpenOffset + i;
                bool hasItem = itemIndex >= 0 && itemIndex < count;
                row.Root.gameObject.SetActive(hasItem);
                if (!hasItem)
                {
                    continue;
                }

                QuickOpenItem item = _quickOpenFiltered[itemIndex];
                bool selected = itemIndex == _quickOpenIndex;
                row.Title.richText = false;
                row.Title.text = item.Title ?? string.Empty;
                row.Detail.text = item.Detail ?? string.Empty;
                row.Background.color = selected
                    ? VsCodeTheme.SelectedBackground
                    : Transparent;
                if (row.Hover != null)
                {
                    row.Hover.NormalColor = selected
                        ? VsCodeTheme.SelectedBackground
                        : Transparent;
                    row.Hover.HoverColor = VsCodeTheme.HoverBackground;
                }

                row.Title.color = selected ? VsCodeTheme.TextBright : VsCodeTheme.TextPrimary;
                row.Detail.color = selected ? VsCodeTheme.TextPrimary : VsCodeTheme.TextMuted;
            }

            // Use the free rows below the template list without covering other quick-open results.
            if (_templatePreview != null)
            {
                bool show = _quickOpenMode == QuickOpenMode.Templates && count > 0 &&
                    count <= _quickOpenRows.Count - 4;
                _templatePreview.gameObject.SetActive(show);
                if (show)
                {
                    float top = -_quickOpenRows[count].Root.anchoredPosition.y + 8f;
                    SetTopLeft(_templatePreview.rectTransform, 18f, top, 744f, 112f);
                    _templatePreview.text = _quickOpenFiltered[_quickOpenIndex].Preview;
                }
            }

            if (_quickOpenHint != null)
            {
                if (count == 0)
                {
                    _quickOpenHint.text = L.T("没有匹配项", "No results");
                }
                else if (count > QuickOpenVisibleRows)
                {
                    _quickOpenHint.text =
                        L.T("共 ", "") + count + L.T(" 项 · 滚轮浏览 · ↑↓ 选择 · Enter 确认 · Esc 取消", " results · Scroll to browse · ↑↓ Select · Enter Open · Esc Cancel");
                }
                else
                {
                    _quickOpenHint.text = L.T("↑↓ 选择 · Enter 确认 · Esc 取消", "↑↓ Select · Enter Open · Esc Cancel");
                }
            }
        }

        private void MoveQuickOpen(int delta)
        {
            int count = _quickOpenFiltered.Count;
            if (count == 0)
            {
                return;
            }

            _quickOpenIndex = (_quickOpenIndex + delta) % count;
            if (_quickOpenIndex < 0)
            {
                _quickOpenIndex += count;
            }

            RefreshQuickOpenRows();
        }

        private void ActivateQuickOpenRow(int rowIndex)
        {
            int itemIndex = _quickOpenOffset + rowIndex;
            if (itemIndex < 0 || itemIndex >= _quickOpenFiltered.Count)
            {
                return;
            }

            _quickOpenIndex = itemIndex;
            ActivateQuickOpenSelection();
        }

        private void ActivateQuickOpenSelection()
        {
            if (_quickOpenFiltered.Count == 0)
            {
                return;
            }

            int index = Mathf.Clamp(_quickOpenIndex, 0, _quickOpenFiltered.Count - 1);
            QuickOpenItem item = _quickOpenFiltered[index];
            CloseQuickOpen(false);
            if (item == null || item.Action == null)
            {
                return;
            }

            try
            {
                item.Action();
            }
            catch (Exception ex)
            {
                Debug.LogError("[VZCode] Quick open action failed: " + ex);
                ShowTransientStatus(L.T("操作失败：", "Action failed: ") + ex.Message, VsCodeTheme.StatusError, 4f);
            }
        }

        private void OpenQuickOpenTarget(VZCodeCSharpExpression definition, int position)
        {
            if (definition == null)
            {
                return;
            }

            if (!ReferenceEquals(definition, _expression))
            {
                if (!SwitchToDefinition(definition))
                {
                    return;
                }
            }

            if (_editor != null && position >= 0)
            {
                _editor.JumpToPosition(
                    Mathf.Clamp(position, 0, (_editor.Text ?? string.Empty).Length));
            }

            _focusCountdown = 1;
        }

        private void OpenGlobalSearch()
        {
            if (_confirmDialog != null)
            {
                return;
            }

            _referenceOverlay.gameObject.SetActive(false);

            _focusCountdown = 0;
            EnsureSidebarVisible();
            SetSidebarView("SEARCH");
            SelectActivity(_searchActivity);
            _searchAllClasses = true;
            UpdateSearchScopeVisuals();
            if (_searchInput != null)
            {
                string selected = _editor == null ? string.Empty : _editor.GetSelectedText();
                if (!string.IsNullOrEmpty(selected) &&
                    selected.IndexOf('\n') < 0 &&
                    selected.IndexOf('\r') < 0)
                {
                    _searchInput.text = selected;
                }
                else if (string.IsNullOrEmpty(_searchInput.text) && _editor != null)
                {
                    string word = _editor.GetWordAtCaret();
                    if (!string.IsNullOrEmpty(word))
                    {
                        _searchInput.text = word;
                    }
                }

                _searchInput.ActivateInputField();
            }

            RefreshSearchResultsNow();
        }

        private void GoToLine()
        {
            if (_editor == null)
            {
                return;
            }

            string code = _editor.Text ?? string.Empty;
            int lineCount = code.Split('\n').Length;
            try
            {
                InputDialogScript dialog = Game.Instance.UserInterface.CreateInputDialog(
                    _window != null ? (Transform)_window : transform);
                dialog.MessageText = L.T("跳转到行（1 - ", "Go to line (1 - ") + lineCount + L.T("）", ")");
                dialog.InputPlaceholderText = L.T("行号", "Line");
                dialog.OkayButtonText = L.T("跳转", "Go");
                dialog.CancelButtonText = L.T("取消", "Cancel");
                dialog.MaxLength = 8;
                dialog.OkayClicked += delegate(InputDialogScript d)
                {
                    int line;
                    if (int.TryParse((d.InputText ?? string.Empty).Trim(), out line))
                    {
                        JumpToLine(Mathf.Clamp(line, 1, lineCount));
                    }

                    d.Close();
                };
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[VZCode] Failed to show go-to-line dialog: " + ex.Message);
            }
        }

        private void JumpToLine(int line)
        {
            if (_editor == null)
            {
                return;
            }

            HideSuggestions();
            int index = _editor.GetIndexForLineColumn(Mathf.Max(1, line), 1);
            _editor.JumpToPosition(index);
            _focusCountdown = 1;
        }

        private void FormatDocument()
        {
            if (_editor == null)
            {
                return;
            }

            HideSuggestions();
            string code = _editor.Text ?? string.Empty;
            string formatted = CodeFormatter.Format(code);
            if (string.Equals(code, formatted, StringComparison.Ordinal))
            {
                ShowTransientStatus(L.T("文档格式已经整齐。", "Already formatted."), VsCodeTheme.StatusMuted, 2f);
                _editor.Focus();
                return;
            }

            int caret = Mathf.Clamp(_editor.CaretPosition, 0, formatted.Length);
            _editor.ReplaceRange(0, code.Length, formatted, true);
            _editor.SetCaretSilently(Mathf.Clamp(caret, 0, formatted.Length));
            _outlineDirty = true;
            _searchDirty = true;
            _searchAt = Time.unscaledTime + 0.12f;
            MarkDraftsDirty();
            ShowTransientStatus(L.T("文档已格式化。", "Document formatted."), VsCodeTheme.StatusSuccess, 2f);
            _editor.Focus();
            _focusCountdown = 1;
        }

        private void ScheduleLiveChecks(float syntaxDelay = 0.25f)
        {
            _liveCheckDirty = true;
            _liveCheckAt = Time.unscaledTime + syntaxDelay;
            if (_autoCompile)
            {
                _autoCompileDirty = true;
                _autoCompileAt = Time.unscaledTime + _autoCompileDelay;
            }
        }

        private void RunLiveSyntaxCheck()
        {
            if (_editor == null)
            {
                return;
            }

            List<CodeDiagnostics.Issue> issues = CodeDiagnostics.Check(_editor.Text ?? string.Empty);
            if (issues == null || issues.Count == 0)
            {
                _liveCheckMessage = L.T("实时检查：正常", "Live check OK");
                _liveCheckColor = VsCodeTheme.StatusMuted;
            }
            else
            {
                CodeDiagnostics.Issue first = issues[0];
                _liveCheckMessage = L.T("实时检查：", "Live check: ") + first.Message +
                    (first.Line > 0 ? L.T("（行 ", " (line ") + first.Line + L.T("）", ")") : string.Empty);
                _liveCheckColor = VsCodeTheme.StatusError;
            }

            UpdateLiveCheckLabel();
        }

        private void RunAutoCompileCheck()
        {
            if (_editor == null)
            {
                return;
            }

            string className = NormalizeIdentifier(
                _classInput == null ? null : _classInput.text,
                null);
            string rawMethod = _methodInput == null ? string.Empty : _methodInput.text.Trim();
            bool library = string.IsNullOrEmpty(rawMethod);
            string methodName = library ? string.Empty : NormalizeIdentifier(rawMethod, null);
            if (className == null)
            {
                _liveCheckMessage = L.T("实时检查：类名无效", "Live check: invalid class name");
                _liveCheckColor = VsCodeTheme.StatusError;
                UpdateLiveCheckLabel();
                return;
            }

            if (!library && methodName == null)
            {
                _liveCheckMessage = L.T("实时检查：方法名无效", "Live check: invalid method name");
                _liveCheckColor = VsCodeTheme.StatusError;
                UpdateLiveCheckLabel();
                return;
            }

            try
            {
                CheckEditorCode(_editor.Text ?? string.Empty, className, methodName, true);
            }
            catch (Exception ex)
            {
                _liveCheckMessage = L.T("实时检查：编译器异常", "Live check: compiler exception");
                _liveCheckColor = VsCodeTheme.StatusError;
                UpdateLiveCheckLabel();
                Debug.LogWarning("[VZCode] Auto compile check failed: " + ex.Message);
            }
        }

        private string CheckEditorCode(string code, string className, string methodName, bool automatic = false)
        {
            // A manual compile also satisfies the pending check for this edit.
            // Running it twice would allocate another Mono.CSharp assembly.
            _autoCompileDirty = false;
            var sources = BuildCompileSources(className, methodName, code);
            string error;
            var primary = new CSharpExpressionCompiler.ExpressionSource(code, className, methodName);
            if (!CSharpExpressionCompiler.TryCheckSources(sources, primary, automatic, out error))
            {
                SetAutoCompile(false);
                ShowTransientStatus(L.T("自动编译已暂停，可按 Ctrl+Enter 编译", "Auto build paused. Press Ctrl+Enter to compile."), VsCodeTheme.StatusWarning, 6f);
                return null;
            }
            if (!_autoCompile) return error;

            _liveCheckDirty = false;
            if (string.IsNullOrEmpty(error))
            {
                _liveCheckMessage = L.T("实时检查：通过", "Live check passed");
                _liveCheckColor = VsCodeTheme.StatusSuccess;
            }
            else
            {
                int errors = 0;
                foreach (string line in error.Split('\n'))
                {
                    if (line.IndexOf("error CS", StringComparison.OrdinalIgnoreCase) >= 0) errors++;
                }
                _liveCheckMessage = L.T("实时检查：", "Live check: ") + (errors > 0 ? errors + L.T(" 个错误", errors == 1 ? " error" : " errors") : L.T("有错误", "Errors")) +
                    L.T("（点编译查看详情）", " (Compile for details)");
                _liveCheckColor = VsCodeTheme.StatusError;
            }

            UpdateLiveCheckLabel();
            return error;
        }

        private void ToggleAutoCompile()
        {
            SetAutoCompile(!_autoCompile);
            _focusCountdown = 1;
        }

        private void SetAutoCompile(bool enabled)
        {
            if (enabled) CSharpExpressionCompiler.ResumeAutoCompile();
            _autoCompile = enabled;
            StyleStatusToggle(_autoCompileButton, L.T("自动编译", "Auto build"), enabled);
            if (_autoCompile)
            {
                _autoCompileDirty = true;
                _autoCompileAt = Time.unscaledTime + 0.2f;
            }
            else
            {
                _autoCompileDirty = false;
                RunLiveSyntaxCheck();
            }
        }

        private void UpdateLiveCheckLabel()
        {
            if (_liveCheckText == null)
            {
                return;
            }

            _liveCheckText.text = _liveCheckMessage ?? L.T("实时检查：正常", "Live check OK");
            _liveCheckText.color = _liveCheckColor;
        }

        private static string GetTelemetryDirectory()
        {
            return Path.Combine(GetDataDirectory(), "telemetry");
        }

        private void OpenFindFromButton()
        {
            OpenFind(false);
        }

        private void OpenFind(bool replaceMode, bool prefill = true)
        {
            if (_findPanel == null || _editor == null || _confirmDialog != null)
            {
                return;
            }

            if (_referenceOverlay.gameObject.activeSelf)
            {
                _referenceOverlay.gameObject.SetActive(false);
                RestoreActivity();
            }

            HideSuggestions();
            bool wasVisible = _findVisible && _findPanel.gameObject.activeSelf;
            _focusCountdown = 0;
            _findVisible = true;
            if (!wasVisible)
            {
                _findReplaceVisible = replaceMode;
            }
            else if (replaceMode)
            {
                _findReplaceVisible = true;
            }

            _findPanel.gameObject.SetActive(true);
            _findReplaceRow.gameObject.SetActive(_findReplaceVisible);
            _findPanel.sizeDelta = new Vector2(
                _findPanelWidth,
                _findReplaceVisible ? _findPanelReplaceHeight : _findPanelFindHeight);
            UpdateFindReplaceArrow();

            if (!wasVisible && prefill)
            {
                string initial = null;
                string selected = _editor.GetSelectedText();
                if (!string.IsNullOrEmpty(selected) &&
                    selected.IndexOf('\n') < 0 &&
                    selected.IndexOf('\r') < 0)
                {
                    initial = selected;
                }
                else
                {
                    string word = _editor.GetWordAtCaret();
                    if (!string.IsNullOrEmpty(word))
                    {
                        initial = word;
                    }
                }

                if (initial != null)
                {
                    _suppressFindRefresh = true;
                    _findInput.text = initial;
                    _suppressFindRefresh = false;
                }
            }

            FocusAuxInput(_findInput, true);
            RefreshFindMatches(!wasVisible);
        }

        private void CloseFind(bool focusEditor)
        {
            if (_findPanel == null)
            {
                return;
            }

            int matchStart = -1;
            int matchEnd = -1;
            if (_findCurrentIndex >= 0 && _findCurrentIndex < _findMatches.Count)
            {
                matchStart = _findMatches[_findCurrentIndex].Start;
                matchEnd = _findMatches[_findCurrentIndex].End;
            }

            _findPanel.gameObject.SetActive(false);
            _findReplaceRow.gameObject.SetActive(false);
            _findVisible = false;
            _findReplaceVisible = false;
            if (_editor != null)
            {
                _editor.SetSearchHighlights(null, -1);
            }

            if (focusEditor && _editor != null)
            {
                string code = _editor.Text ?? string.Empty;
                if (matchStart >= 0 && matchEnd >= 0 && matchEnd <= code.Length)
                {
                    _editor.RevealRange(matchStart, matchEnd);
                }
                else
                {
                    _editor.Focus();
                }

                _focusCountdown = 1;
            }
        }

        private void ToggleFindReplace()
        {
            if (_findPanel == null)
            {
                return;
            }

            if (!_findVisible)
            {
                OpenFind(true);
                return;
            }

            SetFindReplaceExpanded(!_findReplaceVisible);
            FocusAuxInput(_findInput, false);
        }

        private void SetFindReplaceExpanded(bool expanded)
        {
            if (_findPanel == null)
            {
                return;
            }

            _findReplaceVisible = expanded;
            _findReplaceRow.gameObject.SetActive(expanded);
            _findPanel.sizeDelta = new Vector2(
                _findPanelWidth,
                expanded ? _findPanelReplaceHeight : _findPanelFindHeight);
            UpdateFindReplaceArrow();
        }

        private void UpdateFindReplaceArrow()
        {
            if (_findReplaceArrowButton == null)
            {
                return;
            }

            TextMeshProUGUI label =
                _findReplaceArrowButton.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label != null)
            {
                label.text = _findReplaceVisible ? "▼" : "▶";
            }
        }

        private static void FocusAuxInput(TMP_InputField input, bool selectAll)
        {
            if (input == null)
            {
                return;
            }

            string text = input.text ?? string.Empty;
            int end = text.Length;
            int anchor = selectAll ? 0 : end;
            input.caretPosition = end;
            input.selectionAnchorPosition = anchor;
            input.selectionFocusPosition = end;
            input.stringPosition = end;
            input.selectionStringAnchorPosition = anchor;
            input.selectionStringFocusPosition = end;
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(input.gameObject);
            }

            input.ActivateInputField();
            input.ForceLabelUpdate();
        }

        private void OnFindQueryChanged(string value)
        {
            if (!_findVisible || _suppressFindRefresh)
            {
                return;
            }

            RefreshFindMatches(true);
        }

        private void ToggleMatchCase()
        {
            _findMatchCase = !_findMatchCase;
            SetFindToggleVisual(_matchCaseButton, _findMatchCase);
            RefreshFindMatches(false);
            FocusAuxInput(_findInput, false);
        }

        private void ToggleWholeWord()
        {
            _findWholeWord = !_findWholeWord;
            SetFindToggleVisual(_wholeWordButton, _findWholeWord);
            RefreshFindMatches(false);
            FocusAuxInput(_findInput, false);
        }

        private void SetFindToggleVisual(Button button, bool active)
        {
            if (button == null)
            {
                return;
            }

            Image image = button.targetGraphic as Image;
            if (image != null)
            {
                image.color = active ? VsCodeTheme.Accent : Transparent;
            }

            HoverTint hover = button.GetComponent<HoverTint>();
            if (hover != null)
            {
                hover.NormalColor = active ? VsCodeTheme.Accent : Transparent;
                hover.HoverColor = active
                    ? VsCodeTheme.AccentHover
                    : VsCodeTheme.HoverBackground;
            }

            TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label != null)
            {
                label.color = active ? VsCodeTheme.TextBright : VsCodeTheme.TextMuted;
            }
        }

        private void FindStep(int delta)
        {
            if (_editor == null || _findInput == null)
            {
                return;
            }

            if (_findMatches.Count == 0)
            {
                RefreshFindMatches(false);
                if (_findMatches.Count == 0)
                {
                    return;
                }
            }

            int count = _findMatches.Count;
            if (_findCurrentIndex < 0)
            {
                _findCurrentIndex = delta >= 0 ? 0 : count - 1;
            }
            else
            {
                _findCurrentIndex = ((_findCurrentIndex + delta) % count + count) % count;
            }

            UpdateFindHighlightsAndScroll(true);
            UpdateFindCount();
        }

        private void RefreshFindMatches(bool fromCaret, int preferStart = -1, bool scroll = true)
        {
            if (_editor == null || _findInput == null)
            {
                return;
            }

            int oldStart = -1;
            if (_findCurrentIndex >= 0 && _findCurrentIndex < _findMatches.Count)
            {
                oldStart = _findMatches[_findCurrentIndex].Start;
            }

            _findMatches.Clear();
            string code = _editor.Text ?? string.Empty;
            string query = _findInput.text ?? string.Empty;
            if (!string.IsNullOrEmpty(query))
            {
                List<TextMatch> found = CodeSearch.FindAll(
                    code,
                    query,
                    _findMatchCase,
                    _findWholeWord);
                _findMatches.AddRange(found);
            }

            if (_findMatches.Count == 0)
            {
                _findCurrentIndex = -1;
            }
            else
            {
                int from = preferStart >= 0
                    ? preferStart
                    : (fromCaret ? _editor.CaretPosition : Mathf.Max(0, oldStart));
                _findCurrentIndex = CodeSearch.FindNextIndex(_findMatches, from);
                if (_findCurrentIndex < 0)
                {
                    _findCurrentIndex = 0;
                }
            }

            UpdateFindHighlightsAndScroll(scroll);
            UpdateFindCount();
        }

        private void UpdateFindHighlightsAndScroll(bool scroll)
        {
            if (_editor == null)
            {
                return;
            }

            _editor.SetSearchHighlights(_findMatches, _findCurrentIndex);
            if (scroll &&
                _findCurrentIndex >= 0 &&
                _findCurrentIndex < _findMatches.Count)
            {
                _editor.ScrollToIndex(_findMatches[_findCurrentIndex].Start);
            }
        }

        private void UpdateFindCount()
        {
            if (_findCountText == null)
            {
                return;
            }

            if (_findMatches.Count == 0)
            {
                _findCountText.text = "0/0";
                return;
            }

            string total = _findMatches.Count >= CodeSearch.DefaultMaxMatches
                ? _findMatches.Count + "+"
                : _findMatches.Count.ToString();
            int current = _findCurrentIndex >= 0 ? _findCurrentIndex + 1 : 0;
            _findCountText.text = current + "/" + total;
        }

        private void ReplaceCurrentMatch()
        {
            if (_editor == null || _findInput == null || _confirmDialog != null)
            {
                return;
            }

            if (_findMatches.Count == 0)
            {
                RefreshFindMatches(true);
                if (_findMatches.Count == 0)
                {
                    return;
                }
            }

            if (_findCurrentIndex < 0 || _findCurrentIndex >= _findMatches.Count)
            {
                _findCurrentIndex = 0;
            }

            TextMatch match = _findMatches[_findCurrentIndex];
            string code = _editor.Text ?? string.Empty;
            if (match.Start < 0 || match.End > code.Length)
            {
                RefreshFindMatches(true);
                return;
            }

            string matched = code.Substring(match.Start, match.Length);
            string replacement = _replaceInput == null
                ? string.Empty
                : (_replaceInput.text ?? string.Empty);
            bool unchanged = string.Equals(matched, replacement, StringComparison.Ordinal);
            int preferStart = unchanged
                ? match.End
                : match.Start + replacement.Length;

            HideSuggestions();
            _suppressFindRefresh = true;
            try
            {
                if (!unchanged)
                {
                    _editor.ReplaceRange(match.Start, match.End, replacement, true);
                }
            }
            finally
            {
                _suppressFindRefresh = false;
            }

            RefreshFindMatches(false, preferStart, true);
            FocusAuxAfterReplace();
        }

        private void ReplaceAllMatches()
        {
            if (_editor == null || _findInput == null || _confirmDialog != null)
            {
                return;
            }

            string query = _findInput.text ?? string.Empty;
            if (string.IsNullOrEmpty(query))
            {
                return;
            }

            string code = _editor.Text ?? string.Empty;
            string replacement = _replaceInput == null
                ? string.Empty
                : (_replaceInput.text ?? string.Empty);
            int count;
            string result = CodeSearch.ReplaceAll(
                code,
                query,
                replacement,
                _findMatchCase,
                _findWholeWord,
                out count);

            if (count > 0 && !string.Equals(result, code, StringComparison.Ordinal))
            {
                int caret = Mathf.Clamp(_editor.CaretPosition, 0, result.Length);
                HideSuggestions();
                _suppressFindRefresh = true;
                try
                {
                    _editor.ReplaceRange(0, code.Length, result, true);
                    _editor.SetCaretSilently(caret);
                }
                finally
                {
                    _suppressFindRefresh = false;
                }

                _editor.ScrollToIndex(caret);
            }

            RefreshFindMatches(false, -1, true);
            FocusAuxAfterReplace();
        }

        private void FocusAuxAfterReplace()
        {
            TMP_InputField target = _findReplaceVisible ? _replaceInput : _findInput;
            if (target != null)
            {
                FocusAuxInput(target, false);
            }
        }

        private void OnEditorTextChanged(string code)
        {
            _outlineDirty = true;
            _searchDirty = true;
            _searchAt = Time.unscaledTime + 0.12f;
            MarkDraftsDirty();
            ScheduleLiveChecks();
            RefreshDirtyState();
            if (!string.IsNullOrEmpty(_lastCompiledCode))
            {
                if (string.Equals(_lastCompiledCode, code, StringComparison.Ordinal))
                {
                    if (string.IsNullOrEmpty(_lastCompileError))
                    {
                        UpdateCompileStatus(L.T("编译成功", "Compiled"), VsCodeTheme.StatusSuccess);
                    }
                    else
                    {
                        UpdateCompileStatus(L.T("编译失败", "Compile failed"), VsCodeTheme.StatusError);
                    }
                }
                else
                {
                    UpdateCompileStatus(L.T("已修改", "Modified"), VsCodeTheme.StatusWarning);
                }
            }

            UpdateUndoRedoButtons();
            if (_findVisible && !_suppressFindRefresh)
            {
                RefreshFindMatches(false, -1, false);
            }

            if (_autoSuggestions)
            {
                UpdateSuggestions(false);
            }
            else
            {
                HideSuggestions();
            }
        }

        private void OnFieldChanged(bool updateFileName)
        {
            if (_suppressFieldEvents)
            {
                return;
            }

            _searchDirty = true;
            MarkDraftsDirty();
            ScheduleLiveChecks();
            RefreshDirtyState();
            if (!string.IsNullOrEmpty(_lastCompiledCode))
            {
                UpdateCompileStatus(L.T("已修改", "Modified"), VsCodeTheme.StatusWarning);
            }

            UpdateFileLabels();
        }

        private void RefreshDirtyState()
        {
            bool dirty = HasChangedFromSaved();
            if (_dirty != dirty)
            {
                _dirty = dirty;
                RefreshClassRowDirtyDots();
            }
        }

        private bool HasChangedFromSaved()
        {
            return !string.Equals(
                    _editor == null ? string.Empty : _editor.Text,
                    _loadedCode ?? string.Empty,
                    StringComparison.Ordinal) ||
                !string.Equals(
                    _nameInput == null ? string.Empty : _nameInput.text,
                    _loadedName ?? string.Empty,
                    StringComparison.Ordinal) ||
                !string.Equals(
                    _classInput == null ? string.Empty : _classInput.text,
                    _loadedClass ?? string.Empty,
                    StringComparison.Ordinal) ||
                !string.Equals(
                    _methodInput == null ? string.Empty : _methodInput.text,
                    _loadedMethod ?? string.Empty,
                    StringComparison.Ordinal);
        }

        private void UpdateFileLabels()
        {
            string className = GetIdentifierText(_classInput, "MyExpression");
            string fileName = SanitizeFileName(className) + ".cs";
            if (_activeRow != null)
            {
                _activeRow.Label.text = fileName;
                _activeRow.Tab.Label.text = fileName;
            }

            UpdateBreadcrumb();
        }

        private static string GetIdentifierText(TMP_InputField input, string fallback)
        {
            if (input == null || string.IsNullOrEmpty(input.text) || !Identifier.IsMatch(input.text.Trim()))
            {
                return fallback;
            }

            return input.text.Trim();
        }

        private static string SanitizeFileName(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return "MyExpression";
            }

            StringBuilder builder = new StringBuilder(value.Length);
            foreach (char c in value)
            {
                if (char.IsLetterOrDigit(c) || c == '_')
                {
                    builder.Append(c);
                }
            }

            return builder.Length == 0 ? "MyExpression" : builder.ToString();
        }

        private void UpdateCompileStatus(string text, Color color)
        {
            _compileStatusLabel = text ?? string.Empty;
            _compileStatusColor = color;
            _transientStatus = null;
            ApplyCompileStatusDisplay(text, color);
        }

        private void ApplyCompileStatusDisplay(string text, Color color)
        {
            if (_compileStatusText != null)
            {
                _compileStatusText.text = text;
                _compileStatusText.color = color;
            }

            if (_compileStatusIcon != null)
            {
                bool show = color == VsCodeTheme.StatusSuccess || color == VsCodeTheme.StatusError;
                _compileStatusIcon.gameObject.SetActive(show);
                _compileStatusIcon.sprite = VsCodeIcons.Get(
                    color == VsCodeTheme.StatusError ? VsCodeIcon.Close : VsCodeIcon.Check);
                _compileStatusIcon.color = color;
            }
        }

        private void ShowTransientStatus(string text, Color color, float seconds = 2.5f)
        {
            _transientStatus = text ?? string.Empty;
            _transientStatusUntil = Time.unscaledTime + Mathf.Max(0.5f, seconds);
            ApplyCompileStatusDisplay(_transientStatus, color);
        }

        private void OnSearchChanged(string value)
        {
            _searchDirty = true;
            _searchAt = Time.unscaledTime + 0.12f;
            _searchResultsContent.anchoredPosition = Vector2.zero;
        }

        private void RefreshSearchResultsNow()
        {
            _searchDirty = false;
            if (_searchInput != null)
            {
                RebuildSearchResults(_searchInput.text);
            }
        }

        private void MarkSearchDirty()
        {
            _searchDirty = true;
        }

        private bool IsSearchViewActive()
        {
            GameObject view;
            return _sidebar != null &&
                   _sidebar.gameObject.activeInHierarchy &&
                   _sidebarViews.TryGetValue("SEARCH", out view) &&
                   view != null &&
                   view.activeInHierarchy;
        }

        private void SetSearchScope(bool allClasses)
        {
            if (_searchAllClasses == allClasses)
            {
                if (_searchInput != null)
                {
                    _searchInput.ActivateInputField();
                }

                return;
            }

            _searchAllClasses = allClasses;
            UpdateSearchScopeVisuals();
            RefreshSearchResultsNow();
            if (_searchInput != null)
            {
                _searchInput.ActivateInputField();
            }
        }

        private void ToggleSearchMatchCase()
        {
            _searchMatchCase = !_searchMatchCase;
            SetFindToggleVisual(_searchMatchCaseButton, _searchMatchCase);
            RefreshSearchResultsNow();
        }

        private void ToggleSearchWholeWord()
        {
            _searchWholeWord = !_searchWholeWord;
            SetFindToggleVisual(_searchWholeWordButton, _searchWholeWord);
            RefreshSearchResultsNow();
        }

        private void UpdateSearchScopeVisuals()
        {
            SetSearchScopeVisual(_searchCurrentButton, !_searchAllClasses);
            SetSearchScopeVisual(_searchAllButton, _searchAllClasses);
            SetFindToggleVisual(_searchMatchCaseButton, _searchMatchCase);
            SetFindToggleVisual(_searchWholeWordButton, _searchWholeWord);
            if (_searchInput != null)
            {
                TextMeshProUGUI placeholder =
                    _searchInput.placeholder as TextMeshProUGUI;
                if (placeholder != null)
                {
                    placeholder.text = _searchAllClasses ? L.T("搜索所有类", "Search all classes") : L.T("搜索当前文件", "Search this file");
                }
            }
        }

        private void SetSearchScopeVisual(Button button, bool active)
        {
            if (button == null)
            {
                return;
            }

            Image image = button.targetGraphic as Image;
            if (image != null)
            {
                image.color = active ? VsCodeTheme.SelectedBackground : Transparent;
            }

            HoverTint hover = button.GetComponent<HoverTint>();
            if (hover != null)
            {
                hover.NormalColor = active ? VsCodeTheme.SelectedBackground : Transparent;
                hover.HoverColor = VsCodeTheme.HoverBackground;
            }

            TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label != null)
            {
                label.color = active ? VsCodeTheme.TextBright : VsCodeTheme.TextMuted;
            }
        }

        private void ClearSearchResultRows()
        {
            for (int i = 0; i < _searchResultRows.Count; i++)
            {
                GameObject row = _searchResultRows[i];
                if (row != null)
                {
                    row.SetActive(false);
                    Destroy(row);
                }
            }

            _searchResultRows.Clear();
        }

        private void RebuildSearchResults(string query)
        {
            ClearSearchResultRows();
            RectTransform content = _searchResultsContent;
            if (content == null)
            {
                GameObject searchView;
                if (_sidebarViews.TryGetValue("SEARCH", out searchView) &&
                    searchView != null)
                {
                    Transform viewport = searchView.transform.Find("Viewport");
                    if (viewport != null)
                    {
                        content = FindChild<RectTransform>(viewport, "Content");
                    }
                }
            }

            if (content == null)
            {
                return;
            }

            query = query ?? string.Empty;
            if (string.IsNullOrWhiteSpace(query))
            {
                if (_searchSummary != null)
                {
                    _searchSummary.text = _searchAllClasses
                        ? L.T("输入关键词搜索所有类", "Type to search all classes")
                        : L.T("输入关键词搜索当前文件", "Type to search this file");
                }

                return;
            }

            if (_searchAllClasses)
            {
                RebuildGlobalSearchResults(content, query);
            }
            else
            {
                RebuildCurrentFileSearchResults(content, query);
            }
        }

        private void RebuildCurrentFileSearchResults(RectTransform content, string query)
        {
            string code = _editor == null ? string.Empty : _editor.Text;
            List<TextMatch> matches = CodeSearch.FindAll(
                code,
                query,
                _searchMatchCase,
                _searchWholeWord,
                200);
            List<int> lineStarts = BuildLineStarts(code);
            for (int i = 0; i < matches.Count; i++)
            {
                int lineNumber;
                string text;
                GetLinePreview(code, lineStarts, matches[i].Start, out lineNumber, out text);
                CreateSearchResultRow(
                    content,
                    lineNumber,
                    text,
                    matches[i].Start,
                    _expression);
            }

            if (_searchSummary != null)
            {
                _searchSummary.text = matches.Count == 0
                    ? L.T("没有匹配", "No matches")
                    : matches.Count + L.T(" 个匹配（当前文件）", matches.Count == 1 ? " match in file" : " matches in file") +
                      (matches.Count >= 200 ? L.T("，仅显示前 200 个", ", showing first 200") : string.Empty);
            }
        }

        private void RebuildGlobalSearchResults(RectTransform content, string query)
        {
            List<VZCodeCSharpExpression> definitions = GetDefinitionList();
            int totalMatches = 0;
            int classesWithMatches = 0;
            int shownRows = 0;
            bool truncated = false;
            const int maxRows = 160;
            const int maxPerClass = 10;

            for (int d = 0; d < definitions.Count && shownRows < maxRows; d++)
            {
                VZCodeCSharpExpression definition = definitions[d];
                string code = GetEffectiveCode(definition);
                if (string.IsNullOrEmpty(code))
                {
                    continue;
                }

                List<TextMatch> matches = CodeSearch.FindAll(
                    code,
                    query,
                    _searchMatchCase,
                    _searchWholeWord,
                    200);
                if (matches.Count == 0)
                {
                    continue;
                }

                classesWithMatches++;
                totalMatches += matches.Count;
                CreateSearchClassHeaderRow(
                    content,
                    definition,
                    matches.Count,
                    matches[0].Start);
                shownRows++;

                List<int> lineStarts = BuildLineStarts(code);
                int shown = Mathf.Min(matches.Count, maxPerClass);
                for (int i = 0; i < shown && shownRows < maxRows; i++)
                {
                    int lineNumber;
                    string text;
                    GetLinePreview(code, lineStarts, matches[i].Start, out lineNumber, out text);
                    CreateSearchResultRow(
                        content,
                        lineNumber,
                        text,
                        matches[i].Start,
                        definition);
                    shownRows++;
                }

                if (matches.Count > shown)
                {
                    CreateSearchMoreRow(content, L.T("… 还有 ", "… ") + (matches.Count - shown) + L.T(" 处", " more"));
                    shownRows++;
                }

                if (shownRows >= maxRows)
                {
                    truncated = true;
                }
            }

            if (_searchSummary != null)
            {
                _searchSummary.text = classesWithMatches == 0
                    ? L.T("没有匹配", "No matches")
                    : classesWithMatches + L.T(" 个类，", classesWithMatches == 1 ? " class, " : " classes, ") + totalMatches + L.T(" 个匹配", totalMatches == 1 ? " match" : " matches") +
                      (truncated ? L.T("（仅显示前 ", " (showing first ") + maxRows + L.T(" 行）", " rows)") : string.Empty);
            }
        }

        private static List<int> BuildLineStarts(string code)
        {
            List<int> starts = new List<int> { 0 };
            if (string.IsNullOrEmpty(code))
            {
                return starts;
            }

            for (int i = 0; i < code.Length; i++)
            {
                if (code[i] == '\n' && i + 1 <= code.Length)
                {
                    starts.Add(i + 1);
                }
            }

            return starts;
        }

        private static void GetLinePreview(
            string code,
            List<int> lineStarts,
            int index,
            out int lineNumber,
            out string text)
        {
            code = code ?? string.Empty;
            index = Mathf.Clamp(index, 0, code.Length);
            int low = 0;
            int high = lineStarts.Count - 1;
            int found = 0;
            while (low <= high)
            {
                int mid = (low + high) / 2;
                if (lineStarts[mid] <= index)
                {
                    found = mid;
                    low = mid + 1;
                }
                else
                {
                    high = mid - 1;
                }
            }

            lineNumber = found + 1;
            int lineStart = lineStarts[found];
            int lineEnd = found + 1 < lineStarts.Count
                ? lineStarts[found + 1] - 1
                : code.Length;
            if (lineEnd < lineStart)
            {
                lineEnd = lineStart;
            }

            // Include the match in the sidebar even when it is far along a long line.
            int start = Math.Max(lineStart, index - 8);
            int end = Math.Min(lineEnd, start + 58);
            text = (start > lineStart ? "…" : string.Empty) +
                code.Substring(start, Math.Max(0, end - start)).Trim() +
                (end < lineEnd ? "…" : string.Empty);
        }

        private void CreateSearchClassHeaderRow(
            RectTransform content,
            VZCodeCSharpExpression definition,
            int count,
            int firstMatchIndex)
        {
            RectTransform row = UiFactory.CreateRect("Class Header", content);
            LayoutElement layout = row.gameObject.AddComponent<LayoutElement>();
            layout.preferredHeight = 30f;
            layout.minHeight = 30f;

            Image background = row.gameObject.AddComponent<Image>();
            background.color = Transparent;
            background.sprite = null;
            background.raycastTarget = true;

            Button button = row.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            VZCodeCSharpExpression capturedDefinition = definition;
            button.onClick.AddListener(() =>
            {
                OpenSearchResult(capturedDefinition, firstMatchIndex);
            });

            HoverTint hover = row.gameObject.AddComponent<HoverTint>();
            hover.Target = background;
            hover.NormalColor = Transparent;
            hover.HoverColor = VsCodeTheme.HoverBackground;

            TextMeshProUGUI label = UiFactory.CreateText(
                row,
                "Class Header Label",
                GetEffectiveClassName(definition) + ".cs  ·  " + count + L.T(" 处", count == 1 ? " match" : " matches"),
                VsCodeTheme.UiFont,
                PanelSecondaryFont(),
                VsCodeTheme.TextBright,
                TextAlignmentOptions.Left,
                false);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(8f, 0f);
            label.rectTransform.offsetMax = new Vector2(-4f, 0f);
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.fontStyle = FontStyles.Bold;

            _searchResultRows.Add(row.gameObject);
        }

        private void CreateSearchMoreRow(RectTransform content, string text)
        {
            RectTransform row = UiFactory.CreateRect("Search More", content);
            LayoutElement layout = row.gameObject.AddComponent<LayoutElement>();
            layout.preferredHeight = 24f;
            layout.minHeight = 24f;

            TextMeshProUGUI label = UiFactory.CreateText(
                row,
                "Search More Label",
                text,
                VsCodeTheme.UiFont,
                PanelSmallFont(),
                VsCodeTheme.TextMuted,
                TextAlignmentOptions.Left,
                false);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(24f, 0f);
            label.rectTransform.offsetMax = new Vector2(-4f, 0f);
            _searchResultRows.Add(row.gameObject);
        }

        private void OpenSearchResult(VZCodeCSharpExpression definition, int caretIndex)
        {
            if (_searchDirty)
            {
                RefreshSearchResultsNow();
                return;
            }

            if (definition != null && !ReferenceEquals(definition, _expression))
            {
                if (!SwitchToDefinition(definition))
                {
                    return;
                }
            }

            if (_editor != null)
            {
                int length = _searchInput.text.Length;
                _editor.RevealRange(caretIndex, caretIndex + length);
                _focusCountdown = 1;
            }
        }

        private void CreateSearchResultRow(
            RectTransform content,
            int lineNumber,
            string text,
            int caretIndex,
            VZCodeCSharpExpression definition)
        {
            RectTransform row = UiFactory.CreateRect("Result " + lineNumber, content);
            LayoutElement layout = row.gameObject.AddComponent<LayoutElement>();
            layout.preferredHeight = 28f;
            layout.minHeight = 28f;

            Image background = row.gameObject.AddComponent<Image>();
            background.color = Transparent;
            background.sprite = null;
            background.raycastTarget = true;

            Button button = row.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            VZCodeCSharpExpression capturedDefinition = definition;
            int capturedCaret = caretIndex;
            button.onClick.AddListener(() =>
            {
                OpenSearchResult(capturedDefinition, capturedCaret);
            });

            HoverTint hover = row.gameObject.AddComponent<HoverTint>();
            hover.Target = background;
            hover.NormalColor = Transparent;
            hover.HoverColor = VsCodeTheme.HoverBackground;

            TextMeshProUGUI lineText = UiFactory.CreateText(
                row,
                "Line",
                lineNumber.ToString(),
                VsCodeTheme.CodeFont,
                Mathf.Clamp(PanelSmallFont() * 0.95f, 11f, 16f),
                VsCodeTheme.TextMuted,
                TextAlignmentOptions.Right,
                false);
            lineText.rectTransform.anchorMin = new Vector2(0f, 0f);
            lineText.rectTransform.anchorMax = new Vector2(0f, 1f);
            lineText.rectTransform.pivot = new Vector2(0f, 0.5f);
            lineText.rectTransform.anchoredPosition = Vector2.zero;
            lineText.rectTransform.sizeDelta = new Vector2(34f, 0f);

            TextMeshProUGUI label = UiFactory.CreateText(
                row,
                "Result Text",
                text,
                VsCodeTheme.CodeFont,
                PanelSecondaryFont(),
                VsCodeTheme.TextPrimary,
                TextAlignmentOptions.Left,
                false);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.richText = false;
            label.rectTransform.offsetMin = new Vector2(38f, 0f);
            label.rectTransform.offsetMax = new Vector2(-4f, 0f);
            label.overflowMode = TextOverflowModes.Ellipsis;

            _searchResultRows.Add(row.gameObject);
        }

        private void ReplaceAllInSearchScope()
        {
            string query = _searchInput == null ? string.Empty : (_searchInput.text ?? string.Empty);
            if (query.Trim().Length == 0)
            {
                if (_searchSummary != null)
                {
                    _searchSummary.text = L.T("请先输入要查找的内容", "Enter text to find");
                }

                return;
            }

            string replacement = _searchReplaceInput == null
                ? string.Empty
                : (_searchReplaceInput.text ?? string.Empty);
            int total = 0;
            int changedClasses = 0;
            int currentCaret = _editor == null ? 0 : _editor.CaretPosition;
            bool currentChanged = false;

            if (!_searchAllClasses)
            {
                if (_editor == null)
                {
                    return;
                }

                string code = _editor.Text ?? string.Empty;
                string result = CodeSearch.ReplaceAll(
                    code,
                    query,
                    replacement,
                    _searchMatchCase,
                    _searchWholeWord,
                    out total);
                if (total > 0)
                {
                    HideSuggestions();
                    _editor.ReplaceRange(0, code.Length, result, true);
                    _editor.SetCaretSilently(Mathf.Clamp(currentCaret, 0, result.Length));
                    currentChanged = true;
                    changedClasses = 1;
                }
            }
            else
            {
                List<VZCodeCSharpExpression> definitions = GetDefinitionList();
                for (int i = 0; i < definitions.Count; i++)
                {
                    VZCodeCSharpExpression definition = definitions[i];
                    string code = GetEffectiveCode(definition);
                    int count;
                    string result = CodeSearch.ReplaceAll(
                        code,
                        query,
                        replacement,
                        _searchMatchCase,
                        _searchWholeWord,
                        out count);
                    if (count == 0)
                    {
                        continue;
                    }

                    total += count;
                    changedClasses++;
                    if (ReferenceEquals(definition, _expression))
                    {
                        if (_editor != null)
                        {
                            _editor.ReplaceRange(0, code.Length, result, true);
                            _editor.SetCaretSilently(
                                Mathf.Clamp(currentCaret, 0, result.Length));
                            currentChanged = true;
                        }
                    }
                    else
                    {
                        ExpressionDraft draft;
                        if (!_drafts.TryGetValue(definition, out draft))
                        {
                            draft = new ExpressionDraft
                            {
                                Definition = definition,
                                Name = GetEffectiveName(definition),
                                ClassName = GetEffectiveClassName(definition),
                                MethodName = GetEffectiveMethod(definition)
                            };
                            _drafts[definition] = draft;
                        }

                        draft.Code = result;
                        if (DraftMatchesDefinition(draft, definition))
                        {
                            _drafts.Remove(definition);
                        }
                    }
                }
            }

            if (total == 0)
            {
                if (_searchSummary != null)
                {
                    _searchSummary.text = L.T("没有可替换的匹配", "No matches to replace");
                }

                if (_searchInput != null)
                {
                    FocusAuxInput(_searchInput, false);
                }

                return;
            }

            if (currentChanged && _editor != null)
            {
                _outlineDirty = true;
            }

            _otherCSharpSourceBuilt = false;
            RebuildClassRows();
            UpdateFileLabels();
            MarkDraftsDirty();
            MarkSearchDirty();
            RefreshSearchResultsNow();
            ShowTransientStatus(
                L.T("已替换 ", "Replaced ") + total + L.T(" 处", total == 1 ? " match" : " matches") +
                (changedClasses > 1 ? L.T("（", " (") + changedClasses + L.T(" 个类）", " classes)") : string.Empty),
                VsCodeTheme.StatusSuccess,
                3f);
            if (_searchInput != null)
            {
                FocusAuxInput(_searchInput, false);
            }
        }

        private void NavigateToSymbol(string symbol)
        {
            if (_editor == null || _editor.Input == null)
            {
                return;
            }

            int index = _editor.Text.IndexOf(symbol, StringComparison.Ordinal);
            if (index >= 0)
            {
                _editor.MoveCaretTo(index);
            }
        }

        private void JumpToSymbol(string symbol)
        {
            NavigateToSymbol(symbol);
        }

        private void InsertSnippet(VzSnippet snippet)
        {
            if (_editor == null || snippet == null)
            {
                return;
            }

            HideSuggestions();
            _editor.InsertAtCaret(snippet.Insert);
            _editor.Focus();
        }

        private static VzSnippet FindSnippet(string trigger)
        {
            foreach (VzSnippet snippet in VzApiSnippets.All)
            {
                if (string.Equals(snippet.Trigger, trigger, StringComparison.Ordinal))
                {
                    return snippet;
                }
            }

            return new VzSnippet(trigger, trigger);
        }

        private void SetSidebarView(string view)
        {
            if (string.IsNullOrEmpty(view))
            {
                return;
            }

            foreach (KeyValuePair<string, GameObject> entry in _sidebarViews)
            {
                entry.Value.SetActive(entry.Key == view);
            }

            if (view == "SEARCH" && _searchInput != null)
            {
                _searchInput.ActivateInputField();
            }
        }

        // The legacy Input.GetKeyDown API throws in projects using only the new input system.
        // Receive Escape here even when neither the editor nor the filter has focus.
        private void OnGUI()
        {
            Event evt = Event.current;
            if (!_initialized || evt.type != EventType.KeyDown || evt.keyCode != KeyCode.Escape ||
                _confirmDialog != null || _quickOpenVisible || !string.IsNullOrEmpty(Input.compositionString))
            {
                return;
            }

            if (_referenceOverlay.gameObject.activeSelf)
            {
                CloseReference();
                evt.Use();
            }
        }

        private void Update()
        {
            if (!_initialized)
            {
                return;
            }

            // Tab moves the UI selection to the next control when navigation is enabled,
            // which removed focus (and the caret) from the code editor. Keep navigation
            // disabled for as long as the dialog is open.
            if (_panel != null && EventSystem.current != null &&
                EventSystem.current.sendNavigationEvents)
            {
                EventSystem.current.sendNavigationEvents = false;
            }

            if (_focusCountdown > 0 &&
                _confirmDialog == null &&
                !_findVisible &&
                !_quickOpenVisible &&
                !_referenceOverlay.gameObject.activeSelf)
            {
                _focusCountdown--;
                if (_focusCountdown == 0 && _editor != null)
                {
                    _editor.Focus();
                }
            }

        }

        private void LateUpdate()
        {
            if (!_initialized)
            {
                return;
            }

            if (_runtimeBadge != null && _runtimeVersion != RuntimeErrors.Version &&
                Time.unscaledTime >= _nextRuntimeRefresh) RefreshRuntimeBadge();
            if (_saveSettingsAt >= 0f && (Time.unscaledTime >= _saveSettingsAt || !_settingsPage.gameObject.activeInHierarchy))
            {
                SaveEditorSettings();
            }

            if (_frameSize != _windowFrame.rect.size)
            {
                SizeWorkbench();
                RefreshWorkbenchLayout();
            }

            // Only format the status and inspect the outline after edits or caret moves.
            if (_editor != null && (_outlineDirty || _editor.CaretPosition != _statusCaret))
            {
                int line, column;
                _editor.GetLineColumn(out line, out column);
                _statusCaret = _editor.CaretPosition;
                _lineColumnText.text = L.T("行 ", "Ln ") + line + L.T(", 列 ", ", Col ") + column;
                if (_outlineDirty)
                {
                    RefreshOutlineFromCode();
                }
                else
                {
                    UpdateOutlineCurrent();
                }

                UpdateBreadcrumb();
            }

            if (_liveCheckDirty && Time.unscaledTime >= _liveCheckAt)
            {
                _liveCheckDirty = false;
                RunLiveSyntaxCheck();
            }

            if (_autoCompile &&
                _autoCompileDirty &&
                Time.unscaledTime >= _autoCompileAt)
            {
                _autoCompileDirty = false;
                RunAutoCompileCheck();
            }

            if (_searchDirty && Time.unscaledTime >= _searchAt && IsSearchViewActive())
            {
                _searchDirty = false;
                RefreshSearchResultsNow();
            }

            if (_draftsFileDirty &&
                Time.unscaledTime - _lastDraftAutosaveTime >= _draftBackupInterval)
            {
                SaveDraftsToDisk();
            }

            if (!string.IsNullOrEmpty(_transientStatus) &&
                Time.unscaledTime >= _transientStatusUntil)
            {
                _transientStatus = null;
                ApplyCompileStatusDisplay(_compileStatusLabel, _compileStatusColor);
            }
        }

        private bool PointerOverSuggestionPanel()
        {
            if (_suggestionPanel == null)
            {
                return false;
            }

            return RectTransformUtility.RectangleContainsScreenPoint(
                _suggestionPanel,
                Input.mousePosition,
                _uiCamera);
        }

        private bool HandleEditorKey(Event current)
        {
            if (!_initialized || _editor == null || _panel == null)
            {
                return false;
            }

            // A confirmation dialog is modal; consume keys that still reach the code
            // editor so nothing is edited or undone underneath it.
            if (_confirmDialog != null)
            {
                return true;
            }

            // While an IME composition is active, let TMP/IME process the keys (Enter
            // commits the candidate, etc.) instead of our completion/indent shortcuts.
            if (!string.IsNullOrEmpty(Input.compositionString))
            {
                return false;
            }

            if (_quickOpenVisible || _referenceOverlay.gameObject.activeSelf ||
                HandleWorkbenchShortcut(current) || HandleNavigationKey(current))
            {
                return true;
            }

            if (current.alt && current.shift && current.keyCode == KeyCode.F)
            {
                FormatDocument();
                return true;
            }

            bool ctrl = current.control || current.command;
            if (ctrl && !current.alt)
            {
                if (current.keyCode == KeyCode.V)
                {
                    // Insert the clipboard with a single edit. TMP would otherwise fall back
                    // to its character-by-character paste, which freezes on large snippets.
                    string clipboard = null;
                    try
                    {
                        clipboard = GUIUtility.systemCopyBuffer;
                    }
                    catch (Exception)
                    {
                    }

                    if (_editor.PasteText(clipboard))
                    {
                        return true;
                    }
                }
                else if (current.keyCode == KeyCode.Z)
                {
                    if (current.shift)
                    {
                        RedoCode();
                    }
                    else
                    {
                        UndoCode();
                    }

                    return true;
                }
                else if (current.keyCode == KeyCode.F)
                {
                    if (current.shift)
                    {
                        OpenGlobalSearch();
                    }
                    else
                    {
                        OpenFind(false);
                    }

                    return true;
                }
                else if (current.keyCode == KeyCode.P)
                {
                    OpenQuickOpen(current.shift
                        ? QuickOpenMode.Commands
                        : QuickOpenMode.QuickOpen);
                    return true;
                }
                else if (current.keyCode == KeyCode.G)
                {
                    GoToLine();
                    return true;
                }
                else if (current.keyCode == KeyCode.Y)
                {
                    RedoCode();
                    return true;
                }
                else if (current.keyCode == KeyCode.Space)
                {
                    UpdateSuggestions(true);
                    return true;
                }
                else if (current.keyCode == KeyCode.S)
                {
                    HideSuggestions();
                    Save();
                    return true;
                }
                else if (current.keyCode == KeyCode.Slash ||
                         current.keyCode == KeyCode.KeypadDivide)
                {
                    ToggleCommentShortcut();
                    return true;
                }
                else if (current.keyCode == KeyCode.D)
                {
                    DuplicateLineShortcut();
                    return true;
                }
                else if (current.keyCode == KeyCode.Return ||
                         current.keyCode == KeyCode.KeypadEnter)
                {
                    Compile();
                    return true;
                }
            }

            if (_autoPair && current.keyCode == KeyCode.Backspace &&
                !ctrl &&
                !current.alt &&
                HandleEmptyPairBackspace())
            {
                return true;
            }

            if (current.keyCode == KeyCode.Tab)
            {
                if (EventSystem.current != null)
                {
                    // Tab is also the UI navigation key; keep it from moving the selection
                    // away from the code editor (which hid the caret until the next click).
                    EventSystem.current.sendNavigationEvents = false;
                }

                _focusCountdown = 1;

                // Tab first tries to complete the current keyword / identifier / API
                // prefix. A single character is enough for an explicit Tab press
                // (auto-popup still waits for two characters). When the selected entry is
                // already complete, Tab consumes the press and closes the popup without
                // adding trailing spaces.
                if (!current.shift &&
                    EnsureSuggestionsForCurrentToken(true) &&
                    TryAcceptSuggestion(true))
                {
                    return true;
                }

                // A single physical Tab press can occasionally deliver more than one
                // key-down event in the same frame. Swallow those duplicates instead of
                // letting TMP insert a tab; the next frame's Tab still indents.
                if (_lastCompletionFrame >= 0 &&
                    Time.frameCount - _lastCompletionFrame <= 1)
                {
                    return true;
                }

                int tabAnchor = _editor.Input == null
                    ? _editor.CaretPosition
                    : _editor.SelectionAnchor;
                int tabFocus = _editor.Input == null
                    ? _editor.CaretPosition
                    : _editor.SelectionFocus;
                bool hasSelection = tabAnchor != tabFocus;

                // Tab on a selection indents every selected line; Shift+Tab outdents the
                // selection (or the current line when the caret is collapsed).
                if (hasSelection || current.shift)
                {
                    ApplyBlockIndent(current.shift, tabAnchor, tabFocus);
                    return true;
                }

                // No completion. Only indent while the caret is still in the leading
                // whitespace of a line; pressing Tab at the end of a token must not leave
                // four trailing spaces (for example "int    "). New lines are indented
                // automatically on Enter. TMP's literal tab insertion is blocked for the
                // code editor as well, so a leaked Tab key event cannot add spaces.
                if (CanIndentAtCaret())
                {
                    _editor.InsertAtCaret("    ");
                    HideSuggestions();
                }

                return true;
            }

            if (current.keyCode == KeyCode.DownArrow || current.keyCode == KeyCode.UpArrow)
            {
                if (HasSuggestions && _suggestions.Count > 0)
                {
                    MoveSuggestionSelection(
                        current.keyCode == KeyCode.DownArrow ? 1 : -1);
                    return true;
                }
            }

            if (current.keyCode == KeyCode.Escape && HasSuggestions)
            {
                _suppressedSuggestionToken = _editor.GetCurrentToken(out _);
                _suppressedSuggestionCaret = _editor.CaretPosition;
                HideSuggestions();
                return true;
            }

            if (current.keyCode == KeyCode.Escape)
            {
                if (_findVisible)
                {
                    CloseFind(true);
                }

                // TMP normally restores the text from the last focus event. That snapshot
                // can belong to a different class after keyboard tab switching.
                return true;
            }

            if (current.keyCode == KeyCode.F3)
            {
                if (!_findVisible)
                {
                    if (_findInput != null && !string.IsNullOrEmpty(_findInput.text))
                    {
                        OpenFind(false, false);
                    }

                    return true;
                }

                FindStep(current.shift ? -1 : 1);
                return true;
            }

            if (current.keyCode == KeyCode.Return || current.keyCode == KeyCode.KeypadEnter)
            {
                // Duplicate key-down events for one physical press must not insert a second
                // newline (the same issue that used to append a tab after a completion).
                if (_lastEnterFrame >= 0 &&
                    Time.frameCount - _lastEnterFrame <= 1)
                {
                    return true;
                }

                _lastEnterFrame = Time.frameCount;
                if (HasSuggestions &&
                    EnsureSuggestionsForCurrentToken(false) &&
                    TryAcceptSuggestion(false))
                {
                    return true;
                }

                if (_autoIndent)
                {
                    HandleEnterWithAutoIndent();
                }
                else
                {
                    _editor.InsertAtCaret("\n");
                    HideSuggestions();
                }
                return true;
            }

            if (HasSuggestions &&
                (current.keyCode == KeyCode.LeftArrow ||
                 current.keyCode == KeyCode.RightArrow ||
                 current.keyCode == KeyCode.Home ||
                 current.keyCode == KeyCode.End))
            {
                // Moving the caret makes the popup stale; let TMP move the caret.
                HideSuggestions();
            }

            if ((current.character == '}' ||
                 current.character == ')' ||
                 current.character == ']') &&
                !current.control &&
                !current.command &&
                !current.alt &&
                _autoIndent && HandleClosingDedent(current.character))
            {
                return true;
            }

            if (current.character != '\0' &&
                !current.control &&
                !current.command &&
                !current.alt &&
                _autoPair && HandleAutoPair(current.character))
            {
                return true;
            }

            return false;
        }

        /// <summary>
        /// Inserts a newline and copies the current line's indentation. A line ending with
        /// "{" adds one level; an auto-paired closing "}" on the same line is expanded to
        /// its own dedented line, so Enter between "{}" produces a normal C# block.
        /// </summary>
        private void HandleEnterWithAutoIndent()
        {
            if (_editor == null)
            {
                return;
            }

            string text = _editor.Text ?? string.Empty;
            int anchor = _editor.Input == null
                ? _editor.CaretPosition
                : _editor.SelectionAnchor;
            int focus = _editor.Input == null
                ? _editor.CaretPosition
                : _editor.SelectionFocus;
            int start = Mathf.Min(anchor, focus);
            int end = Mathf.Max(anchor, focus);
            if (start == end)
            {
                start = end = Mathf.Clamp(_editor.CaretPosition, 0, text.Length);
            }

            CodeAutoIndent.EnterResult result = CodeAutoIndent.ComputeEnter(text, start, end);
            _editor.ReplaceRange(
                result.ReplaceStart,
                result.ReplaceEnd,
                result.Insertion,
                true);
            _editor.MoveCaretTo(result.Caret);
            HideSuggestions();
        }

        private bool HandleEmptyPairBackspace()
        {
            if (_editor == null || _editor.Input == null)
            {
                return false;
            }

            if (_editor.SelectionAnchor != _editor.SelectionFocus)
            {
                return false;
            }

            string text = _editor.Text ?? string.Empty;
            int caret = Mathf.Clamp(_editor.CaretPosition, 0, text.Length);
            int start;
            int end;
            if (!CodeAutoIndent.TryGetEmptyPairDelete(text, caret, out start, out end))
            {
                return false;
            }

            _editor.ReplaceRange(start, end, string.Empty, true);
            _editor.MoveCaretTo(start);
            HideSuggestions();

            return true;
        }

        private void ApplyBlockIndent(bool outdent, int anchor, int focus)
        {
            if (_editor == null)
            {
                return;
            }

            CodeAutoIndent.BlockIndentResult result = CodeAutoIndent.IndentLines(
                _editor.Text ?? string.Empty,
                anchor,
                focus,
                outdent);
            HideSuggestions();
            _editor.ReplaceRange(
                result.ReplaceStart,
                result.ReplaceEnd,
                result.Replacement,
                true);
            _editor.SelectRange(result.SelectionAnchor, result.SelectionFocus);
            HideSuggestions();
        }

        private void ToggleCommentShortcut()
        {
            if (_editor == null)
            {
                return;
            }

            int anchor = _editor.Input == null
                ? _editor.CaretPosition
                : _editor.SelectionAnchor;
            int focus = _editor.Input == null
                ? _editor.CaretPosition
                : _editor.SelectionFocus;
            CodeAutoIndent.CommentToggleResult result = CodeAutoIndent.ToggleLineComment(
                _editor.Text ?? string.Empty,
                anchor,
                focus);
            HideSuggestions();
            _editor.ReplaceRange(
                result.ReplaceStart,
                result.ReplaceEnd,
                result.Replacement,
                true);
            _editor.SelectRange(result.SelectionAnchor, result.SelectionFocus);
            HideSuggestions();
        }

        private void DuplicateLineShortcut()
        {
            if (_editor == null)
            {
                return;
            }

            int anchor = _editor.Input == null
                ? _editor.CaretPosition
                : _editor.SelectionAnchor;
            int focus = _editor.Input == null
                ? _editor.CaretPosition
                : _editor.SelectionFocus;
            HideSuggestions();

            if (anchor != focus)
            {
                string text = _editor.Text ?? string.Empty;
                int start = Mathf.Clamp(Mathf.Min(anchor, focus), 0, text.Length);
                int end = Mathf.Clamp(Mathf.Max(anchor, focus), start, text.Length);
                string selected = text.Substring(start, end - start);
                if (selected.Length == 0)
                {
                    return;
                }

                _editor.ReplaceRange(end, end, selected, true);
                _editor.SelectRange(end, end + selected.Length);
                HideSuggestions();
                return;
            }

            CodeAutoIndent.DuplicateLineResult result = CodeAutoIndent.DuplicateLine(
                _editor.Text ?? string.Empty,
                _editor.CaretPosition);
            if (string.IsNullOrEmpty(result.Insertion))
            {
                return;
            }

            _editor.ReplaceRange(
                result.ReplaceStart,
                result.ReplaceEnd,
                result.Insertion,
                true);
            _editor.MoveCaretTo(result.Caret);
            HideSuggestions();
        }

        private void UndoCode()
        {
            if (_confirmDialog != null || _editor == null)
            {
                return;
            }

            HideSuggestions();
            _editor.Undo();
            HideSuggestions();
            if (_findVisible)
            {
                _editor.Focus();
            }
            else
            {
                _focusCountdown = 1;
            }

            UpdateUndoRedoButtons();
        }

        private void RedoCode()
        {
            if (_confirmDialog != null || _editor == null)
            {
                return;
            }

            HideSuggestions();
            _editor.Redo();
            HideSuggestions();
            if (_findVisible)
            {
                _editor.Focus();
            }
            else
            {
                _focusCountdown = 1;
            }

            UpdateUndoRedoButtons();
        }

        private void UpdateUndoRedoButtons()
        {
            SetTitleButtonEnabled(_undoButton, _editor != null && _editor.CanUndo);
            SetTitleButtonEnabled(_redoButton, _editor != null && _editor.CanRedo);
        }

        private static void SetTitleButtonEnabled(Button button, bool enabled)
        {
            if (button == null)
            {
                return;
            }

            button.interactable = enabled;
            TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label != null)
            {
                label.color = enabled ? VsCodeTheme.TextBright : VsCodeTheme.TextMuted;
            }
        }

        /// <summary>
        /// Typing "}", ")" or "]" on a whitespace-only line removes one indentation level
        /// and reuses an existing matching closer (the auto-paired one or the one left on
        /// a following line by Enter) instead of producing a duplicate.
        /// </summary>
        private bool HandleClosingDedent(char closeChar)
        {
            if (_editor == null)
            {
                return false;
            }

            if (_editor.Input != null &&
                _editor.SelectionAnchor != _editor.SelectionFocus)
            {
                return false;
            }

            string text = _editor.Text ?? string.Empty;
            int caret = Mathf.Clamp(_editor.CaretPosition, 0, text.Length);
            CodeAutoIndent.ClosingResult result;
            if (!CodeAutoIndent.TryComputeClosingChar(text, caret, closeChar, out result))
            {
                return false;
            }

            _editor.ReplaceRange(
                result.ReplaceStart,
                result.ReplaceEnd,
                result.Replacement,
                true);
            _editor.MoveCaretTo(result.Caret);
            HideSuggestions();

            return true;
        }

        private bool CanIndentAtCaret()
        {
            if (_editor == null)
            {
                return false;
            }

            if (_editor.Input != null &&
                _editor.SelectionAnchor != _editor.SelectionFocus)
            {
                return false;
            }

            return CodeAutoIndent.CanIndentAt(
                _editor.Text ?? string.Empty,
                _editor.CaretPosition);
        }

        private bool EnsureSuggestionsForCurrentToken(bool allowSingleCharacter)
        {
            if (_editor == null)
            {
                return false;
            }

            if (HasSuggestions)
            {
                int start;
                string token = _editor.GetCurrentToken(out start);
                if (string.Equals(token, _lastSuggestionToken, StringComparison.Ordinal) &&
                    start == _suggestionStart &&
                    _editor.CaretPosition == _suggestionEnd)
                {
                    return true;
                }
            }

            UpdateSuggestions(false, allowSingleCharacter);
            return HasSuggestions;
        }

        private bool TryAcceptSuggestion(bool consumeNoOp)
        {
            if (!HasSuggestions || _editor == null)
            {
                return false;
            }

            int index = Mathf.Clamp(_suggestionIndex, 0, _suggestions.Count - 1);
            VzSnippet suggestion = _suggestions[index];
            string token = _lastSuggestionToken ?? string.Empty;
            if (string.Equals(suggestion.Insert, token, StringComparison.Ordinal))
            {
                // The token is already complete (for example "return" or "ctx.Craft").
                // Keep the popup dismissed for this exact caret position so the next Tab
                // indents instead of reopening it, and never insert four spaces in the
                // middle of a completed token.
                _suppressedSuggestionToken = token;
                _suppressedSuggestionCaret = _editor.CaretPosition;
                _lastCompletionFrame = Time.frameCount;
                HideSuggestions();
                return consumeNoOp;
            }

            AcceptSuggestion(suggestion);
            return true;
        }

        private void MoveSuggestionSelection(int delta)
        {
            int count = _suggestions.Count;
            if (count <= 0)
            {
                return;
            }

            _suggestionIndex = ((_suggestionIndex + delta) % count + count) % count;
            RebuildSuggestionRows();
        }

        private bool HandleAutoPair(char typed)
        {
            if (_editor == null || _editor.Input == null)
            {
                return false;
            }

            char close;
            if (TryGetPair(typed, out close))
            {
                string text = _editor.Text;
                int caret = _editor.CaretPosition;
                int anchor = _editor.SelectionAnchor;
                int focus = _editor.SelectionFocus;
                int start = Mathf.Min(anchor, focus);
                int end = Mathf.Max(anchor, focus);

                if (start != end)
                {
                    string selected = text.Substring(start, end - start);
                    _editor.ReplaceRange(start, end, typed + selected + close, true);
                    return true;
                }

                if (caret < text.Length && text[caret] == close)
                {
                    _editor.MoveCaretTo(caret + 1);
                    return true;
                }

                _editor.InsertAtCaret(new string(new[] { typed, close }));
                _editor.MoveCaretTo(caret + 1);
                return true;
            }

            if (IsClosingCharacter(typed))
            {
                string text = _editor.Text;
                int caret = _editor.CaretPosition;
                if (caret < text.Length && text[caret] == typed)
                {
                    _editor.MoveCaretTo(caret + 1);
                    return true;
                }
            }

            return false;
        }

        private static bool TryGetPair(char typed, out char close)
        {
            switch (typed)
            {
                case '(':
                    close = ')';
                    return true;
                case '[':
                    close = ']';
                    return true;
                case '{':
                    close = '}';
                    return true;
                case '"':
                    close = '"';
                    return true;
                case '\'':
                    close = '\'';
                    return true;
                default:
                    close = '\0';
                    return false;
            }
        }

        private static bool IsClosingCharacter(char typed)
        {
            return typed == ')' || typed == ']' || typed == '}';
        }

        private bool HasSuggestions
        {
            get
            {
                return _suggestions.Count > 0 && _suggestionPanel != null &&
                       _suggestionPanel.gameObject.activeSelf;
            }
        }

        private void UpdateSuggestions(bool force, bool allowSingleCharacter = false)
        {
            if (_editor == null || _editor.Input == null || _suggestionPanel == null)
            {
                return;
            }

            if (!_editor.IsFocused || string.IsNullOrEmpty(_editor.Text))
            {
                if (!force)
                {
                    HideSuggestions();
                    return;
                }
            }

            int start;
            string token = _editor.GetCurrentToken(out start);

            if (force)
            {
                _suppressedSuggestionToken = null;
                _suppressedSuggestionCaret = -1;
            }
            else
            {
                if (_suppressedSuggestionToken != null &&
                    (!string.Equals(token, _suppressedSuggestionToken, StringComparison.Ordinal) ||
                     _editor.CaretPosition != _suppressedSuggestionCaret))
                {
                    _suppressedSuggestionToken = null;
                    _suppressedSuggestionCaret = -1;
                }

                if (_suppressedSuggestionToken != null)
                {
                    HideSuggestions();
                    return;
                }
            }

            int minimumLength = allowSingleCharacter ? 1 : 2;
            if (!force && token.Length < minimumLength)
            {
                HideSuggestions();
                return;
            }

            if (!force && (_editor.SelectionAnchor != _editor.SelectionFocus))
            {
                HideSuggestions();
                return;
            }

            List<VzSnippet> found = force && token.Length == 0
                ? VzApiSnippets.GetDefaults(MaxSuggestions)
                : VzApiSnippets.Find(
                    token,
                    MaxSuggestions,
                    _editor.Text,
                    GetOtherCSharpSource());

            if (found.Count == 0)
            {
                HideSuggestions();
                return;
            }

            // Reuse the row GameObjects when the candidate list is unchanged (for
            // example typing "pu" -> "pub" -> ... -> "public" where the only suggestion
            // stays "public"). Rebuilding TMP rows on every keystroke is wasteful.
            bool same = found.Count == _suggestions.Count;
            if (same)
            {
                for (int i = 0; i < found.Count && same; i++)
                {
                    same = found[i] == _suggestions[i];
                }
            }

            _suggestionStart = start;
            _suggestionEnd = _editor.CaretPosition;
            _lastSuggestionToken = token;

            float panelWidth = ComputeSuggestionPanelWidth();
            _suggestionPanel.sizeDelta = new Vector2(
                panelWidth,
                28f + found.Count * 23f + 4f);

            if (!same)
            {
                _suggestions.Clear();
                _suggestions.AddRange(found);
                _suggestionIndex = 0;
                RebuildSuggestionRows();
            }

            _suggestionPanel.gameObject.SetActive(true);
            PositionSuggestionPanel();

            if (_suggestionsTitle != null)
            {
                _suggestionsTitle.text = force && token.Length == 0
                    ? L.T("代码补全", "Suggestions")
                    : L.T("代码补全 · ", "Suggestions · ") + token;
            }
        }

        /// <summary>
        /// The other C# definitions of the program, used to offer variable, field and
        /// member completions in addition to the edited file. The result is cached while
        /// the dialog is open; the current editor text is passed separately so it is not
        /// concatenated on every keystroke.
        /// </summary>
        private string GetOtherCSharpSource()
        {
            if (_otherCSharpSourceBuilt)
            {
                return _cachedOtherCSharpSource;
            }

            StringBuilder builder = new StringBuilder();
            string current = _editor == null ? string.Empty : _editor.Text;
            if (_program != null && _program.CustomExpressions != null)
            {
                foreach (CustomExpression definition in _program.CustomExpressions)
                {
                    VZCodeCSharpExpression csharp = definition as VZCodeCSharpExpression;
                    if (csharp == null || ReferenceEquals(csharp, _expression))
                    {
                        continue;
                    }

                    ExpressionDraft draft;
                    string otherCode = _drafts.TryGetValue(csharp, out draft)
                        ? draft.Code
                        : csharp.Code;
                    if (!string.IsNullOrEmpty(otherCode) &&
                        !string.Equals(otherCode, current, StringComparison.Ordinal))
                    {
                        builder.Append('\n').Append(otherCode);
                    }
                }
            }

            _cachedOtherCSharpSource = builder.ToString();
            _otherCSharpSourceBuilt = true;
            return _cachedOtherCSharpSource;
        }

        private float ComputeSuggestionPanelWidth()
        {
            float width = 380f;
            if (_codeHost != null)
            {
                float available = _codeHost.rect.width - 16f;
                if (available < width)
                {
                    width = Mathf.Max(300f, available);
                }
            }

            return width;
        }

        private void PositionSuggestionPanel()
        {
            if (_suggestionPanel == null || _codeHost == null)
            {
                return;
            }

            Rect host = _codeHost.rect;
            float margin = 8f;
            float gap = 6f;
            FitOverlay(_suggestionPanel, host.width - 2f * margin, host.height - 2f * margin);
            float width = _suggestionPanel.sizeDelta.x * _suggestionPanel.localScale.x;
            float height = _suggestionPanel.sizeDelta.y * _suggestionPanel.localScale.y;

            float x;
            float top;
            float lineTop;
            float lineBottom;
            if (!TryGetCaretPositionInCodeHost(out x, out lineTop, out lineBottom))
            {
                // Fallback: bottom-left of the code area, above the status bar.
                x = host.xMin + CodeEditorControl.GutterWidth + 8f;
                top = host.yMin + height + margin;
            }
            else
            {
                x = Mathf.Clamp(
                    x,
                    host.xMin + margin,
                    Mathf.Max(host.xMin + margin, host.xMax - width - margin));
                lineTop = Mathf.Min(lineTop, host.yMax - margin);
                lineBottom = Mathf.Max(lineBottom, host.yMin + margin);

                if (lineBottom - gap - height >= host.yMin + margin)
                {
                    top = lineBottom - gap;
                }
                else
                {
                    // Not enough room below the current line: place the popup above it.
                    top = lineTop + gap + height;
                }

                float minimumTop = host.yMin + margin + height;
                float maximumTop = host.yMax - margin;
                top = minimumTop > maximumTop
                    ? maximumTop
                    : Mathf.Clamp(top, minimumTop, maximumTop);
            }

            // The panel uses a top-left anchor/pivot, so y is negative downwards.
            _suggestionPanel.anchoredPosition = new Vector2(x - host.xMin, top - host.yMax);
        }

        /// <summary>
        /// Computes the caret anchor in the code host's local space directly from TMP's
        /// character layout, including the current scroll offset.
        /// </summary>
        private bool TryGetCaretPositionInCodeHost(
            out float x,
            out float lineTop,
            out float lineBottom)
        {
            x = 0f;
            lineTop = 0f;
            lineBottom = 0f;
            if (_editor == null || _codeHost == null)
            {
                return false;
            }

            TMP_InputField input = _editor.Input;
            if (input == null)
            {
                return false;
            }

            TMP_Text text = input.textComponent;
            if (text == null || text.rectTransform == null)
            {
                return false;
            }

            TMP_TextInfo info = text.textInfo;
            if (info == null || info.characterInfo == null || info.characterCount == 0)
            {
                return false;
            }

            int count = info.characterCount;
            int caret = Mathf.Clamp(input.caretPosition, 0, count);
            float localX;
            float localTop;
            float localBottom;

            if (caret >= count)
            {
                TMP_CharacterInfo last = info.characterInfo[count - 1];
                localX = last.xAdvance;
                localTop = last.ascender;
                localBottom = last.descender;
            }
            else
            {
                TMP_CharacterInfo current = info.characterInfo[caret];
                int line = current.lineNumber;
                bool atLineStart = line >= 0 && line < info.lineCount &&
                                   caret == info.lineInfo[line].firstCharacterIndex;
                TMP_CharacterInfo glyph = current;
                if (atLineStart || caret == 0)
                {
                    localX = current.origin;
                }
                else
                {
                    glyph = info.characterInfo[caret - 1];
                    localX = glyph.xAdvance;
                }

                localTop = glyph.ascender;
                localBottom = glyph.descender;
            }

            RectTransform textRect = text.rectTransform;
            Vector3 worldTop = textRect.TransformPoint(new Vector3(localX, localTop, 0f));
            Vector3 worldBottom = textRect.TransformPoint(new Vector3(localX, localBottom, 0f));
            Vector3 localTopPoint = _codeHost.InverseTransformPoint(worldTop);
            Vector3 localBottomPoint = _codeHost.InverseTransformPoint(worldBottom);
            x = localTopPoint.x;
            lineTop = Mathf.Max(localTopPoint.y, localBottomPoint.y);
            lineBottom = Mathf.Min(localTopPoint.y, localBottomPoint.y);
            return true;
        }

        private void RebuildSuggestionRows()
        {
            // Resolve the current candidate on click so pooled buttons never insert stale results.
            while (_suggestionRows.Count < _suggestions.Count)
            {
                int index = _suggestionRows.Count;
                Button row = UiFactory.CreateButton(_suggestionPanel, "Suggestion " + index, string.Empty,
                    VsCodeTheme.CodeFont, 11f, Transparent, VsCodeTheme.HoverBackground,
                    VsCodeTheme.TextPrimary, () =>
                    {
                        if (index < _suggestions.Count)
                        {
                            AcceptSuggestion(_suggestions[index]);
                        }
                    });
                TextMeshProUGUI label = row.GetComponentInChildren<TextMeshProUGUI>(true);
                label.alignment = TextAlignmentOptions.Left;
                label.overflowMode = TextOverflowModes.Ellipsis;
                label.richText = false;
                _suggestionRows.Add(row);
            }

            for (int i = 0; i < _suggestionRows.Count; i++)
            {
                Button row = _suggestionRows[i];
                row.gameObject.SetActive(i < _suggestions.Count);
                if (i >= _suggestions.Count)
                {
                    continue;
                }

                SetTopLeft((RectTransform)row.transform, 0f, 26f + i * 23f, _suggestionPanel.sizeDelta.x, 23f);
                bool selected = i == _suggestionIndex;
                HoverTint hover = row.GetComponent<HoverTint>();
                hover.Target.color = hover.NormalColor = selected ? VsCodeTheme.SuggestionSelected : Transparent;
                TextMeshProUGUI label = row.GetComponentInChildren<TextMeshProUGUI>(true);
                label.text = _suggestions[i].Trigger;
                label.color = selected ? VsCodeTheme.TextBright :
                    (_suggestions[i].IsKeyword ? VsCodeTheme.CodeKeyword : VsCodeTheme.CodeVariable);
            }
        }

        private void AcceptSuggestion(VzSnippet snippet)
        {
            if (_editor == null || snippet == null)
            {
                return;
            }

            int start = _suggestionStart;
            int end = _suggestionEnd;
            HideSuggestions();
            _editor.ReplaceRange(start, end, snippet.Insert, true);
            HideSuggestions();
            // Keep the popup closed for the inserted text. The next Tab should indent
            // (or the next typed character reopens suggestions for the new token).
            _suppressedSuggestionToken = _editor.GetCurrentToken(out _);
            _suppressedSuggestionCaret = _editor.CaretPosition;
            _lastCompletionFrame = Time.frameCount;
            _editor.Focus();
        }

        private void HideSuggestions()
        {
            if (_suggestionPanel != null)
            {
                _suggestionPanel.gameObject.SetActive(false);
            }

            _suggestions.Clear();
            _lastSuggestionToken = null;
        }

        private void Compile()
        {
            if (_confirmDialog != null)
            {
                return;
            }

            HideSuggestions();
            _focusCountdown = 1;

            string className = NormalizeIdentifier(_classInput == null ? null : _classInput.text, null);
            string rawMethod = _methodInput == null ? string.Empty : _methodInput.text.Trim();
            bool library = string.IsNullOrEmpty(rawMethod);
            string methodName = library ? string.Empty : NormalizeIdentifier(rawMethod, null);
            if (className == null)
            {
                ShowCompileFailure(L.T("类名必须是合法的 C# 标识符。", "Enter a valid C# class name."));
                return;
            }

            if (!library && methodName == null)
            {
                ShowCompileFailure(L.T("方法名必须是合法的 C# 标识符。", "Enter a valid C# method name."));
                return;
            }

            string code = _editor == null ? string.Empty : _editor.Text;
            if (string.IsNullOrEmpty(code))
            {
                ShowCompileFailure(L.T("代码为空。", "Source is empty."));
                return;
            }

            _lastCompiledClass = className;
            string error;
            try
            {
                error = CheckEditorCode(code, className, methodName);
            }
            catch (Exception ex)
            {
                error = L.T("编译器异常：", "Compiler exception: ") + ex.Message;
            }

            if (string.IsNullOrEmpty(error))
            {
                _lastCompiledCode = code;
                _lastCompileError = null;
                UpdateCompileStatus(L.T("编译成功", "Compiled"), VsCodeTheme.StatusSuccess);
                HideProblems();
                return;
            }

            ShowCompileFailure(error);
            Debug.LogError("[VZCode] Compile failed (" + className + "):\n" + error);
            _lastCompiledCode = code;
        }

        private List<CSharpExpressionCompiler.ExpressionSource> BuildCompileSources(
            string currentClassName,
            string currentMethodName,
            string currentCode)
        {
            if (_program == null)
            {
                return null;
            }

            List<CSharpExpressionCompiler.ExpressionSource> sources =
                new List<CSharpExpressionCompiler.ExpressionSource>();
            bool addedCurrent = false;
            foreach (CustomExpression expression in _program.CustomExpressions)
            {
                VZCodeCSharpExpression csharp = expression as VZCodeCSharpExpression;
                if (csharp == null)
                {
                    continue;
                }

                if (ReferenceEquals(csharp, _expression))
                {
                    sources.Add(new CSharpExpressionCompiler.ExpressionSource(
                        currentCode,
                        currentClassName,
                        currentMethodName));
                    addedCurrent = true;
                    continue;
                }

                ExpressionDraft draft;
                if (_drafts.TryGetValue(csharp, out draft))
                {
                    string className = NormalizeIdentifier(draft.ClassName, "MyExpression");
                    string rawMethod = (draft.MethodName ?? string.Empty).Trim();
                    string methodName = string.IsNullOrEmpty(rawMethod)
                        ? string.Empty
                        : (NormalizeIdentifier(rawMethod, "Evaluate") ?? "Evaluate");
                    sources.Add(new CSharpExpressionCompiler.ExpressionSource(
                        draft.Code,
                        className,
                        methodName));
                }
                else if (!string.IsNullOrEmpty(csharp.ClassName))
                {
                    sources.Add(new CSharpExpressionCompiler.ExpressionSource(
                        csharp.Code,
                        csharp.ClassName,
                        csharp.MethodName));
                }
            }

            if (!addedCurrent)
            {
                sources.Add(new CSharpExpressionCompiler.ExpressionSource(
                    currentCode,
                    currentClassName,
                    currentMethodName));
            }

            return sources;
        }

        private void ShowCompileFailure(string error)
        {
            _lastCompileError = error;
            UpdateCompileStatus(L.T("编译失败", "Compile failed"), VsCodeTheme.StatusError);
            ShowProblems(error);
        }

        private void ShowProblems(string error)
        {
            if (_problemsPanel == null || _problemsList == null)
            {
                return;
            }

            string[] lines = (error ?? L.T("未知编译错误。", "Unknown compiler error.")).Split('\n');
            List<string> errors = new List<string>();
            int count = 0;
            foreach (string line in lines)
            {
                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                errors.Add(line.Trim());
                if (line.IndexOf("error CS", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    count++;
                }
            }

            if (errors.Count == 0)
            {
                errors.Add(L.T("未知编译错误。", "Unknown compiler error."));
            }

            if (count == 0)
            {
                count = 1;
            }

            if (_problemsTitle != null)
            {
                _problemsTitle.text = L.T("问题  ", "Problems  ") + count;
            }

            ClearProblemRows();
            for (int i = 0; i < errors.Count; i++)
            {
                CreateProblemRow(errors[i], i);
            }

            _problemsList.sizeDelta = new Vector2(0f, errors.Count * ProblemRowHeight);
            _problemsScroll.StopMovement();
            _problemsList.anchoredPosition = Vector2.zero;
            _problemsPanel.gameObject.SetActive(true);

            if (_problemBadge != null)
            {
                _problemBadge.gameObject.SetActive(true);
                _problemBadgeText.text = count + L.T(" 个错误", count == 1 ? " error" : " errors");
            }

            if (_codeHost != null)
            {
                _codeHost.offsetMin = new Vector2(0f, ProblemsHeight);
            }
        }

        private void ClearProblemRows()
        {
            for (int i = 0; i < _problemRows.Count; i++)
            {
                GameObject row = _problemRows[i];
                if (row != null)
                {
                    row.SetActive(false);
                    Destroy(row);
                }
            }

            _problemRows.Clear();
        }

        private RectTransform CreateProblemRowRoot(string name, int index)
        {
            RectTransform row = UiFactory.CreateRect(name, _problemsList);
            row.anchorMin = new Vector2(0f, 1f);
            row.anchorMax = new Vector2(1f, 1f);
            row.pivot = new Vector2(0.5f, 1f);
            row.anchoredPosition = new Vector2(0f, -index * ProblemRowHeight);
            row.sizeDelta = new Vector2(0f, ProblemRowHeight - 1f);
            _problemRows.Add(row.gameObject);
            return row;
        }

        private void CreateProblemRow(string error, int index)
        {
            RectTransform row = CreateProblemRowRoot("Problem " + index, index);

            Image background = row.gameObject.AddComponent<Image>();
            background.color = Transparent;
            background.sprite = null;
            background.raycastTarget = true;

            Button button = row.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => OnProblemClicked(error));

            HoverTint hover = row.gameObject.AddComponent<HoverTint>();
            hover.Target = background;
            hover.NormalColor = Transparent;
            hover.HoverColor = VsCodeTheme.HoverBackground;

            string errorClass;
            int line;
            int column;
            bool parsed = TryParseDiagnosticLocation(error, out errorClass, out line, out column);
            bool isCurrent = parsed &&
                string.Equals(errorClass, GetCurrentCompiledClass(), StringComparison.Ordinal);
            Color color = parsed && !isCurrent
                ? VsCodeTheme.Warning
                : VsCodeTheme.Error;

            TextMeshProUGUI label = UiFactory.CreateText(
                row,
                "Problem Text",
                error,
                VsCodeTheme.CodeFont,
                11.5f,
                color,
                TextAlignmentOptions.Left);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(2f, 0f);
            label.rectTransform.offsetMax = new Vector2(-2f, 0f);
            label.richText = false;
            label.enableWordWrapping = false;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
        }

        private void RefreshProblemColors()
        {
            string current = GetCurrentCompiledClass();
            foreach (GameObject row in _problemRows)
            {
                TextMeshProUGUI label = row.GetComponentInChildren<TextMeshProUGUI>(true);
                string file;
                int line, column;
                bool located = TryParseDiagnosticLocation(label.text, out file, out line, out column);
                label.color = located && file != current ? VsCodeTheme.Warning : VsCodeTheme.Error;
            }
        }

        private void OnProblemClicked(string error)
        {
            string errorClass;
            int line;
            int column;
            if (!TryParseDiagnosticLocation(error, out errorClass, out line, out column))
            {
                if (_problemsTitle != null)
                {
                    _problemsTitle.text = L.T("问题（该错误没有行号信息）", "Problems (line unavailable)");
                }

                return;
            }

            VZCodeCSharpExpression target = FindDefinitionByErrorClass(errorClass);
            if (target == null)
            {
                if (_problemsTitle != null)
                {
                    _problemsTitle.text = L.T("无法定位 ", "Cannot locate ") + errorClass + L.T(".cs（该类可能已被修改）", ".cs (class may have changed)");
                }

                return;
            }

            JumpToProblem(target, line, column);
        }

        private void JumpToProblem(VZCodeCSharpExpression target, int line, int column)
        {
            if (!ReferenceEquals(target, _expression))
            {
                if (!SwitchToDefinition(target))
                {
                    return;
                }
            }

            if (_editor == null)
            {
                return;
            }

            if (_findVisible)
            {
                CloseFind(false);
            }

            int position = _editor.GetIndexForLineColumn(line, column);
            HideSuggestions();
            _editor.JumpToPosition(position);
            _focusCountdown = 1;
        }

        private VZCodeCSharpExpression FindDefinitionByErrorClass(string errorClass)
        {
            if (string.IsNullOrEmpty(errorClass))
            {
                return null;
            }

            if (string.Equals(errorClass, GetCurrentCompiledClass(), StringComparison.Ordinal))
            {
                return _expression;
            }

            List<VZCodeCSharpExpression> definitions = GetDefinitionList();
            for (int i = 0; i < definitions.Count; i++)
            {
                VZCodeCSharpExpression definition = definitions[i];
                if (ReferenceEquals(definition, _expression))
                {
                    continue;
                }

                if (string.Equals(
                    GetEffectiveClassName(definition),
                    errorClass,
                    StringComparison.Ordinal))
                {
                    return definition;
                }
            }

            return null;
        }

        private string GetCurrentCompiledClass()
        {
            string current = NormalizeIdentifier(_classInput == null ? null : _classInput.text, null);
            if (current != null)
            {
                return current;
            }

            if (!string.IsNullOrEmpty(_lastCompiledClass))
            {
                return _lastCompiledClass;
            }

            return GetIdentifierText(_classInput, "MyExpression");
        }

        private static bool TryParseDiagnosticLocation(
            string error,
            out string className,
            out int line,
            out int column)
        {
            className = null;
            line = 0;
            column = 0;
            if (string.IsNullOrEmpty(error))
            {
                return false;
            }

            int open = error.IndexOf('(');
            if (open <= 0)
            {
                return false;
            }

            string file = error.Substring(0, open);
            if (!file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            int comma = error.IndexOf(',', open + 1);
            if (comma < 0)
            {
                return false;
            }

            int close = error.IndexOf(')', comma + 1);
            if (close < 0)
            {
                return false;
            }

            string lineText = error.Substring(open + 1, comma - open - 1).Trim();
            string columnText = error.Substring(comma + 1, close - comma - 1).Trim();
            if (columnText.EndsWith("+", StringComparison.Ordinal))
            {
                columnText = columnText.Substring(0, columnText.Length - 1);
            }

            if (!int.TryParse(lineText, out line) ||
                !int.TryParse(columnText, out column) ||
                line < 1 ||
                column < 1)
            {
                return false;
            }

            className = file.Substring(0, file.Length - 3);
            return className.Length > 0;
        }

        private void HideProblems()
        {
            CollapseProblems();
            _problemBadge.gameObject.SetActive(false);
            ClearProblemRows();
        }

        private void CollapseProblems()
        {
            _problemsPanel.gameObject.SetActive(false);
            _codeHost.offsetMin = Vector2.zero;
        }

        private void ShowProblemsFromBadge()
        {
            if (_problemsPanel.gameObject.activeSelf)
            {
                CollapseProblems();
            }
            else if (_problemRows.Count > 0)
            {
                _problemsPanel.gameObject.SetActive(true);
                _codeHost.offsetMin = new Vector2(0f, ProblemsHeight);
            }
            else
            {
                ShowTransientStatus(L.T("暂无编译问题", "No compiler problems"), VsCodeTheme.StatusMuted);
            }

            _focusCountdown = 1;
        }

        private void Save()
        {
            if (_confirmDialog != null)
            {
                return;
            }

            HideSuggestions();
            _focusCountdown = 1;

            string className = NormalizeIdentifier(_classInput == null ? null : _classInput.text, null);
            string rawMethod = _methodInput == null ? string.Empty : _methodInput.text.Trim();
            bool library = string.IsNullOrEmpty(rawMethod);
            string methodName = library ? string.Empty : NormalizeIdentifier(rawMethod, null);
            if (className == null)
            {
                ShowProblems(L.T("类名必须是合法的 C# 标识符。", "Enter a valid C# class name."));
                return;
            }

            if (!library && methodName == null)
            {
                ShowProblems(L.T("方法名必须是合法的 C# 标识符。", "Enter a valid C# method name."));
                return;
            }

            string code = _editor == null ? string.Empty : _editor.Text;
            if (string.IsNullOrEmpty(code))
            {
                ShowProblems(L.T("代码为空。", "Source is empty."));
                return;
            }

            if (!Regex.IsMatch(code, @"\bclass\s+" + Regex.Escape(className) + @"\b"))
            {
                ShowProblems(L.T("代码必须定义类 ", "Define class ") + className + L.T("。", "."));
                return;
            }

            if (!library && !Regex.IsMatch(code, @"\b" + Regex.Escape(methodName) + @"\s*\("))
            {
                ShowProblems(L.T("代码必须定义方法 ", "Define method ") + methodName + L.T("。", "."));
                return;
            }

            string name = _nameInput == null ? string.Empty : _nameInput.text;
            if (string.IsNullOrEmpty(name))
            {
                name = VizzyBlockRegistration.CSharpExpressionDefaultName;
            }

            if (_expression == null)
            {
                Action<string, string, string, string> legacyCallback = _onApply;
                _onApply = null;
                _dirty = false;
                RefreshClassRowDirtyDots();
                if (legacyCallback != null)
                {
                    legacyCallback(name, className, methodName, code);
                }

                Close();
                return;
            }

            _drafts[_expression] = new ExpressionDraft
            {
                Definition = _expression,
                Name = name,
                ClassName = className,
                MethodName = methodName,
                Code = code
            };

            List<ExpressionDraft> pending = CollectPendingDrafts();
            Action<string, string, string, string> fallbackCallback = _onApply;
            Action<VZCodeCSharpExpression, string, string, string, string> applyDefinition =
                _onApplyDefinition;
            _onApply = null;
            _onApplyDefinition = null;
            _drafts.Clear();
            _dirty = false;
            RefreshClassRowDirtyDots();

            for (int i = 0; i < pending.Count; i++)
            {
                ExpressionDraft draft = pending[i];
                try
                {
                    if (applyDefinition != null)
                    {
                        applyDefinition(
                            draft.Definition,
                            draft.Name,
                            draft.ClassName,
                            draft.MethodName,
                            draft.Code);
                    }
                    else if (ReferenceEquals(draft.Definition, _expression) &&
                             fallbackCallback != null)
                    {
                        fallbackCallback(
                            draft.Name,
                            draft.ClassName,
                            draft.MethodName,
                            draft.Code);
                    }
                    else
                    {
                        ApplyDraftWithoutBlock(draft);
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogError(
                        "[VZCode] Failed to apply expression " +
                        (draft.Definition == null ? "?" : draft.Definition.ClassName) +
                        ": " + ex);
                }
            }

            Close();
        }

        private List<ExpressionDraft> CollectPendingDrafts()
        {
            List<ExpressionDraft> pending = new List<ExpressionDraft>();
            if (_program != null)
            {
                foreach (CustomExpression expression in _program.CustomExpressions)
                {
                    VZCodeCSharpExpression csharp = expression as VZCodeCSharpExpression;
                    ExpressionDraft draft;
                    if (csharp != null &&
                        _drafts.TryGetValue(csharp, out draft) &&
                        !pending.Contains(draft))
                    {
                        pending.Add(draft);
                    }
                }
            }

            if (_expression != null)
            {
                ExpressionDraft current;
                if (_drafts.TryGetValue(_expression, out current) && !pending.Contains(current))
                {
                    pending.Add(current);
                }
            }

            foreach (KeyValuePair<VZCodeCSharpExpression, ExpressionDraft> pair in _drafts)
            {
                if (!pending.Contains(pair.Value))
                {
                    pending.Add(pair.Value);
                }
            }

            return pending;
        }

        private void ApplyDraftWithoutBlock(ExpressionDraft draft)
        {
            if (draft == null || draft.Definition == null)
            {
                return;
            }

            VZCodeCSharpExpression definition = draft.Definition;
            string name = string.IsNullOrEmpty(draft.Name)
                ? VizzyBlockRegistration.CSharpExpressionDefaultName
                : draft.Name;
            string rawMethod = (draft.MethodName ?? string.Empty).Trim();
            definition.Name = name;
            definition.Format = name;
            definition.CallFormat = name;
            definition.ClassName = NormalizeIdentifier(draft.ClassName, "MyExpression");
            definition.MethodName = string.IsNullOrEmpty(rawMethod)
                ? string.Empty
                : (NormalizeIdentifier(rawMethod, null) ?? string.Empty);
            definition.Code = draft.Code ?? string.Empty;
            CSharpExpressionCompiler.SetProgram(_program);
        }

        private static string NormalizeIdentifier(string value, string fallback)
        {
            if (string.IsNullOrEmpty(value) || !Identifier.IsMatch(value.Trim()))
            {
                return fallback;
            }

            return value.Trim();
        }

        private static float GetEditorFontSize()
        {
            return Mathf.Clamp(ModSettings.Instance?.EditorFontSize?.Value ?? DefaultCodeFontSize, 12f, 32f);
        }

        private static float PanelPrimaryFont()
        {
            return Mathf.Clamp(GetEditorFontSize() - 2f, 13f, 30f);
        }

        private static float PanelSecondaryFont()
        {
            return Mathf.Clamp(PanelPrimaryFont() * 0.74f, 12f, 22f);
        }

        private static float PanelSmallFont()
        {
            return Mathf.Clamp(PanelPrimaryFont() * 0.64f, 11f, 18f);
        }

        private static float PanelButtonFont(float actualSize)
        {
            return actualSize / Mathf.Max(0.01f, UiFactory.FontScale);
        }

        internal static string BuildDefaultCode(string className, string methodName)
        {
            return
                "using System;\n" +
                "using System.Collections.Generic;\n" +
                "using System.Threading.Tasks;\n" +
                "using Assets.Scripts.Vizzy;\n" +
                "using ModApi.Craft.Program;\n" +
                "using UnityEngine;\n" +
                "\n" +
                "public sealed class " + className + "\n" +
                "{\n" +
                "    public async Task<double> " + methodName + "(IThreadContext ctx)\n" +
                "    {\n" +
                L.T("        // 等待一帧：await 0;  等待 N 秒：await 2.0;\n", "        // Wait one frame: await 0;  Wait N seconds: await 2.0;\n") +
                L.T("        // 等条件：while (!条件) await 0;  或 await Vz.Until(() => 条件);\n", "        // Wait for a condition: while (!ready) await 0;  or await Vz.Until(() => ready);\n") +
                L.T("        // 子函数：async Task<double> Helper(IThreadContext ctx) { await 0; return 0.0; }\n", "        // Helper: async Task<double> Helper(IThreadContext ctx) { await 0; return 0.0; }\n") +
                L.T("        // VZ 变量（优先本地，找不到再用全局）：\n", "        // VZ variables (local first, then global):\n") +
                "        //   Vz.Get(ctx, \"name\") / Vz.Set(ctx, \"name\", value)\n" +
                L.T("        // 全局：Vz.GetGlobal(ctx, \"name\") / Vz.SetGlobal(...)\n", "        // Global: Vz.GetGlobal(ctx, \"name\") / Vz.SetGlobal(...)\n") +
                L.T("        // 调用另一个 C# 表达式：Vz.Call(ctx, \"name\")\n", "        // Call another C# expression: Vz.Call(ctx, \"name\")\n") +
                "        return 0.0;\n" +
                "    }\n" +
                "}\n";
        }

        /// <summary>
        /// Cancel / exit path. Always asks for confirmation so a stray click on 取消 cannot
        /// discard the expression; Save keeps using Close directly after it has been saved.
        /// </summary>
        private void RequestClose()
        {
            if (_confirmDialog != null)
            {
                return;
            }

            if (!_initialized || _panel == null)
            {
                Close();
                return;
            }

            ModApi.Ui.MessageDialogScript dialog;
            try
            {
                dialog = Game.Instance.UserInterface.CreateMessageDialog(
                    MessageDialogType.OkayCancel,
                    null);
            }
            catch (Exception ex)
            {
                Debug.LogError("[VZCode] Failed to show the exit confirmation: " + ex);
                return;
            }

            if (dialog == null)
            {
                return;
            }

            _confirmDialog = dialog;
            _focusCountdown = 0;
            HideSuggestions();
            RefreshDirtyState();
            bool dirty = HasUnsavedChanges();
            dialog.MessageText = dirty
                ? L.T("有未保存的修改（可能涉及多个类）。\n确定放弃修改并退出编辑器吗？", "Discard unsaved changes in all files and exit the editor?")
                : L.T("确定退出 C# 表达式编辑器吗？", "Exit the C# expression editor?");
            dialog.OkayButtonText = dirty ? L.T("放弃并退出", "Discard and exit") : L.T("退出", "Exit");
            dialog.CancelButtonText = L.T("继续编辑", "Keep editing");
            dialog.UseDangerButtonStyle = dirty;
            dialog.OkayClicked += delegate(ModApi.Ui.MessageDialogScript d)
            {
                if (ReferenceEquals(_confirmDialog, d))
                {
                    _confirmDialog = null;
                }

                d.Close();
                if (this != null)
                {
                    Close();
                }
            };
            dialog.CancelClicked += delegate(ModApi.Ui.MessageDialogScript d)
            {
                if (ReferenceEquals(_confirmDialog, d))
                {
                    _confirmDialog = null;
                }

                d.Close();
                if (this != null)
                {
                    UpdateUndoRedoButtons();
                    if (_findVisible)
                    {
                        FocusAuxInput(
                            _findReplaceVisible ? _replaceInput : _findInput,
                            false);
                    }
                    else
                    {
                        _focusCountdown = 1;
                    }
                }
            };
            dialog.Closed += delegate(IDialog closed)
            {
                if (ReferenceEquals(_confirmDialog, dialog))
                {
                    _confirmDialog = null;
                }
            };
        }

        private void Close()
        {
            _closedNormally = true;
            if (_initialized)
            {
                ClearDraftsFile();
            }
            if (_confirmDialog != null)
            {
                ModApi.Ui.MessageDialogScript dialog = _confirmDialog;
                _confirmDialog = null;
                try
                {
                    dialog.Close();
                }
                catch (Exception)
                {
                }
            }

            HideSuggestions();
            RestoreNavigation();
            if (_panel == null)
            {
                Destroy(gameObject);
                return;
            }

            _panel.Hide(false, delegate
            {
                if (this != null)
                {
                    gameObject.SetActive(false);
                    Destroy(gameObject);
                }
            });
        }

        private void OnDestroy()
        {
            if (_saveSettingsAt >= 0f) SaveEditorSettings();
            if (!_closedNormally && _initialized)
            {
                SaveDraftsToDisk();
            }

            if (CodeEditorControl.AuxKeyHandler == _auxKeyHandler)
            {
                CodeEditorControl.AuxKeyHandler = null;
            }

            if (_confirmDialog != null)
            {
                ModApi.Ui.MessageDialogScript dialog = _confirmDialog;
                _confirmDialog = null;
                try
                {
                    dialog.Close();
                }
                catch (Exception)
                {
                }
            }

            RestoreNavigation();
        }

        private void SuppressNavigation()
        {
            if (_navigationCaptured || EventSystem.current == null)
            {
                return;
            }

            _navigationWasEnabled = EventSystem.current.sendNavigationEvents;
            EventSystem.current.sendNavigationEvents = false;
            _navigationCaptured = true;
        }

        private void RestoreNavigation()
        {
            if (!_navigationCaptured)
            {
                return;
            }

            _navigationCaptured = false;
            if (EventSystem.current != null)
            {
                EventSystem.current.sendNavigationEvents = _navigationWasEnabled;
            }
        }

        private static RectTransform TopLeft(Transform parent, string name, float x, float y, float width, float height)
        {
            RectTransform rect = UiFactory.CreateRect(name, parent);
            SetTopLeft(rect, x, y, width, height);
            return rect;
        }

        private static void SetTopLeft(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void PlaceLeft(RectTransform rect, float x, float centerOffset, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(x, centerOffset);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void PlaceRight(RectTransform rect, float right, float centerOffset, float width, float height)
        {
            rect.anchorMin = new Vector2(1f, 0.5f);
            rect.anchorMax = new Vector2(1f, 0.5f);
            rect.pivot = new Vector2(1f, 0.5f);
            rect.anchoredPosition = new Vector2(-right, centerOffset);
            rect.sizeDelta = new Vector2(width, height);
        }

        private RectTransform CreateDivider(RectTransform parent, float y)
        {
            Image divider = UiFactory.CreateImage(parent, "Divider", VsCodeTheme.PanelBorder);
            RectTransform rect = divider.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -y);
            rect.sizeDelta = new Vector2(0f, 1f);
            return rect;
        }

        private static Image CreateCSharpBadge(Transform parent, float x, float y, float size)
        {
            Image badge = UiFactory.CreateImage(parent, "C# Badge", VsCodeTheme.Accent);
            RectTransform rect = badge.rectTransform;
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(x, 0f);
            rect.sizeDelta = new Vector2(size, size);

            TextMeshProUGUI text = UiFactory.CreateText(
                rect,
                "Badge Text",
                "C#",
                VsCodeTheme.UiFont,
                7f,
                VsCodeTheme.TextBright,
                TextAlignmentOptions.Center);
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = Vector2.zero;
            text.rectTransform.offsetMax = Vector2.zero;
            text.fontStyle = FontStyles.Bold;
            return badge;
        }

        private ScrollRect CreateScrollArea(RectTransform parent, float top, float bottom, out RectTransform content)
        {
            RectTransform viewport = UiFactory.CreateRect("Viewport", parent);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(0f, bottom);
            viewport.offsetMax = new Vector2(0f, -top);
            viewport.gameObject.AddComponent<RectMask2D>();

            Image background = viewport.gameObject.AddComponent<Image>();
            background.color = Transparent;
            background.sprite = null;
            background.raycastTarget = true;

            ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;

            content = UiFactory.CreateRect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0f, 0f);

            VerticalLayoutGroup layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            layout.spacing = 0f;
            layout.padding = new RectOffset(0, 0, 4, 4);

            ContentSizeFitter fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.content = content;
            return scroll;
        }

        private static T FindChild<T>(Transform parent, string name) where T : Component
        {
            Transform child = parent.Find(name);
            return child == null ? null : child.GetComponent<T>();
        }

        private sealed class ActivityItem
        {
            public RectTransform Root;
            public Image Background;
            public Image Icon;
            public Image Indicator;
            public string View;
            public Action Action;
        }

        private sealed class ExplorerSection
        {
            public RectTransform Root;
            public RectTransform Header;
            public RectTransform Content;
            public Image Chevron;
            public string Title;
            public float ContentHeight;
            public bool Expanded;
        }

        private sealed class SnippetGroupNode
        {
            public VzSnippetGroup Group;
            public RectTransform Header;
            public Image Chevron;
            public bool Expanded;
            public readonly List<RectTransform> Rows = new List<RectTransform>();
            public readonly List<SnippetGroupNode> Groups = new List<SnippetGroupNode>();
        }
    }
}
