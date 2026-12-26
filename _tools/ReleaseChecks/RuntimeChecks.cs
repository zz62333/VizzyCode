#if UNITY_EDITOR
namespace Assets.Scripts.Vizzy
{
    using System;
    using System.Reflection;
    using Source = CSharpExpressionCompiler.ExpressionSource;

    internal static class RuntimeChecks
    {
        // Run in a disposable project. The script exceptions here are intentional.
        internal static void Run(Action<bool, string> check)
        {
            const string helper = "using System;\r\npublic class Helper {\r\n" +
                "  public static int Fail() {\r\n    int zero = 0;\r\n    return 1 / zero;\r\n  }\r\n}";
            try
            {
                foreach (string kind in new[] { "int", "System.Collections.IEnumerator", "async System.Threading.Tasks.Task<int>" })
                {
                    RuntimeErrors.Clear();
                    bool iterator = kind.Contains("IEnumerator");
                    string wait = iterator ? "yield return 0;" : kind.StartsWith("async") ? "await 0;" : "";
                    string code = "public class Caller {\n public static " + kind +
                        " Run(ModApi.Craft.Program.IThreadContext ctx) {\n " + wait + "\n " +
                        (iterator ? "yield return " : "return ") + "Helper.Fail();\n }\n}";
                    CSharpExpressionCompiler.SetProgramSources(new[] {
                        new Source(code, "Caller", "Run"), new Source(helper, "Helper", "") });
                    var script = new VZCodeCSharpExpression { Code = code, ClassName = "Caller", MethodName = "Run" };
                    script.Evaluate(null);
                    if (wait.Length != 0)
                    {
                        check(RuntimeErrors.History.Count == 0, "wait does not report an error " + kind);
                        script.Evaluate(null);
                    }
                    var item = RuntimeErrors.History[0];
                    check(item.ClassName == "Helper" && item.Line == 5 && item.Reason.Contains("DivideByZeroException")
                        && item.SourceKey == CSharpExpressionCompiler.RuntimeSourceKey(helper.Replace("\r\n", "\n")),
                        "cross-file original line and exception " + kind + " " + item.Location + " " + item.Reason);
                }

                RuntimeErrors.Clear();
                CSharpExpressionCompiler.SetProgramSources(null);
                var local = new VZCodeCSharpExpression { ClassName = "Solo", MethodName = "Run",
                    Code = "public class Solo {\npublic int Run(ModApi.Craft.Program.IThreadContext ctx) {\n" +
                        "throw new System.InvalidOperationException(\"<b>detail</b>\");\n}\n}" };
                local.Evaluate(null);
                local.Evaluate(null);
                var entry = RuntimeErrors.History[0];
                check(RuntimeErrors.History.Count == 1 && entry.Count == 2 && entry.Line == 3 &&
                    entry.Reason == "InvalidOperationException: <b>detail</b>", "standalone line and repeated error");
                RuntimeErrors.Report(new TargetInvocationException(new VizzyWaitException()), "Solo");
                check(RuntimeErrors.History.Count == 1, "ignore wrapped wait signal");
                for (int i = 0; i <= RuntimeErrors.Capacity; i++)
                    RuntimeErrors.Report(new Exception(i.ToString()), "Fallback");
                check(RuntimeErrors.History.Count == RuntimeErrors.Capacity && RuntimeErrors.History[0].Line == 0 &&
                    RuntimeErrors.History[0].Reason.EndsWith(RuntimeErrors.Capacity.ToString()), "bounded history, unknown line");
            }
            finally
            {
                RuntimeErrors.Clear();
                CSharpExpressionCompiler.SetProgramSources(null);
            }
        }
    }
}
#endif
