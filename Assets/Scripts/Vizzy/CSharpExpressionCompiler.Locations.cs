namespace Assets.Scripts.Vizzy
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Reflection;
    using System.Reflection.Emit;
    using System.Runtime.CompilerServices;
    using HarmonyLib;
    using Mono.CSharp;

    public static partial class CSharpExpressionCompiler
    {
        // Evaluator produces in-memory assemblies without PDBs. Observe the compiler's
        // own sequence points, without editing user code or executing it a second time.
        private sealed class LocationMap
        {
            public List<SourceLineMap> Files;
            public readonly Dictionary<int, List<Point>> Methods = new Dictionary<int, List<Point>>();
        }

        private struct Point
        {
            public int Offset;
            public int Row;
        }

        private static readonly ConditionalWeakTable<Assembly, LocationMap> Locations =
            new ConditionalWeakTable<Assembly, LocationMap>();
        [ThreadStatic] private static LocationMap collecting;
        private static bool locationHookAttempted;

        internal static string RuntimeSourceKey(string code) =>
            CodeUi.EditorDraftStore.Key((code ?? "").Replace("\r\n", "\n"));

        private static string CompileWithLocations(Evaluator evaluator, string code, List<SourceLineMap> files)
        {
            if (files == null) return evaluator.Compile(code, out _);
            if (!locationHookAttempted)
            {
                locationHookAttempted = true;
                try
                {
                    new Harmony("com.zz6.vzcode.locations").Patch(
                        AccessTools.Method(typeof(EmitContext), nameof(EmitContext.Mark)),
                        prefix: new HarmonyMethod(typeof(CSharpExpressionCompiler), nameof(RecordPoint)));
                }
                catch (Exception ex)
                {
                    UnityEngine.Debug.LogWarning("[VZCode] Runtime locations unavailable: " + ex.Message);
                }
            }

            var previous = collecting;
            collecting = new LocationMap { Files = files };
            try { return evaluator.Compile(code, out _); }
            finally { collecting = previous; }
        }

        private static void RecordPoint(EmitContext __instance, Location loc)
        {
            var map = collecting;
            if (map == null || loc.IsNull) return;
            try
            {
                MemberCore member = __instance.CurrentTypeDefinition;
                MethodBase method = member is Constructor ctor ? ctor.ConstructorBuilder :
                    (member as IMethodData)?.Spec?.GetMetaInfo();
                int token;
                if (method is MethodBuilder builder) token = builder.GetToken().Token;
                else if (method is ConstructorBuilder constructor) token = constructor.GetToken().Token;
                else return;

                if (!map.Methods.TryGetValue(token, out var points))
                {
                    if (map.Methods.Count == 0) Locations.Add(method.DeclaringType.Assembly, map);
                    map.Methods.Add(token, points = new List<Point>());
                }
                points.Add(new Point { Offset = __instance.ig.ILOffset, Row = loc.Row });
            }
            catch (Exception ex)
            {
                // A runtime without Reflection.Emit metadata must still run scripts.
                collecting = null;
                UnityEngine.Debug.LogWarning("[VZCode] Cannot map script locations: " + ex.Message);
            }
        }

        internal static bool TryLocate(Exception error, out string file, out int line, out string key)
        {
            file = key = null;
            line = 0;
            var trace = new StackTrace(error, false);
            foreach (var frame in trace.GetFrames() ?? Array.Empty<StackFrame>())
            {
                var method = frame.GetMethod();
                var type = method?.DeclaringType;
                if (type == null || !Locations.TryGetValue(type.Assembly, out var map) ||
                    !map.Methods.TryGetValue(method.MetadataToken, out var points)) continue;

                int offset = frame.GetILOffset();
                for (int j = points.Count - 1; j >= 0; j--)
                {
                    if (points[j].Offset > offset) continue;
                    int row = points[j].Row;
                    foreach (var source in map.Files)
                    {
                        if (row < source.BaseLine || row >= source.EndLine) continue;
                        file = source.ClassName;
                        line = row - source.BaseLine + 1;
                        key = source.SourceKey;
                        return true;
                    }
                    break;
                }
            }
            return false;
        }
    }
}
