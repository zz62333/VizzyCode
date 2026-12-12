namespace Assets.Scripts.Vizzy
{
    using System.Reflection;
    using Assets.Scripts.Vizzy.UI;
    using HarmonyLib;
    using ModApi.Craft.Program;
    using ModApi.Craft.Program.Expressions;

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
            CustomCSharpExpression csharp = expression as CustomCSharpExpression;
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
            if (target is CustomCSharpExpression)
            {
                call.Style = VizzyBlockRegistration.CSharpCallBlockStyleId;
            }
        }
    }
}
