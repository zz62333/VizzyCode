namespace Assets.Scripts.Vizzy.CodeUi
{
    using System;
    using System.Collections.Generic;
    using Token = CodeOutline.Token;

    // Resolve identifiers in editable C# files. Overloads and other equal
    // candidates are presented to the user instead of guessing an argument type.
    internal sealed class CodeDefinition
    {
        public sealed class Target
        {
            public int File, Position, Line;
            public string Preview;
        }

        public readonly List<Target> Results = new List<Target>();
        public string Name { get; private set; }
        private int _best;
        private readonly int _position;
        private readonly bool _call, _qualified;
        private readonly string _receiver, _currentType;
        private const int LocalRank = 50;

        // File zero is the current buffer. All offsets are in the original source.
        public CodeDefinition(IList<string> files, int position)
        {
            List<Token> tokens = CodeOutline.Tokenize(files[0]);
            int index = tokens.FindIndex(t => !t.IsSymbol && t.Index <= position && position <= t.Index + t.Text.Length);
            if (index < 0) return;

            _position = tokens[index].Index;
            Name = tokens[index].Text;
            _call = At(tokens, index + 1) == "(" || At(tokens, index + 1) == "<";
            if (At(tokens, index - 1) == "new") _call = false;
            _qualified = At(tokens, index - 1) == "." || At(tokens, index - 1) == "?.";
            int[] pairs = CodeOutline.BuildBraceMap(tokens);
            List<OutlineEntry> outline = CodeOutline.ParseTokens(tokens, pairs);
            _currentType = ContainingType(outline, _position);
            if (_qualified)
            {
                _receiver = At(tokens, index - 2);
                if (_receiver == "this") _receiver = _currentType;
                else _receiver = ReceiverType(_receiver, tokens, pairs, outline);
            }

            for (int file = 0; file < files.Count; file++)
            {
                string code = files[file];
                if (file != 0)
                {
                    if (_best >= LocalRank || code.IndexOf(Name, StringComparison.Ordinal) < 0) continue;
                    tokens = CodeOutline.Tokenize(code);
                    pairs = CodeOutline.BuildBraceMap(tokens);
                    outline = CodeOutline.ParseTokens(tokens, pairs);
                }
                Inspect(file, code, tokens, pairs, outline);
            }
        }

        private static string At(List<Token> tokens, int index)
        {
            return index >= 0 && index < tokens.Count ? tokens[index].Text : string.Empty;
        }

        private static string ContainingType(List<OutlineEntry> outline, int index)
        {
            string owner = null;
            foreach (var item in outline)
                if (item.Kind == OutlineKind.Class && item.Start <= index && index < item.End)
                    owner = item.Name;
            return owner;
        }

        private string ReceiverType(string name, List<Token> tokens, int[] pairs, List<OutlineEntry> outline)
        {
            string type = name;
            int best = 0;
            // A field can be declared below its use. A local from another
            // method, even if closer in the text, must not mask that field.
            FindVariables(name, _currentType, true, tokens, pairs, outline, (i, rank) =>
            {
                if (rank < best) return;
                best = rank;
                type = At(tokens, i - 1);
                if (type == "var" && At(tokens, i + 2) == "new") type = At(tokens, i + 3);
            });
            return type;
        }

        private static bool IsDeclaration(List<Token> tokens, int i)
        {
            if (i <= 0 || tokens[i].IsSymbol) return false;
            string prev = At(tokens, i - 1);
            string next = At(tokens, i + 1);
            if (next != "=" && next != ";" && next != "," && next != ")" && next != "in" &&
                next != "{" && next != "=>" && next != "[") return false;
            if (prev == "]" || prev == ">" || prev == "?") return true;
            if (tokens[i - 1].IsSymbol) return false;
            switch (prev)
            {
                case "return": case "throw": case "await": case "yield": case "case":
                case "new": case "in": case "is": case "as": case "ref": case "out":
                case "class": case "struct": case "interface": case "namespace":
                case "else": case "this": case "using": case "goto": case "record":
                    return false;
                default: return true;
            }
        }

        private void Inspect(int file, string code, List<Token> tokens, int[] pairs, List<OutlineEntry> outline)
        {
            foreach (OutlineEntry entry in outline)
            {
                if (entry.Name != Name) continue;
                bool type = entry.Kind == OutlineKind.Class;
                string owner = ContainingType(outline, entry.NameStart);
                if (_qualified && !type && owner != _receiver) continue;
                int rank = type ? (_call ? 12 : 35) : (_call ? 30 : 15);
                if (!type && owner == _currentType && !_qualified) rank += 10;
                if (file == 0 && entry.NameStart == _position) rank = 90;
                Offer(file, code, entry.NameStart, entry.Line, rank);
            }

            FindVariables(Name, _qualified ? _receiver : _currentType, !_qualified && file == 0,
                tokens, pairs, outline, (i, rank) =>
                {
                    if (_call && rank < LocalRank) rank = 20;
                    Offer(file, code, tokens[i].Index, tokens[i].Line, rank);
                });
        }

        private void FindVariables(string name, string expectedOwner, bool includeLocals, List<Token> tokens,
            int[] pairs, List<OutlineEntry> outline, Action<int, int> accept)
        {
            var scopes = new Stack<int>();
            for (int i = 0; i < tokens.Count; i++)
            {
                Token token = tokens[i];
                if (token.Text == "{") scopes.Push(i);
                else if (token.Text == "}" && scopes.Count > 0) scopes.Pop();
                if (token.Text != name || !IsDeclaration(tokens, i)) continue;

                string owner = ContainingType(outline, token.Index);
                OutlineEntry method = CodeOutline.FindMethodAt(outline, token.Index);
                bool local = method != null || owner == null;
                if (local)
                {
                    if (!includeLocals || token.Index > _position) continue;
                    if (method != null && _position >= method.End) continue;
                    if (scopes.Count > 0)
                    {
                        int end = pairs[scopes.Peek()];
                        if (end >= 0 && _position > tokens[end].Index) continue;
                    }
                    accept(i, LocalRank + scopes.Count);
                }
                else if (owner == expectedOwner)
                {
                    accept(i, 40);
                }
            }
        }

        private void Offer(int file, string code, int position, int line, int rank)
        {
            if (rank < _best) return;
            if (rank > _best) Results.Clear();
            _best = rank;
            int start = code.LastIndexOf('\n', position) + 1;
            int end = code.IndexOf('\n', position);
            if (end < 0) end = code.Length;
            Results.Add(new Target
            {
                File = file, Position = position, Line = line,
                Preview = code.Substring(start, end - start).Trim()
            });
        }
    }
}
