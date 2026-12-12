namespace Assets.Scripts.Vizzy
{
    using System;
    using Assets.Scripts.Craft.Parts.Modifiers;
    using HarmonyLib;
    using ModApi.Craft.Program;

    /// <summary>
    /// Compiles all C# expression definitions when a flight program starts, so compiler
    /// diagnostics appear at load time instead of during the first in-flight evaluation.
    /// </summary>
    [HarmonyPatch(typeof(FlightProgramScript), "StartProgram", new Type[0])]
    internal static class VizzyCSharpCompileOnLoadPatch
    {
        private static void Postfix(FlightProgramScript __instance)
        {
            FlightProgram program = __instance.FlightProgram;
            if (program == null)
            {
                return;
            }

            // A craft has one flight program per part. Registering each program separately
            // keeps its definitions together, so one part's program can never hide the
            // definitions of another part.
            CSharpExpressionCompiler.Register(program);
        }
    }
}
