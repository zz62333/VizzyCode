namespace Assets.Scripts.Vizzy.CodeUi
{
    using System;
    using System.Collections.Generic;
    using System.Text;

    /// <summary>
    /// Lightweight C# tokenizer that produces TextMeshPro rich text for the syntax
    /// layer. This is intentionally not a full Roslyn parser: it only needs to be fast
    /// enough to run on every keystroke and to color the constructs that matter while
    /// editing an expression.
    /// </summary>
    internal static class CSharpHighlighter
    {
        private static readonly HashSet<string> ControlKeywords = new HashSet<string>(StringComparer.Ordinal)
        {
            "if", "else", "for", "foreach", "while", "do", "switch", "case", "default",
            "break", "continue", "return", "goto", "try", "catch", "finally", "throw",
            "yield", "await", "lock", "fixed", "checked", "unchecked", "unsafe",
            "when"
        };

        private static readonly HashSet<string> Keywords = new HashSet<string>(StringComparer.Ordinal)
        {
            "abstract", "as", "base", "bool", "byte", "char", "class", "const", "decimal",
            "delegate", "double", "enum", "event", "explicit", "extern", "false", "float",
            "implicit", "in", "int", "interface", "internal", "is", "long", "namespace",
            "new", "null", "object", "operator", "out", "override", "params", "private",
            "protected", "public", "readonly", "ref", "sbyte", "sealed", "short", "sizeof",
            "stackalloc", "static", "string", "struct", "this", "true", "typeof", "uint",
            "ulong", "unchecked", "ushort", "using", "var", "virtual", "void", "volatile",
            "async", "partial", "record", "init", "required", "global", "dynamic", "nameof",
            "with", "get", "set", "add", "remove", "where", "select", "from", "let", "orderby",
            "ascending", "descending", "group", "by", "into", "join", "on", "equals"
        };

        private static readonly HashSet<string> PrimitiveTypes = new HashSet<string>(StringComparer.Ordinal)
        {
            "bool", "byte", "char", "decimal", "double", "float", "int", "long", "object",
            "sbyte", "short", "string", "uint", "ulong", "ushort", "void", "dynamic", "var"
        };

        private static readonly Dictionary<string, string> Colors = new Dictionary<string, string>
        {
            { "keyword", "#569CD6" },
            { "control", "#C586C0" },
            { "type", "#4EC9B0" },
            { "string", "#CE9178" },
            { "comment", "#6A9955" },
            { "number", "#B5CEA8" },
            { "function", "#DCDCAA" },
            { "variable", "#9CDCFE" },
            { "preprocessor", "#C586C0" }
        };

        /// <summary>
        /// Keywords offered by the editor's Tab completion. The syntax sets above include
        /// a few C# 9 and LINQ-only contextual words; those are left out so the list stays
        /// short and only contains keywords the bundled expression compiler accepts.
        /// </summary>
        public static readonly string[] CompletionKeywords = BuildCompletionKeywords();

        private static string[] BuildCompletionKeywords()
        {
            HashSet<string> excluded = new HashSet<string>(StringComparer.Ordinal)
            {
                "record", "init", "required", "with", "when",
                "from", "select", "let", "orderby", "ascending", "descending",
                "group", "by", "into", "join", "on", "equals"
            };
            HashSet<string> all = new HashSet<string>(Keywords, StringComparer.Ordinal);
            all.UnionWith(ControlKeywords);
            all.ExceptWith(excluded);

            List<string> list = new List<string>(all);
            list.Sort(StringComparer.Ordinal);
            return list.ToArray();
        }

        /// <summary>
        /// Highlights the code and splits it into one rich-text string per line, closing
        /// and reopening color tags at line breaks. The editor only renders the visible
        /// lines, so it needs line-sized strings instead of one mesh for the whole file.
        /// </summary>
        public static string[] HighlightLines(string code)
        {
            return SplitLines(Highlight(code));
        }

        private static string[] SplitLines(string highlighted)
        {
            List<string> lines = new List<string>();
            StringBuilder current = new StringBuilder(highlighted.Length / 4 + 16);
            List<string> openColors = new List<string>();
            int index = 0;
            while (index < highlighted.Length)
            {
                char c = highlighted[index];
                if (c == '\n')
                {
                    for (int i = openColors.Count - 1; i >= 0; i--)
                    {
                        current.Append("</color>");
                    }

                    lines.Add(current.ToString());
                    current.Length = 0;
                    for (int i = 0; i < openColors.Count; i++)
                    {
                        current.Append(openColors[i]);
                    }

                    index++;
                    continue;
                }

                if (c == '\r')
                {
                    index++;
                    continue;
                }

                if (c == '<' && StartsWithColorTag(highlighted, index))
                {
                    int end = highlighted.IndexOf('>', index);
                    if (end < 0)
                    {
                        current.Append(c);
                        index++;
                        continue;
                    }

                    string tag = highlighted.Substring(index, end - index + 1);
                    if (tag == "</color>")
                    {
                        if (openColors.Count > 0)
                        {
                            openColors.RemoveAt(openColors.Count - 1);
                        }
                    }
                    else
                    {
                        openColors.Add(tag);
                    }

                    current.Append(tag);
                    index = end + 1;
                    continue;
                }

                current.Append(c);
                index++;
            }

            for (int i = openColors.Count - 1; i >= 0; i--)
            {
                current.Append("</color>");
            }

            lines.Add(current.ToString());
            return lines.ToArray();
        }

        private static bool StartsWithColorTag(string value, int index)
        {
            if (index + 7 <= value.Length &&
                string.CompareOrdinal(value, index, "<color=", 0, 7) == 0)
            {
                return true;
            }

            return index + 8 <= value.Length &&
                string.CompareOrdinal(value, index, "</color>", 0, 8) == 0;
        }

        public static string Highlight(string code)
        {            if (string.IsNullOrEmpty(code))
            {
                return string.Empty;
            }

            StringBuilder builder = new StringBuilder(code.Length + code.Length / 2);
            int length = code.Length;
            int index = 0;
            bool lineStart = true;

            while (index < length)
            {
                char c = code[index];

                if (c == '\r' || c == '\n')
                {
                    builder.Append(c);
                    index++;
                    lineStart = true;
                    continue;
                }

                if (char.IsWhiteSpace(c))
                {
                    builder.Append(c);
                    index++;
                    continue;
                }

                if (c == '/' && index + 1 < length && code[index + 1] == '/')
                {
                    int end = code.IndexOf('\n', index);
                    if (end < 0)
                    {
                        end = length;
                    }

                    AppendColored(builder, code.Substring(index, end - index), Colors["comment"]);
                    index = end;
                    lineStart = false;
                    continue;
                }

                if (c == '/' && index + 1 < length && code[index + 1] == '*')
                {
                    int end = code.IndexOf("*/", index + 2, StringComparison.Ordinal);
                    end = end < 0 ? length : end + 2;
                    AppendColored(builder, code.Substring(index, end - index), Colors["comment"]);
                    index = end;
                    lineStart = false;
                    continue;
                }

                if (c == '#' && lineStart)
                {
                    int end = code.IndexOf('\n', index);
                    if (end < 0)
                    {
                        end = length;
                    }

                    AppendColored(builder, code.Substring(index, end - index), Colors["preprocessor"]);
                    index = end;
                    lineStart = false;
                    continue;
                }

                if (TryReadString(code, ref index, out string stringToken))
                {
                    AppendColored(builder, stringToken, Colors["string"]);
                    lineStart = false;
                    continue;
                }

                if (c == '\'')
                {
                    int end = index + 1;
                    while (end < length)
                    {
                        if (code[end] == '\\')
                        {
                            end += 2;
                            continue;
                        }

                        if (code[end] == '\'')
                        {
                            end++;
                            break;
                        }

                        end++;
                    }

                    AppendColored(builder, code.Substring(index, end - index), Colors["string"]);
                    index = end;
                    lineStart = false;
                    continue;
                }

                if (char.IsDigit(c))
                {
                    int end = ReadNumber(code, index);
                    AppendColored(builder, code.Substring(index, end - index), Colors["number"]);
                    index = end;
                    lineStart = false;
                    continue;
                }

                if (char.IsLetter(c) || c == '_' || (c == '@' && index + 1 < length && (char.IsLetter(code[index + 1]) || code[index + 1] == '_')))
                {
                    int start = index;
                    if (c == '@')
                    {
                        index++;
                    }

                    int wordStart = index;
                    while (index < length && (char.IsLetterOrDigit(code[index]) || code[index] == '_'))
                    {
                        index++;
                    }

                    string word = code.Substring(wordStart, index - wordStart);
                    string color = Classify(word, code, index);
                    if (color != null)
                    {
                        AppendColored(builder, code.Substring(start, index - start), color);
                    }
                    else
                    {
                        AppendEscaped(builder, code.Substring(start, index - start));
                    }

                    lineStart = false;
                    continue;
                }

                if (c == '<')
                {
                    builder.Append("<noparse><</noparse>");
                    index++;
                    lineStart = false;
                    continue;
                }

                builder.Append(c);
                index++;
                lineStart = false;
            }

            return builder.ToString();
        }

        private static int ReadNumber(string code, int index)
        {
            int position = index;
            if (position + 1 < code.Length && code[position] == '0' &&
                (code[position + 1] == 'x' || code[position + 1] == 'X'))
            {
                position += 2;
                while (position < code.Length && IsHex(code[position]))
                {
                    position++;
                }
            }
            else
            {
                while (position < code.Length && (char.IsDigit(code[position]) || code[position] == '_'))
                {
                    position++;
                }

                if (position + 1 < code.Length && code[position] == '.' &&
                    char.IsDigit(code[position + 1]))
                {
                    position++;
                    while (position < code.Length && (char.IsDigit(code[position]) || code[position] == '_'))
                    {
                        position++;
                    }
                }

                if (position < code.Length && (code[position] == 'e' || code[position] == 'E'))
                {
                    int exponent = position + 1;
                    if (exponent < code.Length && (code[exponent] == '+' || code[exponent] == '-'))
                    {
                        exponent++;
                    }

                    if (exponent < code.Length && char.IsDigit(code[exponent]))
                    {
                        position = exponent;
                        while (position < code.Length && char.IsDigit(code[position]))
                        {
                            position++;
                        }
                    }
                }
            }

            while (position < code.Length && "fFdDmMuUlL".IndexOf(code[position]) >= 0)
            {
                position++;
            }

            return position;
        }

        private static bool IsHex(char c)
        {
            return (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
        }

        private static bool TryReadString(string code, ref int index, out string token)
        {
            token = null;
            int start = index;
            int position = index;

            bool verbatim = false;
            bool interpolated = false;

            while (position < code.Length)
            {
                char prefix = code[position];
                if (prefix == '@' && !verbatim && position + 1 < code.Length && code[position + 1] == '"')
                {
                    verbatim = true;
                    position++;
                    continue;
                }

                if (prefix == '@' && !verbatim && position + 2 < code.Length &&
                    code[position + 1] == '$' && code[position + 2] == '"')
                {
                    verbatim = true;
                    position++;
                    continue;
                }

                if (prefix == '$' && !interpolated && position + 1 < code.Length &&
                    (code[position + 1] == '"' || code[position + 1] == '@'))
                {
                    interpolated = true;
                    position++;
                    continue;
                }

                break;
            }

            if (position >= code.Length || code[position] != '"')
            {
                return false;
            }

            position++;
            while (position < code.Length)
            {
                char c = code[position];
                if (c == '\\' && !verbatim)
                {
                    position += 2;
                    continue;
                }

                if (c == '"')
                {
                    if (verbatim && position + 1 < code.Length && code[position + 1] == '"')
                    {
                        position += 2;
                        continue;
                    }

                    position++;
                    break;
                }

                if ((c == '\n' || c == '\r') && !verbatim)
                {
                    break;
                }

                position++;
            }

            token = code.Substring(start, position - start);
            index = position;
            return true;
        }

        private static string Classify(string word, string code, int afterWord)
        {
            if (string.IsNullOrEmpty(word))
            {
                return null;
            }

            if (ControlKeywords.Contains(word))
            {
                return Colors["control"];
            }

            if (Keywords.Contains(word))
            {
                return PrimitiveTypes.Contains(word) ? Colors["keyword"] : Colors["keyword"];
            }

            int next = SkipWhitespace(code, afterWord);
            bool methodCall = next < code.Length && code[next] == '(';

            if (methodCall)
            {
                return Colors["function"];
            }

            int previous = PreviousNonWhitespace(code, afterWord - word.Length);
            bool afterDot = previous >= 0 && code[previous] == '.';

            if (afterDot)
            {
                return Colors["variable"];
            }

            if (char.IsUpper(word[0]))
            {
                return Colors["type"];
            }

            return Colors["variable"];
        }

        private static int SkipWhitespace(string code, int index)
        {
            while (index < code.Length && (code[index] == ' ' || code[index] == '\t'))
            {
                index++;
            }

            return index;
        }

        private static int PreviousNonWhitespace(string code, int index)
        {
            for (int i = index - 1; i >= 0; i--)
            {
                if (code[i] != ' ' && code[i] != '\t')
                {
                    return i;
                }
            }

            return -1;
        }

        private static void AppendColored(StringBuilder builder, string text, string color)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            builder.Append("<color=").Append(color).Append('>');
            AppendEscaped(builder, text);
            builder.Append("</color>");
        }

        private static void AppendEscaped(StringBuilder builder, string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            int start = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] != '<')
                {
                    continue;
                }

                if (i > start)
                {
                    builder.Append(text, start, i - start);
                }

                builder.Append("<noparse><</noparse>");
                start = i + 1;
            }

            if (start < text.Length)
            {
                builder.Append(text, start, text.Length - start);
            }
        }
    }
}
