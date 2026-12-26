namespace Assets.Scripts.Vizzy
{
    using Assets.Scripts.Vizzy.CodeUi;
    using TMPro;
    using UnityEngine;

    public partial class CustomExpressionDialog
    {
        private void AddLanguageButton(RectTransform titleBar)
        {
            var button = UiFactory.CreateButton(titleBar, "Language", L.T("English", "中文"),
                VsCodeTheme.UiFont, 12f, VsCodeTheme.InputBackground, VsCodeTheme.HoverBackground,
                VsCodeTheme.TextBright, () => ChangeLanguage(false));
            PlaceLeft((RectTransform)button.transform, 136f, 0f, 78f, 26f);
            button.GetComponentInChildren<TMP_Text>().fontSizeMax = 14f;
        }

        private void ChangeLanguage(bool fromSettings)
        {
            if (_confirmDialog != null || _editor == null) return;
            var settings = ModSettings.Instance;
            bool english = !L.English;
            settings?.English?.UpdateAndCommit(english);
            L.English = english;

            // Keep the actual editor and all file state. Only replace the controls
            // around it. In particular, never reload a draft or translate user text.
            string name = _nameInput.text, type = _classInput.text, method = _methodInput.text;
            string search = _searchInput.text, replacement = _searchReplaceInput.text;
            bool sidebar = _sidebar.gameObject.activeSelf, searching = _sidebarViews["SEARCH"].activeSelf;
            bool auto = _autoCompile, problems = _problemsPanel.gameObject.activeSelf;
            bool hasProblems = _problemRows.Count > 0;
            bool showSettings = fromSettings || _settingsPage.gameObject.activeInHierarchy;
            bool showRuntime = _runtimePage.gameObject.activeInHierarchy;
            bool showTutorial = _tutorialPage.gameObject.activeInHierarchy;
            bool showKeys = _shortcutsPage.gameObject.activeInHierarchy;
            if (_findVisible) CloseFind(false);
            _quickOpenVisible = false;
            _sidebarViews.Clear();
            _activityItems.Clear();
            _explorerSections.Clear();
            _snippetGroupRoots.Clear();
            _searchResultRows.Clear();
            _classRows.Clear();
            _outlineEntries.Clear();
            _outlineRowNodes.Clear();
            _quickOpenRows.Clear();
            _quickOpenItems.Clear();
            _quickOpenFiltered.Clear();
            _suggestionRows.Clear();
            _problemRows.Clear();
            _shortcutRows.Clear();
            _shortcutContent = null;
            _activeLesson = null;
            _activeLessonTab = null;
            _refreshSettingsControls = null;
            _settingsNotice = null;
            _transientStatus = null;
            _statusCaret = -1;

            var previous = _window;
            _window = UiFactory.CreateRect("Workbench", _windowFrame);
            SizeWorkbench();
            BuildWindow();
            previous.gameObject.SetActive(false);
            Destroy(previous.gameObject);
            _nameInput.SetTextWithoutNotify(name);
            _classInput.SetTextWithoutNotify(type);
            _methodInput.SetTextWithoutNotify(method);
            _searchInput.SetTextWithoutNotify(search);
            _searchReplaceInput.SetTextWithoutNotify(replacement);
            _autoCompile = auto;
            StyleStatusToggle(_autoCompileButton, L.T("自动编译", "Auto build"), auto);
            RefreshOutlineFromCode();
            RebuildClassRows();
            UpdateFileLabels();
            UpdateUndoRedoButtons();
            ScheduleLiveChecks(0.05f);
            if (hasProblems && !string.IsNullOrEmpty(_lastCompileError))
            {
                ShowProblems(_lastCompileError);
                if (!problems) CollapseProblems();
            }
            if (_lastCompiledCode == null) UpdateCompileStatus(L.T("未编译", "Not compiled"), VsCodeTheme.StatusMuted);
            else if (_lastCompiledCode != _editor.Text) UpdateCompileStatus(L.T("已修改", "Modified"), VsCodeTheme.StatusWarning);
            else if (hasProblems) UpdateCompileStatus(L.T("编译失败", "Compile failed"), VsCodeTheme.StatusError);
            else UpdateCompileStatus(L.T("编译成功", "Compiled"), VsCodeTheme.StatusSuccess);
            if (searching) ShowSearchView();
            SetSidebarVisible(sidebar);
            if (showSettings) ShowReference(ReferencePage.Settings);
            else if (showRuntime) ShowReference(ReferencePage.Runtime);
            else if (showTutorial) ShowReference(ReferencePage.Tutorial);
            else if (showKeys) ShowReference(ReferencePage.Shortcuts);
            if (settings?.English != null) SaveEditorSettings();
            else ShowTransientStatus(L.T("设置暂不可用，语言仅在本次游戏生效。",
                "Settings unavailable. Language changed for this session only."), VsCodeTheme.StatusWarning, 4f);
        }
    }
}
