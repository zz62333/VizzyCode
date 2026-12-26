namespace Assets.Scripts.Vizzy
{
    using System;
    using System.Collections.Generic;
    using Assets.Scripts.Vizzy.CodeUi;
    using TMPro;
    using UnityEngine;
    using UnityEngine.UI;

    public partial class CustomExpressionDialog
    {
        private Button _wrapButton;

        private void ToggleWordWrap()
        {
            _editor.ToggleWordWrap();
            StyleStatusToggle(_wrapButton, L.T("自动换行", "Wrap"), _editor.WordWrap);
        }

        private void FoldCurrent(bool collapse)
        {
            if (!_editor.FoldAtCaret(collapse))
            {
                _editor.Focus();
                ShowTransientStatus(collapse ? L.T("当前位置没有可折叠的代码块", "No block to fold here") : L.T("当前位置没有可展开的代码块", "No block to unfold here"),
                    VsCodeTheme.StatusMuted);
            }
        }

        private bool HandleNavigationKey(Event key)
        {
            bool ctrl = key.control || key.command;
            bool fold = ctrl && key.shift && !key.alt &&
                (key.keyCode == KeyCode.LeftBracket || key.keyCode == KeyCode.RightBracket);
            bool wrap = !ctrl && !key.shift && key.alt && key.keyCode == KeyCode.Z;
            bool plain = !ctrl && !key.shift && !key.alt;
            bool definition = plain && key.keyCode == KeyCode.F12;
            bool shortcuts = plain && key.keyCode == KeyCode.F1;
            if (!fold && !wrap && !definition && !shortcuts) return false;
            if (_lastShortcutFrame == Time.frameCount) return true;
            _lastShortcutFrame = Time.frameCount;
            if (shortcuts) ShowReference(ReferencePage.Shortcuts);
            else if (wrap) ToggleWordWrap();
            else if (fold) FoldCurrent(key.keyCode == KeyCode.LeftBracket);
            else GoToDefinition(_editor.CaretPosition);
            return true;
        }

        private void GoToDefinition(int position)
        {
            HideSuggestions();
            var definitions = GetDefinitionList();
            definitions.Remove(_expression);
            definitions.Insert(0, _expression);
            var files = new List<string> { _editor.Text };
            for (int i = 1; i < definitions.Count; i++)
                files.Add(GetEffectiveCode(definitions[i]));

            var lookup = new CodeDefinition(files, position);
            if (lookup.Results.Count == 0)
            {
                _editor.Focus();
                ShowTransientStatus(string.IsNullOrEmpty(lookup.Name) ? L.T("请将光标放在标识符上", "Place the cursor on an identifier") :
                    L.T("当前程序中未找到 ", "Cannot find ") + lookup.Name + L.T(" 的定义", " in this program"), VsCodeTheme.StatusMuted);
                return;
            }

            if (lookup.Results.Count == 1)
            {
                var target = lookup.Results[0];
                JumpToDefinition(definitions[target.File], target.Position, lookup.Name.Length);
                return;
            }

            var choices = new List<QuickOpenItem>();
            foreach (var target in lookup.Results)
            {
                var file = definitions[target.File];
                int index = target.Position;
                choices.Add(new QuickOpenItem
                {
                    Title = target.Preview,
                    Detail = GetEffectiveClassName(file) + L.T(".cs  ·  第 ", ".cs  ·  Line ") + target.Line + L.T(" 行", ""),
                    Action = () => JumpToDefinition(file, index, lookup.Name.Length)
                });
            }
            OpenQuickOpen(QuickOpenMode.Definitions, choices);
        }

        private void JumpToDefinition(VZCodeCSharpExpression file, int start, int length)
        {
            if (!ReferenceEquals(file, _expression) && !SwitchToDefinition(file)) return;
            _editor.RevealRange(start, start + length);
            _focusCountdown = 1;
        }
    }
}
