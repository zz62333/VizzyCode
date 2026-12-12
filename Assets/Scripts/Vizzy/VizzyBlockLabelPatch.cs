namespace Assets.Scripts.Vizzy
{
    using System.Linq;
    using Assets.Scripts.Vizzy.UI.Elements;
    using HarmonyLib;
    using ModApi.Craft.Program;

    /// <summary>
    /// Displays the custom block's label as its text. The block format is normally taken
    /// from the toolbox style; this postfix overrides it with the per-instance label.
    /// NodeFormat treats parentheses, brackets, braces and pipes as expression-slot
    /// delimiters, so those characters are removed from the displayed label.
    /// </summary>
    [HarmonyPatch(typeof(InstructionElementScript), "Initialize")]
    internal static class VizzyBlockLabelPatch
    {
        private static void Postfix(InstructionElementScript __instance, ProgramNode node)
        {
            CustomVizzyInstruction custom = node as CustomVizzyInstruction;
            if (custom == null || string.IsNullOrEmpty(custom.Label))
            {
                return;
            }

            string label = new string(custom.Label.Where(c => "()[]{}|".IndexOf(c) < 0).ToArray());
            if (!string.IsNullOrEmpty(label))
            {
                __instance.Format = label;
            }
        }
    }
}
