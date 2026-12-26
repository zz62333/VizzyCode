namespace Assets.Scripts.Vizzy
{
    using System.Collections.Generic;
    using Assets.Scripts.Vizzy.CodeUi;
    using TMPro;
    using UnityEngine;
    using UnityEngine.UI;

    public partial class CustomExpressionDialog
    {
        private RectTransform _windowFrame;
        private Vector2 _frameSize;
        private Button _commandCenter;
        private TextMeshProUGUI _activityHint;
        private ScrollRect _explorerScroll;
        private ScrollRect _problemsScroll;
        private ScrollRect _tabScroll;
        private RectTransform _tabNavigation;
        private int _statusCaret = -1;
        private int _lastShortcutFrame = -1;
        private readonly Dictionary<VZCodeCSharpExpression, CodeEditorControl.ViewState> _views =
            new Dictionary<VZCodeCSharpExpression, CodeEditorControl.ViewState>();

        private sealed class FileTab
        {
            public RectTransform Root;
            public HoverTint Hover;
            public TextMeshProUGUI Label;
            public GameObject Accent;
            public GameObject Dirty;
        }

        // Work in canvas units, independent of game DPI. Keep the configured code
        // font at native size unless the entire window is below the usable minimum.
        private void SizeWorkbench()
        {
            _frameSize = _windowFrame.rect.size;
            if (_frameSize.x <= 0f || _frameSize.y <= 0f)
            {
                return;
            }

            float scale = Mathf.Min(1f, Mathf.Min(_frameSize.x / 800f, _frameSize.y / 480f));
            _window.sizeDelta = _frameSize / scale - _frameSize;
            _window.localScale = new Vector3(scale, scale, 1f);
        }

        private void RefreshWorkbenchLayout()
        {
            Vector2 size = _window.rect.size;
            float available = size.x - 510f;
            float centerWidth = Mathf.Min(520f, Mathf.Min(available - 230f, size.x * 0.34f));
            _commandCenter.gameObject.SetActive(centerWidth >= 210f);
            if (centerWidth >= 210f)
            {
                float left = Mathf.Min((size.x - centerWidth) / 2f, available - centerWidth);
                PlaceLeft((RectTransform)_commandCenter.transform, left, 0f, centerWidth, 28f);
            }

            // Reserve the right edge for wrap, auto-compile, position and problems.
            float statusSpace = Mathf.Max(0f, size.x - 620f);
            float compileWidth = Mathf.Min(300f, statusSpace * 0.46f);
            PlaceLeft(_compileStatusText.rectTransform, 128f, 0f, compileWidth, StatusBarHeight);
            PlaceLeft(_liveCheckText.rectTransform, 140f + compileWidth, 0f,
                statusSpace - compileWidth, StatusBarHeight);
            FitOverlay(_quickOpenPanel, size.x - 24f, size.y - 60f);
            FitOverlay(_findPanel, _codeHost.rect.width - 32f, _codeHost.rect.height - 16f);
            LayoutFileTabs();
            if (HasSuggestions)
            {
                PositionSuggestionPanel();
            }
        }

        private static void FitOverlay(RectTransform panel, float width, float height)
        {
            if (width <= 0f || height <= 0f)
            {
                return;
            }

            float scale = Mathf.Min(1f, Mathf.Min(width / panel.rect.width, height / panel.rect.height));
            panel.localScale = new Vector3(scale, scale, 1f);
        }

        private static void AddInputBorder(GameObject root)
        {
            Outline outline = root.AddComponent<Outline>();
            outline.effectColor = VsCodeTheme.StrongBorder;
            outline.effectDistance = new Vector2(1f, -1f);
        }

        private static void StyleStatusToggle(Button button, string title, bool enabled)
        {
            HoverTint hover = button.GetComponent<HoverTint>();
            hover.NormalColor = enabled ? VsCodeTheme.WithAlpha(Color.black, 0.25f) : Transparent;
            hover.HoverColor = VsCodeTheme.WithAlpha(Color.white, 0.16f);
            hover.Target.color = hover.NormalColor;
            TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>(true);
            label.text = title + (enabled ? L.T(" 开", " On") : L.T(" 关", " Off"));
            label.color = enabled ? VsCodeTheme.TextBright : VsCodeTheme.StatusMuted;
        }

        private void BuildActivityHint()
        {
            Image hint = UiFactory.CreateImage(_body, "Activity Hint", VsCodeTheme.InputBackground);
            AddInputBorder(hint.gameObject);
            _activityHint = UiFactory.CreateText(hint.transform, "Label", string.Empty,
                VsCodeTheme.UiFont, 11f, VsCodeTheme.TextBright, TextAlignmentOptions.Center);
            hint.gameObject.SetActive(false);
        }

        private void ShowActivityHint(ActivityItem item, bool visible)
        {
            if (_activityHint == null)
            {
                return;
            }

            RectTransform hint = (RectTransform)_activityHint.transform.parent;
            hint.gameObject.SetActive(visible);
            if (visible)
            {
                _activityHint.text = item.Root.name + (item == _filesActivity ? "  Ctrl+B" :
                    item == _searchActivity ? "  Ctrl+Shift+F" : item == _shortcutsActivity ? "  F1" : string.Empty);
                SetTopLeft(hint, ActivityBarWidth + 6f, -item.Root.anchoredPosition.y + 4f,
                    Mathf.Ceil(_activityHint.preferredWidth) + 24f, 30f);
                hint.SetAsLastSibling();
            }
        }

        private void RestoreActivity()
        {
            if (_referenceOverlay.gameObject.activeSelf)
            {
                SelectActivity(_runtimePage.gameObject.activeSelf ? null : _settingsPage.gameObject.activeSelf ? _settingsActivity :
                    _tutorialPage.gameObject.activeSelf ? _tutorialActivity : _shortcutsActivity);
            }
            else
            {
                SelectActivity(!_sidebar.gameObject.activeSelf ? null :
                    (_sidebarViews["EXPLORER"].activeSelf ? _filesActivity : _searchActivity));
            }
        }

        private void SetSidebarVisible(bool visible)
        {
            _sidebar.gameObject.SetActive(visible);
            _editorGroup.offsetMin = new Vector2(ActivityBarWidth + (visible ? SidebarWidth : 0f), 0f);
            RestoreActivity();
            RefreshWorkbenchLayout();
        }

        private void ToggleSidebar()
        {
            HideSuggestions();
            SetSidebarVisible(!_sidebar.gameObject.activeSelf);
            _editor.Focus();
        }

        private RectTransform CreateListViewport(RectTransform parent, float top, float bottom,
            out ScrollRect scroll)
        {
            RectTransform content = CreateFixedScrollArea(parent, 0f, top, 0f, 0f, out scroll);
            RectTransform viewport = scroll.viewport;
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(0f, bottom);
            viewport.offsetMax = new Vector2(0f, -top);
            scroll.inertia = false;
            scroll.scrollSensitivity = 54f;

            scroll.verticalScrollbar = CreateListScrollbar(parent, top, bottom, Scrollbar.Direction.BottomToTop);
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return content;
        }

        private static Scrollbar CreateListScrollbar(RectTransform parent, float top, float bottom,
            Scrollbar.Direction direction, float width = 7f)
        {
            Image track = UiFactory.CreateImage(parent, "Scroll Track", Transparent, true);
            RectTransform bar = track.rectTransform;
            bar.anchorMin = new Vector2(1f, 0f);
            bar.anchorMax = Vector2.one;
            bar.offsetMin = new Vector2(-width - 1f, bottom);
            bar.offsetMax = new Vector2(-1f, -top);
            RectTransform slidingArea = UiFactory.CreateRect("Sliding Area", bar);
            Image handle = UiFactory.CreateImage(slidingArea, "Handle", VsCodeTheme.ScrollbarHandle, true);
            Scrollbar scrollbar = track.gameObject.AddComponent<Scrollbar>();
            scrollbar.direction = direction;
            scrollbar.handleRect = handle.rectTransform;
            scrollbar.targetGraphic = handle;
            scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };
            return scrollbar;
        }

        private void RevealClassRow()
        {
            if (_activeRow == null || !_folderExpanded)
            {
                return;
            }

            float top = -_fileRow.anchoredPosition.y - _activeRow.Root.anchoredPosition.y;
            float offset = _explorerView.anchoredPosition.y;
            float height = _explorerScroll.viewport.rect.height;
            if (height >= ClassRowHeight)
            {
                _explorerScroll.StopMovement();
                _explorerView.anchoredPosition = new Vector2(0f,
                    Mathf.Clamp(offset, top + ClassRowHeight - height, top));
            }
        }

        private void BuildFileTabs()
        {
            RectTransform viewport = UiFactory.CreateRect("Files", _tabBar);
            viewport.gameObject.AddComponent<RectMask2D>();
            _tabScroll = viewport.gameObject.AddComponent<ScrollRect>();
            _tabScroll.viewport = viewport;
            _tabScroll.horizontal = true;
            _tabScroll.vertical = false;
            _tabScroll.movementType = ScrollRect.MovementType.Clamped;
            _tabScroll.inertia = false;
            _tabScroll.scrollSensitivity = 96f;
            RectTransform content = UiFactory.CreateRect("Tabs", viewport);
            content.anchorMax = new Vector2(0f, 1f);
            content.pivot = new Vector2(0f, 0.5f);
            content.anchoredPosition = Vector2.zero;
            _tabScroll.content = content;

            _tabNavigation = UiFactory.CreateRect("Tab Navigation", _tabBar);
            PlaceRight(_tabNavigation, 2f, 0f, 64f, TabBarHeight);
            for (int i = 0; i < 2; i++)
            {
                int delta = i == 0 ? -1 : 1;
                Button button = CreateFindButton(_tabNavigation, i == 0 ? "Previous" : "Next",
                    string.Empty, i * 32f, 0f, 32f, TabBarHeight, 12f, () => CycleFile(delta));
                Image arrow = UiFactory.CreateImage(button.transform, "Arrow", VsCodeTheme.TextPrimary);
                arrow.sprite = VsCodeIcons.Get(VsCodeIcon.ChevronRight);
                arrow.rectTransform.offsetMin = new Vector2(7f, 9f);
                arrow.rectTransform.offsetMax = new Vector2(-7f, -9f);
                arrow.rectTransform.localScale = new Vector3(delta, 1f, 1f);
            }
        }

        private FileTab CreateFileTab(ClassRow row)
        {
            Button button = UiFactory.CreateButton(_tabScroll.content, "File Tab", string.Empty,
                VsCodeTheme.UiFont, 11.5f, VsCodeTheme.TabInactiveBackground, VsCodeTheme.HoverBackground,
                VsCodeTheme.TextPrimary, () => SwitchToDefinition(row.Definition));
            RectTransform root = (RectTransform)button.transform;
            TextMeshProUGUI title = button.GetComponentInChildren<TextMeshProUGUI>(true);
            title.alignment = TextAlignmentOptions.Left;
            title.rectTransform.offsetMin = new Vector2(34f, 0f);
            title.rectTransform.offsetMax = new Vector2(-23f, 0f);
            title.overflowMode = TextOverflowModes.Ellipsis;
            CreateCSharpBadge(root, 11f, 10f, 15f);
            Image accent = UiFactory.CreateImage(root, "Active Tab", VsCodeTheme.Accent);
            accent.rectTransform.anchorMin = new Vector2(0f, 1f);
            accent.rectTransform.offsetMin = new Vector2(0f, -2f);
            accent.rectTransform.offsetMax = Vector2.zero;
            TextMeshProUGUI dot = UiFactory.CreateText(root, "Unsaved", "●", VsCodeTheme.UiFont,
                9f, VsCodeTheme.TextBright, TextAlignmentOptions.Center);
            PlaceRight(dot.rectTransform, 7f, 0f, 12f, TabBarHeight);
            return new FileTab
            {
                Root = root, Hover = button.GetComponent<HoverTint>(), Label = title,
                Accent = accent.gameObject, Dirty = dot.gameObject
            };
        }

        private void LayoutFileTabs()
        {
            int count = _classRows.Count;
            float width = _tabBar.rect.width;
            bool overflow = count * 132f > width;
            _tabNavigation.gameObject.SetActive(overflow);
            _tabScroll.viewport.offsetMax = new Vector2(overflow ? -68f : 0f, 0f);
            float visible = _tabScroll.viewport.rect.width;
            float tabWidth = Mathf.Clamp(Mathf.Floor(visible / Mathf.Max(1, count)), 132f, 196f);
            RectTransform strip = _tabScroll.content;
            strip.sizeDelta = new Vector2(tabWidth * count, 0f);
            for (int i = 0; i < count; i++)
            {
                SetTopLeft(_classRows[i].Tab.Root, i * tabWidth, 0f, tabWidth - 1f, TabBarHeight);
            }

            if (_activeRow != null && visible >= tabWidth)
            {
                float start = _activeRow.Tab.Root.anchoredPosition.x;
                float scroll = Mathf.Clamp(-strip.anchoredPosition.x, start + tabWidth - visible, start);
                strip.anchoredPosition = new Vector2(-Mathf.Clamp(scroll, 0f,
                    Mathf.Max(0f, strip.sizeDelta.x - visible)), 0f);
            }
        }

        private bool HandleWorkbenchShortcut(Event evt)
        {
            if ((!evt.control && !evt.command) || evt.alt)
            {
                return false;
            }

            KeyCode key = evt.keyCode;
            bool matches = key == KeyCode.Tab || (evt.shift
                ? key == KeyCode.M || key == KeyCode.E || key == KeyCode.O
                : key == KeyCode.B || key == KeyCode.H);
            if (!matches)
            {
                return false;
            }

            if (_lastShortcutFrame == Time.frameCount)
            {
                return true;
            }

            _lastShortcutFrame = Time.frameCount;
            switch (key)
            {
                case KeyCode.Tab: CycleFile(evt.shift ? -1 : 1); break;
                case KeyCode.B: ToggleSidebar(); break;
                case KeyCode.H: OpenFind(true); break;
                case KeyCode.E: ShowEditorView(); break;
                case KeyCode.O: OpenQuickOpen(QuickOpenMode.Symbols); break;
                case KeyCode.M: ShowProblemsFromBadge(); break;
            }

            return true;
        }

        private void CycleFile(int delta)
        {
            int count = _classRows.Count;
            if (count > 1 && _activeRow != null)
            {
                int next = (_classRows.IndexOf(_activeRow) + delta + count) % count;
                SwitchToDefinition(_classRows[next].Definition);
            }
        }
    }
}
