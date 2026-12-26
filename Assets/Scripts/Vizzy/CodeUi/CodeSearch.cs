namespace Assets.Scripts.Vizzy.CodeUi
{
    using System;
    using System.Collections.Generic;
    using System.Text;

    /// <summary>
    /// A plain-text match inside the editor document. Start is a character index and
    /// Length is measured in UTF-16 code units, matching string indices.
    /// </summary>
    internal struct TextMatch
    {
        public int Start;
        public int Length;

        public int End
        {
            get { return Start + Length; }
        }

        public TextMatch(int start, int length)
        {
            Start = start;
            Length = length;
        }
    }

    /// <summary>
    /// Pure current-file find/replace helpers used by the editor's find bar. Kept free of
    /// Unity/TMP dependencies so they can be covered by the offline tests.
    /// </summary>
    internal static class CodeSearch
    {
        public const int DefaultMaxMatches = 5000;

        public static List<TextMatch> FindAll(
            string text,
            string query,
            bool matchCase,
            bool wholeWord,
            int maxMatches = DefaultMaxMatches)
        {
            List<TextMatch> matches = new List<TextMatch>();
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(query) || maxMatches <= 0)
            {
                return matches;
            }

            StringComparison comparison = matchCase
                ? StringComparison.Ordinal
                : StringComparison.OrdinalIgnoreCase;
            int searchFrom = 0;
            int lastPossible = text.Length - query.Length;
            while (searchFrom <= lastPossible)
            {
                int start = text.IndexOf(query, searchFrom, comparison);
                if (start < 0)
                {
                    break;
                }

                int end = start + query.Length;
                if (wholeWord && !IsWholeWord(text, query, start, end))
                {
                    searchFrom = start + 1;
                    continue;
                }

                matches.Add(new TextMatch(start, query.Length));
                if (matches.Count >= maxMatches)
                {
                    break;
                }

                searchFrom = end;
            }

            return matches;
        }

        /// <summary>
        /// Replaces every match in one pass. Returns the new text and the number of
        /// replacements through <paramref name="replacements"/>.
        /// </summary>
        public static string ReplaceAll(
            string text,
            string query,
            string replacement,
            bool matchCase,
            bool wholeWord,
            out int replacements)
        {
            replacements = 0;
            text = text ?? string.Empty;
            if (string.IsNullOrEmpty(query))
            {
                return text;
            }

            List<TextMatch> matches = FindAll(
                text,
                query,
                matchCase,
                wholeWord,
                int.MaxValue);
            if (matches.Count == 0)
            {
                return text;
            }

            replacements = matches.Count;
            replacement = replacement ?? string.Empty;
            StringBuilder builder = new StringBuilder(text.Length);
            int last = 0;
            for (int i = 0; i < matches.Count; i++)
            {
                TextMatch match = matches[i];
                if (match.Start < last)
                {
                    continue;
                }

                builder.Append(text, last, match.Start - last);
                builder.Append(replacement);
                last = match.End;
            }

            builder.Append(text, last, text.Length - last);
            return builder.ToString();
        }

        /// <summary>
        /// Index of the first match starting at or after <paramref name="fromPosition"/>,
        /// wrapping to the first match when none follows.
        /// </summary>
        public static int FindNextIndex(IList<TextMatch> matches, int fromPosition)
        {
            if (matches == null || matches.Count == 0)
            {
                return -1;
            }

            for (int i = 0; i < matches.Count; i++)
            {
                if (matches[i].Start >= fromPosition)
                {
                    return i;
                }
            }

            return 0;
        }

        /// <summary>
        /// Index of the last match starting before <paramref name="fromPosition"/>,
        /// wrapping to the last match when none precedes it.
        /// </summary>
        public static int FindPreviousIndex(IList<TextMatch> matches, int fromPosition)
        {
            if (matches == null || matches.Count == 0)
            {
                return -1;
            }

            for (int i = matches.Count - 1; i >= 0; i--)
            {
                if (matches[i].Start < fromPosition)
                {
                    return i;
                }
            }

            return matches.Count - 1;
        }

        private static bool IsWholeWord(string text, string query, int start, int end)
        {
            char first = query[0];
            char last = query[query.Length - 1];
            if (IsWordChar(first) && start > 0 && IsWordChar(text[start - 1]))
            {
                return false;
            }

            if (IsWordChar(last) && end < text.Length && IsWordChar(text[end]))
            {
                return false;
            }

            return true;
        }

        private static bool IsWordChar(char c)
        {
            return char.IsLetterOrDigit(c) || c == '_';
        }
    }
}
