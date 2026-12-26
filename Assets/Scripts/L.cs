namespace Assets.Scripts
{
    using System.Globalization;

    /// <summary>Only UI literals go through this selector. Source and player data stay unchanged.</summary>
    internal static class L
    {
        internal static readonly bool DefaultEnglish =
            CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "zh";
        internal static bool English { get; set; } = DefaultEnglish;

        internal static string T(string chinese, string english) => English ? english : chinese;

        // The game's settings list is created before the saved language is loaded.
        // Keep both languages there, and show only the selected one in the editor.
        private const string Separator = "  /  ";
        internal static string Option(string chinese, string english) => chinese + Separator + english;
        internal static string Selected(string option)
        {
            int split = option?.IndexOf(Separator, System.StringComparison.Ordinal) ?? -1;
            if (split < 0) return option;
            return English ? option.Substring(split + Separator.Length) : option.Substring(0, split);
        }
    }
}
