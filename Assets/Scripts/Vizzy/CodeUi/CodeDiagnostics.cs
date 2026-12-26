namespace Assets.Scripts.Vizzy.CodeUi
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Lightweight static checks for the VZCode editor: unbalanced (), [] and {} as well
    /// as unterminated strings, char literals and block comments. Comments, string/char
    /// literals (including interpolation holes, verbatim and basic raw strings) and
    /// preprocessor directive lines are skipped so they cannot trigger false positives.
    /// This is not a C# parser: angle brackets are not checked and conditional-compilation
    /// branches are scanned as one text. Kept free of UnityEngine references so it can be
    /// tested outside the game.
    /// </summary>
    internal static class CodeDiagnostics
    {
        public const int MaxIssues = 10;

        /// <summary>
        /// One diagnostic entry. Line and Column are 1-based character positions; a tab
        /// counts as one character. Message is user-facing Chinese text.
        /// </summary>
        public sealed class Issue
        {
            public string Message;
            public int Line;
            public int Column;
        }

        private struct OpenDelimiter
        {
            public char Open;
            public int Index;
        }

        /// <summary>
        /// Checks <paramref name="text"/> and returns at most <see cref="MaxIssues"/>
        /// issues ordered by source position. Null, empty and whitespace-only input yields
        /// no issues; the caller handles empty code separately.
        /// </summary>
        public static List<Issue> Check(string text)
        {
            List<Issue> issues = new List<Issue>();
            if (string.IsNullOrEmpty(text))
            {
                return issues;
            }

            LineMap lines = new LineMap(text);
            List<OpenDelimiter> open = new List<OpenDelimiter>();
            int i = 0;
            int length = text.Length;
            bool reachedLimit = false;

            while (i < length)
            {
                char c = text[i];

                // Line comment: ignore everything up to the line break.
                if (c == '/' && i + 1 < length && text[i + 1] == '/')
                {
                    i += 2;
                    while (i < length && text[i] != '\r' && text[i] != '\n')
                    {
                        i++;
                    }

                    continue;
                }

                // Block comment: braces and quotes inside are comment text.
                if (c == '/' && i + 1 < length && text[i + 1] == '*')
                {
                    bool closed;
                    int end = ScanBlockComment(text, i + 2, out closed);
                    if (!closed)
                    {
                        AddIssue(issues, lines, i, L.T("块注释未闭合，缺少 '*/'", "Unclosed block comment, missing '*/'"));
                        break;
                    }

                    i = end;
                    continue;
                }

                // Preprocessor directives are not C# expressions. Skip the line so quotes
                // or braces in #error/#region/#if text are not reported.
                if (c == '#' && IsFirstNonWhitespaceOnLine(text, i))
                {
                    while (i < length && text[i] != '\r' && text[i] != '\n')
                    {
                        i++;
                    }

                    continue;
                }

                if (c == '\'')
                {
                    bool closed;
                    int end = ScanCharLiteral(text, i, out closed);
                    if (!closed)
                    {
                        AddIssue(issues, lines, i, L.T("字符字面量未闭合", "Unclosed character literal"));
                        if (issues.Count >= MaxIssues)
                        {
                            reachedLimit = true;
                            break;
                        }
                    }

                    i = end;
                    continue;
                }

                if (c == '"' || c == '@' || c == '$')
                {
                    int end;
                    string error;
                    if (TryScanString(text, i, out end, out error))
                    {
                        if (error != null)
                        {
                            AddIssue(issues, lines, i, error);
                            if (issues.Count >= MaxIssues)
                            {
                                reachedLimit = true;
                                break;
                            }
                        }

                        i = end;
                        continue;
                    }
                }

                if (c == '{' || c == '(' || c == '[')
                {
                    OpenDelimiter delimiter = new OpenDelimiter();
                    delimiter.Open = c;
                    delimiter.Index = i;
                    open.Add(delimiter);
                    i++;
                    continue;
                }

                if (c == '}' || c == ')' || c == ']')
                {
                    char expectedOpen = OpenFor(c);
                    if (open.Count == 0)
                    {
                        AddIssue(issues, lines, i,
                            L.T("多余的 '", "Unexpected '") + c + L.T("'，没有匹配的 '", "' without a matching '") + expectedOpen + "'");
                    }
                    else
                    {
                        OpenDelimiter top = open[open.Count - 1];
                        open.RemoveAt(open.Count - 1);
                        if (top.Open != expectedOpen)
                        {
                            AddIssue(issues, lines, i,
                                L.T("括号不匹配：此处应为 '", "Expected '") + CloseFor(top.Open) + L.T("'，实际为 '", "' but found '") + c + "'");
                        }
                    }

                    if (issues.Count >= MaxIssues)
                    {
                        reachedLimit = true;
                        break;
                    }

                    i++;
                    continue;
                }

                i++;
            }

            if (!reachedLimit)
            {
                // Openers left on the stack are unclosed; report them at their own position.
                // They are added from the bottom of the stack (earliest) to keep source order.
                for (int k = 0; k < open.Count && issues.Count < MaxIssues; k++)
                {
                    OpenDelimiter delimiter = open[k];
                    AddIssue(issues, lines, delimiter.Index,
                        L.T("未闭合的 '", "Unclosed '") + delimiter.Open + L.T("'，缺少 '", "' missing '") + CloseFor(delimiter.Open) + "'");
                }

                SortByPosition(issues);
                if (issues.Count > MaxIssues)
                {
                    issues.RemoveRange(MaxIssues, issues.Count - MaxIssues);
                }
            }

            return issues;
        }

        private static void AddIssue(List<Issue> issues, LineMap lines, int index, string message)
        {
            int line;
            int column;
            lines.GetPosition(index, out line, out column);
            Issue issue = new Issue();
            issue.Message = message;
            issue.Line = line;
            issue.Column = column;
            issues.Add(issue);
        }

        private static void SortByPosition(List<Issue> issues)
        {
            // Insertion sort is stable and only runs on at most a handful of entries.
            for (int a = 1; a < issues.Count; a++)
            {
                Issue current = issues[a];
                int b = a - 1;
                while (b >= 0 && ComparePositions(issues[b], current) > 0)
                {
                    issues[b + 1] = issues[b];
                    b--;
                }

                issues[b + 1] = current;
            }
        }

        private static int ComparePositions(Issue left, Issue right)
        {
            if (left.Line != right.Line)
            {
                return left.Line < right.Line ? -1 : 1;
            }

            if (left.Column != right.Column)
            {
                return left.Column < right.Column ? -1 : 1;
            }

            return 0;
        }

        private static char OpenFor(char close)
        {
            if (close == '}')
            {
                return '{';
            }

            if (close == ')')
            {
                return '(';
            }

            return '[';
        }

        private static char CloseFor(char open)
        {
            if (open == '{')
            {
                return '}';
            }

            if (open == '(')
            {
                return ')';
            }

            return ']';
        }

        private static bool IsFirstNonWhitespaceOnLine(string text, int index)
        {
            for (int i = index - 1; i >= 0; i--)
            {
                char c = text[i];
                if (c == '\r' || c == '\n')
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

        private static int ScanBlockComment(string text, int i, out bool closed)
        {
            int length = text.Length;
            while (i + 1 < length)
            {
                if (text[i] == '*' && text[i + 1] == '/')
                {
                    closed = true;
                    return i + 2;
                }

                i++;
            }

            closed = false;
            return length;
        }

        private static int ScanRegularString(string text, int i, out bool closed)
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
                        closed = false;
                        return length;
                    }

                    char next = text[i + 1];
                    if (next == '\r' || next == '\n')
                    {
                        closed = false;
                        return i + 1;
                    }

                    i += 2;
                    continue;
                }

                if (c == '"')
                {
                    closed = true;
                    return i + 1;
                }

                if (c == '\r' || c == '\n')
                {
                    closed = false;
                    return i;
                }

                i++;
            }

            closed = false;
            return length;
        }

        private static int ScanCharLiteral(string text, int i, out bool closed)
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
                        closed = false;
                        return length;
                    }

                    char next = text[i + 1];
                    if (next == '\r' || next == '\n')
                    {
                        closed = false;
                        return i + 1;
                    }

                    i += 2;
                    continue;
                }

                if (c == '\'')
                {
                    closed = true;
                    return i + 1;
                }

                if (c == '\r' || c == '\n')
                {
                    closed = false;
                    return i;
                }

                i++;
            }

            closed = false;
            return length;
        }

        private static int ScanVerbatimString(string text, int i, out bool closed)
        {
            int length = text.Length;
            while (i < length)
            {
                if (text[i] == '"')
                {
                    if (i + 1 < length && text[i + 1] == '"')
                    {
                        i += 2;
                        continue;
                    }

                    closed = true;
                    return i + 1;
                }

                i++;
            }

            closed = false;
            return length;
        }

        private static int ScanRawString(string text, int start, int quoteCount, out bool closed)
        {
            int length = text.Length;
            int i = start + quoteCount;
            while (i < length)
            {
                if (text[i] == '"')
                {
                    int run = CountRun(text, i, '"');
                    if (run >= quoteCount)
                    {
                        closed = true;
                        return i + quoteCount;
                    }

                    i += run;
                    continue;
                }

                i++;
            }

            closed = false;
            return length;
        }

        private static int ScanInterpolatedRegularString(string text, int i, out bool closed)
        {
            int length = text.Length;
            while (i < length)
            {
                char c = text[i];
                if (c == '\\')
                {
                    if (i + 1 >= length)
                    {
                        closed = false;
                        return length;
                    }

                    char next = text[i + 1];
                    if (next == '\r' || next == '\n')
                    {
                        closed = false;
                        return i + 1;
                    }

                    i += 2;
                    continue;
                }

                if (c == '"')
                {
                    closed = true;
                    return i + 1;
                }

                if (c == '\r' || c == '\n')
                {
                    closed = false;
                    return i;
                }

                if (c == '{')
                {
                    if (i + 1 < length && text[i + 1] == '{')
                    {
                        i += 2;
                        continue;
                    }

                    bool holeClosed;
                    i = ScanInterpolationHole(text, i + 1, out holeClosed);
                    if (!holeClosed)
                    {
                        closed = false;
                        return i;
                    }

                    continue;
                }

                if (c == '}' && i + 1 < length && text[i + 1] == '}')
                {
                    i += 2;
                    continue;
                }

                i++;
            }

            closed = false;
            return length;
        }

        private static int ScanInterpolatedVerbatimString(string text, int i, out bool closed)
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

                    closed = true;
                    return i + 1;
                }

                if (c == '{')
                {
                    if (i + 1 < length && text[i + 1] == '{')
                    {
                        i += 2;
                        continue;
                    }

                    bool holeClosed;
                    i = ScanInterpolationHole(text, i + 1, out holeClosed);
                    if (!holeClosed)
                    {
                        closed = false;
                        return i;
                    }

                    continue;
                }

                if (c == '}' && i + 1 < length && text[i + 1] == '}')
                {
                    i += 2;
                    continue;
                }

                i++;
            }

            closed = false;
            return length;
        }

        /// <summary>
        /// Scans an interpolation hole starting just after its opening brace. Nested braces,
        /// parens/brackets, strings, chars, comments and format specifiers are accounted for;
        /// the hole ends at the matching "}". Unterminated constructs propagate closed=false.
        /// </summary>
        private static int ScanInterpolationHole(string text, int i, out bool closed)
        {
            int length = text.Length;
            int braceDepth = 1;
            int parens = 0;
            int brackets = 0;

            while (i < length)
            {
                char c = text[i];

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
                    bool commentClosed;
                    int commentEnd = ScanBlockComment(text, i + 2, out commentClosed);
                    if (!commentClosed)
                    {
                        closed = false;
                        return length;
                    }

                    i = commentEnd;
                    continue;
                }

                if (c == '\'')
                {
                    bool charClosed;
                    int charEnd = ScanCharLiteral(text, i, out charClosed);
                    if (!charClosed)
                    {
                        closed = false;
                        return charEnd;
                    }

                    i = charEnd;
                    continue;
                }

                if (c == '"' || c == '@' || c == '$')
                {
                    int stringEnd;
                    string stringError;
                    if (TryScanString(text, i, out stringEnd, out stringError))
                    {
                        if (stringError != null)
                        {
                            closed = false;
                            return stringEnd;
                        }

                        i = stringEnd;
                        continue;
                    }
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
                        closed = true;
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
                        i++;
                    }

                    if (i < length)
                    {
                        closed = true;
                        return i + 1;
                    }

                    break;
                }

                i++;
            }

            closed = false;
            return length;
        }

        /// <summary>
        /// Detects a string literal starting at <paramref name="i"/> and scans it. Returns
        /// false when the position does not start a literal. On an unterminated literal the
        /// returned end is the newline that terminated a regular literal or the end of the
        /// text, and <paramref name="error"/> carries the message.
        /// </summary>
        private static bool TryScanString(string text, int i, out int end, out string error)
        {
            end = i;
            error = null;
            int length = text.Length;
            char c = text[i];

            if (c == '"')
            {
                int quotes = CountRun(text, i, '"');
                if (quotes >= 3)
                {
                    bool rawClosed;
                    end = ScanRawString(text, i, quotes, out rawClosed);
                    if (!rawClosed)
                    {
                        error = L.T("原始字符串未闭合", "Unclosed raw string");
                    }

                    return true;
                }

                bool normalClosed;
                end = ScanRegularString(text, i, out normalClosed);
                if (!normalClosed)
                {
                    error = L.T("字符串未闭合", "Unclosed string");
                }

                return true;
            }

            if (c == '@')
            {
                if (i + 1 < length && text[i + 1] == '"')
                {
                    bool verbatimClosed;
                    end = ScanVerbatimString(text, i + 2, out verbatimClosed);
                    if (!verbatimClosed)
                    {
                        error = L.T("逐字字符串未闭合", "Unclosed verbatim string");
                    }

                    return true;
                }

                if (i + 2 < length && text[i + 1] == '$' && text[i + 2] == '"')
                {
                    bool interpolatedClosed;
                    end = ScanInterpolatedVerbatimString(text, i + 3, out interpolatedClosed);
                    if (!interpolatedClosed)
                    {
                        error = L.T("插值字符串未闭合", "Unclosed interpolated string");
                    }

                    return true;
                }

                return false;
            }

            if (c == '$')
            {
                int dollars = CountRun(text, i, '$');
                int afterDollars = i + dollars;
                if (dollars == 1 && afterDollars + 1 < length &&
                    text[afterDollars] == '@' && text[afterDollars + 1] == '"')
                {
                    bool interpolatedClosed;
                    end = ScanInterpolatedVerbatimString(text, afterDollars + 2, out interpolatedClosed);
                    if (!interpolatedClosed)
                    {
                        error = L.T("插值字符串未闭合", "Unclosed interpolated string");
                    }

                    return true;
                }

                if (afterDollars < length && text[afterDollars] == '"')
                {
                    int quotes = CountRun(text, afterDollars, '"');
                    if (quotes >= 3)
                    {
                        bool rawClosed;
                        end = ScanRawString(text, afterDollars, quotes, out rawClosed);
                        if (!rawClosed)
                        {
                            error = L.T("原始字符串未闭合", "Unclosed raw string");
                        }

                        return true;
                    }

                    if (dollars == 1)
                    {
                        bool interpolatedClosed;
                        end = ScanInterpolatedRegularString(text, afterDollars + 1, out interpolatedClosed);
                        if (!interpolatedClosed)
                        {
                            error = L.T("插值字符串未闭合", "Unclosed interpolated string");
                        }

                        return true;
                    }
                }

                return false;
            }

            return false;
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

        /// <summary>
        /// Maps character indices to 1-based line/column positions, treating "\r\n", "\n"
        /// and "\r" as line breaks.
        /// </summary>
        private sealed class LineMap
        {
            private readonly List<int> _starts;

            public LineMap(string text)
            {
                _starts = new List<int>();
                _starts.Add(0);
                int i = 0;
                int length = text.Length;
                while (i < length)
                {
                    char c = text[i];
                    if (c == '\r')
                    {
                        if (i + 1 < length && text[i + 1] == '\n')
                        {
                            i++;
                        }

                        i++;
                        _starts.Add(i);
                        continue;
                    }

                    if (c == '\n')
                    {
                        i++;
                        _starts.Add(i);
                        continue;
                    }

                    i++;
                }
            }

            public void GetPosition(int index, out int line, out int column)
            {
                if (index < 0)
                {
                    index = 0;
                }

                int low = 0;
                int high = _starts.Count - 1;
                while (low < high)
                {
                    int middle = low + (high - low + 1) / 2;
                    if (_starts[middle] <= index)
                    {
                        low = middle;
                    }
                    else
                    {
                        high = middle - 1;
                    }
                }

                line = low + 1;
                column = index - _starts[low] + 1;
            }
        }
    }
}
