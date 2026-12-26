namespace Assets.Scripts.Vizzy.CodeUi
{
    using System;
    using System.Collections.Generic;

    internal sealed class VzSnippet
    {
        public readonly string Trigger;
        public readonly string Insert;
        public readonly bool IsKeyword;
        public readonly bool IsIdentifier;

        public VzSnippet(string trigger, string insert)
            : this(trigger, insert, false, false)
        {
        }

        public VzSnippet(string trigger, string insert, bool isKeyword)
            : this(trigger, insert, isKeyword, false)
        {
        }

        public VzSnippet(string trigger, string insert, bool isKeyword, bool isIdentifier)
        {
            Trigger = trigger;
            Insert = insert;
            IsKeyword = isKeyword;
            IsIdentifier = isIdentifier;
        }
    }

    /// <summary>
    /// The small API catalog shown in the API Reference view and used by the editor's
    /// completion popup. Everything here can be inserted directly into the expression
    /// source. The explorer's "代码片段" tree lives in VzSnippetCatalog.
    /// </summary>
    internal static class VzApiSnippets
    {
        public static readonly VzSnippet[] All =
        {
            new VzSnippet("Vz.GetVariable", "Vz.GetVariable(ctx, \"name\")"),
            new VzSnippet("Vz.Get", "Vz.Get(ctx, \"name\")"),
            new VzSnippet("Vz.Set", "Vz.Set(ctx, \"name\", 0.0)"),
            new VzSnippet("Vz.GetText", "Vz.GetText(ctx, \"name\")"),
            new VzSnippet("Vz.SetText", "Vz.SetText(ctx, \"name\", \"text\")"),
            new VzSnippet("Vz.GetVector", "Vz.GetVector(ctx, \"name\")"),
            new VzSnippet("Vz.SetVector", "Vz.SetVector(ctx, \"name\", new Vector3d(0.0, 0.0, 1.0))"),
            new VzSnippet("Vz.GetList", "Vz.GetList(ctx, \"name\")"),
            new VzSnippet("Vz.GetMutableList", "Vz.GetMutableList(ctx, \"name\")"),
            new VzSnippet("Vz.MarkListModified", "Vz.MarkListModified(ctx, \"name\")"),
            new VzSnippet("Vz.GetListCount", "Vz.GetListCount(ctx, \"name\")"),
            new VzSnippet("Vz.GetListItem", "Vz.GetListItem(ctx, \"name\", 0)"),
            new VzSnippet("Vz.AddListItem", "Vz.AddListItem(ctx, \"name\", 0.0)"),
            new VzSnippet("Vz.InsertListItem", "Vz.InsertListItem(ctx, \"name\", 0, 0.0)"),
            new VzSnippet("Vz.SetListItem", "Vz.SetListItem(ctx, \"name\", 0, 0.0)"),
            new VzSnippet("Vz.RemoveListItemAt", "Vz.RemoveListItemAt(ctx, \"name\", 0)"),
            new VzSnippet("Vz.ClearList", "Vz.ClearList(ctx, \"name\")"),
            new VzSnippet("Vz.SetList", "Vz.SetList(ctx, \"name\", values)"),
            new VzSnippet("Vz.Call", "Vz.Call(ctx, \"name\")"),
            new VzSnippet("Vz.CallNumber", "Vz.CallNumber(ctx, \"name\")"),
            new VzSnippet("Vz.GetGlobal", "Vz.GetGlobal(ctx, \"name\")"),
            new VzSnippet("Vz.SetGlobal", "Vz.SetGlobal(ctx, \"name\", 0.0)"),
            new VzSnippet("Vz.GetGlobalText", "Vz.GetGlobalText(ctx, \"name\")"),
            new VzSnippet("Vz.SetGlobalText", "Vz.SetGlobalText(ctx, \"name\", \"text\")"),
            new VzSnippet("Vz.SetTargetNode", "Vz.SetTargetNode(ctx, \"name\")"),
            new VzSnippet("Vz.SetTargetVector", "Vz.SetTargetVector(ctx, new Vector3d(0.0, 0.0, 0.0))"),
            new VzSnippet("Vz.LockHeading", "Vz.LockHeading(ctx, new Vector3d(0.0, 0.0, 1.0))"),
            new VzSnippet("Vz.LockHeadingToward", "Vz.LockHeadingToward(ctx, new Vector3d(0.0, 0.0, 0.0))"),
            new VzSnippet("Vz.LockCurrentHeading", "Vz.LockCurrentHeading(ctx)"),
            new VzSnippet("Vz.UnlockHeading", "Vz.UnlockHeading(ctx)"),
            new VzSnippet("Vz.SetNavPitch", "Vz.SetNavPitch(ctx, 45.0)"),
            new VzSnippet("Vz.SetNavHeading", "Vz.SetNavHeading(ctx, 90.0)"),
            new VzSnippet("Vz.LockHeadingAngles", "Vz.LockHeadingAngles(ctx, 45.0, 90.0)"),
            new VzSnippet("Vz.GetPidPitch", "Vz.GetPidPitch(ctx)"),
            new VzSnippet("Vz.GetPidRoll", "Vz.GetPidRoll(ctx)"),
            new VzSnippet("Vz.SetPidPitch", "Vz.SetPidPitch(ctx, 1.0, 0.0, 0.1)"),
            new VzSnippet("Vz.SetPidRoll", "Vz.SetPidRoll(ctx, 1.0, 0.0, 0.1)"),
            new VzSnippet("Vz.LatLongToPci", "Vz.LatLongToPci(ctx, 0.0, 0.0, 1000.0)"),
            new VzSnippet("Vz.LatLongAslToPci", "Vz.LatLongAslToPci(ctx, 0.0, 0.0, 1000.0)"),
            new VzSnippet("Vz.PciToLatLong", "Vz.PciToLatLong(ctx, ctx.Craft.Data.Position)"),
            new VzSnippet("Vz.PciToLatLongAsl", "Vz.PciToLatLongAsl(ctx, ctx.Craft.Data.Position)"),
            new VzSnippet("Vz.LocalVectorToPci", "Vz.LocalVectorToPci(ctx, Vector3.forward)"),
            new VzSnippet("Vz.PciVectorToLocal", "Vz.PciVectorToLocal(ctx, Vector3d.zero)"),
            new VzSnippet("Vz.LocalPointToPci", "Vz.LocalPointToPci(ctx, Vector3.zero)"),
            new VzSnippet("Vz.PciPointToLocal", "Vz.PciPointToLocal(ctx, ctx.Craft.Data.Position)"),
            new VzSnippet("Vz.WaitUntil", "Vz.WaitUntil(ctx, ctx.Craft.Data.AltitudeAboveGroundLevel > 1000.0)"),
            new VzSnippet("Vz.WaitFrame", "Vz.WaitFrame(ctx)"),
            new VzSnippet("Vz.WaitSeconds", "Vz.WaitSeconds(ctx, 2.0)"),
            new VzSnippet("Vz.Until", "Vz.Until(() => ctx.Craft.Data.AltitudeAboveGroundLevel > 1000.0)"),
            new VzSnippet("Vz.Once", "Vz.Once(ctx, \"key\")"),
            new VzSnippet("Vz.ResetOnce", "Vz.ResetOnce(ctx, \"key\")"),
            new VzSnippet("Vz.ResetAllOnce", "Vz.ResetAllOnce(ctx)"),
            new VzSnippet("Vz.DisplayMessage", "Vz.DisplayMessage(ctx, \"text\", 2.0)"),
            new VzSnippet("Vz.LogMessage", "Vz.LogMessage(ctx, \"text\")"),
            new VzSnippet("Vz.LogFlight", "Vz.LogFlight(ctx, \"text\")"),
            new VzSnippet("Vz.LogFlightUpdate", "Vz.LogFlightUpdate(ctx, \"key\", \"text\")"),
            new VzSnippet("ctx.Craft", "ctx.Craft"),
            new VzSnippet("ctx.DeltaTime", "ctx.DeltaTime"),
            new VzSnippet("ctx.Log", "ctx.Log"),
            new VzSnippet("ctx.GetLocalVariable", "ctx.GetLocalVariable(\"name\")"),
            new VzSnippet("ctx.GetOrCreateGlobalVariable", "ctx.GetOrCreateGlobalVariable(\"name\")"),
            new VzSnippet("ctx.Craft.TotalTime", "ctx.Craft.TotalTime"),
            new VzSnippet("ctx.Craft.TimeSinceLaunch", "ctx.Craft.TimeSinceLaunch"),
            new VzSnippet("ctx.Craft.Inputs", "ctx.Craft.Inputs"),
            new VzSnippet("ctx.Craft.ExecutingPart", "ctx.Craft.ExecutingPart"),
            new VzSnippet("ctx.Craft.DisplayMessage", "ctx.Craft.DisplayMessage(\"text\", 2f)"),
            new VzSnippet("Math.Abs", "Math.Abs("),
            new VzSnippet("Math.Sin", "Math.Sin("),
            new VzSnippet("Math.Cos", "Math.Cos("),
            new VzSnippet("Math.Tan", "Math.Tan("),
            new VzSnippet("Math.Sqrt", "Math.Sqrt("),
            new VzSnippet("Math.Min", "Math.Min("),
            new VzSnippet("Math.Max", "Math.Max("),
            new VzSnippet("Math.PI", "Math.PI"),
            new VzSnippet("Vector3.zero", "Vector3.zero"),
            new VzSnippet("Vector3.up", "Vector3.up"),
            new VzSnippet("Vector3.forward", "Vector3.forward"),
            new VzSnippet("Vector3.Distance", "Vector3.Distance("),
            new VzSnippet("double.TryParse", "double.TryParse("),
            new VzSnippet("String.Format", "String.Format(")
        };

        private static readonly VzSnippet[] KeywordSnippets = CreateKeywordSnippets();

        private static readonly string[] DefaultSuggestionTriggers =
        {
            "if", "for", "foreach", "while", "return", "await", "async", "public",
            "private", "class", "new", "var", "double", "string",
            "bool", "long", "using", "true", "this", "try"
        };

        private static readonly HashSet<string> IdentifierExclusions =
            new HashSet<string>(CSharpHighlighter.CompletionKeywords, StringComparer.Ordinal);

        private static VzSnippet[] CreateKeywordSnippets()
        {
            string[] keywords = CSharpHighlighter.CompletionKeywords;
            VzSnippet[] snippets = new VzSnippet[keywords.Length];
            for (int i = 0; i < keywords.Length; i++)
            {
                snippets[i] = new VzSnippet(keywords[i], keywords[i], true);
            }

            return snippets;
        }

        public static List<VzSnippet> Find(
            string token,
            int maximum,
            string source = null,
            string extraSource = null)
        {
            List<VzSnippet> results = new List<VzSnippet>();
            if (string.IsNullOrEmpty(token) || maximum <= 0)
            {
                return results;
            }

            AddMatches(results, token, All, true, true);
            AddMatches(results, token, KeywordSnippets, false, false);
            if (!string.IsNullOrEmpty(source) || !string.IsNullOrEmpty(extraSource))
            {
                int identifierBudget = Math.Max(32, maximum * 8);
                AddIdentifierMatches(results, token, source, extraSource, identifierBudget);
            }

            results.Sort((a, b) =>
            {
                bool reverseA = !a.IsKeyword && !a.IsIdentifier;
                bool reverseB = !b.IsKeyword && !b.IsIdentifier;
                int rankA = MatchRank(a.Trigger, token, reverseA, !a.IsKeyword);
                int rankB = MatchRank(b.Trigger, token, reverseB, !b.IsKeyword);
                if (rankA != rankB)
                {
                    return rankA.CompareTo(rankB);
                }

                int preferredA = PreferredTriggerRank(a.Trigger);
                int preferredB = PreferredTriggerRank(b.Trigger);
                if (preferredA != preferredB)
                {
                    return preferredA.CompareTo(preferredB);
                }

                int length = a.Trigger.Length.CompareTo(b.Trigger.Length);
                if (length != 0)
                {
                    return length;
                }

                return StringComparer.OrdinalIgnoreCase.Compare(a.Trigger, b.Trigger);
            });

            if (results.Count > maximum)
            {
                results.RemoveRange(maximum, results.Count - maximum);
            }

            return results;
        }

        /// <summary>
        /// Ranks the common keywords/API entries from DefaultSuggestionTriggers ahead of
        /// other prefix matches, so Tab on a single letter picks the expected keyword
        /// (for example "s" -> "string" instead of "set").
        /// </summary>
        private static int PreferredTriggerRank(string trigger)
        {
            for (int i = 0; i < DefaultSuggestionTriggers.Length; i++)
            {
                if (string.Equals(DefaultSuggestionTriggers[i], trigger, StringComparison.Ordinal))
                {
                    return i;
                }
            }

            return int.MaxValue;
        }

        /// <summary>
        /// Suggestions shown for Ctrl+Space when the caret is not on a token yet.
        /// </summary>
        public static List<VzSnippet> GetDefaults(int maximum)
        {
            List<VzSnippet> results = new List<VzSnippet>();
            if (maximum <= 0)
            {
                return results;
            }

            for (int i = 0; i < DefaultSuggestionTriggers.Length && results.Count < maximum; i++)
            {
                VzSnippet snippet = FindExact(DefaultSuggestionTriggers[i]);
                if (snippet != null)
                {
                    results.Add(snippet);
                }
            }

            return results;
        }

        private static VzSnippet FindExact(string trigger)
        {
            for (int i = 0; i < KeywordSnippets.Length; i++)
            {
                if (string.Equals(KeywordSnippets[i].Trigger, trigger, StringComparison.Ordinal))
                {
                    return KeywordSnippets[i];
                }
            }

            for (int i = 0; i < All.Length; i++)
            {
                if (string.Equals(All[i].Trigger, trigger, StringComparison.Ordinal))
                {
                    return All[i];
                }
            }

            return null;
        }

        private static void AddMatches(
            List<VzSnippet> results,
            string token,
            VzSnippet[] snippets,
            bool allowTokenStartsWithTrigger,
            bool ignoreCase)
        {
            for (int i = 0; i < snippets.Length; i++)
            {
                if (MatchRank(
                    snippets[i].Trigger,
                    token,
                    allowTokenStartsWithTrigger,
                    ignoreCase) >= 0)
                {
                    results.Add(snippets[i]);
                }
            }
        }

        /// <summary>
        /// Adds identifiers that already exist in the edited file (and the other C#
        /// definitions of the program), so fields, locals, parameters, class names and
        /// dotted member paths can be completed alongside keywords and the API catalog.
        /// This is a single manual scan (no regex/Match allocations) and only allocates
        /// strings for candidates that actually match the token.
        /// </summary>
        private static void AddIdentifierMatches(
            List<VzSnippet> results,
            string token,
            string source,
            string extraSource,
            int budget)
        {
            HashSet<string> existing = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < results.Count; i++)
            {
                existing.Add(results[i].Trigger);
            }

            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            ScanIdentifiers(results, token, source, existing, seen, budget);
            ScanIdentifiers(results, token, extraSource, existing, seen, budget);
        }

        private static void ScanIdentifiers(
            List<VzSnippet> results,
            string token,
            string source,
            HashSet<string> existing,
            HashSet<string> seen,
            int budget)
        {
            if (string.IsNullOrEmpty(source))
            {
                return;
            }

            int length = source.Length;
            int i = 0;
            while (i < length)
            {
                if (!IsIdentifierStart(source[i]))
                {
                    i++;
                    continue;
                }

                int wordStart = i;
                int wordEnd = ScanIdentifierEnd(source, wordStart);
                int chainEnd = wordEnd;

                // Extend through dotted member access: ctx.Craft.Data.Altitude...
                while (chainEnd + 1 < length &&
                       source[chainEnd] == '.' &&
                       IsIdentifierStart(source[chainEnd + 1]))
                {
                    chainEnd = ScanIdentifierEnd(source, chainEnd + 1);
                }

                AddIdentifierCandidate(
                    results,
                    token,
                    source,
                    wordStart,
                    wordEnd - wordStart,
                    true,
                    existing,
                    seen,
                    budget);

                if (chainEnd > wordEnd)
                {
                    AddIdentifierCandidate(
                        results,
                        token,
                        source,
                        wordStart,
                        chainEnd - wordStart,
                        false,
                        existing,
                        seen,
                        budget);
                }

                i = chainEnd;
            }
        }

        private static int ScanIdentifierEnd(string source, int start)
        {
            int i = start + 1;
            while (i < source.Length && IsIdentifierPart(source[i]))
            {
                i++;
            }

            return i;
        }

        private static bool IsIdentifierStart(char c)
        {
            return char.IsLetter(c) || c == '_';
        }

        private static bool IsIdentifierPart(char c)
        {
            return char.IsLetterOrDigit(c) || c == '_';
        }

        private static void AddIdentifierCandidate(
            List<VzSnippet> results,
            string token,
            string source,
            int start,
            int length,
            bool isWord,
            HashSet<string> existing,
            HashSet<string> seen,
            int budget)
        {
            if (length < token.Length)
            {
                return;
            }

            for (int i = 0; i < token.Length; i++)
            {
                char candidate = source[start + i];
                char expected = token[i];
                if (candidate == expected)
                {
                    continue;
                }

                if (char.ToUpperInvariant(candidate) != char.ToUpperInvariant(expected))
                {
                    return;
                }
            }

            // Long files can contain thousands of identifiers sharing a short prefix.
            // Keep a bounded number of prefix candidates (exact matches always pass), so
            // typing in a huge file does not allocate thousands of snippets per keystroke.
            bool exact = length == token.Length;
            if (!exact && seen.Count >= budget)
            {
                return;
            }

            string word = source.Substring(start, length);
            if (isWord &&
                (word.Length < 2 || IdentifierExclusions.Contains(word)))
            {
                return;
            }

            if (existing.Contains(word) || !seen.Add(word))
            {
                return;
            }

            results.Add(new VzSnippet(word, word, false, true));
        }

        /// <summary>
        /// Ranks a candidate. The reverse-prefix match is only allowed for API entries:
        /// matching a keyword at the start of a longer identifier (for example "public" in
        /// "publicName") would suggest replacing the whole identifier with the keyword.
        /// </summary>
        private static int MatchRank(
            string trigger,
            string token,
            bool allowTokenStartsWithTrigger,
            bool ignoreCase)
        {
            StringComparison comparison = ignoreCase
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;

            if (trigger.Equals(token, comparison))
            {
                return 0;
            }

            if (trigger.StartsWith(token, comparison))
            {
                return 1;
            }

            if (allowTokenStartsWithTrigger &&
                token.StartsWith(trigger, comparison))
            {
                return 2;
            }

            return -1;
        }
    }
}
