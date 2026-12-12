namespace Assets.Scripts.Vizzy
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Reflection;
    using System.Runtime.CompilerServices;
    using System.Security.Cryptography;
    using System.Text;
    using Mono.CSharp;
    using ModApi.Craft.Program;
    using ModApi.Craft.Program.Expressions;

    /// <summary>
    /// Compiles a C# expression definition's full source file with Mono.CSharp, caches the
    /// resulting type, and invokes its entry method. The source is compiled exactly as
    /// entered: no usings, namespaces, classes or methods are added by the compiler.
    /// </summary>
    public static class CSharpExpressionCompiler
    {
        /// <summary>
        /// Helper source appended to every compilation. It is compiled together with the
        /// user expressions (so it needs no extra assembly reference) and provides the
        /// unit conversions used by the snippets: VzCodeMath.ToRadians / ToDegrees.
        /// </summary>
        private const string BuiltInSource =
            "\npublic static class VzCodeMath\n" +
            "{\n" +
            "    public static double ToRadians(double degrees)\n" +
            "    {\n" +
            "        return degrees * 0.017453292519943295769236907684886;\n" +
            "    }\n" +
            "\n" +
            "    public static double ToDegrees(double radians)\n" +
            "    {\n" +
            "        return radians * 57.295779513082320876798154814105;\n" +
            "    }\n" +
            "}\n";

        private sealed class CompiledExpression
        {
            // Keeps the evaluator (and its dynamic assembly) alive for the lifetime of
            // the compiled type.
            public Evaluator Evaluator { get; private set; }

            public Type Type { get; private set; }

            public MethodInfo Method { get; private set; }

            public CompiledExpression(Evaluator evaluator, Type type, MethodInfo method)
            {
                Evaluator = evaluator;
                Type = type;
                Method = method;
            }

            public object InvokeRaw(IThreadContext context)
            {
                object instance = Method.IsStatic ? null : Activator.CreateInstance(Type);
                return Method.Invoke(instance, new object[] { context });
            }
        }

        public sealed class ExpressionSource
        {
            public string Code;
            public string ClassName;
            public string MethodName;

            public ExpressionSource(string code, string className, string methodName)
            {
                Code = code ?? string.Empty;
                ClassName = className ?? string.Empty;
                MethodName = methodName ?? string.Empty;
            }
        }

        private sealed class ProgramCompilation
        {
            public Evaluator Evaluator;
            public Dictionary<string, Type> Types = new Dictionary<string, Type>(StringComparer.Ordinal);
            public string Error;
        }

        private static readonly object Sync = new object();
        private static readonly Dictionary<string, CompiledExpression> Cache =
            new Dictionary<string, CompiledExpression>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> Errors =
            new Dictionary<string, string>(StringComparer.Ordinal);

        private static List<ExpressionSource> _programSources = new List<ExpressionSource>();
        private static ProgramCompilation _program;
        private static string _programSignature;

        /// <summary>
        /// Compilations of individual flight programs, keyed by the program instance.
        /// A craft can contain many parts and therefore many flight programs, so a single
        /// static "current program" is not enough: every program keeps its own shared
        /// compilation, and the evaluation uses the program of its thread context.
        /// A weak table keeps a compilation alive only while its program is alive.
        /// </summary>
        private static readonly ConditionalWeakTable<FlightProgram, ProgramCompilation>
            ProgramCompilations = new ConditionalWeakTable<FlightProgram, ProgramCompilation>();

        /// <summary>
        /// Cached field used to read the flight program from a thread context. The game does
        /// not expose it on <see cref="IThreadContext"/>.
        /// </summary>
        private static FieldInfo _threadContextProgramField;

        private static bool _threadContextProgramFieldResolved;

        /// <summary>
        /// Compiles the code if necessary and returns the compiled entry point. On failure
        /// <paramref name="error"/> contains the compiler diagnostics.
        /// </summary>
        private static CompiledExpression GetOrCompile(
            string code,
            string className,
            string methodName,
            out string error)
        {
            error = null;

            if (string.IsNullOrEmpty(code))
            {
                error = "Code is empty.";
                return null;
            }

            if (string.IsNullOrEmpty(className) || string.IsNullOrEmpty(methodName))
            {
                error = "Class name and method name are required.";
                return null;
            }

            string key = ComputeKey(code, className, methodName);

            lock (Sync)
            {
                CompiledExpression compiled;
                if (Cache.TryGetValue(key, out compiled))
                {
                    return compiled;
                }

                string cachedError;
                if (Errors.TryGetValue(key, out cachedError))
                {
                    error = cachedError;
                    return null;
                }

                try
                {
                    compiled = CompileInternal(code, className, methodName, out error);
                }
                catch (Exception ex)
                {
                    error = "Compiler failed: " + ex;
                    compiled = null;
                }

                if (compiled != null)
                {
                    Cache[key] = compiled;
                }
                else
                {
                    if (string.IsNullOrEmpty(error))
                    {
                        error = "Unknown compile error.";
                    }

                    Errors[key] = error;
                }

                return compiled;
            }
        }

        /// <summary>
        /// Registers all C# definitions of a flight program so they can be compiled into
        /// one shared assembly. This is what allows one expression class to reference
        /// another expression class directly.
        /// </summary>
        public static void SetProgram(FlightProgram program)
        {
            SetProgramSources(CollectSources(program));
        }

        /// <summary>
        /// Registers and compiles a flight program. Called when a flight program starts so
        /// compiler diagnostics are written to the player log instead of showing up during
        /// the first in-flight evaluation. Every program keeps its own compilation because a
        /// craft has one flight program per part.
        /// </summary>
        public static void Register(FlightProgram program)
        {
            if (program == null)
            {
                return;
            }

            lock (Sync)
            {
                SetProgram(program);

                ProgramCompilation compilation = GetProgramCompilation(program);
                if (!string.IsNullOrEmpty(compilation.Error))
                {
                    UnityEngine.Debug.LogError(
                        "[VizzyCode] C# definitions failed to compile:\n" + compilation.Error);
                    return;
                }

                foreach (CustomExpression expression in program.CustomExpressions)
                {
                    CustomCSharpExpression csharp = expression as CustomCSharpExpression;
                    if (csharp == null || string.IsNullOrEmpty(csharp.ClassName))
                    {
                        continue;
                    }

                    string error = Validate(
                        compilation,
                        new ExpressionSource(csharp.Code, csharp.ClassName, csharp.MethodName));

                    if (!string.IsNullOrEmpty(error))
                    {
                        UnityEngine.Debug.LogError(
                            "[VizzyCode] C# expression '" + csharp.Name + "': " + error);
                    }
                }
            }
        }

        /// <summary>
        /// Collects the C# definitions of a flight program. A craft usually has one
        /// flight program per part, so definitions only ever reference classes that live
        /// in the same program.
        /// </summary>
        private static List<ExpressionSource> CollectSources(FlightProgram program)
        {
            List<ExpressionSource> sources = new List<ExpressionSource>();
            if (program != null)
            {
                foreach (CustomExpression expression in program.CustomExpressions)
                {
                    CustomCSharpExpression csharp = expression as CustomCSharpExpression;
                    if (csharp != null && !string.IsNullOrEmpty(csharp.ClassName))
                    {
                        sources.Add(new ExpressionSource(
                            csharp.Code,
                            csharp.ClassName,
                            csharp.MethodName));
                    }
                }
            }

            return sources;
        }

        public static void SetProgramSources(IEnumerable<ExpressionSource> sources)
        {
            List<ExpressionSource> list = new List<ExpressionSource>();
            if (sources != null)
            {
                foreach (ExpressionSource source in sources)
                {
                    if (source == null || string.IsNullOrEmpty(source.ClassName))
                    {
                        continue;
                    }

                    list.Add(new ExpressionSource(source.Code, source.ClassName, source.MethodName));
                }
            }

            lock (Sync)
            {
                string newSignature = ComputeSignature(list);
                if (newSignature == _programSignature && _program != null)
                {
                    return;
                }

                _programSources = list;
                _programSignature = newSignature;
                _program = null;

                if (list.Count > 0)
                {
                    StringBuilder names = new StringBuilder();
                    foreach (ExpressionSource source in list)
                    {
                        if (names.Length > 0)
                        {
                            names.Append(", ");
                        }

                        names.Append(source.ClassName);
                    }

                    UnityEngine.Debug.Log("[VizzyCode] registered " + list.Count +
                        " C# definition(s): " + names);
                }
            }
        }

        /// <summary>
        /// Compiles the current definition together with all other definitions of the
        /// program and returns diagnostics. This is used by the editor's Compile button
        /// so that references to another expression class are resolved.
        /// </summary>
        public static string CheckProgram(
            FlightProgram program,
            string code,
            string className,
            string methodName)
        {
            if (string.IsNullOrEmpty(className))
            {
                return "类名不能为空。";
            }

            List<ExpressionSource> sources = GetSources(program);
            List<ExpressionSource> overridden = OverrideSources(
                sources, code, className, methodName);

            lock (Sync)
            {
                ProgramCompilation compilation = CompileProgram(overridden);
                if (!string.IsNullOrEmpty(compilation.Error))
                {
                    return compilation.Error;
                }

                return Validate(compilation, new ExpressionSource(code, className, methodName));
            }
        }

        /// <summary>
        /// Compiles the definition and returns null on success or the diagnostics on failure.
        /// </summary>
        public static string Check(string code, string className, string methodName)
        {
            lock (Sync)
            {
                if (_programSources.Count > 0)
                {
                    ExpressionSource exact = _programSources.FirstOrDefault(source =>
                        string.Equals(source.ClassName, className, StringComparison.Ordinal) &&
                        string.Equals(source.Code, code, StringComparison.Ordinal) &&
                        string.Equals(source.MethodName ?? string.Empty, methodName ?? string.Empty, StringComparison.Ordinal));

                    if (exact != null)
                    {
                        ProgramCompilation program = GetProgramCompilation();
                        if (!string.IsNullOrEmpty(program.Error))
                        {
                            return program.Error;
                        }

                        return Validate(program, exact);
                    }

                    ProgramCompilation overridden = CompileProgram(
                        OverrideSources(_programSources, code, className, methodName));
                    if (!string.IsNullOrEmpty(overridden.Error))
                    {
                        return overridden.Error;
                    }

                    return Validate(overridden, new ExpressionSource(code, className, methodName));
                }
            }

            string error;
            GetOrCompile(code, className, methodName, out error);
            return error;
        }

        /// <summary>
        /// Invokes a compiled definition with the given Vizzy context.
        /// </summary>
        public static ExpressionResult Evaluate(
            string code,
            string className,
            string methodName,
            IThreadContext context)
        {
            return ToExpressionResult(InvokeRaw(code, className, methodName, context));
        }

        /// <summary>
        /// Invokes a compiled definition and returns its raw return value, so the caller can
        /// detect iterator/coroutine entry points (IEnumerable / IEnumerator).
        /// </summary>
        public static object InvokeRaw(
            string code,
            string className,
            string methodName,
            IThreadContext context)
        {
            Type type = null;
            lock (Sync)
            {
                FlightProgram liveProgram = GetProgram(context);
                if (liveProgram != null)
                {
                    // Use the program that actually owns this thread. It may be a different
                    // part of the craft than the program registered last (a craft has one
                    // program per part), so each program keeps its own compilation.
                    ProgramCompilation compilation = GetProgramCompilation(liveProgram);
                    if (!string.IsNullOrEmpty(compilation.Error))
                    {
                        throw new ProgramException("C# compile failed: " + compilation.Error);
                    }

                    compilation.Types.TryGetValue(className, out type);
                }
                else if (_programSources.Count > 0)
                {
                    ProgramCompilation program = GetProgramCompilation();
                    if (!string.IsNullOrEmpty(program.Error))
                    {
                        throw new ProgramException("C# compile failed: " + program.Error);
                    }

                    if (!program.Types.TryGetValue(className, out type))
                    {
                        throw new ProgramException("C# class was not found: " + className);
                    }
                }
            }

            if (type != null)
            {
                MethodInfo method = FindEntryMethod(type, methodName);
                if (method == null)
                {
                    throw new ProgramException(
                        "C# method was not found: " + className + "." + methodName);
                }

                return InvokeMethodRaw(type, method, context);
            }

            string error;
            CompiledExpression compiled = GetOrCompile(code, className, methodName, out error);
            if (compiled == null)
            {
                throw new ProgramException("C# compile failed: " + error);
            }

            return compiled.InvokeRaw(context);
        }

        /// <summary>Converts a user method's return value to an ExpressionResult.</summary>
        public static ExpressionResult ToExpressionResult(object value)
        {
            ExpressionResult result = value as ExpressionResult;
            if (result != null)
            {
                return result;
            }

            result = new ExpressionResult();
            if (value != null)
            {
                try
                {
                    result.NumberValue = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                }
                catch (Exception)
                {
                    result.NumberValue = 0.0;
                }
            }

            return result;
        }

        private static List<ExpressionSource> GetSources(FlightProgram program)
        {
            return CollectSources(program);
        }

        /// <summary>
        /// Returns the flight program that owns the given thread context, or null when it
        /// cannot be determined. The program is a private field on the game's
        /// <see cref="ThreadContext"/> and is not part of <see cref="IThreadContext"/>.
        /// </summary>
        private static FlightProgram GetProgram(IThreadContext context)
        {
            ThreadContext threadContext = context as ThreadContext;
            if (threadContext == null)
            {
                return null;
            }

            try
            {
                if (!_threadContextProgramFieldResolved)
                {
                    _threadContextProgramField = typeof(ThreadContext).GetField(
                        "_flightProgram",
                        BindingFlags.Instance | BindingFlags.NonPublic);
                    _threadContextProgramFieldResolved = true;
                }

                if (_threadContextProgramField == null)
                {
                    return null;
                }

                return _threadContextProgramField.GetValue(threadContext) as FlightProgram;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// Returns the shared compilation of the given flight program, compiling it on
        /// first use. Each program is compiled once; definitions of different programs
        /// never end up in the same assembly, which matches how the game scopes them.
        /// </summary>
        private static ProgramCompilation GetProgramCompilation(FlightProgram program)
        {
            ProgramCompilation compilation;
            if (ProgramCompilations.TryGetValue(program, out compilation))
            {
                return compilation;
            }

            compilation = CompileProgram(CollectSources(program));
            ProgramCompilations.Add(program, compilation);
            return compilation;
        }

        /// <summary>
        /// Builds a stable signature of a set of definitions, used to detect whether the
        /// currently registered program (editor/diagnostic path) changed.
        /// </summary>
        private static string ComputeSignature(IEnumerable<ExpressionSource> sources)
        {
            StringBuilder signature = new StringBuilder();
            foreach (ExpressionSource source in sources)
            {
                signature.Append(source.ClassName).Append('\u001f')
                    .Append(source.MethodName).Append('\u001f')
                    .Append(source.Code).Append('\u001e');
            }

            return signature.ToString();
        }

        private static ProgramCompilation GetProgramCompilation()
        {
            if (_program != null)
            {
                return _program;
            }

            _program = CompileProgram(_programSources);
            return _program;
        }

        private static List<ExpressionSource> OverrideSources(
            IEnumerable<ExpressionSource> sources,
            string code,
            string className,
            string methodName)
        {
            List<ExpressionSource> result = new List<ExpressionSource>();
            bool replaced = false;
            foreach (ExpressionSource source in sources)
            {
                if (string.Equals(source.ClassName, className, StringComparison.Ordinal))
                {
                    result.Add(new ExpressionSource(code, className, methodName));
                    replaced = true;
                }
                else
                {
                    result.Add(source);
                }
            }

            if (!replaced)
            {
                result.Add(new ExpressionSource(code, className, methodName));
            }

            return result;
        }

        private static ProgramCompilation CompileProgram(IList<ExpressionSource> sources)
        {
            ProgramCompilation result = new ProgramCompilation();
            if (sources == null || sources.Count == 0)
            {
                return result;
            }

            StringWriter diagnostics = new StringWriter();
            ConsoleReportPrinter printer = new ConsoleReportPrinter(diagnostics);
            CompilerContext compilerContext = new CompilerContext(new CompilerSettings(), printer);
            Evaluator evaluator = new Evaluator(compilerContext);

            try
            {
                AddReferences(evaluator);
                string combined = CombineSources(sources) + BuiltInSource;
                string compileResult = evaluator.Compile(combined, out _);
                if (printer.ErrorsCount > 0 || !string.IsNullOrEmpty(compileResult))
                {
                    result.Error = FormatDiagnostics(diagnostics.ToString(), compileResult);
                    return result;
                }

                foreach (ExpressionSource source in sources)
                {
                    object typeObject;
                    try
                    {
                        typeObject = evaluator.Evaluate("typeof(" + source.ClassName + ")");
                    }
                    catch (Exception ex)
                    {
                        result.Error = "Class lookup failed for '" + source.ClassName +
                            "': " + ex.Message;
                        return result;
                    }

                    Type type = typeObject as Type;
                    if (type == null)
                    {
                        result.Error = "Class was not found: " + source.ClassName;
                        return result;
                    }

                    result.Types[source.ClassName] = type;
                }

                result.Evaluator = evaluator;
                return result;
            }
            catch (Exception ex)
            {
                result.Error = "Compiler failed: " + ex.Message;
                return result;
            }
        }

        private static string CombineSources(IEnumerable<ExpressionSource> sources)
        {
            HashSet<string> usings = new HashSet<string>(StringComparer.Ordinal);
            StringBuilder body = new StringBuilder();

            foreach (ExpressionSource source in sources)
            {
                string code = (source.Code ?? string.Empty).Replace("\r\n", "\n");
                string[] lines = code.Split('\n');
                bool header = true;

                // The collected usings are emitted once at the top of the combined
                // file, which would shift every diagnostic by that header. Reset the
                // reported line number at the start of every source instead, so the
                // problems panel shows the line the user actually edited.
                body.AppendLine("#line 1");

                foreach (string line in lines)
                {
                    string trimmed = line.Trim();
                    if (header)
                    {
                        if (trimmed.Length == 0 ||
                            trimmed.StartsWith("//", StringComparison.Ordinal) ||
                            trimmed.StartsWith("/*", StringComparison.Ordinal) ||
                            trimmed.StartsWith("*", StringComparison.Ordinal) ||
                            trimmed.StartsWith("#", StringComparison.Ordinal))
                        {
                            body.AppendLine(line);
                            continue;
                        }

                        if (trimmed.StartsWith("using ", StringComparison.Ordinal) &&
                            trimmed.EndsWith(";", StringComparison.Ordinal))
                        {
                            usings.Add(trimmed);
                            // Keep the line count identical to the editor so compiler
                            // diagnostics map back to the line numbers the user sees.
                            body.AppendLine();
                            continue;
                        }

                        header = false;
                    }

                    body.AppendLine(line);
                }

                body.AppendLine();
            }

            StringBuilder combined = new StringBuilder();
            foreach (string value in usings)
            {
                combined.AppendLine(value);
            }

            combined.AppendLine();
            combined.Append(body);
            return combined.ToString();
        }

        private static string Validate(ProgramCompilation compilation, ExpressionSource source)
        {
            if (!string.IsNullOrEmpty(compilation.Error))
            {
                return compilation.Error;
            }

            Type type;
            if (!compilation.Types.TryGetValue(source.ClassName, out type))
            {
                return "类不存在：" + source.ClassName;
            }

            if (string.IsNullOrEmpty(source.MethodName))
            {
                return null;
            }

            MethodInfo method = FindEntryMethod(type, source.MethodName);
            if (method == null)
            {
                return "方法不存在：" + source.ClassName + "." + source.MethodName +
                    "，它必须是 public、接收一个 IThreadContext 参数并返回非 void。";
            }

            return null;
        }

        private static MethodInfo FindEntryMethod(Type type, string methodName)
        {
            if (type == null || string.IsNullOrEmpty(methodName))
            {
                return null;
            }

            return type
                .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)
                .FirstOrDefault(m => m.Name == methodName &&
                    m.GetParameters().Length == 1 &&
                    m.ReturnType != typeof(void) &&
                    IsContextParameter(m.GetParameters()[0].ParameterType));
        }

        private static object InvokeMethodRaw(
            Type type,
            MethodInfo method,
            IThreadContext context)
        {
            object instance = method.IsStatic ? null : Activator.CreateInstance(type);
            return method.Invoke(instance, new object[] { context });
        }

        private static CompiledExpression CompileInternal(
            string code,
            string className,
            string methodName,
            out string error)
        {
            error = null;

            StringWriter diagnostics = new StringWriter();
            ConsoleReportPrinter printer = new ConsoleReportPrinter(diagnostics);
            CompilerContext compilerContext = new CompilerContext(new CompilerSettings(), printer);
            Evaluator evaluator = new Evaluator(compilerContext);
            AddReferences(evaluator);

            CompiledMethod compiledMethod;
            string compileResult;
            try
            {
                compileResult = evaluator.Compile(code + BuiltInSource, out compiledMethod);
            }
            catch (Exception ex)
            {
                error = "Compiler failed: " + ex.Message;
                return null;
            }

            if (printer.ErrorsCount > 0 || !string.IsNullOrEmpty(compileResult))
            {
                error = FormatDiagnostics(diagnostics.ToString(), compileResult);
                return null;
            }

            Type type;
            int errorsBeforeTypeLoad = printer.ErrorsCount;
            try
            {
                object typeObject = evaluator.Evaluate("typeof(" + className + ")");
                type = typeObject as Type;
            }
            catch (Exception ex)
            {
                error = "Class lookup failed: " + ex.Message;
                return null;
            }

            if (printer.ErrorsCount > errorsBeforeTypeLoad)
            {
                error = FormatDiagnostics(diagnostics.ToString(), null);
                return null;
            }

            if (type == null)
            {
                error = "Class '" + className + "' was not found in the compiled source.";
                return null;
            }

            MethodInfo method = type
                .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)
                .FirstOrDefault(m =>
                    m.Name == methodName &&
                    m.GetParameters().Length == 1 &&
                    m.ReturnType != typeof(void) &&
                    IsContextParameter(m.GetParameters()[0].ParameterType));

            if (method == null)
            {
                error = "Method '" + methodName +
                    "(IThreadContext)' was not found on class '" + className +
                    "'. It must be public, take one IThreadContext parameter and return a value.";
                return null;
            }

            return new CompiledExpression(evaluator, type, method);
        }

        private static bool IsContextParameter(Type parameterType)
        {
            return parameterType == typeof(object) ||
                parameterType.IsAssignableFrom(typeof(IThreadContext)) ||
                typeof(IThreadContext).IsAssignableFrom(parameterType);
        }

        private static void AddReferences(Evaluator evaluator)
        {
            HashSet<string> referenced = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // Mono.CSharp's dynamic loader already imports the runtime corlib and its
            // default assemblies (including System.Core). Referencing them again makes
            // types such as System.Math resolve twice and every Math.* call fails with
            // CS0433 ("The imported type 'System.Math' is defined multiple times"), so
            // only the game and mod assemblies are added here.
            ReferenceAssembly(evaluator, typeof(IThreadContext).Assembly, referenced);
            ReferenceAssembly(evaluator, typeof(Vz).Assembly, referenced);
            ReferenceAssembly(evaluator, typeof(UnityEngine.Vector3).Assembly, referenced);

            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly == null || assembly.IsDynamic)
                {
                    continue;
                }

                string name = assembly.GetName().Name;
                if (name == "SimpleRockets2" ||
                    name == "ModApi" ||
                    name == "System.Xml" ||
                    name == "System.Xml.Linq" ||
                    // ALGLIB (convex QP / L-BFGS) ships as a separate plugin assembly.
                    name == "alglib408gpl_net2" ||
                    name.StartsWith("UnityEngine.", StringComparison.Ordinal))
                {
                    ReferenceAssembly(evaluator, assembly, referenced);
                }
            }
        }

        private static void ReferenceAssembly(
            Evaluator evaluator,
            Assembly assembly,
            HashSet<string> referenced)
        {
            if (assembly == null || assembly.IsDynamic)
            {
                return;
            }

            string name = assembly.GetName().Name;
            if (!referenced.Add(name))
            {
                return;
            }

            try
            {
                evaluator.ReferenceAssembly(assembly);
            }
            catch (Exception)
            {
                // Assemblies without a loadable location (for example assemblies loaded
                // from bytes by the mod loader) cannot be referenced; skip them.
            }
        }

        private static string FormatDiagnostics(string diagnostics, string compileResult)
        {
            List<string> errors = new List<string>();
            if (!string.IsNullOrEmpty(diagnostics))
            {
                foreach (string line in diagnostics.Split('\n'))
                {
                    if (line.IndexOf("error CS", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        errors.Add(line.Trim());
                    }
                }
            }

            if (errors.Count == 0 && !string.IsNullOrEmpty(compileResult))
            {
                errors.Add(compileResult.Trim());
            }

            if (errors.Count == 0 && !string.IsNullOrEmpty(diagnostics))
            {
                errors.Add(diagnostics.Trim());
            }

            if (errors.Count == 0)
            {
                errors.Add("Unknown compile error.");
            }

            return string.Join("\n", errors.Take(8));
        }

        private static string ComputeKey(string code, string className, string methodName)
        {
            string text = code + "\n// class=" + className + " method=" + methodName +
                " api=" + typeof(IThreadContext).Assembly.GetName().Version;
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                StringBuilder builder = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash)
                {
                    builder.Append(b.ToString("x2"));
                }

                return builder.ToString();
            }
        }
    }
}
