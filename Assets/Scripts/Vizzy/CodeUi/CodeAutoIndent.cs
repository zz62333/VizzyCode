namespace Assets.Scripts.Vizzy.CodeUi
{
    using System;
    using System.Text;

    /// <summary>
    /// Pure text calculations for the code editor's automatic indentation. Kept free of
    /// UnityEngine references so the behavior can be tested outside the game.
    /// </summary>
    internal static class CodeAutoIndent
    {
        public const int IndentSize = 4;

        public struct EnterResult
        {
            public string Insertion;
            public int ReplaceStart;
            public int ReplaceEnd;
            public int Caret;
            public bool OpensBlock;
            public bool SplitClosing;
            public bool Allman;
            public bool CommentContinuation;
        }

        public struct ClosingResult
        {
            public int ReplaceStart;
            public int ReplaceEnd;
            public string Replacement;
            public int Caret;
        }

        public struct CommentToggleResult
        {
            public int ReplaceStart;
            public int ReplaceEnd;
            public string Replacement;
            public int SelectionAnchor;
            public int SelectionFocus;
            public bool Commented;
        }

        public struct BlockIndentResult
        {
            public int ReplaceStart;
            public int ReplaceEnd;
            public string Replacement;
            public int SelectionAnchor;
            public int SelectionFocus;
        }

        public struct DuplicateLineResult
        {
            public int ReplaceStart;
            public int ReplaceEnd;
            public string Insertion;
            public int Caret;
        }

        /// <summary>
        /// True when the caret is collapsed inside the leading whitespace of its line, so
        /// Tab may add an indentation level. Tab at the end of a token is not an indent.
        /// </summary>
        public static bool CanIndentAt(string text, int caret)
        {
            text = text ?? string.Empty;
            caret = Clamp(caret, 0, text.Length);
            int lineStart = LineStart(text, caret);
            for (int i = lineStart; i < caret; i++)
            {
                if (text[i] != ' ' && text[i] != '\t')
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Computes the edit for Enter: newline plus the current line's indentation, one
        /// extra level after "{", "(" or "[", and a split block when the caret is just
        /// before the matching auto-paired closer on the same line.
        /// </summary>
        public static EnterResult ComputeEnter(string text, int start, int end)
        {
            text = text ?? string.Empty;
            start = Clamp(start, 0, text.Length);
            end = Clamp(end, 0, text.Length);
            if (end < start)
            {
                int swap = start;
                start = end;
                end = swap;
            }

            int lineStart = LineStart(text, start);
            string linePrefix = text.Substring(lineStart, start - lineStart);
            string baseIndent = LeadingIndent(linePrefix);
            int rawLeading = RawLeadingWhitespace(linePrefix);
            string lineContent = linePrefix.Substring(rawLeading);

            // "//" and "///" comments continue on the next line (unless the comment line
            // has no content, in which case Enter simply leaves the comment).
            if (lineContent.StartsWith("//", StringComparison.Ordinal))
            {
                string marker = lineContent.StartsWith("///", StringComparison.Ordinal)
                    ? "///"
                    : "//";
                bool hasContent = lineContent.Substring(marker.Length).Trim().Length > 0;
                string commentIndent = hasContent ? marker + " " : string.Empty;
                string commentInsertion = "\n" + baseIndent + commentIndent;
                return new EnterResult
                {
                    Insertion = commentInsertion,
                    ReplaceStart = start,
                    ReplaceEnd = end,
                    Caret = start + commentInsertion.Length,
                    CommentContinuation = true
                };
            }

            string trimmed = linePrefix.TrimEnd();
            char opener = trimmed.Length > 0 ? trimmed[trimmed.Length - 1] : '\0';
            char closer = MatchingCloser(opener);
            bool opensBlock = closer != '\0';
            string innerIndent = opensBlock ? baseIndent + "    " : baseIndent;

            int nextNonWhitespace = start;
            while (nextNonWhitespace < text.Length &&
                   (text[nextNonWhitespace] == ' ' || text[nextNonWhitespace] == '\t'))
            {
                nextNonWhitespace++;
            }

            // Allman braces: if the line has code followed by "{" (including an empty
            // auto-paired "{}"), Enter moves "{" to its own line. "(" and "[" deliberately
            // stay at the end of the previous line, which is normal C# formatting.
            if (opener == '{' && start == end)
            {
                int openIndex = start - 1;
                while (openIndex >= lineStart &&
                       (text[openIndex] == ' ' || text[openIndex] == '\t'))
                {
                    openIndex--;
                }

                if (openIndex >= lineStart && text[openIndex] == '{')
                {
                    string prefixBeforeOpen = text.Substring(lineStart, openIndex - lineStart);
                    int rawLeadBeforeOpen = RawLeadingWhitespace(prefixBeforeOpen);
                    string contentBeforeOpen = prefixBeforeOpen
                        .Substring(rawLeadBeforeOpen)
                        .TrimEnd();
                    if (contentBeforeOpen.Length > 0)
                    {
                        string prefixTrimmed = baseIndent + contentBeforeOpen;
                        string allmanInnerIndent = baseIndent + "    ";
                        int allmanCaret = lineStart + prefixTrimmed.Length +
                                          baseIndent.Length + allmanInnerIndent.Length + 3;

                        if (nextNonWhitespace < text.Length &&
                            text[nextNonWhitespace] == '}')
                        {
                            string allmanInsertion = prefixTrimmed + "\n" +
                                                     baseIndent + "{\n" +
                                                     allmanInnerIndent + "\n" +
                                                     baseIndent + "}";
                            return new EnterResult
                            {
                                Insertion = allmanInsertion,
                                ReplaceStart = lineStart,
                                ReplaceEnd = nextNonWhitespace + 1,
                                Caret = allmanCaret,
                                OpensBlock = true,
                                SplitClosing = true,
                                Allman = true
                            };
                        }

                        if (nextNonWhitespace >= text.Length ||
                            text[nextNonWhitespace] == '\n')
                        {
                            string allmanInsertion = prefixTrimmed + "\n" +
                                                     baseIndent + "{\n" +
                                                     allmanInnerIndent;
                            return new EnterResult
                            {
                                Insertion = allmanInsertion,
                                ReplaceStart = lineStart,
                                ReplaceEnd = nextNonWhitespace,
                                Caret = allmanCaret,
                                OpensBlock = true,
                                Allman = true
                            };
                        }
                    }
                }
            }

            bool splitClosing = opensBlock && start == end &&
                                nextNonWhitespace < text.Length &&
                                text[nextNonWhitespace] == closer;

            EnterResult result = new EnterResult
            {
                ReplaceStart = start,
                OpensBlock = opensBlock,
                SplitClosing = splitClosing
            };

            if (splitClosing)
            {
                result.Insertion = "\n" + innerIndent + "\n" + baseIndent;
                result.ReplaceEnd = nextNonWhitespace;
                result.Caret = start + 1 + innerIndent.Length;
            }
            else
            {
                result.Insertion = "\n" + innerIndent;
                result.ReplaceEnd = end;
                result.Caret = start + result.Insertion.Length;
            }

            return result;
        }

        /// <summary>
        /// True when Backspace should remove an empty auto-paired pair such as "()",
        /// "[]", "{}", "\"\"" or "''" with the caret between the two characters.
        /// </summary>
        public static bool TryGetEmptyPairDelete(
            string text,
            int caret,
            out int start,
            out int end)
        {
            start = 0;
            end = 0;
            text = text ?? string.Empty;
            caret = Clamp(caret, 0, text.Length);
            if (caret <= 0 || caret >= text.Length)
            {
                return false;
            }

            char open = text[caret - 1];
            char close = text[caret];
            bool pair = (open == '(' && close == ')') ||
                        (open == '[' && close == ']') ||
                        (open == '{' && close == '}') ||
                        (open == '"' && close == '"') ||
                        (open == '\'' && close == '\'');
            if (!pair)
            {
                return false;
            }

            start = caret - 1;
            end = caret + 1;
            return true;
        }

        /// <summary>
        /// Toggles "// " comments on the current line or on every line touched by the
        /// selection. Lines that already start with "//" are left alone when commenting a
        /// mixed selection, and all commented lines are uncommented in one step.
        /// </summary>
        public static CommentToggleResult ToggleLineComment(
            string text,
            int anchor,
            int focus)
        {
            text = text ?? string.Empty;
            anchor = Clamp(anchor, 0, text.Length);
            focus = Clamp(focus, 0, text.Length);
            int start = Math.Min(anchor, focus);
            int end = Math.Max(anchor, focus);
            bool collapsed = start == end;

            int firstLineStart = LineStart(text, start);
            int lastIndex = collapsed ? start : (end > 0 ? end - 1 : 0);
            int lastLineStart = LineStart(text, lastIndex);
            int lastLineEnd = LineEnd(text, lastLineStart);

            string segment = text.Substring(firstLineStart, lastLineEnd - firstLineStart);
            string[] lines = segment.Split('\n');

            bool anyContent = false;
            bool allCommented = true;
            for (int i = 0; i < lines.Length; i++)
            {
                int rawLead = RawLeadingWhitespace(lines[i]);
                string content = lines[i].Substring(rawLead);
                if (content.Trim().Length == 0)
                {
                    continue;
                }

                anyContent = true;
                if (!content.StartsWith("//", StringComparison.Ordinal))
                {
                    allCommented = false;
                    break;
                }
            }

            bool shouldUncomment = anyContent && allCommented;
            int firstLengthBefore = lines.Length > 0 ? lines[0].Length : 0;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                int rawLead = RawLeadingWhitespace(line);
                string indent = line.Substring(0, rawLead);
                string content = line.Substring(rawLead);

                if (shouldUncomment)
                {
                    if (content.StartsWith("///", StringComparison.Ordinal))
                    {
                        int remove = content.Length > 3 && content[3] == ' ' ? 4 : 3;
                        lines[i] = indent + content.Substring(remove);
                    }
                    else if (content.StartsWith("//", StringComparison.Ordinal))
                    {
                        int remove = content.Length > 2 && content[2] == ' ' ? 3 : 2;
                        lines[i] = indent + content.Substring(remove);
                    }
                }
                else if (!content.StartsWith("//", StringComparison.Ordinal))
                {
                    if (content.Length > 0)
                    {
                        lines[i] = indent + "// " + content;
                    }
                    else if (collapsed && lines.Length == 1)
                    {
                        lines[i] = indent + "// ";
                    }
                }
            }

            string replacement = string.Join("\n", lines);
            CommentToggleResult result = new CommentToggleResult
            {
                ReplaceStart = firstLineStart,
                ReplaceEnd = lastLineEnd,
                Replacement = replacement,
                Commented = !shouldUncomment
            };
            if (collapsed)
            {
                int firstLengthAfter = lines.Length > 0 ? lines[0].Length : 0;
                int newLocal = (start - firstLineStart) + (firstLengthAfter - firstLengthBefore);
                newLocal = Clamp(newLocal, 0, firstLengthAfter);
                result.SelectionAnchor = firstLineStart + newLocal;
                result.SelectionFocus = result.SelectionAnchor;
            }
            else
            {
                result.SelectionAnchor = firstLineStart;
                result.SelectionFocus = firstLineStart + replacement.Length;
            }

            return result;
        }

        /// <summary>
        /// Indents every line touched by the selection by one 4-space level, or removes one
        /// level (up to four spaces or one tab) when outdenting. Empty/whitespace-only lines
        /// are left untouched when indenting so block operations do not create trailing
        /// whitespace. A collapsed selection operates on its current line.
        /// </summary>
        public static BlockIndentResult IndentLines(
            string text,
            int anchor,
            int focus,
            bool outdent)
        {
            text = text ?? string.Empty;
            anchor = Clamp(anchor, 0, text.Length);
            focus = Clamp(focus, 0, text.Length);
            int start = Math.Min(anchor, focus);
            int end = Math.Max(anchor, focus);
            bool collapsed = start == end;

            int firstLineStart = LineStart(text, start);
            int lastIndex = collapsed ? start : (end > 0 ? end - 1 : 0);
            int lastLineStart = LineStart(text, lastIndex);
            int lastLineEnd = LineEnd(text, lastLineStart);

            string segment = text.Substring(firstLineStart, lastLineEnd - firstLineStart);
            string[] lines = segment.Split('\n');
            int firstLengthBefore = lines.Length > 0 ? lines[0].Length : 0;

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (!outdent)
                {
                    if (line.Trim().Length > 0)
                    {
                        lines[i] = "    " + line;
                    }

                    continue;
                }

                int remove = 0;
                while (remove < IndentSize && remove < line.Length && line[remove] == ' ')
                {
                    remove++;
                }

                if (remove == 0 && line.Length > 0 && line[0] == '\t')
                {
                    remove = 1;
                }

                lines[i] = line.Substring(remove);
            }

            string replacement = string.Join("\n", lines);
            int firstLengthAfter = lines.Length > 0 ? lines[0].Length : 0;
            BlockIndentResult result = new BlockIndentResult
            {
                ReplaceStart = firstLineStart,
                ReplaceEnd = lastLineEnd,
                Replacement = replacement
            };

            if (collapsed)
            {
                int newLocal = (start - firstLineStart) +
                               (firstLengthAfter - firstLengthBefore);
                newLocal = Clamp(newLocal, 0, firstLengthAfter);
                result.SelectionAnchor = firstLineStart + newLocal;
                result.SelectionFocus = result.SelectionAnchor;
            }
            else
            {
                result.SelectionAnchor = firstLineStart;
                result.SelectionFocus = firstLineStart + replacement.Length;
            }

            return result;
        }

        /// <summary>
        /// Computes Ctrl+D for a collapsed caret: duplicates the current line directly below
        /// it and keeps the caret at the same column in the duplicate.
        /// </summary>
        public static DuplicateLineResult DuplicateLine(string text, int caret)
        {
            text = text ?? string.Empty;
            caret = Clamp(caret, 0, text.Length);
            int lineStart = LineStart(text, caret);
            int lineEnd = LineEnd(text, lineStart);
            string lineText = text.Substring(lineStart, lineEnd - lineStart);
            int column = caret - lineStart;

            DuplicateLineResult result = new DuplicateLineResult();
            if (lineEnd < text.Length)
            {
                // There is a newline after this line: insert the duplicate after it.
                result.ReplaceStart = lineEnd + 1;
                result.ReplaceEnd = lineEnd + 1;
                result.Insertion = lineText + "\n";
                result.Caret = result.ReplaceStart + column;
                return result;
            }

            // Last line without a trailing newline: add a newline before the duplicate.
            result.ReplaceStart = text.Length;
            result.ReplaceEnd = text.Length;
            result.Insertion = (text.Length > 0 ? "\n" : string.Empty) + lineText;
            result.Caret = text.Length + (text.Length > 0 ? 1 : 0) + column;
            return result;
        }

        /// <summary>
        /// Computes the edit for typing "}", ")" or "]" on a whitespace-only line: remove
        /// one indentation level and reuse an existing matching closer (the auto-paired
        /// one or the one on a following line) instead of creating a duplicate.
        /// </summary>
        public static bool TryComputeClosingChar(
            string text,
            int caret,
            char closeChar,
            out ClosingResult result)
        {
            result = new ClosingResult();
            if (closeChar != '}' && closeChar != ')' && closeChar != ']')
            {
                return false;
            }

            text = text ?? string.Empty;
            caret = Clamp(caret, 0, text.Length);
            int lineStart = LineStart(text, caret);
            if (caret <= lineStart)
            {
                return false;
            }

            for (int i = lineStart; i < caret; i++)
            {
                if (text[i] != ' ' && text[i] != '\t')
                {
                    return false;
                }
            }

            string currentIndent = LeadingIndent(text.Substring(lineStart, caret - lineStart));
            string dedented = currentIndent.Length >= IndentSize
                ? currentIndent.Substring(0, currentIndent.Length - IndentSize)
                : string.Empty;

            int nextNonWhitespace = caret;
            while (nextNonWhitespace < text.Length &&
                   (text[nextNonWhitespace] == ' ' ||
                    text[nextNonWhitespace] == '\t' ||
                    text[nextNonWhitespace] == '\n'))
            {
                nextNonWhitespace++;
            }

            if (nextNonWhitespace < text.Length && text[nextNonWhitespace] == closeChar)
            {
                result.ReplaceStart = lineStart;
                result.ReplaceEnd = nextNonWhitespace + 1;
                result.Replacement = dedented + closeChar;
                result.Caret = lineStart + dedented.Length + 1;
                return true;
            }

            int removeStart = caret;
            int removed = 0;
            while (removeStart > lineStart && removed < IndentSize && text[removeStart - 1] == ' ')
            {
                removeStart--;
                removed++;
            }

            result.ReplaceStart = removeStart;
            result.ReplaceEnd = caret;
            result.Replacement = closeChar.ToString();
            result.Caret = removeStart + 1;
            return true;
        }

        private static char MatchingCloser(char opener)
        {
            switch (opener)
            {
                case '{':
                    return '}';
                case '(':
                    return ')';
                case '[':
                    return ']';
                default:
                    return '\0';
            }
        }

        private static int RawLeadingWhitespace(string line)
        {
            int count = 0;
            while (count < line.Length &&
                   (line[count] == ' ' || line[count] == '\t'))
            {
                count++;
            }

            return count;
        }

        private static int LineStart(string text, int index)
        {
            if (index <= 0)
            {
                return 0;
            }

            index = Clamp(index, 0, text.Length);
            if (index == 0)
            {
                return 0;
            }

            int newline = text.LastIndexOf('\n', index - 1);
            return newline < 0 ? 0 : newline + 1;
        }

        private static int LineEnd(string text, int lineStart)
        {
            int newline = text.IndexOf('\n', Clamp(lineStart, 0, text.Length));
            return newline < 0 ? text.Length : newline;
        }

        private static string LeadingIndent(string linePrefix)
        {
            if (string.IsNullOrEmpty(linePrefix))
            {
                return string.Empty;
            }

            int count = 0;
            while (count < linePrefix.Length)
            {
                char c = linePrefix[count];
                if (c != ' ' && c != '\t')
                {
                    break;
                }

                count++;
            }

            if (count == 0)
            {
                return string.Empty;
            }

            StringBuilder builder = new StringBuilder(count);
            for (int i = 0; i < count; i++)
            {
                builder.Append(linePrefix[i] == '\t' ? "    " : " ");
            }

            return builder.ToString();
        }

        private static int Clamp(int value, int minimum, int maximum)
        {
            if (value < minimum)
            {
                return minimum;
            }

            if (value > maximum)
            {
                return maximum;
            }

            return value;
        }
    }
}
