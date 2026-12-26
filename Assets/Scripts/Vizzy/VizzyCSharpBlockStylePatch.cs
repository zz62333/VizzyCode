namespace Assets.Scripts.Vizzy
{
    using System.Reflection;
    using Assets.Scripts.Vizzy.UI;
    using HarmonyLib;
    using ModApi.Craft.Program;
    using ModApi.Craft.Program.Expressions;

    // Normalize styles during deserialization, including calls nested in native blocks.
    // Existing XML may never be opened in the editor before being flown or saved again.
    [HarmonyPatch(typeof(ProgramSerializer), nameof(ProgramSerializer.DeserializeProgramNode))]
    internal static class LegacyVizzyStylePatch
    {
        private static void Postfix(ProgramNode __result)
        {
            switch (__result?.Style)
            {
                case "vizzycode-vizzy-block":
                    if (__result is VZCodeLegacyBlock) __result.Style = VizzyBlockRegistration.StyleId;
                    break;
                case "vizzycode-call-csharp-instruction":
                    if (__result is VZCodeCSharpCall) __result.Style = VizzyBlockRegistration.CSharpCallStyleId;
                    break;
                case "vizzycode-csharp-expression":
                    if (__result is VZCodeCSharpExpression) __result.Style = VizzyBlockRegistration.CSharpBlockStyleId;
                    break;
                case "vizzycode-csharp-call":
                    if (__result is CallCustomExpression) __result.Style = VizzyBlockRegistration.CSharpCallBlockStyleId;
                    break;
            }
        }
    }

    /// <summary>
    /// Migrates existing serialized C# blocks to this mod's light-blue styles and keeps
    /// new blocks consistent when Vizzy rebuilds them from XML.
    /// </summary>
    [HarmonyPatch(typeof(NodeBuilderScript), "BuildExpressionElement")]
    internal static class VizzyCSharpBlockStylePatch
    {
        private static readonly FieldInfo VizzyField = typeof(NodeBuilderScript).GetField(
            "_vizzyUI",
            BindingFlags.Instance | BindingFlags.NonPublic);

        private static void Prefix(NodeBuilderScript __instance, ProgramExpression expression)
        {
            VZCodeCSharpExpression csharp = expression as VZCodeCSharpExpression;
            if (csharp != null &&
                (string.IsNullOrEmpty(csharp.Style) || csharp.Style == "custom-expression"))
            {
                csharp.Style = VizzyBlockRegistration.CSharpBlockStyleId;
                return;
            }

            CallCustomExpression call = expression as CallCustomExpression;
            if (call == null || call.Style != "call-custom-expression")
            {
                return;
            }

            if (VizzyField == null)
            {
                return;
            }

            IVizzyUI vizzy = VizzyField.GetValue(__instance) as IVizzyUI;
            if (vizzy == null || vizzy.FlightProgram == null)
            {
                return;
            }

            CustomExpression target = vizzy.FlightProgram.GetCustomExpression(call.Call);
            if (target is VZCodeCSharpExpression)
            {
                call.Style = VizzyBlockRegistration.CSharpCallBlockStyleId;
            }
        }
    }
}
