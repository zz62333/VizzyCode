namespace Assets.Scripts.Vizzy.CodeUi
{
    using TMPro;
    using UnityEngine;

    /// <summary>
    /// VS Code "Dark+" palette and the editor fonts. The editor deliberately uses the
    /// game's own localized UI font (Ui.PrimaryFontPath) so Chinese/Japanese/Korean
    /// comments and strings render exactly like the rest of the game UI.
    /// </summary>
    internal static class VsCodeTheme
    {
        // Window chrome.
        public static readonly Color EditorBackground = Hex("#1E1E1E");
        public static readonly Color SidebarBackground = Hex("#181818");
        public static readonly Color ActivityBarBackground = Hex("#181818");
        public static readonly Color TitleBarBackground = Hex("#181818");
        public static readonly Color TabBarBackground = Hex("#2B2B2B");
        public static readonly Color TabActiveBackground = Hex("#1E1E1E");
        public static readonly Color TabInactiveBackground = Hex("#181818");
        public static readonly Color StatusBarBackground = Hex("#006BB3");
        public static readonly Color PanelBorder = Hex("#2B2B2B");
        public static readonly Color StrongBorder = Hex("#3C3C3C");
        public static readonly Color InputBackground = Hex("#2B2B2B");
        public static readonly Color HoverBackground = Hex("#2A2D2E");
        public static readonly Color SelectedBackground = Hex("#203C56");
        public static readonly Color SuggestionSelected = Hex("#04395E");
        public static readonly Color Accent = Hex("#0078D4");
        public static readonly Color AccentHover = Hex("#1F8AD2");

        // Text.
        public static readonly Color TextPrimary = Hex("#CCCCCC");
        public static readonly Color TextBright = Hex("#FFFFFF");
        public static readonly Color TextMuted = Hex("#989898");
        public static readonly Color TextDim = Hex("#B1B1B1");
        public static readonly Color TextFaint = Hex("#939393");

        // Code (VS Code Dark+).
        public static readonly Color CodeText = Hex("#D4D4D4");
        public static readonly Color CodeKeyword = Hex("#569CD6");
        public static readonly Color CodeControl = Hex("#C586C0");
        public static readonly Color CodeType = Hex("#4EC9B0");
        public static readonly Color CodeString = Hex("#CE9178");
        public static readonly Color CodeComment = Hex("#6A9955");
        public static readonly Color CodeNumber = Hex("#B5CEA8");
        public static readonly Color CodeFunction = Hex("#DCDCAA");
        public static readonly Color CodeVariable = Hex("#9CDCFE");
        public static readonly Color CodePreprocessor = Hex("#C586C0");
        public static readonly Color CodePunctuation = Hex("#D4D4D4");
        public static readonly Color GutterText = Hex("#858585");
        public static readonly Color GutterActiveText = Hex("#C6C6C6");
        public static readonly Color CurrentLine = Hex("#282828");
        public static readonly Color Selection = new Color(0.149f, 0.309f, 0.470f, 0.72f);
        public static readonly Color Caret = Hex("#AEAFAD");
        public static readonly Color ScrollbarHandle = Hex("#424242");
        public static readonly Color ScrollbarHandleHover = Hex("#4F4F4F");
        public static readonly Color Error = Hex("#F48771");
        public static readonly Color Warning = Hex("#CCA700");
        public static readonly Color Success = Hex("#89D185");
        public static readonly Color StatusMuted = Hex("#D5E8F6");
        public static readonly Color StatusWarning = Hex("#FFE9B0");
        public static readonly Color StatusSuccess = Hex("#DFFFE0");
        public static readonly Color StatusError = Hex("#FFD7D7");

        private static TMP_FontAsset _codeFont;
        private static TMP_FontAsset _uiFont;
        private static bool _fontsLoaded;

        public static TMP_FontAsset CodeFont
        {
            get
            {
                EnsureFonts();
                return _codeFont;
            }
        }

        public static TMP_FontAsset UiFont
        {
            get
            {
                EnsureFonts();
                return _uiFont;
            }
        }

        public static void EnsureFonts()
        {
            if (_fontsLoaded)
            {
                return;
            }

            _fontsLoaded = true;
            _uiFont = TMP_Settings.defaultFontAsset;
            _codeFont = _uiFont;
        }

        /// <summary>
        /// Uses the exact font asset the game UI resolved for the current language
        /// (the XML style's {Ui.PrimaryFontPath}). This keeps CJK glyphs and the game's
        /// typography consistent in the editor.
        /// </summary>
        public static void SetGameFont(TMP_FontAsset font)
        {
            if (font == null)
            {
                return;
            }

            _fontsLoaded = true;
            _uiFont = font;
            _codeFont = font;
        }

        public static Color Hex(string value)
        {
            Color color;
            if (!string.IsNullOrEmpty(value) && ColorUtility.TryParseHtmlString(value, out color))
            {
                return color;
            }

            return Color.magenta;
        }

        public static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        public static Color Scale(Color color, float factor)
        {
            return new Color(
                Mathf.Clamp01(color.r * factor),
                Mathf.Clamp01(color.g * factor),
                Mathf.Clamp01(color.b * factor),
                color.a);
        }

    }
}
