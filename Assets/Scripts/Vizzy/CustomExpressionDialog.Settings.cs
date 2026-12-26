namespace Assets.Scripts.Vizzy
{
    using System;
    using Assets.Scripts.Vizzy.CodeUi;
    using ModApi.Common;
    using ModApi.Settings.Core;
    using TMPro;
    using UnityEngine;
    using UnityEngine.UI;

    public partial class CustomExpressionDialog
    {
        private Action _refreshSettingsControls;
        private TextMeshProUGUI _settingsNotice;
        private float _saveSettingsAt = -1f;

        private void ReadEditingPreferences(ModSettings settings)
        {
            _autoCompileDelay = Mathf.Clamp(settings?.AutoCompileDelay?.Value ?? ModSettings.DefaultCompileDelay, 0.5f, 5f);
            _draftBackupInterval = Mathf.Clamp(settings?.DraftBackupInterval?.Value ?? ModSettings.DefaultDraftInterval, 1f, 30f);
            _autoSuggestions = settings?.AutoSuggestions?.Value ?? true;
            _autoIndent = settings?.AutoIndent?.Value ?? true;
            _autoPair = settings?.AutoPair?.Value ?? true;
        }

        private void ShowEditorSettings()
        {
            if (_refreshSettingsControls != null)
            {
                _refreshSettingsControls();
                return;
            }

            if (_settingsNotice == null)
            {
                _settingsNotice = UiFactory.CreateText(_settingsPage, "Settings Notice", string.Empty,
                    VsCodeTheme.UiFont, 15f, VsCodeTheme.TextDim, TextAlignmentOptions.Left, false);
                PlaceReferenceRow(_settingsNotice.rectTransform, 56f, 38f);
            }

            ModSettings settings = ModSettings.Instance;
            if (settings?.Settings == null)
            {
                _settingsNotice.text = L.T("暂时无法读取 VZCode 设置，请稍后重新打开此页。", "VZCode settings unavailable. Try opening this page again.");
                return;
            }

            _settingsNotice.text = L.T("与「设置 → 模组 → VZCode」同步。修改立即生效，状态栏开关仅影响本次编辑。", "Synced with Settings → Mods → VZCode. Status bar changes are temporary.");
            ScrollRect scroll;
            RectTransform content = CreateListViewport(_settingsPage, 98f, 8f, out scroll);
            float top = 0f;
            foreach (Setting setting in settings.Settings)
            {
                if (ReferenceEquals(setting, settings.OrbitPlanning)) continue;
                if (setting == settings.EditorFontSize) AddSettingsHeading(content, L.T("显示与滚动", "Display and scrolling"), ref top);
                if (setting == settings.AutoSuggestions) AddSettingsHeading(content, L.T("代码输入", "Typing"), ref top);
                if (setting == settings.AutoCompile) AddSettingsHeading(content, L.T("编译与草稿", "Compilation and drafts"), ref top);

                RectTransform row = UiFactory.CreateRect(setting.XmlName, content);
                PlaceReferenceRow(row, top, 76f);
                top += 76f;
                var name = UiFactory.CreateText(row, "Name", L.Selected(setting.DisplayName), VsCodeTheme.UiFont,
                    17f, VsCodeTheme.TextBright, TextAlignmentOptions.Left, false);
                PlaceLeft(name.rectTransform, 0f, 18f, 360f, 26f);
                var description = UiFactory.CreateText(row, "Description", L.Selected(setting.Description) ?? string.Empty, VsCodeTheme.UiFont,
                    14f, VsCodeTheme.TextDim, TextAlignmentOptions.TopLeft, false);
                description.enableWordWrapping = true;
                description.rectTransform.offsetMin = new Vector2(0f, 3f);
                description.rectTransform.offsetMax = new Vector2(-280f, -33f);
                var rule = UiFactory.CreateImage(row, "Divider", VsCodeTheme.PanelBorder).rectTransform;
                rule.anchorMax = Vector2.right;
                rule.sizeDelta = Vector2.up;

                if (setting is BoolSetting toggle) AddSettingToggle(row, toggle);
                else if (setting is NumericSetting<float> number) AddSettingSlider(row, number);
            }
            content.sizeDelta = new Vector2(0f, top + 12f);
            _refreshSettingsControls?.Invoke();
        }

        private static void AddSettingsHeading(RectTransform content, string title, ref float top)
        {
            var heading = UiFactory.CreateText(content, title, title, VsCodeTheme.UiFont, 18f,
                VsCodeTheme.CodeVariable, TextAlignmentOptions.Left, false);
            heading.fontStyle = FontStyles.Bold;
            PlaceReferenceRow(heading.rectTransform, top, 42f);
            top += 42f;
        }

        private void AddSettingToggle(RectTransform row, BoolSetting setting)
        {
            Button button = UiFactory.CreateButton(row, "Toggle", string.Empty, VsCodeTheme.UiFont,
                13f, Transparent, VsCodeTheme.HoverBackground, VsCodeTheme.TextBright, null);
            PlaceRight((RectTransform)button.transform, 0f, 0f, 80f, 32f);
            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            HoverTint hover = button.GetComponent<HoverTint>();
            void Refresh()
            {
                label.text = setting == ModSettings.Instance?.English ? setting.DisplayValue :
                    (setting.Value ? L.T("开", "On") : L.T("关", "Off"));
                hover.NormalColor = setting.Value ? VsCodeTheme.Accent : VsCodeTheme.StrongBorder;
                hover.HoverColor = setting.Value ? VsCodeTheme.AccentHover : VsCodeTheme.HoverBackground;
                hover.Target.color = hover.NormalColor;
            }
            button.onClick.AddListener(() =>
            {
                if (setting == ModSettings.Instance?.English) { ChangeLanguage(true); return; }
                setting.UpdateAndCommit(!setting.Value);
                Refresh();
                ApplyEditorSetting(setting);
            });
            _refreshSettingsControls += Refresh;
        }

        private void AddSettingSlider(RectTransform row, NumericSetting<float> setting)
        {
            var label = UiFactory.CreateText(row, "Value", string.Empty, VsCodeTheme.UiFont,
                16f, VsCodeTheme.TextBright, TextAlignmentOptions.Right, false);
            PlaceRight(label.rectTransform, 0f, 0f, 66f, 32f);
            var track = UiFactory.CreateImage(row, "Slider", Transparent, true);
            PlaceRight(track.rectTransform, 112f, 0f, 118f, 32f);
            var rail = UiFactory.CreateImage(track.transform, "Rail", VsCodeTheme.StrongBorder);
            PlaceLeft(rail.rectTransform, 5f, 0f, 108f, 4f);
            var fill = UiFactory.CreateImage(rail.transform, "Fill", VsCodeTheme.Accent);
            var handle = UiFactory.CreateImage(rail.transform, "Handle", VsCodeTheme.CodeVariable);
            handle.rectTransform.sizeDelta = new Vector2(10f, 14f);
            Slider slider = track.gameObject.AddComponent<Slider>();
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            slider.targetGraphic = handle;
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            // Integer positions keep the 0.1-second steps stable in both directions.
            slider.wholeNumbers = true;
            slider.maxValue = Mathf.Round((setting.Max - setting.Min) / setting.Step);
            Button minus = UiFactory.CreateButton(row, "Decrease", "-", VsCodeTheme.UiFont, 14f,
                VsCodeTheme.InputBackground, VsCodeTheme.StrongBorder, VsCodeTheme.TextBright, () => slider.value--);
            Button plus = UiFactory.CreateButton(row, "Increase", "+", VsCodeTheme.UiFont, 14f,
                VsCodeTheme.InputBackground, VsCodeTheme.StrongBorder, VsCodeTheme.TextBright, () => slider.value++);
            PlaceRight((RectTransform)minus.transform, 236f, 0f, 32f, 32f);
            PlaceRight((RectTransform)plus.transform, 74f, 0f, 32f, 32f);
            void Refresh()
            {
                slider.SetValueWithoutNotify((setting.Value - setting.Min) / setting.Step);
                label.text = setting.DisplayValue;
                minus.interactable = slider.value > 0f;
                plus.interactable = slider.value < slider.maxValue;
            }
            slider.onValueChanged.AddListener(step =>
            {
                setting.UpdateAndCommit(Mathf.Clamp(setting.Min + step * setting.Step, setting.Min, setting.Max));
                Refresh();
                ApplyEditorSetting(setting);
            });
            _refreshSettingsControls += Refresh;
        }

        private void ApplyEditorSetting(Setting changed)
        {
            var settings = (ModSettings)changed.Category;
            ReadEditingPreferences(settings);
            // Keep the status bar's temporary overrides when editing unrelated preferences.
            if (changed == settings.WordWrap)
            {
                _editor.SetWordWrap(settings.WordWrap.Value);
                StyleStatusToggle(_wrapButton, L.T("自动换行", "Wrap"), _editor.WordWrap);
            }
            else if (changed == settings.AutoCompile) SetAutoCompile(settings.AutoCompile.Value);
            else if (changed == settings.AutoCompileDelay && _autoCompileDirty)
                _autoCompileAt = Time.unscaledTime + _autoCompileDelay;
            else if (changed == settings.EditorFontSize) _editor.SetFontSize(GetEditorFontSize());
            else if (changed == settings.EditorScrollLines) _editor.SetScrollLines(settings.EditorScrollLines.Value);
            else if (changed == settings.HighlightCurrentLine) _editor.SetCurrentLineHighlight(settings.HighlightCurrentLine.Value);
            else if (changed == settings.HighlightBrackets) _editor.SetBracketHighlight(settings.HighlightBrackets.Value);

            // Coalesce disk writes while the slider is dragged. Leaving the page flushes immediately.
            _saveSettingsAt = Time.unscaledTime + 0.3f;
        }

        private void SaveEditorSettings()
        {
            _saveSettingsAt = -1f;
            try
            {
                Game.Instance.Settings.ModSettings.SaveSettings();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[VZCode] Failed to save editor settings: " + ex.Message);
                if (_settingsNotice != null) _settingsNotice.text = L.T("设置已生效，但保存失败。请在模组设置中重新保存。", "Changes applied but could not be saved. Save again in mod settings.");
            }
        }
    }
}
