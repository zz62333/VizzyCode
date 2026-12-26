namespace Assets.Scripts.Vizzy.CodeUi
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Lightweight C# bracket matcher for the editor's matching-bracket highlight. It
    /// skips comments, regular/verbatim/interpolated strings and character literals so a
    /// bracket inside a string like "(" does not break nesting. It is intentionally not a
    /// full parser (raw strings and interpolation holes are treated as string content).
    /// </summary>
    internal static class CodeBracketMatcher
    {
        private struct OpenBracket
        {
            public char Character;
            public int Index;

            public OpenBracket(char character, int index)
            {
                Character = character;
                Index = index;
            }
        }

        /// <summary>
        /// Finds the matching pair for the bracket immediately before or at the caret.
        /// </summary>
        public static bool TryFindMatchingPair(
            string text,
            int caret,
            out int openIndex,
            out int closeIndex)
        {
            openIndex = -1;
            closeIndex = -1;
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            caret = Math.Max(0, Math.Min(caret, text.Length));
            int candidate = -1;
            if (caret > 0 && IsBracket(text[caret - 1]))
            {
                candidate = caret - 1;
            }
            else if (caret < text.Length && IsBracket(text[caret]))
            {
                candidate = caret;
            }

            if (candidate < 0)
            {
                return false;
            }

            Stack<OpenBracket> stack = new Stack<OpenBracket>();
            int length = text.Length;
            int i = 0;
            while (i < length)
            {
                char c = text[i];

                if (c == '/' && i + 1 < length && text[i + 1] == '/')
                {
                    i += 2;
                    while (i < length && text[i] != '\n')
                    {
                        i++;
                    }

                    continue;
                }

                if (c == '/' && i + 1 < length && text[i + 1] == '*')
                {
                    i += 2;
                    while (i + 1 < length && !(text[i] == '*' && text[i + 1] == '/'))
                    {
                        i++;
                    }

                    i = i + 1 < length ? i + 2 : length;
                    continue;
                }

                if (c == '@' && i + 1 < length && text[i + 1] == '"')
                {
                    i = SkipVerbatimString(text, i + 2);
                    continue;
                }

                if (c == '$' && i + 2 < length && text[i + 1] == '@' && text[i + 2] == '"')
                {
                    i = SkipVerbatimString(text, i + 3);
                    continue;
                }

                if (c == '@' && i + 2 < length && text[i + 1] == '$' && text[i + 2] == '"')
                {
                    i = SkipVerbatimString(text, i + 3);
                    continue;
                }

                if (c == '$' && i + 1 < length && text[i + 1] == '"')
                {
                    i = SkipRegularString(text, i + 2);
                    continue;
                }

                if (c == '"')
                {
                    i = SkipRegularString(text, i + 1);
                    continue;
                }

                if (c == '\'')
                {
                    i = SkipCharLiteral(text, i + 1);
                    continue;
                }

                if (IsOpen(c))
                {
                    stack.Push(new OpenBracket(c, i));
                    i++;
                    continue;
                }

                if (IsClose(c))
                {
                    if (stack.Count > 0 && Matches(stack.Peek().Character, c))
                    {
                        OpenBracket open = stack.Pop();
                        if (open.Index == candidate || i == candidate)
                        {
                            openIndex = open.Index;
                            closeIndex = i;
                            return true;
                        }
                    }
                    else if (i == candidate)
                    {
                        // A closing bracket with no compatible opener on the stack.
                        return false;
                    }

                    i++;
                    continue;
                }

                i++;
            }

            return false;
        }

        private static int SkipRegularString(string text, int i)
        {
            int length = text.Length;
            while (i < length)
            {
                char c = text[i];
                if (c == '\\')
                {
                    i += 2;
                    continue;
                }

                if (c == '"')
                {
                    return i + 1;
                }

                if (c == '\n' || c == '\r')
                {
                    // Incomplete regular string: stop at the line break so the rest of the
                    // file is still scanned as code.
                    return i;
                }

                i++;
            }

            return length;
        }

        private static int SkipVerbatimString(string text, int i)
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

                    return i + 1;
                }

                i++;
            }

            return length;
        }

        private static int SkipCharLiteral(string text, int i)
        {
            int length = text.Length;
            while (i < length)
            {
                char c = text[i];
                if (c == '\\')
                {
                    i += 2;
                    continue;
                }

                if (c == '\'')
                {
                    return i + 1;
                }

                if (c == '\n' || c == '\r')
                {
                    return i;
                }

                i++;
            }

            return length;
        }

        private static bool IsBracket(char c)
        {
            return c == '(' || c == ')' || c == '[' || c == ']' || c == '{' || c == '}';
        }

        private static bool IsOpen(char c)
        {
            return c == '(' || c == '[' || c == '{';
        }

        private static bool IsClose(char c)
        {
            return c == ')' || c == ']' || c == '}';
        }

        private static bool Matches(char open, char close)
        {
            return (open == '(' && close == ')') ||
                   (open == '[' && close == ']') ||
                   (open == '{' && close == '}');
        }
    }
}
