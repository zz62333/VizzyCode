namespace Assets.Scripts
{
    using System;
    using ModApi.Common;
    using ModApi.Settings.Core;

    /// <summary>
    /// The settings for the mod.
    /// </summary>
    /// <seealso cref="ModApi.Settings.Core.SettingsCategory{Assets.Scripts.ModSettings}" />
    public class ModSettings : SettingsCategory<ModSettings>
    {
        /// <summary>
        /// The mod settings instance.
        /// </summary>
        private static ModSettings _instance;

        /// <summary>
        /// Initializes a new instance of the <see cref="ModSettings"/> class.
        /// </summary>
        public ModSettings() : base("VZCode")
        {
        }

        /// <summary>
        /// Gets the mod settings instance.
        /// </summary>
        /// <value>
        /// The mod settings instance.
        /// </value>
        public static ModSettings Instance
        {
            get
            {
                try
                {
                    return _instance ?? (_instance = Game.Instance?.Settings?.ModSettings?.GetCategory<ModSettings>());
                }
                catch (Exception)
                {
                    // The game settings service may not be ready while the mod loads.
                    return null;
                }
            }
        }

        internal const float DefaultCompileDelay = 1.2f;
        internal const float DefaultDraftInterval = 1f;

        /// <summary>
        /// Gets the editor font size setting.
        /// </summary>
        public NumericSetting<float> EditorFontSize { get; private set; }

        /// <summary>
        /// Gets the number of lines scrolled per mouse-wheel notch.
        /// </summary>
        public NumericSetting<float> EditorScrollLines { get; private set; }

        public BoolSetting English { get; private set; }
        public BoolSetting WordWrap { get; private set; }
        public BoolSetting HighlightCurrentLine { get; private set; }
        public BoolSetting HighlightBrackets { get; private set; }
        public BoolSetting AutoSuggestions { get; private set; }
        public BoolSetting AutoIndent { get; private set; }
        public BoolSetting AutoPair { get; private set; }
        public BoolSetting AutoCompile { get; private set; }
        public NumericSetting<float> AutoCompileDelay { get; private set; }
        public NumericSetting<float> DraftBackupInterval { get; private set; }
        public BoolSetting OrbitPlanning { get; private set; }

        protected override void OnInitializationComplete()
        {
            base.OnInitializationComplete();
            L.English = English.Value;
        }

        private BoolSetting EditorToggle(string label, string xmlName, string description)
        {
            return CreateBool(label, xmlName)
                .SetDisplayText(L.Option("关", "Off"), L.Option("开", "On"))
                .SetDescription(description)
                .SetDefault(true);
        }

        /// <summary>
        /// Initializes the settings in the category.
        /// </summary>
        protected override void InitializeSettings()
        {
            English = CreateBool("语言 / Language", "english")
                .SetDisplayText("中文", "English")
                .SetDescription(L.Option("切换 VZCode 界面语言。重新打开 Vizzy 后更新积木文字。",
                    "Switch VZCode language. Reopen Vizzy to refresh block labels."))
                .SetDefault(L.DefaultEnglish)
                .OnChanged((_, e) => L.English = e.Setting.Value);

            this.EditorFontSize = this.CreateNumeric<float>(L.Option("编辑器字体大小", "Font size"), 12f, 32f, 1f, "编辑器字体大小")
                .SetDescription(L.Option("C# 表达式编辑器的字号。", "Text size in the C# editor."))
                .SetDisplayFormatter(x => x.ToString("F0"))
                .SetDefault(24f);

            this.EditorScrollLines = this.CreateNumeric<float>(L.Option("滚轮滚动行数", "Scroll lines"), 1f, 10f, 1f, "滚轮滚动行数")
                .SetDescription(L.Option("代码编辑器中鼠标滚轮一次滚动多少行。", "Lines per mouse wheel step."))
                .SetDisplayFormatter(x => x.ToString("F0"))
                .SetDefault(3f);

            WordWrap = EditorToggle(L.Option("自动换行", "Word wrap"), "wordWrap",
                L.Option("打开编辑器时按窗口宽度折行显示长代码，保留源码换行。可用 Alt+Z 临时切换。", "Wrap long lines without editing the source. Toggle with Alt+Z."));
            HighlightCurrentLine = EditorToggle(L.Option("高亮当前行", "Highlight current line"), "highlightCurrentLine",
                L.Option("用背景色标出光标所在行。", "Highlight the line containing the cursor."));
            HighlightBrackets = EditorToggle(L.Option("高亮匹配括号", "Match brackets"), "highlightBrackets",
                L.Option("光标移到括号旁时，同时高亮对应的另一半括号。", "Highlight the matching bracket next to the cursor."));
            AutoSuggestions = EditorToggle(L.Option("自动显示补全建议", "Suggestions"), "autoSuggestions",
                L.Option("输入时自动弹出建议列表。关闭后仍可按 Ctrl+空格或 Tab 补全。", "Show suggestions as you type. Ctrl+Space and Tab always work."));
            AutoIndent = EditorToggle(L.Option("自动缩进", "Auto indent"), "autoIndent",
                L.Option("回车时延续缩进和行注释，输入右括号时自动回退缩进。", "Continue indentation and line comments. Outdent closing brackets."));
            AutoPair = EditorToggle(L.Option("自动配对括号和引号", "Auto pair"), "autoPair",
                L.Option("输入左括号或引号时补齐另一半。在空括号或引号之间按退格键可同时删除两侧符号。", "Pair brackets and quotes. Backspace removes empty pairs."));
            AutoCompile = EditorToggle(L.Option("自动编译", "Auto compile"), "autoCompile",
                L.Option("自动检查整个程序。每 128 次新编译后暂停以控制内存，可在状态栏重新开启。", "Check all files. After 128 new builds, resume from the status bar."));
            AutoCompileDelay = CreateNumeric<float>(L.Option("自动编译延迟", "Compile delay"), 0.5f, 5f, 0.1f, "autoCompileDelay")
                .SetDescription(L.Option("停止输入多久后自动检查整个程序。代码较多时可适当调长。", "Wait this long after typing before compiling all files."))
                .SetDisplayFormatter(x => x.ToString("F1") + L.T(" 秒", " s"))
                .SetDefault(DefaultCompileDelay);
            DraftBackupInterval = CreateNumeric<float>(L.Option("草稿备份间隔", "Draft interval"), 1f, 30f, 1f, "draftBackupInterval")
                .SetDescription(L.Option("有未保存的修改时，按此间隔将草稿备份到本地。仍需手动保存才能应用修改。", "Back up pending edits locally. Save manually to apply them."))
                .SetDisplayFormatter(x => x.ToString("F0") + L.T(" 秒", " s"))
                .SetDefault(DefaultDraftInterval);

            OrbitPlanning = CreateBool(L.Option("轨道规划（测试内容）", "Orbit planning (beta)"), "orbitPlanning")
                .SetDisplayText(L.Option("关", "Off"), L.Option("开", "On"))
                .SetDescription(L.Option("在飞行界面右侧栏显示飞行计算机。关闭后会取消搜索，停止自动发射和节点执行。", "Show the flight computer. Turning it off cancels searches and stops launch and node guidance."))
                .SetDefault(false)
                .OnChanged((_, e) => Vizzy.Launch.LaunchController.SetOrbitPlanningEnabled(e.Setting.Value));
        }
    }
}
