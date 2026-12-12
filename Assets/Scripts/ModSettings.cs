namespace Assets.Scripts
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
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
        public ModSettings() : base("VizzyCode")
        {
        }

        /// <summary>
        /// Gets the mod settings instance.
        /// </summary>
        /// <value>
        /// The mod settings instance.
        /// </value>
        public static ModSettings Instance => _instance ?? (_instance = Game.Instance.Settings.ModSettings.GetCategory<ModSettings>());

        ///// <summary>
        ///// Gets the TestSetting1 value
        ///// </summary>
        ///// <value>
        ///// The TestSetting1 value.
        ///// </value>
        //public NumericSetting<float> TestSetting1 { get; private set; }

        /// <summary>
        /// Gets the editor font size setting.
        /// </summary>
        public NumericSetting<float> EditorFontSize { get; private set; }

        /// <summary>
        /// Gets the number of lines scrolled per mouse-wheel notch.
        /// </summary>
        public NumericSetting<float> EditorScrollLines { get; private set; }

        /// <summary>
        /// Initializes the settings in the category.
        /// </summary>
        protected override void InitializeSettings()
        {
            this.EditorFontSize = this.CreateNumeric<float>("编辑器字体大小", 12f, 32f, 1f)
                .SetDescription("C# 表达式编辑器的字号。")
                .SetDisplayFormatter(x => x.ToString("F0"))
                .SetDefault(24f);

            this.EditorScrollLines = this.CreateNumeric<float>("滚轮滚动行数", 1f, 10f, 1f)
                .SetDescription("代码编辑器中鼠标滚轮一次滚动多少行。")
                .SetDisplayFormatter(x => x.ToString("F0"))
                .SetDefault(3f);

            //this.TestSetting1 = this.CreateNumeric<float>("Test Setting 1", 1f, 10f, 1f)
            //    .SetDescription("A test setting that does nothing.")
            //    .SetDisplayFormatter(x => x.ToString("F1"))
            //    .SetDefault(2f);
        }
    }
}