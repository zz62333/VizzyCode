namespace Assets.Scripts.Vizzy
{
    using System;
    using System.Collections.Generic;
    using System.Xml.Linq;
    using Assets.Scripts.Vizzy.CodeUi;
    using Assets.Scripts.Vizzy.UI;
    using global::UI.Xml;
    using HarmonyLib;
    using UnityEngine.UI;

    [HarmonyPatch(typeof(VizzyUIController), "CreateToolboxCategories")]
    internal static class CSharpCategoryIconPatch
    {
        // Harmony injects the controller's _categories field after the game clones its buttons.
        private static void Postfix(Dictionary<string, XmlElement> ____categories)
        {
            if (!____categories.TryGetValue(VizzyBlockRegistration.CSharpExpressionCategoryName, out var button) ||
                button == null || button.childElements.Count == 0)
            {
                return;
            }

            // Keep the template's normal/selected tint even when XML styles are reapplied.
            var image = button.childElements[0].GetComponent<Image>();
            if (image != null) image.overrideSprite = VsCodeIcons.Get(VsCodeIcon.CSharp);
        }
    }

    /// <summary>
    /// Injects the custom block's style and toolbox category into the Vizzy toolbox.
    ///
    /// VizzyUIScript.Initialize loads the toolbox XML from resources and immediately
    /// constructs VizzyToolbox, which parses styles and categories. Patching the
    /// constructor is the earliest point where we can add our entries before the UI
    /// builds the category buttons.
    /// </summary>
    [HarmonyPatch(typeof(VizzyToolbox), MethodType.Constructor, new Type[] { typeof(XElement), typeof(bool) })]
    internal static class VizzyToolboxPatch
    {
        private static bool _applied;
        private static HarmonyLib.Harmony _harmony;

        /// <summary>
        /// Applies the Harmony patch. Safe to call more than once.
        /// </summary>
        public static void Apply()
        {
            if (_applied)
            {
                return;
            }

            _harmony = new HarmonyLib.Harmony("com.zz6.vzcode.customblock");
            _harmony.PatchAll(typeof(VizzyToolboxPatch).Assembly);
            _applied = true;
        }

        /// <summary>
        /// Adds the custom style and category to the toolbox XML before it is parsed.
        /// </summary>
        private static void Prefix(XElement xml)
        {
            VizzyBlockRegistration.PatchToolboxXml(xml);
        }
    }
}
