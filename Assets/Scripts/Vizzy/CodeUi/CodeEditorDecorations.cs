namespace Assets.Scripts.Vizzy.CodeUi
{
    using System;
    using System.Collections.Generic;
    using System.Text;

    /// <summary>
    /// Adds TMP &lt;mark&gt; highlights for search matches and the matching bracket to one
    /// syntax-highlighted line. The syntax overlay contains &lt;color&gt; and &lt;noparse&gt;
    /// tags; this helper rebuilds the line so mark tags are always properly nested inside
    /// the existing color tags. Pure logic, covered by the offline tests.
    /// </summary>
    internal static class CodeEditorDecorations
    {
        internal const string SearchMatchOpen = "<mark=#FFD54F55>";
        internal const string CurrentMatchOpen = "<mark=#E53935D9>";
        internal const string BracketMatchOpen = "<mark=#4FC3F7AA>";
        internal const string MarkClose = "</mark>";

        private const string ColorOpenPrefix = "<color=";
        private const string ColorClose = "</color>";
        private const string NoParseOpen = "<noparse>";
        private const string NoParseClose = "</noparse>";

        /// <summary>
        /// Returns a syntax-highlighted line with marks added for matches/brackets. If no
        /// decoration intersects this line, the original string is returned unchanged.
        /// </summary>
        public static string DecorateLine(
            string highlightedLine,
            string plainLine,
            int lineStart,
            IList<TextMatch> matches,
            int currentMatchIndex,
            int bracketOpen,
            int bracketClose)
        {
            if (string.IsNullOrEmpty(plainLine))
            {
                return highlightedLine;
            }

            int lineEnd = lineStart + plainLine.Length;
            int[] marks = null;

            if (matches != null)
            {
                for (int i = 0; i < matches.Count; i++)
                {
                    TextMatch match = matches[i];
                    int start = Math.Max(match.Start, lineStart);
                    int end = Math.Min(match.End, lineEnd);
                    if (end <= start)
                    {
                        continue;
                    }

                    if (marks == null)
                    {
                        marks = new int[plainLine.Length];
                    }

                    int mark = i == currentMatchIndex ? 2 : 1;
                    for (int p = start - lineStart; p < end - lineStart; p++)
                    {
                        marks[p] = mark;
                    }
                }
            }

            if (TryMarkPosition(marks, plainLine, lineStart, bracketOpen))
            {
                if (marks == null)
                {
                    marks = new int[plainLine.Length];
                }

                marks[bracketOpen - lineStart] = 3;
            }

            if (TryMarkPosition(marks, plainLine, lineStart, bracketClose))
            {
                if (marks == null)
                {
                    marks = new int[plainLine.Length];
                }

                marks[bracketClose - lineStart] = 3;
            }

            if (marks == null)
            {
                return highlightedLine;
            }

            return Rebuild(highlightedLine, plainLine, marks);
        }

        private static bool TryMarkPosition(
            int[] marks,
            string plainLine,
            int lineStart,
            int position)
        {
            if (position < lineStart || position >= lineStart + plainLine.Length)
            {
                return false;
            }

            if (marks != null)
            {
                // A bracket mark overrides a search mark on the same character.
                marks[position - lineStart] = 3;
            }

            return true;
        }

        private static string Rebuild(string highlightedLine, string plainLine, int[] marks)
        {
            List<string> colors = ParseColors(highlightedLine);
            if (colors.Count != plainLine.Length)
            {
                // Never emit malformed rich text if the highlighter output changes shape.
                return highlightedLine;
            }

            StringBuilder builder = new StringBuilder(highlightedLine.Length + 64);
            string openColor = null;
            int openMark = 0;
            for (int i = 0; i < plainLine.Length; i++)
            {
                int targetMark = marks[i];
                string targetColor = colors[i];

                if (!string.Equals(targetColor, openColor, StringComparison.Ordinal))
                {
                    // Marks live inside color tags, so close the mark before switching
                    // colors and reopen it after opening the new color.
                    if (openMark > 0)
                    {
                        builder.Append(MarkClose);
                        openMark = 0;
                    }

                    if (openColor != null)
                    {
                        builder.Append(ColorClose);
                    }

                    openColor = targetColor;
                    if (openColor != null)
                    {
                        builder.Append(openColor);
                    }
                }

                if (targetMark != openMark)
                {
                    if (openMark > 0)
                    {
                        builder.Append(MarkClose);
                    }

                    if (targetMark > 0)
                    {
                        builder.Append(MarkOpen(targetMark));
                    }

                    openMark = targetMark;
                }

                char c = plainLine[i];
                if (c == '<')
                {
                    builder.Append("<noparse><</noparse>");
                }
                else
                {
                    builder.Append(c);
                }
            }

            if (openMark > 0)
            {
                builder.Append(MarkClose);
            }

            if (openColor != null)
            {
                builder.Append(ColorClose);
            }

            return builder.ToString();
        }

        private static string MarkOpen(int mark)
        {
            switch (mark)
            {
                case 2:
                    return CurrentMatchOpen;
                case 3:
                    return BracketMatchOpen;
                default:
                    return SearchMatchOpen;
            }
        }

        /// <summary>
        /// Recovers the color tag active for each plain character of a line emitted by
        /// CSharpHighlighter (color tags and &lt;noparse&gt; escaped '&lt;').
        /// </summary>
        private static List<string> ParseColors(string rich)
        {
            List<string> colors = new List<string>(rich.Length);
            string currentColor = null;
            int i = 0;
            while (i < rich.Length)
            {
                if (StartsWith(rich, i, ColorOpenPrefix))
                {
                    int end = rich.IndexOf('>', i);
                    if (end < 0)
                    {
                        colors.Add(currentColor);
                        i++;
                        continue;
                    }

                    currentColor = rich.Substring(i, end - i + 1);
                    i = end + 1;
                    continue;
                }

                if (StartsWith(rich, i, ColorClose))
                {
                    currentColor = null;
                    i += ColorClose.Length;
                    continue;
                }

                if (StartsWith(rich, i, NoParseOpen))
                {
                    int end = rich.IndexOf(NoParseClose, i, StringComparison.Ordinal);
                    if (end < 0)
                    {
                        colors.Add(currentColor);
                        i++;
                        continue;
                    }

                    int contentStart = i + NoParseOpen.Length;
                    for (int j = contentStart; j < end; j++)
                    {
                        colors.Add(currentColor);
                    }

                    i = end + NoParseClose.Length;
                    continue;
                }

                colors.Add(currentColor);
                i++;
            }

            return colors;
        }

        private static bool StartsWith(string value, int index, string prefix)
        {
            return index + prefix.Length <= value.Length &&
                   string.CompareOrdinal(value, index, prefix, 0, prefix.Length) == 0;
        }
    }
}
