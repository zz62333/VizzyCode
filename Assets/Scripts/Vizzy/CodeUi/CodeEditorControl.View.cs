namespace Assets.Scripts.Vizzy.CodeUi
{
    using System;
    using System.Collections.Generic;
    using TMPro;
    using UnityEngine;
    using UnityEngine.EventSystems;
    using UnityEngine.UI;

    internal sealed partial class CodeEditorControl
    {
        private readonly CodeFolding _folding = new CodeFolding();
        private readonly List<int> _displayStarts = new List<int>();
        private readonly List<int> _rowStarts = new List<int>();
        private readonly List<int> _rowLines = new List<int>();
        private readonly List<int> _firstRows = new List<int>();
        private readonly List<TextMatch> _displayMatches = new List<TextMatch>();
        private readonly List<FoldButton> _foldButtons = new List<FoldButton>();

        public Action<int> DefinitionRequested;
        public Action ViewChanged;
        public bool WordWrap { get; private set; }
        public int SelectionAnchor { get { return _folding.ToSource(_input.selectionAnchorPosition); } }
        public int SelectionFocus { get { return _folding.ToSource(_input.selectionFocusPosition); } }

        private sealed class FoldButton
        {
            public Image Icon;
            public CodeFolding.Block Block;
        }

        private void UpdateFoldButton(int slot, int line, RectTransform label)
        {
            CodeFolding.Block block = line < 0 ? null : _folding.AtLine(line);
            while (slot >= _foldButtons.Count)
            {
                var item = new FoldButton();
                item.Icon = UiFactory.CreateImage(_lineNumberLayer, "Fold", VsCodeTheme.TextMuted, true);
                item.Icon.preserveAspect = true;
                RectTransform rect = item.Icon.rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
                Button button = item.Icon.gameObject.AddComponent<Button>();
                button.targetGraphic = item.Icon;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.onClick.AddListener(() => ToggleFold(item.Block));
                _foldButtons.Add(item);
            }

            FoldButton fold = _foldButtons[slot];
            fold.Block = block;
            fold.Icon.gameObject.SetActive(block != null);
            if (block == null) return;
            fold.Icon.sprite = VsCodeIcons.Get(block.Collapsed ? VsCodeIcon.ChevronRight : VsCodeIcon.ChevronDown);
            fold.Icon.color = block.Collapsed ? VsCodeTheme.Accent : VsCodeTheme.TextMuted;
            fold.Icon.rectTransform.anchoredPosition = new Vector2(GutterWidth - 20f, label.anchoredPosition.y);
            fold.Icon.rectTransform.sizeDelta = new Vector2(20f, label.sizeDelta.y);
        }

        public bool FoldAtCaret(bool collapse)
        {
            FlushPendingTextChange();
            int position = CaretPosition;
            var block = _folding.AtCaret(position, LineIndexAt(position), collapse);
            if (block == null) return false;
            ToggleFold(block);
            ScrollToIndex(block.Open);
            return true;
        }

        private void ToggleFold(CodeFolding.Block block)
        {
            if (block == null) return;
            FlushPendingTextChange();
            int anchor = SelectionAnchor, focus = SelectionFocus;
            _folding.Toggle(block);
            if (block.Collapsed && focus > block.Open && focus < block.Close)
                anchor = focus = block.Open;
            ApplyProjection(anchor, focus);
            Focus();
            ViewChanged?.Invoke();
        }

        public void ExpandAll()
        {
            FlushPendingTextChange();
            RevealHidden(0, Text.Length);
            Focus();
            ViewChanged?.Invoke();
        }

        private void RevealHidden(int start, int end)
        {
            if (!_folding.HasFolds) return;
            int anchor = SelectionAnchor, focus = SelectionFocus;
            if (_folding.Expand(start, end)) ApplyProjection(anchor, focus);
        }

        // A fold is a view change. It must never enter the undo stack, trigger
        // auto-compile, or take focus from a search field revealing a match.
        private void ApplyProjection(int anchor, int focus)
        {
            _input.SetTextWithoutNotify(_folding.Display);
            _pendingCaret = -1;
            SetSelection(anchor, focus);
            _lastHighlighted = null;
            _bracketCaret = -1;
            _bracketOpen = _bracketClose = -1;
            RemapMatches();
            RefreshLayout(false);
            PreserveScrollUntilCaretMoves();
            _lastKnownState = CaptureSnapshot();
        }

        private void RemapMatches()
        {
            _displayMatches.Clear();
            foreach (TextMatch match in _searchMatches)
            {
                int start = _folding.ToDisplay(match.Start);
                int end = _folding.ToDisplay(match.End);
                _displayMatches.Add(new TextMatch(start, end - start));
            }
        }

        public void ToggleWordWrap()
        {
            SetWordWrap(!WordWrap);
            Focus();
        }

        public void SetWordWrap(bool enabled)
        {
            if (WordWrap == enabled) return;
            FlushPendingTextChange();
            WordWrap = enabled;
            _input.textComponent.enableWordWrapping = WordWrap;
            foreach (TMP_Text label in _syntaxLines) label.enableWordWrapping = WordWrap;
            RefreshTextLayout();
        }

        public void SetFontSize(float size)
        {
            if (Mathf.Approximately(size, _fontSize)) return;
            FlushPendingTextChange();
            _fontSize = size;
            _input.pointSize = size;
            foreach (TMP_Text label in _lineNumberLabels) label.fontSize = size;
            RefreshTextLayout();
        }

        private void RefreshTextLayout()
        {
            RefreshLayout(false);
            EnsureLineVisible(RowAt(_input.caretPosition));
            if (!WordWrap) EnsureCharacterVisible(_input.caretPosition);
            ViewChanged?.Invoke();
        }

        public void SetCurrentLineHighlight(bool enabled)
        {
            if (enabled && _currentLine == null)
            {
                CreateCurrentLine();
                _currentLine.transform.SetAsFirstSibling();
            }
            if (_currentLine != null) _currentLine.enabled = enabled;
        }

        public void SetBracketHighlight(bool enabled)
        {
            _highlightBrackets = enabled;
            _bracketCaret = _bracketOpen = _bracketClose = -1;
            _syntaxVersion++;
            UpdateBracketHighlight();
            UpdateVisibleSyntaxLines();
        }

        public void SetScrollLines(float lines)
        {
            _scrollLines = Mathf.Clamp(lines, 1f, 10f);
        }

        private bool HandleFoldKey(Event evt)
        {
            if (!_folding.HasFolds) return false;
            if ((evt.control || evt.command) && !evt.alt && (evt.keyCode == KeyCode.C || evt.keyCode == KeyCode.X))
            {
                string selection = GetSelectedText();
                if (selection.Length == 0) return false;
                GUIUtility.systemCopyBuffer = selection;
                if (evt.keyCode == KeyCode.X && !_input.readOnly) InsertAtCaret(string.Empty);
                return true;
            }

            if (SelectionAnchor != SelectionFocus ||
                (evt.keyCode != KeyCode.Backspace && evt.keyCode != KeyCode.Delete)) return false;
            int at = _input.caretPosition - (evt.keyCode == KeyCode.Backspace ? 1 : 0);
            var block = _folding.MarkerAt(at);
            if (block == null) return false;
            ToggleFold(block);
            return true;
        }

        private bool HandleCodeClick(PointerEventData data)
        {
            bool definition = IsControlShortcutHeld() && DefinitionRequested != null;
            if (!definition && !_folding.HasFolds) return false;
            TMP_Text text = _input.textComponent;
            int glyph = TMP_TextUtilities.FindIntersectingCharacter(text, data.position, data.pressEventCamera, true);
            if (glyph < 0 || glyph >= text.textInfo.characterCount) return false;
            int offset = text.textInfo.characterInfo[glyph].index;
            var block = _folding.MarkerAt(offset);
            if (block != null)
            {
                ToggleFold(block);
                return true;
            }
            if (!definition || offset >= _input.text.Length || !IsWordChar(_input.text[offset])) return false;
            DefinitionRequested(_folding.ToSource(offset));
            return true;
        }

        // One logical line can span several TMP rows. Row offsets always refer
        // to the displayed string. Source line numbers are resolved separately.
        private void RebuildRows(TMP_TextInfo info, int count)
        {
            _rowStarts.Clear();
            _rowLines.Clear();
            _firstRows.Clear();
            int logical = 0;
            for (int row = 0; row < count; row++)
            {
                int first = info != null && row < info.lineCount ? info.lineInfo[row].firstCharacterIndex : 0;
                int start = info != null && first >= 0 && first < info.characterCount
                    ? info.characterInfo[first].index : 0;
                while (logical + 1 < _displayStarts.Count && _displayStarts[logical + 1] <= start) logical++;
                _rowStarts.Add(start);
                _rowLines.Add(logical);
                while (_firstRows.Count <= logical) _firstRows.Add(row);
            }
        }

        private int RowAt(int offset)
        {
            int index = _rowStarts.BinarySearch(offset);
            return index >= 0 ? index : Mathf.Max(0, ~index - 1);
        }
    }
}
