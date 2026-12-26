namespace Assets.Scripts.Vizzy.CodeUi
{
    /// <summary>
    /// Built-in class templates for the editor's "new class" / template picker. The
    /// templates are plain source strings with {{CLASS}} and {{METHOD}} placeholders; the
    /// editor replaces them when creating a new C# expression definition.
    /// </summary>
    internal sealed class CodeTemplate
    {
        public readonly string Title;
        public readonly string SuggestedClassName;
        public readonly string Description;
        public readonly string Code;

        public CodeTemplate(
            string title,
            string suggestedClassName,
            string description,
            string code)
        {
            Title = title;
            SuggestedClassName = suggestedClassName;
            Description = description;
            Code = code;
        }
    }

    internal static class CodeTemplates
    {
        private const string CommonUsings =
            "using System;\n" +
            "using System.Globalization;\n" +
            "using System.IO;\n" +
            "using System.Text;\n" +
            "using System.Threading.Tasks;\n" +
            "using Assets.Scripts.Vizzy;\n" +
            "using ModApi.Craft.Program;\n" +
            "using UnityEngine;\n";

        public static CodeTemplate[] All => new CodeTemplate[]
        {
            new CodeTemplate(
                L.T("基础模板", "Basic"),
                "MyExpression",
                L.T("最小可运行表达式，返回 0", "Minimal expression that returns 0"),
                CommonUsings +
                "\n" +
                "public sealed class {{CLASS}}\n" +
                "{\n" +
                "    public async Task<double> {{METHOD}}(IThreadContext ctx)\n" +
                "    {\n" +
                "        await 0;\n" +
                "        return 0.0;\n" +
                "    }\n" +
                "}\n"),
            new CodeTemplate(
                L.T("遥测记录（CSV）", "CSV telemetry"),
                "TelemetryLogger",
                L.T("按 20Hz 记录 t/setpoint/actual/control/error 到 telemetry 目录", "Log t/setpoint/actual/control/error at 20 Hz in the telemetry folder"),
                CommonUsings +
                "\n" +
                "public sealed class {{CLASS}}\n" +
                "{\n" +
                "    private StreamWriter _writer;\n" +
                "\n" +
                "    public async Task<double> {{METHOD}}(IThreadContext ctx)\n" +
                "    {\n" +
                "        string dir = Path.Combine(Application.persistentDataPath, \"UserData\", \"DesignerTools\", \"VZCode\", \"telemetry\");\n" +
                "        Directory.CreateDirectory(dir);\n" +
                "        string file = Path.Combine(dir, \"flight_\" + DateTime.Now.ToString(\"yyyyMMdd_HHmmss\") + \".csv\");\n" +
                "        _writer = new StreamWriter(file, false, Encoding.UTF8);\n" +
                "        _writer.WriteLine(\"t,setpoint,actual,control,error\");\n" +
                "        double start = ctx.Craft.TimeSinceLaunch;\n" +
                "        double nextLog = 0.0;\n" +
                "        while (true)\n" +
                "        {\n" +
                "            double t = ctx.Craft.TimeSinceLaunch - start;\n" +
                "            if (t >= nextLog)\n" +
                "            {\n" +
                L.T("                double setpoint = 0.0;                                   // 改成你的目标值\n", "                double setpoint = 0.0;                                   // Target value\n") +
                L.T("                double actual = ctx.Craft.Data.AltitudeAboveGroundLevel; // 改成被控量\n", "                double actual = ctx.Craft.Data.AltitudeAboveGroundLevel; // Measured value\n") +
                L.T("                double control = ctx.Craft.Inputs.Throttle;              // 改成控制量\n", "                double control = ctx.Craft.Inputs.Throttle;              // Control input\n") +
                "                double error = setpoint - actual;\n" +
                "                _writer.WriteLine(\n" +
                "                    t.ToString(\"F3\", CultureInfo.InvariantCulture) + \",\" +\n" +
                "                    setpoint.ToString(\"F3\", CultureInfo.InvariantCulture) + \",\" +\n" +
                "                    actual.ToString(\"F3\", CultureInfo.InvariantCulture) + \",\" +\n" +
                "                    control.ToString(\"F3\", CultureInfo.InvariantCulture) + \",\" +\n" +
                "                    error.ToString(\"F3\", CultureInfo.InvariantCulture));\n" +
                "                _writer.Flush();\n" +
                "                nextLog = t + 0.05;\n" +
                "                if (t >= 120.0)\n" +
                "                {\n" +
                "                    break;\n" +
                "                }\n" +
                "            }\n" +
                "            await 0;\n" +
                "        }\n" +
                "        _writer.Close();\n" +
                "        return 0.0;\n" +
                "    }\n" +
                "}\n"),
            new CodeTemplate(
                L.T("PID 控制器 + 遥测", "PID and telemetry"),
                "PidController",
                L.T("高度保持 PID，将目标高度、实际高度和油门记录到 CSV", "Hold altitude and log the target, altitude and throttle to CSV"),
                CommonUsings +
                "\n" +
                "public sealed class {{CLASS}}\n" +
                "{\n" +
                "    private StreamWriter _writer;\n" +
                "    private double _integral;\n" +
                "    private double _lastError;\n" +
                "    private double _lastTime = -1.0;\n" +
                "\n" +
                "    public async Task<double> {{METHOD}}(IThreadContext ctx)\n" +
                "    {\n" +
                L.T("        double target = 1000.0;   // 目标高度（米）\n", "        double target = 1000.0;   // Altitude in meters\n") +
                "        double kp = 0.04;\n" +
                "        double ki = 0.005;\n" +
                "        double kd = 0.02;\n" +
                L.T("        double hover = 0.35;      // 悬停油门前馈，按载具调整\n", "        double hover = 0.35;      // Adjust hover throttle for your craft\n") +
                "        string dir = Path.Combine(Application.persistentDataPath, \"UserData\", \"DesignerTools\", \"VZCode\", \"telemetry\");\n" +
                "        Directory.CreateDirectory(dir);\n" +
                "        string file = Path.Combine(dir, \"pid_\" + DateTime.Now.ToString(\"yyyyMMdd_HHmmss\") + \".csv\");\n" +
                "        _writer = new StreamWriter(file, false, Encoding.UTF8);\n" +
                "        _writer.WriteLine(\"t,setpoint,actual,control,error\");\n" +
                "        double start = ctx.Craft.TimeSinceLaunch;\n" +
                "        double nextLog = 0.0;\n" +
                "        while (true)\n" +
                "        {\n" +
                "            double t = ctx.Craft.TimeSinceLaunch - start;\n" +
                "            double actual = ctx.Craft.Data.AltitudeAboveGroundLevel;\n" +
                "            double dt = _lastTime < 0.0 ? 0.0 : t - _lastTime;\n" +
                "            double error = target - actual;\n" +
                "            if (dt > 0.0)\n" +
                "            {\n" +
                "                _integral += error * dt;\n" +
                "                _integral = Math.Max(-500.0, Math.Min(500.0, _integral));\n" +
                "            }\n" +
                "            double derivative = dt > 0.0 ? (error - _lastError) / dt : 0.0;\n" +
                "            double output = hover + kp * error + ki * _integral + kd * derivative;\n" +
                "            double control = Math.Max(0.0, Math.Min(1.0, output));\n" +
                "            ctx.Craft.Inputs.Throttle = (float)control;\n" +
                "            if (t >= nextLog)\n" +
                "            {\n" +
                "                _writer.WriteLine(\n" +
                "                    t.ToString(\"F3\", CultureInfo.InvariantCulture) + \",\" +\n" +
                "                    target.ToString(\"F3\", CultureInfo.InvariantCulture) + \",\" +\n" +
                "                    actual.ToString(\"F3\", CultureInfo.InvariantCulture) + \",\" +\n" +
                "                    control.ToString(\"F3\", CultureInfo.InvariantCulture) + \",\" +\n" +
                "                    error.ToString(\"F3\", CultureInfo.InvariantCulture));\n" +
                "                _writer.Flush();\n" +
                "                nextLog = t + 0.05;\n" +
                "            }\n" +
                "            _lastError = error;\n" +
                "            _lastTime = t;\n" +
                "            if (t >= 120.0)\n" +
                "            {\n" +
                "                break;\n" +
                "            }\n" +
                "            await 0;\n" +
                "        }\n" +
                "        ctx.Craft.Inputs.Throttle = 0.0f;\n" +
                "        _writer.Close();\n" +
                "        return 0.0;\n" +
                "    }\n" +
                "}\n"),
            new CodeTemplate(
                L.T("上升 + 重力转弯", "Ascent and gravity turn"),
                "AscentAutopilot",
                L.T("满油门上升到目标高度，按高度逐渐压低俯仰（示例，需按载具调整）", "Ascend at full throttle and lower pitch with altitude. Tune for your craft."),
                CommonUsings +
                "\n" +
                "public sealed class {{CLASS}}\n" +
                "{\n" +
                "    public async Task<double> {{METHOD}}(IThreadContext ctx)\n" +
                "    {\n" +
                "        double targetAltitude = 80000.0;\n" +
                "        while (ctx.Craft.Data.AltitudeAboveGroundLevel < targetAltitude)\n" +
                "        {\n" +
                "            double alt = ctx.Craft.Data.AltitudeAboveGroundLevel;\n" +
                "            ctx.Craft.Inputs.Throttle = 1.0f;\n" +
                L.T("            // 0-2 km 垂直上升，之后逐渐压低俯仰；俯仰输入正负方向请先试飞确认\n", "            // Ascend vertically to 2 km, then lower pitch. Test pitch direction first.\n") +
                "            double pitch = alt < 2000.0\n" +
                "                ? 0.0\n" +
                "                : -Math.Min(0.75, (alt - 2000.0) / 60000.0 * 0.75);\n" +
                "            ctx.Craft.Inputs.Pitch = (float)pitch;\n" +
                "            await 0;\n" +
                "        }\n" +
                "        ctx.Craft.Inputs.Throttle = 0.0f;\n" +
                "        return 0.0;\n" +
                "    }\n" +
                "}\n"),
            new CodeTemplate(
                L.T("悬停（高度 + 垂直速度）", "Hover"),
                "HoverController",
                L.T("用高度误差算目标垂直速度，再用垂直速度误差控油门", "Set target vertical speed from altitude error, then adjust throttle"),
                CommonUsings +
                "\n" +
                "public sealed class {{CLASS}}\n" +
                "{\n" +
                "    public async Task<double> {{METHOD}}(IThreadContext ctx)\n" +
                "    {\n" +
                "        double targetAltitude = 500.0;\n" +
                "        double start = ctx.Craft.TimeSinceLaunch;\n" +
                "        double lastAlt = ctx.Craft.Data.AltitudeAboveGroundLevel;\n" +
                "        double lastTime = start;\n" +
                "        while (ctx.Craft.TimeSinceLaunch - start < 60.0)\n" +
                "        {\n" +
                "            double t = ctx.Craft.TimeSinceLaunch;\n" +
                "            double alt = ctx.Craft.Data.AltitudeAboveGroundLevel;\n" +
                "            double dt = t - lastTime;\n" +
                "            double vs = dt > 0.0 ? (alt - lastAlt) / dt : 0.0;\n" +
                "            double targetVs = Math.Max(-3.0, Math.Min(3.0, (targetAltitude - alt) * 0.2));\n" +
                "            double throttle = 0.45 + (targetVs - vs) * 0.08;\n" +
                "            ctx.Craft.Inputs.Throttle = (float)Math.Max(0.0, Math.Min(1.0, throttle));\n" +
                "            lastAlt = alt;\n" +
                "            lastTime = t;\n" +
                "            await 0;\n" +
                "        }\n" +
                "        ctx.Craft.Inputs.Throttle = 0.0f;\n" +
                "        return 0.0;\n" +
                "    }\n" +
                "}\n"),
            new CodeTemplate(
                L.T("垂向着陆", "Vertical landing"),
                "LandingController",
                L.T("按离地高度限制下降速度，用垂直速度误差控油门（示例）", "Limit descent speed with altitude and control throttle by speed error"),
                CommonUsings +
                "\n" +
                "public sealed class {{CLASS}}\n" +
                "{\n" +
                "    public async Task<double> {{METHOD}}(IThreadContext ctx)\n" +
                "    {\n" +
                "        double start = ctx.Craft.TimeSinceLaunch;\n" +
                "        while (ctx.Craft.TimeSinceLaunch - start < 90.0)\n" +
                "        {\n" +
                "            double alt = ctx.Craft.Data.AltitudeAboveGroundLevel;\n" +
                "            if (alt <= 0.5 && ctx.Craft.Data.VerticalSurfaceVelocity > -2.0)\n" +
                "            {\n" +
                "                break;\n" +
                "            }\n" +
                "            double targetVs = -Math.Max(0.8, Math.Min(8.0, alt * 0.12));\n" +
                "            double error = targetVs - ctx.Craft.Data.VerticalSurfaceVelocity;\n" +
                "            double throttle = 0.30 + error * 0.06;\n" +
                "            ctx.Craft.Inputs.Throttle = (float)Math.Max(0.0, Math.Min(1.0, throttle));\n" +
                "            await 0;\n" +
                "        }\n" +
                "        ctx.Craft.Inputs.Throttle = 0.0f;\n" +
                "        return 0.0;\n" +
                "    }\n" +
                "}\n"),
            new CodeTemplate(
                L.T("轨道圆化（示例）", "Circularize orbit"),
                "OrbitCircularizer",
                L.T("等到远地点附近后水平加速，提升近地点高度（需按载具调整）", "Accelerate horizontally near apoapsis to raise periapsis. Tune for your craft."),
                CommonUsings +
                "\n" +
                "public sealed class {{CLASS}}\n" +
                "{\n" +
                "    public async Task<double> {{METHOD}}(IThreadContext ctx)\n" +
                "    {\n" +
                "        double targetPeriapsis = 80000.0;\n" +
                L.T("        // 先等到接近远地点（垂直速度接近 0）\n", "        // Wait until vertical speed approaches zero near apoapsis.\n") +
                "        await Vz.Until(() => ctx.Craft.Data.VerticalSurfaceVelocity <= 1.0);\n" +
                "        double start = ctx.Craft.TimeSinceLaunch;\n" +
                L.T("        ctx.Craft.Inputs.Pitch = 0.0f; // 水平方向；俯仰输入正负请先试飞确认\n", "        ctx.Craft.Inputs.Pitch = 0.0f; // Horizontal. Test pitch direction first.\n") +
                "        while (ctx.Craft.Data.Orbit.PeriapsisAltitude < targetPeriapsis &&\n" +
                "               ctx.Craft.TimeSinceLaunch - start < 120.0)\n" +
                "        {\n" +
                "            ctx.Craft.Inputs.Throttle = 1.0f;\n" +
                "            await 0;\n" +
                "        }\n" +
                "        ctx.Craft.Inputs.Throttle = 0.0f;\n" +
                "        return 0.0;\n" +
                "    }\n" +
                "}\n"),
            new CodeTemplate(
                L.T("MathNet 矩阵/统计示例", "MathNet matrices and statistics"),
                "MathNetDemo",
                L.T("解线性方程组 + 统计 + 日志输出", "Solve a linear system, compute statistics and log results"),
                CommonUsings +
                "\n" +
                "public sealed class {{CLASS}}\n" +
                "{\n" +
                "    public async Task<double> {{METHOD}}(IThreadContext ctx)\n" +
                "    {\n" +
                "        await 0;\n" +
                "        var A = MathNet.Numerics.LinearAlgebra.Matrix<double>.Build.DenseOfArray(\n" +
                "            new double[,] { { 2.0, 1.0 }, { 1.0, 3.0 } });\n" +
                "        var b = MathNet.Numerics.LinearAlgebra.Vector<double>.Build.Dense(new[] { 1.0, 2.0 });\n" +
                "        var x = A.Solve(b);\n" +
                "        double mean = MathNet.Numerics.Statistics.Statistics.Mean(new[] { 1.0, 2.0, 3.0 });\n" +
                "        Vz.LogMessage(ctx, \"x=\" + x[0] + \",\" + x[1] + \" mean=\" + mean);\n" +
                "        return x[0] + x[1] + mean;\n" +
                "    }\n" +
                "}\n")
        };

        public static string Render(CodeTemplate template, string className, string methodName)
        {
            if (template == null)
            {
                return string.Empty;
            }

            return (template.Code ?? string.Empty)
                .Replace("{{CLASS}}", className ?? "MyExpression")
                .Replace("{{METHOD}}", methodName ?? "Evaluate");
        }
    }
}
