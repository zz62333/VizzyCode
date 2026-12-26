namespace Assets.Scripts.Vizzy
{
    using System;
    using System.Collections.Generic;
    using Assets.Scripts.Vizzy.CodeUi;
    using TMPro;
    using UnityEngine;
    using UnityEngine.EventSystems;
    using UnityEngine.UI;

    public partial class CustomExpressionDialog
    {
        private enum ReferencePage { Settings, Tutorial, Shortcuts, Runtime }

        private ActivityItem _settingsActivity;
        private ActivityItem _tutorialActivity;
        private ActivityItem _shortcutsActivity;
        private RectTransform _referenceOverlay;
        private RectTransform _settingsPage;
        private RectTransform _tutorialPage;
        private RectTransform _shortcutsPage;
        private Button _settingsTab;
        private Button _tutorialTab;
        private Button _shortcutsTab;
        private TMP_InputField _shortcutFilter;
        private RectTransform _shortcutContent;
        private TextMeshProUGUI _noShortcuts;
        private readonly List<ShortcutRow> _shortcutRows = new List<ShortcutRow>();

        private sealed class ShortcutRow
        {
            public RectTransform Root;
            public string SearchText;
        }

        private void BuildReferenceOverlay()
        {
            _referenceOverlay = UiFactory.CreateImage(_body, "Reference", VsCodeTheme.EditorBackground, true).rectTransform;
            _referenceOverlay.offsetMin = new Vector2(ActivityBarWidth, 0f);
            RectTransform header = UiFactory.CreateImage(_referenceOverlay, "Header", VsCodeTheme.TitleBarBackground, true).rectTransform;
            header.anchorMin = new Vector2(0f, 1f);
            header.offsetMin = new Vector2(0f, -52f);
            header.offsetMax = Vector2.zero;
            _settingsTab = CreateReferenceTab(header, L.T("设置", "Settings"), 12f, 80f, ReferencePage.Settings);
            _tutorialTab = CreateReferenceTab(header, L.T("教程", "Tutorial"), 96f, 80f, ReferencePage.Tutorial);
            _shortcutsTab = CreateReferenceTab(header, L.T("快捷键", "Shortcuts"), 180f, 100f, ReferencePage.Shortcuts);
            _runtimeTab = CreateReferenceTab(header, L.T("运行时错误", "Runtime errors"), 288f, 156f, ReferencePage.Runtime);
            Button close = UiFactory.CreateButton(header, "Close", L.T("返回编辑器", "Back to editor"), VsCodeTheme.UiFont,
                12f, VsCodeTheme.StrongBorder, VsCodeTheme.HoverBackground, VsCodeTheme.TextBright, CloseReference);
            PlaceRight((RectTransform)close.transform, 16f, 0f, 124f, 32f);

            _shortcutFilter = UiFactory.CreateInputField(header, "Filter Shortcuts", VsCodeTheme.UiFont,
                12f, false, L.T("搜索快捷键", "Filter keys"), VsCodeTheme.InputBackground, VsCodeTheme.TextBright, VsCodeTheme.TextMuted);
            RectTransform filter = (RectTransform)_shortcutFilter.transform;
            filter.offsetMin = new Vector2(452f, 10f);
            filter.offsetMax = new Vector2(-160f, -10f);
            _shortcutFilter.restoreOriginalTextOnEscape = false;
            _shortcutFilter.onValueChanged.AddListener(FilterShortcuts);

            _settingsPage = UiFactory.CreateRect("Editor Settings", _referenceOverlay);
            _tutorialPage = UiFactory.CreateRect("Tutorial", _referenceOverlay);
            _shortcutsPage = UiFactory.CreateRect("Keyboard Shortcuts", _referenceOverlay);
            _runtimePage = UiFactory.CreateRect("Runtime Errors", _referenceOverlay);
            _runtimePage.gameObject.SetActive(false);
            _referenceOverlay.gameObject.SetActive(false);
            RefreshRuntimeBadge();
        }

        private Button CreateReferenceTab(RectTransform header, string title, float left, float width, ReferencePage page)
        {
            Button tab = UiFactory.CreateButton(header, title, title, VsCodeTheme.UiFont, 13f,
                Transparent, VsCodeTheme.HoverBackground, VsCodeTheme.TextBright, () => ShowReference(page));
            PlaceLeft((RectTransform)tab.transform, left, 0f, width, 36f);
            return tab;
        }

        private static void SelectReferenceTab(Button tab, bool selected)
        {
            HoverTint hover = tab.GetComponent<HoverTint>();
            hover.NormalColor = selected ? VsCodeTheme.SelectedBackground : Transparent;
            hover.Target.color = hover.NormalColor;
            tab.GetComponentInChildren<TMP_Text>(true).color = selected ? VsCodeTheme.TextBright : VsCodeTheme.TextDim;
        }

        private void ShowReference(ReferencePage page)
        {
            if (_confirmDialog != null) return;
            _focusCountdown = 0;
            HideSuggestions();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);

            _referenceOverlay.gameObject.SetActive(true);
            _referenceOverlay.SetAsLastSibling();
            bool settings = page == ReferencePage.Settings;
            bool tutorial = page == ReferencePage.Tutorial;
            bool shortcuts = page == ReferencePage.Shortcuts;
            bool runtime = page == ReferencePage.Runtime;
            _runtimePage.gameObject.SetActive(runtime);
            SelectReferenceTab(_runtimeTab, runtime);
            if (runtime) ShowRuntimeErrors();
            _settingsPage.gameObject.SetActive(settings);
            _tutorialPage.gameObject.SetActive(tutorial);
            _shortcutsPage.gameObject.SetActive(shortcuts);
            _shortcutFilter.gameObject.SetActive(shortcuts);
            SelectReferenceTab(_settingsTab, settings);
            SelectReferenceTab(_tutorialTab, tutorial);
            SelectReferenceTab(_shortcutsTab, shortcuts);
            RestoreActivity();
            if (settings) ShowEditorSettings();
            if (tutorial && _tutorialPage.childCount == 0) BuildTutorialPage();
            if (shortcuts)
            {
                // Build the long list only when it is first requested.
                if (_shortcutContent == null) BuildShortcutsPage();
                FocusAuxInput(_shortcutFilter, true);
            }
        }

        private void CloseReference()
        {
            _referenceOverlay.gameObject.SetActive(false);
            RestoreActivity();
            if (_findVisible) FocusAuxInput(_findReplaceVisible ? _replaceInput : _findInput, false);
            else _focusCountdown = 1;
        }

        private void BuildShortcutsPage()
        {
            ScrollRect scroll;
            _shortcutContent = CreateListViewport(_shortcutsPage, 56f, 8f, out scroll);
            _noShortcuts = UiFactory.CreateText(_shortcutsPage, "No Results", L.T("没有匹配的快捷键，请换个关键词。", "No shortcuts found. Try another keyword."),
                VsCodeTheme.UiFont, 13f, VsCodeTheme.TextMuted, TextAlignmentOptions.Center);

            AddShortcutGroup(L.T("编辑器与文件", "Editor and files"));
            AddShortcut("F1", L.T("在代码区打开快捷键页", "Open shortcuts from the editor"));
            AddShortcut("Ctrl + S", L.T("保存所有修改并关闭编辑器", "Save all edits and close the editor"));
            AddShortcut("Ctrl + Enter", L.T("编译整个程序的 C# 代码，查看错误详情", "Compile all C# files and show problems"));
            AddShortcut("Ctrl + Shift + M", L.T("显示或收起编译问题面板", "Toggle compiler problems"));
            AddShortcut("Ctrl + Tab", L.T("切换到下一个类文件", "Next class file"));
            AddShortcut("Ctrl + Shift + Tab", L.T("切换到上一个类文件", "Previous class file"));
            AddShortcut("Ctrl + B", L.T("显示或隐藏侧栏", "Toggle sidebar"));
            AddShortcut("Ctrl + Shift + E", L.T("打开资源管理器", "Open Explorer"));
            AddShortcut("Alt + Z", L.T("切换自动换行，保留源码中的换行符", "Toggle word wrap without changing the source"));

            AddShortcutGroup(L.T("代码导航与折叠", "Navigation and folding"));
            AddShortcut("Ctrl + P", L.T("快速打开类、方法或命令，输入 > 只看命令", "Find classes, methods and commands. Type > for commands"));
            AddShortcut("Ctrl + Shift + P", L.T("打开命令面板", "Open Command Palette"));
            AddShortcut("Ctrl + Shift + O", L.T("转到当前文件的类或方法", "Go to a class or method in this file"));
            AddShortcut("Ctrl + G", L.T("跳转到指定行", "Go to line"));
            AddShortcut(L.T("F12 / Ctrl + 单击", "F12 / Ctrl + click"), L.T("跳转到标识符的定义，有多个候选时打开列表", "Go to definition or list matching declarations"));
            AddShortcut("Ctrl + Shift + [", L.T("折叠当前代码块", "Fold block"));
            AddShortcut("Ctrl + Shift + ]", L.T("展开当前代码块", "Unfold block"));
            AddShortcut(L.T("Shift + 滚轮", "Shift + wheel"), L.T("横向滚动未折行的长代码", "Scroll horizontally with word wrap off"));

            AddShortcutGroup(L.T("编辑与选择", "Editing and selection"));
            AddShortcut("Ctrl + Z", L.T("撤销", "Undo"));
            AddShortcut("Ctrl + Y / Ctrl + Shift + Z", L.T("重做", "Redo"));
            AddShortcut("Ctrl + A", L.T("全选", "Select all"));
            AddShortcut("Ctrl + C / Ctrl + X", L.T("复制 / 剪切选中内容，包含折叠的代码", "Copy / cut selection, including folded code"));
            AddShortcut("Ctrl + V", L.T("粘贴剪贴板内容", "Paste"));
            AddShortcut("Ctrl + D", L.T("在原处复制当前行或选中内容", "Duplicate line or selection"));
            AddShortcut("Ctrl + /", L.T("注释或取消注释当前行、选中行", "Toggle line comments"));
            AddShortcut("Shift + Alt + F", L.T("格式化当前文档", "Format document"));
            AddShortcut("← / → / ↑ / ↓", L.T("移动光标，按住 Shift 可扩展选区", "Move the cursor. Hold Shift to extend selection"));
            AddShortcut("Ctrl + ← / Ctrl + →", L.T("按单词移动光标", "Move by word"));
            AddShortcut("Home / End", L.T("移到行首 / 行尾", "Go to start / end of line"));
            AddShortcut("Ctrl + Home / Ctrl + End", L.T("移到文件开头 / 末尾", "Go to start / end of file"));
            AddShortcut("Page Up / Page Down", L.T("向上 / 向下移动一页", "Page up / down"));
            AddShortcut(L.T("Shift + 移动键或单击", "Shift + move or click"), L.T("从选区起点选到新位置，也可配合按词移动或翻页", "Extend selection by character, word or page"));
            AddShortcut("Backspace / Delete", L.T("向前 / 向后删除字符，或删除选中内容", "Delete before / after the cursor or remove the selection"));

            AddShortcutGroup(L.T("补全与缩进", "Suggestions and indentation"));
            AddShortcut("Ctrl + Space", L.T("手动显示补全建议（Ctrl + 空格）", "Show suggestions"));
            AddShortcut("↑ / ↓", L.T("在补全列表中选择上一项 / 下一项", "Previous / next suggestion"));
            AddShortcut("Tab / Enter", L.T("接受当前补全建议，Tab 也可直接尝试补全", "Accept suggestion. Tab can also complete directly"));
            AddShortcut("Esc", L.T("关闭补全列表", "Dismiss suggestions"));
            AddShortcut("← / → / Home / End", L.T("关闭补全列表并移动光标", "Dismiss suggestions and move the cursor"));
            AddShortcut("Tab", L.T("在行首缩进 4 个空格，或整体缩进选中行", "Indent by four spaces or indent selected lines"));
            AddShortcut("Shift + Tab", L.T("减少当前行或选中行的缩进", "Outdent current or selected lines"));
            AddShortcut("Enter", L.T("换行，开启自动缩进时延续缩进和行注释", "New line. Auto indent continues indentation and comments"));
            AddShortcut("(   [   {   \"   '", L.T("自动配对开启时补齐括号或引号，也可包住选区", "Auto pair brackets or quotes around the selection"));
            AddShortcut(")   ]   }", L.T("自动缩进开启时，在行首输入右括号回退一级", "Auto indent outdents a closing bracket at line start"));
            AddShortcut("Backspace", L.T("自动配对开启时，删除光标两侧的空括号或引号", "With auto pair on, delete both empty brackets or quotes"));

            AddShortcutGroup(L.T("查找与替换", "Find and replace"));
            AddShortcut("Ctrl + F", L.T("在当前文件中查找", "Find in current file"));
            AddShortcut("Ctrl + H", L.T("打开当前文件的查找和替换", "Find and replace in current file"));
            AddShortcut("Ctrl + Shift + F", L.T("在侧栏中跨所有类搜索", "Search all classes in the sidebar"));
            AddShortcut("F3 / Shift + F3", L.T("查找下一个 / 上一个匹配项", "Next / previous match"));
            AddShortcut("Enter / Shift + Enter", L.T("查找框中跳到下一个 / 上一个匹配项", "In Find, go to next / previous match"));
            AddShortcut("Enter", L.T("替换框中替换当前匹配项", "In Replace, replace current match"));
            AddShortcut("Shift + Enter", L.T("替换框中跳到上一个匹配项", "In Replace, go to previous match"));
            AddShortcut("Esc", L.T("关闭查找栏并返回代码区", "Close Find and return to code"));

            AddShortcutGroup(L.T("快速打开与命令面板", "Quick Open and Command Palette"));
            AddShortcut("↑ / Shift + Tab", L.T("选中上一项", "Select previous item"));
            AddShortcut("↓ / Tab", L.T("选中下一项", "Select next item"));
            AddShortcut("Enter", L.T("打开所选项目或执行命令", "Open selection or run command"));
            AddShortcut("Ctrl + P / Ctrl + Shift + P", L.T("在快速打开和命令面板之间切换", "Switch between Quick Open and Command Palette"));
            AddShortcut("Ctrl + F / Ctrl + Shift + F", L.T("转到当前文件查找 / 全局搜索", "Find in file / search all classes"));
            AddShortcut("Esc", L.T("关闭列表，或从设置、教程、快捷键页返回编辑器", "Close list or return to the editor"));

            AddShortcutGroup(L.T("按键说明", "Key names"));
            AddShortcut("Command / Option", L.T("Mac 上分别对应 Ctrl / Alt", "Equivalent to Ctrl / Alt on Mac"));
            AddShortcut(L.T("小键盘 Enter / 除号", "Keypad Enter / Divide"), L.T("也可用于 Enter 和 Ctrl + / 的操作", "Also work for Enter and Ctrl + /"));
            FilterShortcuts(string.Empty);
        }

        private void AddShortcutGroup(string title)
        {
            TextMeshProUGUI label = UiFactory.CreateText(_shortcutContent, title, title, VsCodeTheme.UiFont,
                16f, VsCodeTheme.CodeVariable, TextAlignmentOptions.Left, false);
            label.fontStyle = FontStyles.Bold;
            _shortcutRows.Add(new ShortcutRow { Root = label.rectTransform });
        }

        private void AddShortcut(string key, string action)
        {
            RectTransform row = UiFactory.CreateRect(key, _shortcutContent);
            Image cap = UiFactory.CreateImage(row, "Key", VsCodeTheme.InputBackground);
            PlaceLeft(cap.rectTransform, 0f, 0f, 232f, 27f);
            TextMeshProUGUI keys = UiFactory.CreateText(cap.transform, "Binding", key, VsCodeTheme.UiFont,
                15f, VsCodeTheme.TextBright, TextAlignmentOptions.Center, false);
            keys.enableAutoSizing = true;
            keys.fontSizeMin = 12f;
            keys.fontSizeMax = 15f;
            keys.richText = false;
            TextMeshProUGUI description = UiFactory.CreateText(row, "Action", action, VsCodeTheme.UiFont,
                16f, VsCodeTheme.TextPrimary, TextAlignmentOptions.Left, false);
            description.rectTransform.offsetMin = new Vector2(252f, 0f);
            description.richText = false;
            description.enableWordWrapping = true;
            _shortcutRows.Add(new ShortcutRow { Root = row, SearchText = (key + action).Replace(" ", "") });
        }

        private void FilterShortcuts(string filter)
        {
            string query = filter.Replace(" ", "");
            float y = 0f;
            RectTransform heading = null;
            bool groupMatches = false;
            foreach (ShortcutRow row in _shortcutRows)
            {
                if (row.SearchText == null)
                {
                    heading = row.Root;
                    heading.gameObject.SetActive(false);
                    groupMatches = heading.name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
                    continue;
                }

                bool visible = groupMatches || row.SearchText.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
                row.Root.gameObject.SetActive(visible);
                if (!visible) continue;
                if (heading != null)
                {
                    heading.gameObject.SetActive(true);
                    PlaceReferenceRow(heading, y, 44f);
                    y += 44f;
                    heading = null;
                }
                PlaceReferenceRow(row.Root, y, 36f);
                y += 36f;
            }

            _noShortcuts.gameObject.SetActive(y == 0f);
            _shortcutContent.sizeDelta = new Vector2(0f, y + 12f);
            _shortcutContent.anchoredPosition = Vector2.zero;
        }

        private static void PlaceReferenceRow(RectTransform row, float top, float height)
        {
            row.anchorMin = new Vector2(0f, 1f);
            row.anchorMax = Vector2.one;
            row.offsetMin = new Vector2(22f, -top - height);
            row.offsetMax = new Vector2(-24f, -top);
        }
    }
}
