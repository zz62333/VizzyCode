namespace Assets.Scripts.Vizzy.CodeUi
{
    using System;
    using System.Collections.Generic;

    internal enum OutlineKind
    {
        Class,
        Method
    }

    /// <summary>
    /// One symbol in the explorer outline. Start/End delimit the whole declaration (used to
    /// find the function under the caret); NameStart is the position to jump to.
    /// </summary>
    internal sealed class OutlineEntry
    {
        public OutlineKind Kind;
        public string Name;
        public int Start;
        public int End;
        public int NameStart;
        public int Line;
        public int Column;
        public int Depth;

        public OutlineEntry(
            OutlineKind kind,
            string name,
            int start,
            int end,
            int nameStart,
            int line,
            int column,
            int depth)
        {
            Kind = kind;
            Name = name ?? string.Empty;
            Start = start;
            End = end;
            NameStart = nameStart;
            Line = line;
            Column = column;
            Depth = depth;
        }
    }

    /// <summary>
    /// Lightweight C# outline parser for the editor: lists classes/structs/interfaces and
    /// their methods/constructors in source order. It skips comments, preprocessor lines,
    /// strings (including verbatim/interpolated/raw strings) and char literals. It is not a
    /// full parser: fields, properties, events and local functions are not outlined.
    /// </summary>
    internal static class CodeOutline
    {
        internal struct Token
        {
            public string Text;
            public bool IsSymbol;
            public int Index;
            public int Line;
            public int Column;
        }

        private sealed class TypeInfo
        {
            public string Name;
            public int KeywordToken;
            public int NameToken;
            public int OpenToken;
            public int CloseToken;
            public int Start;
            public int NameStart;
            public int NameLine;
            public int NameColumn;
            public int Parent = -1;
            public int Depth;
        }

        private static readonly HashSet<string> NonMethodKeywords = new HashSet<string>(
            new[]
            {
                "if", "else", "for", "foreach", "while", "do", "switch", "case", "catch",
                "finally", "using", "lock", "fixed", "checked", "unchecked", "return",
                "throw", "new", "base", "this", "delegate", "operator", "typeof",
                "sizeof", "nameof", "default", "await", "yield", "when", "where", "select",
                "from", "let", "orderby", "group", "join", "into", "in", "is", "as",
                "public", "private", "protected", "internal", "static", "async",
                "virtual", "override", "sealed", "partial", "extern", "unsafe",
                "readonly", "abstract", "const", "volatile", "required", "file"
            },
            StringComparer.Ordinal);

        public static List<OutlineEntry> Parse(string text)
        {
            List<Token> tokens = Tokenize(text ?? string.Empty);
            return ParseTokens(tokens, BuildBraceMap(tokens));
        }

        internal static List<OutlineEntry> ParseTokens(List<Token> tokens, int[] braceMatch)
        {
            List<OutlineEntry> entries = new List<OutlineEntry>();
            List<TypeInfo> types = FindTypes(tokens, braceMatch);
            if (types.Count == 0)
            {
                return entries;
            }

            ComputeDepths(types);
            for (int t = 0; t < types.Count; t++)
            {
                TypeInfo type = types[t];
                entries.Add(new OutlineEntry(
                    OutlineKind.Class,
                    type.Name,
                    type.Start,
                    tokens[type.CloseToken].Index + 1,
                    type.NameStart,
                    type.NameLine,
                    type.NameColumn,
                    type.Depth));
                ParseMembers(types, t, tokens, braceMatch, entries, type.Depth + 1);
            }

            entries.Sort(CompareEntries);
            return entries;
        }

        /// <summary>
        /// Returns the innermost method/constructor whose declaration or body contains the
        /// caret, or null when the caret is outside every method.
        /// </summary>
        public static OutlineEntry FindMethodAt(IList<OutlineEntry> entries, int position)
        {
            if (entries == null)
            {
                return null;
            }

            OutlineEntry best = null;
            for (int i = 0; i < entries.Count; i++)
            {
                OutlineEntry entry = entries[i];
                if (entry.Kind != OutlineKind.Method || position < entry.Start || position >= entry.End)
                {
                    continue;
                }

                if (best == null ||
                    entry.Depth > best.Depth ||
                    (entry.Depth == best.Depth && (entry.End - entry.Start) < (best.End - best.Start)))
                {
                    best = entry;
                }
            }

            return best;
        }

        private static int CompareEntries(OutlineEntry a, OutlineEntry b)
        {
            int result = a.Start.CompareTo(b.Start);
            if (result != 0)
            {
                return result;
            }

            result = a.Depth.CompareTo(b.Depth);
            if (result != 0)
            {
                return result;
            }

            result = a.Kind.CompareTo(b.Kind);
            if (result != 0)
            {
                return result;
            }

            return string.CompareOrdinal(a.Name, b.Name);
        }

        private static void ComputeDepths(List<TypeInfo> types)
        {
            int[] parents = new int[types.Count];
            for (int i = 0; i < types.Count; i++)
            {
                int best = -1;
                int bestSpan = int.MaxValue;
                for (int j = 0; j < types.Count; j++)
                {
                    if (i == j)
                    {
                        continue;
                    }

                    if (types[j].OpenToken < types[i].OpenToken &&
                        types[j].CloseToken > types[i].CloseToken)
                    {
                        int span = types[j].CloseToken - types[j].OpenToken;
                        if (span < bestSpan)
                        {
                            bestSpan = span;
                            best = j;
                        }
                    }
                }

                parents[i] = best;
            }

            for (int i = 0; i < types.Count; i++)
            {
                types[i].Parent = parents[i];
                int depth = 0;
                int parent = parents[i];
                while (parent >= 0 && depth < 64)
                {
                    depth++;
                    parent = parents[parent];
                }

                types[i].Depth = depth;
            }
        }

        internal static int[] BuildBraceMap(List<Token> tokens)
        {
            int[] match = new int[tokens.Count];
            for (int i = 0; i < match.Length; i++)
            {
                match[i] = -1;
            }

            Stack<int> stack = new Stack<int>();
            for (int i = 0; i < tokens.Count; i++)
            {
                Token token = tokens[i];
                if (!token.IsSymbol)
                {
                    continue;
                }

                if (token.Text == "{")
                {
                    stack.Push(i);
                }
                else if (token.Text == "}" && stack.Count > 0)
                {
                    int open = stack.Pop();
                    match[open] = i;
                    match[i] = open;
                }
            }

            return match;
        }

        private static List<TypeInfo> FindTypes(List<Token> tokens, int[] braceMatch)
        {
            List<TypeInfo> types = new List<TypeInfo>();
            for (int i = 0; i < tokens.Count; i++)
            {
                Token token = tokens[i];
                if (token.IsSymbol)
                {
                    continue;
                }

                string word = token.Text;
                bool isRecord = word == "record";
                bool isStruct = word == "struct";
                bool isClass = word == "class";
                bool isInterface = word == "interface";
                if (!isRecord && !isStruct && !isClass && !isInterface)
                {
                    continue;
                }

                if (isRecord || isStruct || isClass)
                {
                    if (i > 0 && tokens[i - 1].IsSymbol &&
                        (tokens[i - 1].Text == ":" || tokens[i - 1].Text == ","))
                    {
                        // Generic constraint: where T : class / struct.
                        continue;
                    }
                }

                if ((isStruct || isClass) &&
                    i > 0 && !tokens[i - 1].IsSymbol && tokens[i - 1].Text == "record")
                {
                    continue;
                }

                int nameIndex = i + 1;
                if (isRecord &&
                    nameIndex < tokens.Count &&
                    !tokens[nameIndex].IsSymbol &&
                    (tokens[nameIndex].Text == "struct" || tokens[nameIndex].Text == "class"))
                {
                    nameIndex++;
                }

                if (nameIndex >= tokens.Count)
                {
                    continue;
                }

                Token nameToken = tokens[nameIndex];
                if (nameToken.IsSymbol || !IsIdentifier(nameToken.Text))
                {
                    continue;
                }

                int open = -1;
                for (int j = nameIndex + 1; j < tokens.Count; j++)
                {
                    Token candidate = tokens[j];
                    if (candidate.IsSymbol && candidate.Text == "{")
                    {
                        open = j;
                        break;
                    }

                    if (candidate.IsSymbol &&
                        (candidate.Text == ";" || candidate.Text == "}"))
                    {
                        break;
                    }
                }

                if (open < 0 || open >= braceMatch.Length || braceMatch[open] < 0)
                {
                    continue;
                }

                types.Add(new TypeInfo
                {
                    Name = nameToken.Text,
                    KeywordToken = i,
                    NameToken = nameIndex,
                    OpenToken = open,
                    CloseToken = braceMatch[open],
                    Start = token.Index,
                    NameStart = nameToken.Index,
                    NameLine = nameToken.Line,
                    NameColumn = nameToken.Column
                });
            }

            return types;
        }

        private static void ParseMembers(
            List<TypeInfo> types,
            int typeIndex,
            List<Token> tokens,
            int[] braceMatch,
            List<OutlineEntry> entries,
            int methodDepth)
        {
            TypeInfo type = types[typeIndex];
            Dictionary<int, TypeInfo> directNested = new Dictionary<int, TypeInfo>();
            for (int i = 0; i < types.Count; i++)
            {
                if (types[i].Parent == typeIndex)
                {
                    directNested[types[i].KeywordToken] = types[i];
                }
            }

            int j = type.OpenToken + 1;
            int memberStart = j;
            while (j < type.CloseToken)
            {
                Token token = tokens[j];
                if (!token.IsSymbol && directNested.TryGetValue(j, out TypeInfo nested))
                {
                    j = nested.CloseToken + 1;
                    memberStart = j;
                    continue;
                }

                if (token.IsSymbol && token.Text == "{")
                {
                    int close = braceMatch[j];
                    if (close < 0 || close > type.CloseToken)
                    {
                        break;
                    }

                    string methodName;
                    int nameToken;
                    if (ContainsTopLevelArrow(tokens, memberStart, j) &&
                        TryParseMethodSignature(tokens, memberStart, j, out methodName, out nameToken))
                    {
                        // Expression-bodied member whose expression contains an initializer
                        // or lambda block; keep scanning until the terminating semicolon.
                        j++;
                        continue;
                    }

                    if (TryParseMethodSignature(tokens, memberStart, j, out methodName, out nameToken))
                    {
                        entries.Add(CreateMethodEntry(
                            tokens,
                            methodName,
                            nameToken,
                            memberStart,
                            close,
                            methodDepth));
                    }

                    j = close + 1;
                    memberStart = j;
                    continue;
                }

                if (token.IsSymbol && token.Text == ";")
                {
                    string methodName;
                    int nameToken;
                    if (TryParseMethodSignature(tokens, memberStart, j, out methodName, out nameToken))
                    {
                        entries.Add(CreateMethodEntry(
                            tokens,
                            methodName,
                            nameToken,
                            memberStart,
                            j,
                            methodDepth));
                    }

                    j++;
                    memberStart = j;
                    continue;
                }

                j++;
            }
        }

        private static OutlineEntry CreateMethodEntry(
            List<Token> tokens,
            string methodName,
            int nameToken,
            int memberStart,
            int endToken,
            int depth)
        {
            Token name = tokens[nameToken];
            return new OutlineEntry(
                OutlineKind.Method,
                methodName,
                tokens[memberStart].Index,
                tokens[endToken].Index + 1,
                name.Index,
                name.Line,
                name.Column,
                depth);
        }

        private static bool ContainsTopLevelArrow(List<Token> tokens, int start, int end)
        {
            int bracketDepth = 0;
            int parenDepth = 0;
            for (int i = start; i < end; i++)
            {
                Token token = tokens[i];
                if (!token.IsSymbol)
                {
                    continue;
                }

                if (token.Text == "[")
                {
                    bracketDepth++;
                }
                else if (token.Text == "]")
                {
                    if (bracketDepth > 0)
                    {
                        bracketDepth--;
                    }
                }
                else if (bracketDepth == 0)
                {
                    if (token.Text == "(")
                    {
                        parenDepth++;
                    }
                    else if (token.Text == ")")
                    {
                        if (parenDepth > 0)
                        {
                            parenDepth--;
                        }
                    }
                    else if (token.Text == "=>" && parenDepth == 0)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool TryParseMethodSignature(
            List<Token> tokens,
            int start,
            int end,
            out string methodName,
            out int nameToken)
        {
            methodName = null;
            nameToken = -1;

            int bracketDepth = 0;
            bool sawEquals = false;
            bool sawArrow = false;
            bool sawDelegate = false;
            bool sawOperator = false;
            int paramOpen = -1;
            for (int i = start; i < end; i++)
            {
                Token token = tokens[i];
                if (token.IsSymbol)
                {
                    if (token.Text == "[")
                    {
                        bracketDepth++;
                        continue;
                    }

                    if (token.Text == "]")
                    {
                        if (bracketDepth > 0)
                        {
                            bracketDepth--;
                        }

                        continue;
                    }

                    if (bracketDepth > 0)
                    {
                        continue;
                    }

                    if (token.Text == "(")
                    {
                        paramOpen = i;
                        break;
                    }

                    if (token.Text == "=")
                    {
                        sawEquals = true;
                    }
                    else if (token.Text == "=>")
                    {
                        sawArrow = true;
                    }

                    continue;
                }

                if (bracketDepth > 0)
                {
                    continue;
                }

                if (token.Text == "delegate")
                {
                    sawDelegate = true;
                }
                else if (token.Text == "operator")
                {
                    sawOperator = true;
                }
            }

            if (paramOpen < 0 || sawEquals || sawArrow || sawDelegate || sawOperator)
            {
                return false;
            }

            int nameIndex = paramOpen - 1;
            if (nameIndex < start)
            {
                return false;
            }

            // Generic method: FindName<T>(...).
            if (tokens[nameIndex].IsSymbol && tokens[nameIndex].Text == ">")
            {
                int depth = 0;
                for (; nameIndex >= start; nameIndex--)
                {
                    Token token = tokens[nameIndex];
                    if (token.IsSymbol && token.Text == ">")
                    {
                        depth++;
                    }
                    else if (token.IsSymbol && token.Text == "<")
                    {
                        depth--;
                        if (depth == 0)
                        {
                            nameIndex--;
                            break;
                        }
                    }
                }
            }

            if (nameIndex < start || tokens[nameIndex].IsSymbol)
            {
                return false;
            }

            string candidate = tokens[nameIndex].Text;
            if (!IsIdentifier(candidate) || NonMethodKeywords.Contains(candidate))
            {
                return false;
            }

            methodName = candidate;
            nameToken = nameIndex;
            return true;
        }

        internal static List<Token> Tokenize(string text, bool bracesOnly = false)
        {
            List<Token> tokens = new List<Token>();
            int i = 0;
            int line = 1;
            int column = 1;
            int length = text.Length;
            while (i < length)
            {
                char c = text[i];
                if (c == '\n' || c == '\r')
                {
                    Advance(text, ref i, ref line, ref column);
                    continue;
                }

                if (char.IsWhiteSpace(c))
                {
                    i++;
                    column++;
                    continue;
                }

                if (c == '/' && i + 1 < length && text[i + 1] == '/')
                {
                    while (i < length && text[i] != '\n' && text[i] != '\r')
                    {
                        Advance(text, ref i, ref line, ref column);
                    }

                    continue;
                }

                if (c == '/' && i + 1 < length && text[i + 1] == '*')
                {
                    Advance(text, ref i, ref line, ref column);
                    Advance(text, ref i, ref line, ref column);
                    while (i < length)
                    {
                        if (text[i] == '*' && i + 1 < length && text[i + 1] == '/')
                        {
                            Advance(text, ref i, ref line, ref column);
                            Advance(text, ref i, ref line, ref column);
                            break;
                        }

                        Advance(text, ref i, ref line, ref column);
                    }

                    continue;
                }

                if (c == '#' && IsAtLineStart(text, i))
                {
                    while (i < length && text[i] != '\n' && text[i] != '\r')
                    {
                        Advance(text, ref i, ref line, ref column);
                    }

                    continue;
                }

                if (TrySkipStringOrChar(text, ref i, ref line, ref column))
                {
                    continue;
                }

                // Folding only needs real braces. Avoid allocating identifier and
                // punctuation strings on every keystroke.
                if (bracesOnly && c != '{' && c != '}')
                {
                    i++;
                    column++;
                    continue;
                }

                if (IsIdentifierStart(c))
                {
                    int start = i;
                    int tokenLine = line;
                    int tokenColumn = column;
                    while (i < length && IsIdentifierPart(text[i]))
                    {
                        i++;
                        column++;
                    }

                    tokens.Add(new Token
                    {
                        Text = text.Substring(start, i - start),
                        IsSymbol = false,
                        Index = start,
                        Line = tokenLine,
                        Column = tokenColumn
                    });
                    continue;
                }

                int symbolStart = i;
                int symbolLine = line;
                int symbolColumn = column;
                string symbol = ReadSymbol(text, i);
                for (int n = 0; n < symbol.Length; n++)
                {
                    Advance(text, ref i, ref line, ref column);
                }

                tokens.Add(new Token
                {
                    Text = symbol,
                    IsSymbol = true,
                    Index = symbolStart,
                    Line = symbolLine,
                    Column = symbolColumn
                });
            }

            return tokens;
        }

        private static void Advance(string text, ref int index, ref int line, ref int column)
        {
            if (index >= text.Length)
            {
                return;
            }

            char c = text[index];
            if (c == '\n')
            {
                line++;
                column = 1;
            }
            else if (c != '\r')
            {
                column++;
            }

            index++;
        }

        private static bool IsAtLineStart(string text, int index)
        {
            for (int i = index - 1; i >= 0; i--)
            {
                char c = text[i];
                if (c == '\n' || c == '\r')
                {
                    return true;
                }

                if (!char.IsWhiteSpace(c))
                {
                    return false;
                }
            }

            return true;
        }

        private static string ReadSymbol(string text, int index)
        {
            int length = text.Length;
            if (index + 1 < length)
            {
                char c = text[index];
                char n = text[index + 1];
                if (c == '=' && n == '>')
                {
                    return "=>";
                }

                if (c == '=' && n == '=')
                {
                    return "==";
                }

                if (c == '!' && n == '=')
                {
                    return "!=";
                }

                if (c == '<' && n == '=')
                {
                    return "<=";
                }

                if (c == '>' && n == '=')
                {
                    return ">=";
                }

                if (c == '&' && n == '&')
                {
                    return "&&";
                }

                if (c == '|' && n == '|')
                {
                    return "||";
                }

                if (c == '?' && n == '?')
                {
                    return "??";
                }

                if (c == '?' && n == '.')
                {
                    return "?.";
                }

                if (c == ':' && n == ':')
                {
                    return "::";
                }
            }

            return text.Substring(index, 1);
        }

        private static bool TrySkipStringOrChar(
            string text,
            ref int index,
            ref int line,
            ref int column)
        {
            int length = text.Length;
            if (index >= length)
            {
                return false;
            }

            char c = text[index];

            // Raw strings: optional $/@ prefix followed by at least three quotes.
            int prefixEnd = index;
            while (prefixEnd < length && (text[prefixEnd] == '$' || text[prefixEnd] == '@'))
            {
                prefixEnd++;
            }

            if (prefixEnd < length &&
                text[prefixEnd] == '"' &&
                prefixEnd + 2 < length &&
                text[prefixEnd + 1] == '"' &&
                text[prefixEnd + 2] == '"')
            {
                int quoteCount = 0;
                while (prefixEnd + quoteCount < length && text[prefixEnd + quoteCount] == '"')
                {
                    quoteCount++;
                }

                while (index < prefixEnd)
                {
                    Advance(text, ref index, ref line, ref column);
                }

                for (int n = 0; n < quoteCount; n++)
                {
                    Advance(text, ref index, ref line, ref column);
                }

                while (index < length)
                {
                    if (text[index] == '"')
                    {
                        int run = 0;
                        while (index + run < length && text[index + run] == '"')
                        {
                            run++;
                        }

                        if (run >= quoteCount)
                        {
                            for (int n = 0; n < quoteCount; n++)
                            {
                                Advance(text, ref index, ref line, ref column);
                            }

                            break;
                        }

                        for (int n = 0; n < run; n++)
                        {
                            Advance(text, ref index, ref line, ref column);
                        }
                    }
                    else
                    {
                        Advance(text, ref index, ref line, ref column);
                    }
                }

                return true;
            }

            if (c == '"')
            {
                SkipQuotedString(text, ref index, ref line, ref column, false, false);
                return true;
            }

            if (c == '@' && index + 1 < length && text[index + 1] == '"')
            {
                Advance(text, ref index, ref line, ref column);
                SkipQuotedString(text, ref index, ref line, ref column, true, false);
                return true;
            }

            if (c == '$' && index + 1 < length && text[index + 1] == '"')
            {
                Advance(text, ref index, ref line, ref column);
                SkipQuotedString(text, ref index, ref line, ref column, false, true);
                return true;
            }

            if (c == '$' && index + 2 < length && text[index + 1] == '@' && text[index + 2] == '"')
            {
                Advance(text, ref index, ref line, ref column);
                Advance(text, ref index, ref line, ref column);
                SkipQuotedString(text, ref index, ref line, ref column, true, true);
                return true;
            }

            if (c == '@' && index + 2 < length && text[index + 1] == '$' && text[index + 2] == '"')
            {
                Advance(text, ref index, ref line, ref column);
                Advance(text, ref index, ref line, ref column);
                SkipQuotedString(text, ref index, ref line, ref column, true, true);
                return true;
            }

            if (c == '\'')
            {
                Advance(text, ref index, ref line, ref column);
                while (index < length)
                {
                    char ch = text[index];
                    if (ch == '\\')
                    {
                        Advance(text, ref index, ref line, ref column);
                        Advance(text, ref index, ref line, ref column);
                    }
                    else if (ch == '\'')
                    {
                        Advance(text, ref index, ref line, ref column);
                        break;
                    }
                    else if (ch == '\n' || ch == '\r')
                    {
                        break;
                    }
                    else
                    {
                        Advance(text, ref index, ref line, ref column);
                    }
                }

                return true;
            }

            return false;
        }

        private static void SkipQuotedString(
            string text,
            ref int index,
            ref int line,
            ref int column,
            bool verbatim,
            bool interpolated)
        {
            int length = text.Length;
            if (index < length && text[index] == '"')
            {
                Advance(text, ref index, ref line, ref column);
            }

            while (index < length)
            {
                char c = text[index];
                if (c == '\\' && !verbatim)
                {
                    Advance(text, ref index, ref line, ref column);
                    Advance(text, ref index, ref line, ref column);
                    continue;
                }

                if (c == '"')
                {
                    if (verbatim && index + 1 < length && text[index + 1] == '"')
                    {
                        Advance(text, ref index, ref line, ref column);
                        Advance(text, ref index, ref line, ref column);
                        continue;
                    }

                    Advance(text, ref index, ref line, ref column);
                    return;
                }

                if (interpolated && c == '{')
                {
                    if (index + 1 < length && text[index + 1] == '{')
                    {
                        Advance(text, ref index, ref line, ref column);
                        Advance(text, ref index, ref line, ref column);
                        continue;
                    }

                    Advance(text, ref index, ref line, ref column);
                    SkipInterpolationHole(text, ref index, ref line, ref column);
                    continue;
                }

                if (interpolated && c == '}')
                {
                    if (index + 1 < length && text[index + 1] == '}')
                    {
                        Advance(text, ref index, ref line, ref column);
                        Advance(text, ref index, ref line, ref column);
                        continue;
                    }
                }

                Advance(text, ref index, ref line, ref column);
            }
        }

        private static void SkipInterpolationHole(
            string text,
            ref int index,
            ref int line,
            ref int column)
        {
            int length = text.Length;
            int depth = 1;
            while (index < length && depth > 0)
            {
                char c = text[index];
                if (c == '{')
                {
                    depth++;
                    Advance(text, ref index, ref line, ref column);
                    continue;
                }

                if (c == '}')
                {
                    depth--;
                    Advance(text, ref index, ref line, ref column);
                    continue;
                }

                if (c == '/' && index + 1 < length && text[index + 1] == '/')
                {
                    while (index < length && text[index] != '\n' && text[index] != '\r')
                    {
                        Advance(text, ref index, ref line, ref column);
                    }

                    continue;
                }

                if (c == '/' && index + 1 < length && text[index + 1] == '*')
                {
                    Advance(text, ref index, ref line, ref column);
                    Advance(text, ref index, ref line, ref column);
                    while (index < length)
                    {
                        if (text[index] == '*' && index + 1 < length && text[index + 1] == '/')
                        {
                            Advance(text, ref index, ref line, ref column);
                            Advance(text, ref index, ref line, ref column);
                            break;
                        }

                        Advance(text, ref index, ref line, ref column);
                    }

                    continue;
                }

                if (TrySkipStringOrChar(text, ref index, ref line, ref column))
                {
                    continue;
                }

                Advance(text, ref index, ref line, ref column);
            }
        }

        private static bool IsIdentifierStart(char c)
        {
            return char.IsLetter(c) || c == '_';
        }

        private static bool IsIdentifierPart(char c)
        {
            return char.IsLetterOrDigit(c) || c == '_';
        }

        private static bool IsIdentifier(string value)
        {
            if (string.IsNullOrEmpty(value) || !IsIdentifierStart(value[0]))
            {
                return false;
            }

            for (int i = 1; i < value.Length; i++)
            {
                if (!IsIdentifierPart(value[i]))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
