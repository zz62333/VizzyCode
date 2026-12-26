namespace Assets.Scripts.Vizzy.CodeUi
{
    using System;
    using System.Collections.Generic;
    using System.Text;

    /// <summary>
    /// Pure text formatter for the VZCode editor. Every line is re-indented from scratch
    /// with four spaces per brace level. Closing braces dedent the line they start on,
    /// case/default labels sit one level inside their switch body and preprocessor
    /// directives stay in column 0. Braces inside comments and in normal, verbatim,
    /// interpolated or raw string/char literals are ignored.
    /// The formatter only touches leading/trailing whitespace, runs of blank lines and
    /// newlines; it never rewrites code tokens, moves braces or wraps lines. Kept free of
    /// UnityEngine references so it can be tested outside the game.
    /// </summary>
    internal static class CodeFormatter
    {
        public const int IndentSize = 4;

        private const int MaxConsecutiveBlankLines = 2;

        private const int SwitchNone = 0;
        private const int SwitchAwaitingParen = 1;
        private const int SwitchParens = 2;
        private const int SwitchAwaitingBrace = 3;

        private enum TokenKind
        {
            OpenBrace,
            CloseBrace,
            Identifier,
            Other
        }

        private struct Token
        {
            public TokenKind Kind;
            public char Character;
            public string Identifier;
        }

        private struct BraceFrame
        {
            public bool IsSwitchBody;
            public bool CaseActive;
        }

        private sealed class LineScan
        {
            public readonly List<Token>[] Tokens;
            public readonly bool[] Directives;
            // A marked line begins inside a string or block comment.
            public readonly bool[] Continuation;

            public void Protect(int first, int last)
            {
                for (int i = first + 1; i <= last; i++) Continuation[i] = true;
            }

            public LineScan(int lineCount)
            {
                Tokens = new List<Token>[lineCount];
                Directives = new bool[lineCount];
                Continuation = new bool[lineCount];
            }

            public void AddToken(int line, Token token)
            {
                if (line < 0 || line >= Tokens.Length)
                {
                    return;
                }

                List<Token> list = Tokens[line];
                if (list == null)
                {
                    list = new List<Token>(4);
                    Tokens[line] = list;
                }

                list.Add(token);
            }
        }

        /// <summary>
        /// Formats <paramref name="text"/> into a normalized document. Returns an empty
        /// string for null or whitespace-only input. Multiline literals and block comments
        /// retain their original whitespace, including line terminators inside them.
        /// </summary>
        public static string Format(string text)
        {
            text = text ?? string.Empty;
            if (text.Trim().Length == 0)
            {
                return string.Empty;
            }

            var endings = new List<string>();
            List<string> lines = SplitLines(text, endings);
            LineScan scan = Scan(text, lines.Count);
            List<BraceFrame> frames = new List<BraceFrame>();
            int switchState = SwitchNone;
            int switchParens = 0;
            var output = new StringBuilder(text.Length);
            int pendingBlanks = 0;

            for (int lineIndex = 0; lineIndex < lines.Count; lineIndex++)
            {
                bool continued = scan.Continuation[lineIndex];
                bool continues = lineIndex + 1 < lines.Count && scan.Continuation[lineIndex + 1];
                string content = lines[lineIndex];
                if (!continued) content = continues ? content.TrimStart() : content.Trim();
                if (!continued && content.Length == 0)
                {
                    if (output.Length > 0) pendingBlanks = Math.Min(MaxConsecutiveBlankLines, pendingBlanks + 1);
                    continue;
                }

                output.Append('\n', pendingBlanks);
                pendingBlanks = 0;
                if (scan.Directives[lineIndex])
                {
                    output.Append(content).Append('\n');
                    continue;
                }

                List<Token> tokens = scan.Tokens[lineIndex];
                int leadingClosers = 0;
                if (tokens != null)
                {
                    while (leadingClosers < tokens.Count &&
                           tokens[leadingClosers].Kind == TokenKind.CloseBrace)
                    {
                        leadingClosers++;
                    }
                }

                bool caseLabel = false;
                bool defaultLabel = false;
                if (leadingClosers == 0 && tokens != null && tokens.Count > 0 &&
                    tokens[0].Kind == TokenKind.Identifier)
                {
                    string first = tokens[0].Identifier;
                    if (first == "case")
                    {
                        caseLabel = true;
                    }
                    else if (first == "default" && tokens.Count > 1 &&
                             tokens[1].Kind == TokenKind.Other &&
                             tokens[1].Character == ':')
                    {
                        defaultLabel = true;
                    }
                }

                int indent = ComputeIndent(frames, leadingClosers, caseLabel || defaultLabel);
                if (!continued) output.Append(' ', indent * IndentSize);
                output.Append(content);
                if (continues) output.Append(endings[lineIndex]);
                else if (!continued || lineIndex < lines.Count - 1) output.Append('\n');

                if (caseLabel || defaultLabel)
                {
                    // The label line itself is indented like the switch body; following
                    // statements get one extra level until the next label or closing brace.
                    ActivateCaseBody(frames);
                }

                if (tokens != null)
                {
                    ApplyTokens(tokens, frames, ref switchState, ref switchParens);
                }
            }

            return output.ToString();
        }

        private static int ComputeIndent(List<BraceFrame> frames, int leadingClosers, bool caseLabel)
        {
            int depth = frames.Count;
            int popCount = leadingClosers < depth ? leadingClosers : depth;
            int remainingDepth = depth - popCount;

            // Every enclosing switch that is currently inside a case body adds one level.
            // Frames closed by the leading braces of this line no longer contribute.
            int caseDepth = 0;
            for (int i = 0; i < remainingDepth; i++)
            {
                BraceFrame frame = frames[i];
                if (frame.IsSwitchBody && frame.CaseActive)
                {
                    caseDepth++;
                }
            }

            int indent = remainingDepth + caseDepth;
            if (caseLabel && remainingDepth > 0)
            {
                // A label aligns with the switch body, never with the previous case body.
                BraceFrame top = frames[remainingDepth - 1];
                if (top.IsSwitchBody && top.CaseActive)
                {
                    indent--;
                }
            }

            return indent < 0 ? 0 : indent;
        }

        private static void ActivateCaseBody(List<BraceFrame> frames)
        {
            if (frames.Count == 0)
            {
                return;
            }

            int topIndex = frames.Count - 1;
            BraceFrame top = frames[topIndex];
            if (top.IsSwitchBody)
            {
                top.CaseActive = true;
                frames[topIndex] = top;
            }
        }

        private static void ApplyTokens(
            List<Token> tokens,
            List<BraceFrame> frames,
            ref int switchState,
            ref int switchParens)
        {
            for (int i = 0; i < tokens.Count; i++)
            {
                Token token = tokens[i];

                if (token.Kind == TokenKind.OpenBrace)
                {
                    BraceFrame frame = new BraceFrame();
                    if (switchState == SwitchAwaitingBrace)
                    {
                        frame.IsSwitchBody = true;
                        switchState = SwitchNone;
                    }
                    else if (switchState == SwitchAwaitingParen)
                    {
                        // A "switch" followed directly by "{" is a switch expression, not
                        // a switch statement body; case/default label handling is not needed.
                        switchState = SwitchNone;
                    }

                    // A brace inside the switch condition keeps the paren tracking alive.
                    frames.Add(frame);
                    continue;
                }

                if (token.Kind == TokenKind.CloseBrace)
                {
                    if (switchState == SwitchAwaitingParen || switchState == SwitchAwaitingBrace)
                    {
                        switchState = SwitchNone;
                    }

                    if (frames.Count > 0)
                    {
                        frames.RemoveAt(frames.Count - 1);
                    }

                    continue;
                }

                if (token.Kind == TokenKind.Identifier)
                {
                    if (token.Identifier == "switch")
                    {
                        if (switchState == SwitchNone)
                        {
                            switchState = SwitchAwaitingParen;
                        }
                        else if (switchState == SwitchAwaitingBrace)
                        {
                            switchState = SwitchNone;
                        }
                    }
                    else if (switchState == SwitchAwaitingParen || switchState == SwitchAwaitingBrace)
                    {
                        switchState = SwitchNone;
                    }

                    continue;
                }

                char c = token.Character;
                if (switchState == SwitchAwaitingParen)
                {
                    if (c == '(')
                    {
                        switchState = SwitchParens;
                        switchParens = 1;
                    }
                    else
                    {
                        switchState = SwitchNone;
                    }
                }
                else if (switchState == SwitchParens)
                {
                    if (c == '(')
                    {
                        switchParens++;
                    }
                    else if (c == ')')
                    {
                        switchParens--;
                        if (switchParens <= 0)
                        {
                            switchParens = 0;
                            switchState = SwitchAwaitingBrace;
                        }
                    }
                }
                else if (switchState == SwitchAwaitingBrace)
                {
                    switchState = SwitchNone;
                }
            }
        }

        private static List<string> SplitLines(string text, List<string> endings)
        {
            List<string> lines = new List<string>();
            int start = 0;
            int i = 0;
            int length = text.Length;
            while (i < length)
            {
                char c = text[i];
                if (c == '\r' || c == '\n')
                {
                    lines.Add(text.Substring(start, i - start));
                    int end = i;
                    if (c == '\r' && i + 1 < length && text[i + 1] == '\n')
                    {
                        i += 2;
                    }
                    else
                    {
                        i++;
                    }

                    endings.Add(text.Substring(end, i - end));
                    start = i;
                    continue;
                }

                i++;
            }

            lines.Add(text.Substring(start, length - start));
            return lines;
        }

        private static LineScan Scan(string text, int lineCount)
        {
            LineScan result = new LineScan(lineCount);
            int line = 0;
            int i = 0;
            int length = text.Length;
            bool atLineStart = true;

            while (i < length)
            {
                char c = text[i];

                if (c == '\r' || c == '\n')
                {
                    i = ConsumeNewline(text, i, ref line);
                    atLineStart = true;
                    continue;
                }

                if (char.IsWhiteSpace(c))
                {
                    i++;
                    continue;
                }

                if (atLineStart && c == '#')
                {
                    if (line >= 0 && line < result.Directives.Length)
                    {
                        result.Directives[line] = true;
                    }

                    while (i < length && text[i] != '\r' && text[i] != '\n')
                    {
                        i++;
                    }

                    atLineStart = false;
                    continue;
                }

                atLineStart = false;

                if (c == '/' && i + 1 < length && text[i + 1] == '/')
                {
                    i += 2;
                    while (i < length && text[i] != '\r' && text[i] != '\n')
                    {
                        i++;
                    }

                    continue;
                }

                int firstLine = line;
                if (c == '/' && i + 1 < length && text[i + 1] == '*')
                {
                    i = SkipBlockComment(text, i + 2, ref line);
                    result.Protect(firstLine, line);
                    continue;
                }

                int literalEnd = TrySkipLiteral(text, i, ref line);
                if (literalEnd != i)
                {
                    result.Protect(firstLine, line);
                    i = literalEnd;
                    continue;
                }

                if (c == '{')
                {
                    Token token = new Token();
                    token.Kind = TokenKind.OpenBrace;
                    result.AddToken(line, token);
                    i++;
                    continue;
                }

                if (c == '}')
                {
                    Token token = new Token();
                    token.Kind = TokenKind.CloseBrace;
                    result.AddToken(line, token);
                    i++;
                    continue;
                }

                if (IsIdentifierStart(c) ||
                    (c == '@' && i + 1 < length && IsIdentifierStart(text[i + 1])))
                {
                    int start = i;
                    if (c == '@')
                    {
                        i++;
                    }

                    while (i < length && IsIdentifierPart(text[i]))
                    {
                        i++;
                    }

                    Token token = new Token();
                    token.Kind = TokenKind.Identifier;
                    token.Identifier = text.Substring(start, i - start);
                    result.AddToken(line, token);
                    continue;
                }

                Token other = new Token();
                other.Kind = TokenKind.Other;
                other.Character = c;
                result.AddToken(line, other);
                i++;
            }

            return result;
        }

        private static int TrySkipLiteral(string text, int i, ref int line)
        {
            int length = text.Length;
            char c = text[i];

            if (c == '\'')
            {
                return SkipCharLiteral(text, i);
            }

            if (c == '"')
            {
                int quotes = CountRun(text, i, '"');
                if (quotes >= 3)
                {
                    return SkipRawString(text, i, quotes, ref line);
                }

                return SkipRegularString(text, i);
            }

            if (c == '@')
            {
                if (i + 1 < length && text[i + 1] == '"')
                {
                    return SkipVerbatimString(text, i + 2, ref line);
                }

                if (i + 2 < length && text[i + 1] == '$' && text[i + 2] == '"')
                {
                    return SkipInterpolatedVerbatimString(text, i + 3, ref line);
                }

                return i;
            }

            if (c == '$')
            {
                int dollars = CountRun(text, i, '$');
                int afterDollars = i + dollars;
                if (dollars == 1 && afterDollars + 1 < length &&
                    text[afterDollars] == '@' && text[afterDollars + 1] == '"')
                {
                    return SkipInterpolatedVerbatimString(text, afterDollars + 2, ref line);
                }

                if (afterDollars < length && text[afterDollars] == '"')
                {
                    int quotes = CountRun(text, afterDollars, '"');
                    if (quotes >= 3)
                    {
                        return SkipRawString(text, afterDollars, quotes, ref line);
                    }

                    if (dollars == 1)
                    {
                        return SkipInterpolatedRegularString(text, afterDollars + 1, ref line);
                    }
                }

                return i;
            }

            return i;
        }

        private static int SkipRegularString(string text, int i)
        {
            int length = text.Length;
            i++;
            while (i < length)
            {
                char c = text[i];
                if (c == '\\')
                {
                    if (i + 1 >= length)
                    {
                        return length;
                    }

                    char next = text[i + 1];
                    if (next == '\r' || next == '\n')
                    {
                        // A backslash cannot continue a regular string across lines; stop
                        // at the line break so the rest of the file is still scanned.
                        return i + 1;
                    }

                    i += 2;
                    continue;
                }

                if (c == '"')
                {
                    return i + 1;
                }

                if (c == '\r' || c == '\n')
                {
                    return i;
                }

                i++;
            }

            return length;
        }

        private static int SkipCharLiteral(string text, int i)
        {
            int length = text.Length;
            i++;
            while (i < length)
            {
                char c = text[i];
                if (c == '\\')
                {
                    if (i + 1 >= length)
                    {
                        return length;
                    }

                    char next = text[i + 1];
                    if (next == '\r' || next == '\n')
                    {
                        return i + 1;
                    }

                    i += 2;
                    continue;
                }

                if (c == '\'')
                {
                    return i + 1;
                }

                if (c == '\r' || c == '\n')
                {
                    return i;
                }

                i++;
            }

            return length;
        }

        private static int SkipVerbatimString(string text, int i, ref int line)
        {
            int length = text.Length;
            while (i < length)
            {
                char c = text[i];
                if (c == '"')
                {
                    if (i + 1 < length && text[i + 1] == '"')
                    {
                        i += 2;
                        continue;
                    }

                    return i + 1;
                }

                if (c == '\r' || c == '\n')
                {
                    i = ConsumeNewline(text, i, ref line);
                    continue;
                }

                i++;
            }

            return length;
        }

        private static int SkipRawString(string text, int start, int quoteCount, ref int line)
        {
            int length = text.Length;
            int i = start + quoteCount;
            while (i < length)
            {
                char c = text[i];
                if (c == '"')
                {
                    int run = CountRun(text, i, '"');
                    if (run >= quoteCount)
                    {
                        return i + quoteCount;
                    }

                    i += run;
                    continue;
                }

                if (c == '\r' || c == '\n')
                {
                    i = ConsumeNewline(text, i, ref line);
                    continue;
                }

                i++;
            }

            return length;
        }

        private static int SkipInterpolatedRegularString(string text, int i, ref int line)
        {
            int length = text.Length;
            while (i < length)
            {
                char c = text[i];
                if (c == '\\')
                {
                    if (i + 1 >= length)
                    {
                        return length;
                    }

                    char next = text[i + 1];
                    if (next == '\r' || next == '\n')
                    {
                        return i + 1;
                    }

                    i += 2;
                    continue;
                }

                if (c == '"')
                {
                    return i + 1;
                }

                if (c == '\r' || c == '\n')
                {
                    return i;
                }

                if (c == '{')
                {
                    if (i + 1 < length && text[i + 1] == '{')
                    {
                        i += 2;
                        continue;
                    }

                    i = SkipInterpolationHole(text, i + 1, ref line);
                    continue;
                }

                if (c == '}' && i + 1 < length && text[i + 1] == '}')
                {
                    i += 2;
                    continue;
                }

                i++;
            }

            return length;
        }

        private static int SkipInterpolatedVerbatimString(string text, int i, ref int line)
        {
            int length = text.Length;
            while (i < length)
            {
                char c = text[i];
                if (c == '"')
                {
                    if (i + 1 < length && text[i + 1] == '"')
                    {
                        i += 2;
                        continue;
                    }

                    return i + 1;
                }

                if (c == '{')
                {
                    if (i + 1 < length && text[i + 1] == '{')
                    {
                        i += 2;
                        continue;
                    }

                    i = SkipInterpolationHole(text, i + 1, ref line);
                    continue;
                }

                if (c == '}' && i + 1 < length && text[i + 1] == '}')
                {
                    i += 2;
                    continue;
                }

                if (c == '\r' || c == '\n')
                {
                    i = ConsumeNewline(text, i, ref line);
                    continue;
                }

                i++;
            }

            return length;
        }

        /// <summary>
        /// Skips the contents of an interpolation hole starting just after its opening
        /// brace. Strings, chars, comments and nested braces are accounted for; the hole
        /// ends at the matching "}". The hole content is treated as string material for
        /// indentation purposes, so it never emits brace tokens.
        /// </summary>
        private static int SkipInterpolationHole(string text, int i, ref int line)
        {
            int length = text.Length;
            int braceDepth = 1;
            int parens = 0;
            int brackets = 0;

            while (i < length)
            {
                char c = text[i];

                if (c == '\r' || c == '\n')
                {
                    i = ConsumeNewline(text, i, ref line);
                    continue;
                }

                if (c == '/' && i + 1 < length && text[i + 1] == '/')
                {
                    i += 2;
                    while (i < length && text[i] != '\r' && text[i] != '\n')
                    {
                        i++;
                    }

                    continue;
                }

                if (c == '/' && i + 1 < length && text[i + 1] == '*')
                {
                    i = SkipBlockComment(text, i + 2, ref line);
                    continue;
                }

                int literalEnd = TrySkipLiteral(text, i, ref line);
                if (literalEnd != i)
                {
                    i = literalEnd;
                    continue;
                }

                if (c == '{')
                {
                    braceDepth++;
                    i++;
                    continue;
                }

                if (c == '}')
                {
                    braceDepth--;
                    if (braceDepth == 0)
                    {
                        return i + 1;
                    }

                    i++;
                    continue;
                }

                if (c == '(')
                {
                    parens++;
                    i++;
                    continue;
                }

                if (c == ')')
                {
                    if (parens > 0)
                    {
                        parens--;
                    }

                    i++;
                    continue;
                }

                if (c == '[')
                {
                    brackets++;
                    i++;
                    continue;
                }

                if (c == ']')
                {
                    if (brackets > 0)
                    {
                        brackets--;
                    }

                    i++;
                    continue;
                }

                if (c == ':' && i + 1 < length && text[i + 1] == ':')
                {
                    i += 2;
                    continue;
                }

                if (c == ':' && braceDepth == 1 && parens == 0 && brackets == 0)
                {
                    // Interpolation format specifier: plain text up to the closing brace.
                    i++;
                    while (i < length && text[i] != '}')
                    {
                        if (text[i] == '\r' || text[i] == '\n')
                        {
                            i = ConsumeNewline(text, i, ref line);
                            continue;
                        }

                        i++;
                    }

                    if (i < length)
                    {
                        return i + 1;
                    }

                    continue;
                }

                i++;
            }

            return length;
        }

        private static int SkipBlockComment(string text, int i, ref int line)
        {
            int length = text.Length;
            while (i < length)
            {
                if (text[i] == '*' && i + 1 < length && text[i + 1] == '/')
                {
                    return i + 2;
                }

                if (text[i] == '\r' || text[i] == '\n')
                {
                    i = ConsumeNewline(text, i, ref line);
                    continue;
                }

                i++;
            }

            return length;
        }

        private static int ConsumeNewline(string text, int i, ref int line)
        {
            line++;
            if (text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
            {
                return i + 2;
            }

            return i + 1;
        }

        private static int CountRun(string text, int start, char value)
        {
            int i = start;
            int length = text.Length;
            while (i < length && text[i] == value)
            {
                i++;
            }

            return i - start;
        }

        private static bool IsIdentifierStart(char c)
        {
            return char.IsLetter(c) || c == '_';
        }

        private static bool IsIdentifierPart(char c)
        {
            return char.IsLetterOrDigit(c) || c == '_';
        }
    }
}
