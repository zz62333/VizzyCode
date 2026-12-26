namespace Assets.Scripts.Vizzy.CodeUi
{
    using System;
    using System.Collections.Generic;
    using System.Text;

    // All public editor offsets address Source. Only TMP sees the compact Display
    // string, where each collapsed body occupies one character between its braces.
    internal sealed class CodeFolding
    {
        internal sealed class Block
        {
            public int Open, Close, Line, Marker;
            public bool Collapsed;
        }

        private readonly List<Block> _blocks = new List<Block>();
        private readonly List<Block> _visible = new List<Block>();
        private readonly Dictionary<int, Block> _headers = new Dictionary<int, Block>();
        private bool _needsScan;
        public string Source { get; private set; } = string.Empty;
        public string Display { get; private set; } = string.Empty;
        public bool HasFolds { get { return _visible.Count != 0; } }

        public Block AtLine(int line)
        {
            if (_needsScan) Reset(Source);
            _headers.TryGetValue(line, out Block block);
            return block;
        }

        public int[] Capture()
        {
            if (!HasFolds) return null;
            var offsets = new List<int>();
            foreach (Block block in _blocks)
                if (block.Collapsed) offsets.Add(block.Open);
            return offsets.ToArray();
        }

        public void Reset(string source, int[] collapsed = null)
        {
            Source = source ?? string.Empty;
            _needsScan = false;
            _blocks.Clear();
            var tokens = CodeOutline.Tokenize(Source, true);
            int[] pairs = CodeOutline.BuildBraceMap(tokens);
            for (int i = 0; i < tokens.Count; i++)
            {
                int end = pairs[i];
                if (end <= i || tokens[end].Line == tokens[i].Line) continue;
                int open = tokens[i].Index;
                _blocks.Add(new Block
                {
                    Open = open, Close = tokens[end].Index, Line = tokens[i].Line - 1,
                    Collapsed = collapsed != null && Array.BinarySearch(collapsed, open) >= 0
                });
            }
            Project();
        }

        private void Project()
        {
            _visible.Clear();
            _headers.Clear();
            int start = 0;
            StringBuilder buffer = null;
            foreach (Block block in _blocks)
            {
                if (block.Open < start) continue; // inside another collapsed block
                if (!_headers.ContainsKey(block.Line)) _headers.Add(block.Line, block);
                if (!block.Collapsed) continue;
                if (buffer == null) buffer = new StringBuilder();
                buffer.Append(Source, start, block.Open + 1 - start);
                block.Marker = buffer.Length;
                buffer.Append('…');
                start = block.Close;
                _visible.Add(block);
            }

            Display = buffer == null ? Source : buffer.Append(Source, start, Source.Length - start).ToString();
        }

        public int ToSource(int offset)
        {
            int shift = 0;
            foreach (Block block in _visible)
            {
                if (offset <= block.Marker) break;
                shift = block.Close - block.Marker - 1;
            }
            return offset + shift;
        }

        public int ToDisplay(int offset)
        {
            int shift = 0;
            foreach (Block block in _visible)
            {
                if (offset <= block.Open) break;
                if (offset < block.Close) return block.Marker;
                shift = block.Close - block.Marker - 1;
            }
            return offset - shift;
        }

        public void Toggle(Block block)
        {
            block.Collapsed = !block.Collapsed;
            Project();
        }

        public Block AtCaret(int offset, int line, bool collapse)
        {
            if (_needsScan) Reset(Source);
            Block best = null;
            foreach (Block block in _blocks)
            {
                if (block.Collapsed == collapse) continue;
                if (block.Line == line) return block;
                if (block.Line == line + 1 && StartsLine(block.Open)) return block;
                if (block.Open <= offset && offset <= block.Close + 1) best = block;
            }
            return best;
        }

        private bool StartsLine(int offset)
        {
            for (int i = offset - 1; i >= 0 && Source[i] != '\n'; i--)
                if (!char.IsWhiteSpace(Source[i])) return false;
            return true;
        }

        public bool Expand(int start, int end)
        {
            if (!HasFolds) return false;
            bool changed = false;
            foreach (Block block in _blocks)
            {
                if (!block.Collapsed || start >= block.Close || end <= block.Open) continue;
                block.Collapsed = false;
                changed = true;
            }
            if (changed) Project();
            return changed;
        }

        public Block MarkerAt(int offset)
        {
            foreach (Block block in _visible)
                if (block.Marker == offset) return block;
            return null;
        }

        // Adjacent folds can look identical while containing different source.
        // Prefer the selection captured before TMP edited the text. Fall back to
        // comparing unchanged ends for Backspace, Delete and programmatic edits.
        public int EditDisplay(string value, UndoSnapshot? selection)
        {
            if (!HasFolds)
            {
                // TMP may emit many edits per frame. Scan once when the gutter
                // or a fold command actually needs the new block positions.
                Source = Display = value;
                _needsScan = true;
                return 0;
            }

            int start = 0, end = 0;
            if (selection.HasValue)
            {
                int anchor = ToDisplay(selection.Value.Anchor);
                int focus = ToDisplay(selection.Value.Focus);
                start = Math.Min(anchor, focus);
                end = Math.Max(anchor, focus);
            }
            int newEnd = end + value.Length - Display.Length;
            if (!selection.HasValue || newEnd < start || end > Display.Length ||
                string.CompareOrdinal(Display, 0, value, 0, start) != 0 ||
                string.CompareOrdinal(Display, end, value, newEnd, Display.Length - end) != 0)
                Diff(Display, value, out start, out end, out newEnd);

            int from = ToSource(start), to = ToSource(end);
            string inserted = value.Substring(start, newEnd - start);
            int caret = from + inserted.Length;
            ApplyEdit(Source.Remove(from, to - from).Insert(from, inserted), from, to, caret);
            return caret;
        }

        public void SetSource(string value)
        {
            if (value == Source) return;
            if (!HasFolds)
            {
                Reset(value);
                return;
            }
            Diff(Source, value, out int start, out int end, out int newEnd);
            ApplyEdit(value, start, end, newEnd);
        }

        private void ApplyEdit(string value, int start, int end, int newEnd)
        {
            var saved = new List<int>();
            foreach (Block block in _blocks)
            {
                if (!block.Collapsed) continue;
                if (block.Close < start) saved.Add(block.Open);
                else if (block.Open >= end) saved.Add(block.Open + newEnd - end);
            }
            Reset(value, saved.ToArray());
        }

        private static void Diff(string before, string after, out int start, out int end, out int newEnd)
        {
            start = 0;
            end = before.Length;
            newEnd = after.Length;
            while (start < end && start < newEnd && before[start] == after[start]) start++;
            while (end > start && newEnd > start && before[end - 1] == after[newEnd - 1])
            {
                end--;
                newEnd--;
            }
        }
    }
}
