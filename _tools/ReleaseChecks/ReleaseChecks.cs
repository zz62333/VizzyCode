#if UNITY_EDITOR
namespace Assets.Scripts.Vizzy
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Xml.Linq;
    using Assets.Scripts.Vizzy.CodeUi;
    using Assets.Scripts.Vizzy.UI;
    using HarmonyLib;
    using ModApi.Craft.Program;
    using ModApi.Craft.Program.Expressions;
    using UnityEditor;
    using UnityEngine;
    using Compiler = CSharpExpressionCompiler;
    using Source = CSharpExpressionCompiler.ExpressionSource;

    // Copy to the editor assembly of a disposable test project. Never ship the test hooks.
    internal static class ReleaseChecks
    {
        private static Action<bool, string> Check;
        internal static void Run(Action<bool, string> assert)
        {
            Check = assert;
            var data = new SerializedObject(AssetDatabase.LoadMainAssetAtPath("Assets/ModData.asset"));
            foreach (string field in new [] { "_description", "_steamDescription" })
                Check(data.FindProperty(field).stringValue.Contains("没有沙箱"), "C# warning " + field);

            var harmony = new Harmony("vzcode.tests.release");
            try
            {
                harmony.CreateClassProcessor(typeof(DraftOwner)).Patch();
                harmony.CreateClassProcessor(typeof(LegacyVizzyStylePatch)).Patch();
                VizzyBlockRegistration.Register();
                CheckLegacy("VizzyCodeCSharpExpression", "VizzyCodeCSharpCall", "VizzyCodeLegacyBlock");
                CheckLegacy("CustomCSharpExpression", "CallCSharpExpressionInstruction", "CustomVizzyInstruction");
                CheckDuplicateBlockNames();
                CheckDrafts();
                CheckFormatting();
                CheckTemplates();
                RuntimeChecks.Run(Check);
                CheckCompiler();
            }
            finally { harmony.UnpatchAll(harmony.Id); }
        }

        private static void CheckLegacy(string definition, string instruction, string legacyBlock)
        {
            const string code = "// 中文 & < >\nclass Demo { }";
            var serializer = new ProgramSerializer();
            var program = new FlightProgram { Name = "Compatibility" };
            var expr = new VZCodeCSharpExpression {
                Name = "我的表达式", Code = code, ClassName = "Demo", MethodName = "Run",
                Style = "vizzycode-csharp-expression"
            };
            var call = new VZCodeCSharpCall { Style = "vizzycode-call-csharp-instruction" };
            var inner = new CallCustomExpression { Call = expr.Name, Style = "vizzycode-csharp-call" };
            inner.InitializeExpressions(new ProgramExpression[0]);
            call.InitializeExpressions(new ProgramExpression[] { inner });
            program.RootExpressions.Add(expr);
            program.RootInstructions.Add(call);
            program.RootInstructions.Add(new VZCodeLegacyBlock { Style = "vizzycode-vizzy-block" });
            var xml = serializer.SerializeFlightProgram(program);
            xml.Descendants("VZCodeCSharpExpression").Single().Name = definition;
            xml.Descendants("VZCodeCSharpCall").Single().Name = instruction;
            xml.Descendants("VZCodeLegacyBlock").Single().Name = legacyBlock;
            var loaded = serializer.DeserializeFlightProgram(XElement.Parse(xml.ToString()));
            var restored = loaded.CustomExpressions.Single() as VZCodeCSharpExpression;
            var link = loaded.RootInstructions[0].Expressions[0] as CallCustomExpression;
            Check(restored != null && restored.Name == expr.Name && restored.Code == code &&
                restored.ClassName == "Demo" && restored.MethodName == "Run" &&
                restored.Style == VizzyBlockRegistration.CSharpBlockStyleId, definition + " restored");
            Check(loaded.RootInstructions[0] is VZCodeCSharpCall &&
                loaded.RootInstructions[0].Style == VizzyBlockRegistration.CSharpCallStyleId &&
                link != null && link.Call == expr.Name && link.Style == VizzyBlockRegistration.CSharpCallBlockStyleId,
                instruction + " nested call and style restored");
            Check(loaded.RootInstructions[1] is VZCodeLegacyBlock &&
                loaded.RootInstructions[1].Style == VizzyBlockRegistration.StyleId, legacyBlock + " restored");
            var saved = serializer.SerializeFlightProgram(loaded);
            Check(saved.Descendants("VZCodeCSharpExpression").Count() == 1 &&
                saved.Descendants("VZCodeCSharpCall").Count() == 1 && saved.Descendants("VZCodeLegacyBlock").Count() == 1 &&
                !saved.ToString().Contains("vizzycode-"), definition + " canonical output");
            var again = serializer.DeserializeFlightProgram(saved);
            Check(((VZCodeCSharpExpression)again.CustomExpressions.Single()).Code == code &&
                ((CallCustomExpression)again.RootInstructions[0].Expressions[0]).Call == expr.Name,
                definition + " reload after saving");
        }

        private static void CheckDuplicateBlockNames()
        {
            var program = new FlightProgram();
            var original = new VZCodeCSharpExpression { Name = "Launch", Code = "class Launch {}" };
            program.AddCustomExpression(original);
            program.AddCustomExpression(new CustomExpression { Name = "原版表达式" });
            string limit = new string('A', VizzyBlockCreateUi.MaxNameLength);
            program.AddCustomExpression(new CustomExpression { Name = limit });

            var root = new GameObject("Block creation checks");
            root.SetActive(false);
            try
            {
                var ui = root.AddComponent<VizzyUIScript>();
                AccessTools.PropertySetter(typeof(VizzyUIScript), "FlightProgram").Invoke(ui, new object[] { program });
                foreach (string input in new[] { "Launch", " launch ", "La[]unch", "原版表达式", limit + "B" })
                {
                    var result = VizzyBlockCreateUi.CreateDefinition(ui, input, out bool duplicate);
                    Check(result == null && duplicate, "reject duplicate block " + input);
                }
                Check(VizzyBlockCreateUi.CreateDefinition(ui, "  ", out bool exists) == null && !exists,
                    "ignore blank block name");
                Check(program.CustomExpressions.Count == 3 && original.Name == "Launch" && original.Code == "class Launch {}",
                    "rejected creations leave definitions intact");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void CheckDrafts()
        {
            var program = new FlightProgram { Name = "P" };
            var expr = new VZCodeCSharpExpression { Name = "X", ClassName = "X", Code = "class X {}" };
            program.AddCustomExpression(expr);
            string key = DraftOwner.ScopeKey("A", "", "parts", 3, program);
            string other = DraftOwner.ScopeKey("B", "", "parts", 3, program);
            Check(key != other && key != DraftOwner.ScopeKey("A", "", "parts2", 3, program), "different craft");
            Check(key != DraftOwner.ScopeKey("A", "", "parts", 4, program), "different part");
            program.Name = "Q";
            Check(key != DraftOwner.ScopeKey("A", "", "parts", 3, program), "different program");
            program.Name = "P";
            Check(key == DraftOwner.ScopeKey("A", "", "parts", 3, program), "repeat open");
            expr.Code += " // external edit";
            Check(key != DraftOwner.ScopeKey("A", "", "parts", 3, program), "external change protected");
            Check(DraftOwner.GetScope(program) == DraftOwner.GetScope(program) &&
                DraftOwner.GetScope(program) != DraftOwner.GetScope(new FlightProgram()), "session-only owners");
            var draft = new StoredDraft {
                Origin = EditorDraftStore.Key("X", "X", "Eval", "class X {}"),
                ClassName = "NewName", BlockName = "New|Name", MethodName = "Eval", Code = "草稿\n"
            };
            var dir = Path.Combine(Directory.GetCurrentDirectory(), "DraftStoreTest", Guid.NewGuid().ToString("N"));
            string path = Path.Combine(dir, "backup.txt");
            EditorDraftStore.Write(path, key, new [] {draft});
            draft.Code += "// second write";
            EditorDraftStore.Write(path, key, new [] {draft});
            string text = File.ReadAllText(path);
            var restored = EditorDraftStore.Deserialize(key, text + draft.Origin + "|#|#|#|#\n").Single();
            Check(restored.Origin == draft.Origin && restored.Code == draft.Code && restored.BlockName == draft.BlockName &&
                restored.ClassName == draft.ClassName && Directory.GetFiles(dir).Length == 1, "rename, replace, skip corrupt row");
            Check(EditorDraftStore.Deserialize(other, text).Count == 0 &&
                EditorDraftStore.Deserialize(key, "VZCODE_DRAFTS_1\nQQ==|QQ==|QQ==|QQ==").Count == 0, "foreign and unscoped draft ignored");
        }

        private static void CheckFormatting()
        {
            string[] samples = {
                "@\"opening  \r\n    {\r\n    \r\n\r\n\r\n\r\n \t  }\"\"end\"",
                "$@\"a  \n\t{{ {1 + 2} }}\n  b\"",
                "@$\"x   \n {{ }} \n  z\"",
                "\"\"\"\r\n   raw {  }\r\n    \r\n\r\n\r\n   \"\"\"",
                "$$\"\"\"\n    {{1}}\n   \t  \n    \"\"\"",
                "/*   \r\n  comment\n   \n    */ @\"a\rb\""
            };
            for (int index = 0; index < samples.Length; index++)
            {
                var formatted = CodeFormatter.Format("class A {\n  string s = " + samples[index] + ";\nint v;\n}\n");
                Check(formatted.Contains(samples[index]) && formatted.Contains("\n    int v;\n") &&
                    formatted == CodeFormatter.Format(formatted), "multiline content and indentation " + index);
            }
            string incomplete = "@\"start  \r\n  \r\n \t ";
            Check(CodeFormatter.Format("string s = " + incomplete).EndsWith(incomplete), "unfinished literal preserves whitespace");
        }

        private static void CheckTemplates()
        {
            bool previous = L.English;
            try
            {
                foreach (bool english in new[] { false, true })
                {
                    L.English = english;
                    var templates = CodeTemplates.All;
                    var sources = templates.Select(t => new Source(
                        CodeTemplates.Render(t, t.SuggestedClassName + "2", "Run"),
                        t.SuggestedClassName + "2", "Run")).ToArray();
                    Check(sources.Length == 8, "eight built-in templates");
                    foreach (var source in sources)
                    {
                        string error = Compiler.CheckSources(null, source);
                        Check(error == null && CodeDiagnostics.Check(source.Code).Count == 0,
                            "standalone " + source.ClassName + " " + error);
                    }
                    string combined = Compiler.CheckSources(sources, sources[0]);
                    Check(combined == null, "combined templates " + combined);
                    Compiler.SetProgramSources(sources);
                    var demo = sources.Single(s => s.ClassName == "MathNetDemo2");
                    object speed = Compiler.InvokeRaw(demo.Code, demo.ClassName, demo.MethodName, null);
                    Check(Math.Abs((double)speed - 1.8) < 1e-8, "MathNet fitted climb speed");
                }
            }
            finally
            {
                Compiler.SetProgramSources(null);
                L.English = previous;
            }
        }

        private static int Assemblies => AppDomain.CurrentDomain.GetAssemblies().Length;
        private static Source Example(int n) => new Source(
            "public class ReleaseSample { public double Run(ModApi.Craft.Program.IThreadContext ctx) { return " +
            n + "; } }", "ReleaseSample", "Run");

        private static void CheckCompiler()
        {
            string error;
            var source = Example(1);
            var lib = new Source("public class SampleLib { }", "SampleLib", "");
            var sources = new [] {source, lib};
            Check(Compiler.CheckSources(sources, source) == null, "multi-class compile");
            int count = Assemblies;
            bool repeated = true;
            for (int i = 0; i < 1000; i++)
                repeated &= Compiler.TryCheckSources(sources, i % 2 == 0 ? source : lib, true, out error) && error == null;
            Check(repeated && Assemblies == count, "1000 cached checks across two tabs add no assemblies");
            var invalid = new Source("public class ErrorDemo { public int x = UNKNOWN; }", "ErrorDemo", "");
            error = Compiler.CheckSources(null, invalid);
            count = Assemblies;
            Check(!string.IsNullOrEmpty(error) && Compiler.CheckSources(null, invalid) == error && count == Assemblies,
                "failed diagnostics cached");
            var missing = new Source(source.Code, source.ClassName, "Missing");
            Check(!string.IsNullOrEmpty(Compiler.CheckSources(null, missing)), "method name invalidates cache");
            var fields = AccessTools.Field(typeof(Compiler), "_automaticCompilations");
            fields.SetValue(null, 0);
            count = Assemblies;
            long start = GC.GetTotalMemory(true);
            int compiled = 0;
            for (int i = 0; i < 140; i++)
            {
                var item = Example(i + 100);
                if (!Compiler.TryCheckSources(new [] { item, lib }, item, true, out error)) break;
                if (error != null) throw new Exception(error);
                compiled++;
            }
            int paused = Assemblies;
            long limit = GC.GetTotalMemory(true);
            Check(compiled == 128 && Compiler.AutoCompilePaused && paused - count <= 2 * compiled,
                "automatic limit and at most two emissions per two-file compile");
            Check(((System.Collections.IDictionary)AccessTools.Field(typeof(Compiler), "Checks").GetValue(null)).Count == 64,
                "bounded diagnostic cache");
            bool blocked = true;
            for (int i = 0; i < 1000; i++)
                blocked &= !Compiler.TryCheckSources(null, Example(i + 500), true, out error);
            Check(blocked && Assemblies == paused, "1000 new checks after pause add no assemblies");
            Debug.Log("[Release] auto=" + compiled + " assemblies=" + count + "/" + paused + "/" + Assemblies +
                " managedBytes=" + start + "/" + limit + "/" + GC.GetTotalMemory(true));
            Check(Compiler.TryCheckSources(null, Example(9000), false, out error) && error == null, "manual compile when paused");
            Compiler.ResumeAutoCompile();
            Check(Compiler.TryCheckSources(null, Example(9001), true, out error) && error == null, "explicit resume");
        }
    }
}
#endif
