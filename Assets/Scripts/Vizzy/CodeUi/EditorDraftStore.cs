namespace Assets.Scripts.Vizzy.CodeUi
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Security.Cryptography;
    using System.Text;

    /// <summary>
    /// A serialized pending edit for one C# expression definition. Used by the dialog's
    /// crash-recovery autosave; live editing still uses the dialog's ExpressionDraft.
    /// </summary>
    internal sealed class StoredDraft
    {
        // Identity of the saved definition, independent of edits to its name or source.
        public string Origin;
        public string BlockName;
        public string ClassName;
        public string MethodName;
        public string Code;
    }

    internal static class EditorDraftStore
    {
        private const string Header = "VZCODE_DRAFTS_2";

        public static string Key(params string[] fields)
        {
            // Length prefixes prevent names and user source from acting as separators.
            using (var bytes = new MemoryStream())
            using (var writer = new BinaryWriter(bytes, Encoding.UTF8))
            using (var sha = SHA256.Create())
            {
                foreach (string field in fields) writer.Write(field ?? string.Empty);
                writer.Flush();
                bytes.Position = 0;
                return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
            }
        }

        public static void Write(string path, string scope, IEnumerable<StoredDraft> drafts)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, Serialize(scope, drafts), new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }

        public static string Serialize(string scope, IEnumerable<StoredDraft> drafts)
        {
            StringBuilder builder = new StringBuilder();
            builder.Append(Header).Append('|').Append(scope).Append('\n');
            if (drafts != null)
            {
                foreach (StoredDraft draft in drafts)
                {
                    if (draft == null)
                    {
                        continue;
                    }

                    builder.Append(draft.Origin).Append('|').Append(Encode(draft.BlockName))
                        .Append('|')
                        .Append(Encode(draft.ClassName))
                        .Append('|')
                        .Append(Encode(draft.MethodName))
                        .Append('|')
                        .Append(Encode(draft.Code))
                        .Append('\n');
                }
            }

            return builder.ToString();
        }

        public static List<StoredDraft> Deserialize(string scope, string text)
        {
            List<StoredDraft> drafts = new List<StoredDraft>();
            if (string.IsNullOrEmpty(text))
            {
                return drafts;
            }

            string[] lines = text.Split('\n');
            if (lines.Length == 0 || !string.Equals(lines[0].Trim(), Header + "|" + scope, StringComparison.Ordinal))
            {
                return drafts;
            }

            for (int i = 1; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0)
                {
                    continue;
                }

                string[] parts = line.Split('|');
                if (parts.Length != 5 || parts[0].Length != 64)
                {
                    continue;
                }

                try
                {
                    StoredDraft draft = new StoredDraft
                    {
                        Origin = parts[0],
                        BlockName = Decode(parts[1]),
                        ClassName = Decode(parts[2]),
                        MethodName = Decode(parts[3]),
                        Code = Decode(parts[4])
                    };
                    drafts.Add(draft);
                }
                catch (FormatException)
                {
                    // Skip corrupt lines; the rest of the recovery file is still usable.
                }
            }

            return drafts;
        }

        private static string Encode(string value)
        {
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(value ?? string.Empty));
        }

        private static string Decode(string value)
        {
            return Encoding.UTF8.GetString(Convert.FromBase64String(value ?? string.Empty));
        }
    }
}
