namespace Assets.Scripts.Vizzy.CodeUi
{
    internal sealed class CodeTemplate
    {
        public readonly string Title;
        public readonly string SuggestedClassName;
        public readonly string Description;
        public readonly string Usage;
        public readonly string Result;
        public readonly string Code;

        public CodeTemplate(string title, string suggestedClassName, string description,
            string usage, string result, string body, string helpers = "", string extraUsings = "",
            bool synchronous = false)
        {
            Title = title;
            SuggestedClassName = suggestedClassName;
            Description = description;
            Usage = usage;
            Result = result;
            Code = "using System;\n" + extraUsings +
                (synchronous ? "" : "using System.Threading.Tasks;\n") +
                "using Assets.Scripts.Vizzy;\n" +
                "using ModApi.Craft.Program;\n\n" +
                "// " + usage + "\n" +
                "// " + result + "\n" +
                "public sealed class {{CLASS}}\n" +
                "{\n" +
                "    public " + (synchronous ? "double" : "async Task<double>") + " {{METHOD}}(IThreadContext ctx)\n" +
                "    {\n" + body +
                "    }\n" + helpers +
                "}\n";
        }
    }

    internal static class CodeTemplates
    {
        public static CodeTemplate[] All => new[]
        {
            Basic(), Telemetry(), Pid(), Ascent(), Hover(), Landing(), Circularize(), MathNet()
        };

        public static string Render(CodeTemplate template, string className, string methodName)
        {
            if (template == null) return string.Empty;

            return template.Code
                .Replace("{{CLASS}}", className ?? "MyExpression")
                .Replace("{{METHOD}}", methodName ?? "Evaluate");
        }

        private const string CsvUsings =
            "using System.Globalization;\n" +
            "using System.IO;\n" +
            "using System.Text;\n";

        // Both examples write the columns recognized by the editor's telemetry analysis.
        private static string CsvHelpers =>
            "\n" +
            "    private static string StartLog(IThreadContext ctx, string prefix)\n" +
            "    {\n" +
            "        string folder = Path.Combine(UnityEngine.Application.persistentDataPath,\n" +
            "            \"UserData\", \"DesignerTools\", \"VZCode\", \"telemetry\");\n" +
            "        Directory.CreateDirectory(folder);\n" +
            "        string stamp = DateTime.Now.ToString(\"yyyyMMdd_HHmmss\", CultureInfo.InvariantCulture);\n" +
            "        string id = Guid.NewGuid().ToString(\"N\").Substring(0, 8);\n" +
            "        string path = Path.Combine(folder, prefix + \"_\" + stamp + \"_\" + id + \".csv\");\n" +
            "        File.WriteAllText(path, \"t,setpoint,actual,control,error\\n\", Encoding.UTF8);\n" +
            "        Vz.LogMessage(ctx, path);\n" +
            "        return path;\n" +
            "    }\n" +
            "\n" +
            "    private static void Sample(StringBuilder rows, double t, double goal, double height, double throttle)\n" +
            "    {\n" +
            L.T("        // 固定小数点，避免系统的小数逗号被识别为分列符。\n", "        // Keep decimal points separate from CSV field delimiters.\n") +
            "        rows.AppendFormat(CultureInfo.InvariantCulture, \"{0:F3},{1:F3},{2:F3},{3:F4},{4:F3}\\n\",\n" +
            "            t, goal, height, throttle, goal - height);\n" +
            "    }\n" +
            "\n" +
            "    private static void Flush(string path, StringBuilder rows)\n" +
            "    {\n" +
            "        if (rows.Length == 0) return;\n" +
            "        File.AppendAllText(path, rows.ToString(), Encoding.UTF8);\n" +
            "        rows.Clear();\n" +
            "    }\n";

        private static CodeTemplate Basic()
        {
            return new CodeTemplate(
                L.T("基础模板", "Basic"), "MyExpression",
                L.T("显示离地高度并返回米数", "Display and return altitude in meters"),
                L.T("飞行开始 → 执行 → 放入本表达式。要保留读数，也可直接放进数字赋值槽。", "At flight start, use Run for a message or assign this expression to a number."),
                L.T("屏幕显示取整后的高度，返回值保留小数。每次调用只读取一次。", "The display rounds to whole meters. Each call returns one unrounded reading."),
                L.T("        // 直接返回数字，赋值时无需等待。只要读数时可删掉显示和日志两行。\n", "        // Return immediately for numeric assignments. Remove both messages for a silent reading.\n") +
                "        const double showSeconds = 3.0;\n" +
                "\n" +
                L.T("        // 离地高度会随地形改变。要读取海拔，改用 AltitudeAboveSeaLevel。\n", "        // For height above sea level, use AltitudeAboveSeaLevel instead.\n") +
                "        double height = ctx.Craft.Data.AltitudeAboveGroundLevel;\n" +
                L.T("        string text = \"离地 \" + height.ToString(\"F0\") + \" m\";\n", "        string text = \"AGL \" + height.ToString(\"F0\") + \" m\";\n") +
                "        Vz.DisplayMessage(ctx, text, showSeconds);\n" +
                "        Vz.LogMessage(ctx, text);\n" +
                "        return height;\n", synchronous: true);
        }

        private static CodeTemplate Telemetry()
        {
            return new CodeTemplate(
                L.T("遥测记录（CSV）", "CSV telemetry"), "TelemetryLogger",
                L.T("只读采样 · 20 Hz · 120 秒", "Read only · 20 Hz for 120 s"),
                L.T("在独立的飞行开始事件下执行一次，其他事件可同时控制载具。", "Run once in a separate flight start event so other events can fly the craft."),
                L.T("返回记录行数。日志显示文件路径，CSV 保存在 VZCode 数据目录的 telemetry 文件夹。", "Returns the row count. Find the CSV in the telemetry folder or check the log for its path."),
                L.T("        // 时间单位为游戏秒。目标高度仅用于画参考线，不会改变油门。\n", "        // Use game seconds. The reference altitude only affects the plot.\n") +
                "        const double duration = 120.0;\n" +
                "        const double sampleHz = 20.0;\n" +
                "        const double targetMeters = 500.0;\n" +
                "        string path = StartLog(ctx, \"flight\");\n" +
                "        var rows = new StringBuilder();\n" +
                "        int count = 0;\n" +
                "        double start = ctx.Craft.TimeSinceLaunch;\n" +
                "        double next = 0.0;\n" +
                "        try\n" +
                "        {\n" +
                "            while (true)\n" +
                "            {\n" +
                "                double t = ctx.Craft.TimeSinceLaunch - start;\n" +
                "                if (t < 0.0 || t >= duration) break;\n" +
                "                if (t >= next)\n" +
                "                {\n" +
                L.T("                    // 列顺序为秒、目标米数、离地米数、油门比例、目标减实测。\n", "                    // Columns are seconds, target m, AGL m, throttle fraction and error m.\n") +
                "                    double height = ctx.Craft.Data.AltitudeAboveGroundLevel;\n" +
                "                    Sample(rows, t, targetMeters, height, ctx.Craft.Inputs.Throttle);\n" +
                "                    count++;\n" +
                "                    if (count % 20 == 0) Flush(path, rows);\n" +
                "\n" +
                L.T("                    // 每帧最多记一次。掉帧时跳过错过的采样点，保留真实时间。\n", "                    // Skip missed samples at low frame rates. Keep the actual timestamp.\n") +
                "                    next = (Math.Floor(t * sampleHz) + 1.0) / sampleHz;\n" +
                "                }\n" +
                "                await 0;\n" +
                "            }\n" +
                "        }\n" +
                "        finally\n" +
                "        {\n" +
                "            Flush(path, rows);\n" +
                "        }\n" +
                L.T("        Vz.LogMessage(ctx, \"已记录 \" + count + \" 行\");\n", "        Vz.LogMessage(ctx, count + \" samples logged\");\n") +
                "        return count;\n",
                CsvHelpers, CsvUsings);
        }

        private static CodeTemplate Pid()
        {
            return new CodeTemplate(
                L.T("PID 控制器 + 遥测", "PID and telemetry"), "PidController",
                L.T("升高 20 米 · 记录阶跃响应", "20 m altitude step · CSV log"),
                L.T("在竖直悬停时执行一次。先把 hover 调到能维持高度的油门，停用其他油门控制。", "Run once in a vertical hover. Set hover to the trim throttle and disable other throttle controls."),
                L.T("60 秒后恢复原油门并解除姿态锁定，返回目标高度减实际高度的米数。", "After 60 s, restore initial throttle and unlock attitude. Returns final height error in meters."),
                L.T("        // 先用小幅阶跃测试。增大 kp 加快响应，增大 kd 抑制过冲，最后用 ki 消除静差。\n", "        // Tune kp for response, kd for damping, then ki for steady error.\n") +
                "        const double stepMeters = 20.0;\n" +
                "        const double duration = 60.0;\n" +
                "        const double hover = 0.45;\n" +
                "        const double kp = 0.015;\n" +
                "        const double ki = 0.002;\n" +
                "        const double kd = 0.065;\n" +
                "        const double maxIntegral = 50.0;\n" +
                "\n" +
                "        var craft = ctx.Craft;\n" +
                "        double target = craft.Data.AltitudeAboveGroundLevel + stepMeters;\n" +
                "        double start = craft.TimeSinceLaunch;\n" +
                "        double last = 0.0;\n" +
                "        double integral = 0.0;\n" +
                "        double next = 0.0;\n" +
                "        int count = 0;\n" +
                "        var initialThrottle = craft.Inputs.Throttle;\n" +
                "        string path = StartLog(ctx, \"pid\");\n" +
                "        var rows = new StringBuilder();\n" +
                "        try\n" +
                "        {\n" +
                "            while (true)\n" +
                "            {\n" +
                "                double t = craft.TimeSinceLaunch - start;\n" +
                "                if (t < last || t >= duration) break;\n" +
                "                double dt = Math.Min(0.25, t - last);\n" +
                "                last = t;\n" +
                "                double height = craft.Data.AltitudeAboveGroundLevel;\n" +
                "                double error = target - height;\n" +
                "\n" +
                L.T("                // 上升速度为正。用实测速度做阻尼，目标突变时微分项不会跳变。\n", "                // Damp measured climb speed to avoid a derivative spike on a target step.\n") +
                "                double command = hover + kp * error - kd * craft.Data.VerticalSurfaceVelocity;\n" +
                "                double raw = command + ki * integral;\n" +
                L.T("                // 油门饱和时，只允许积分向解除饱和的方向变化。\n", "                // At a throttle limit, only integrate toward the usable range.\n") +
                "                if ((raw < 1.0 || error < 0.0) && (raw > 0.0 || error > 0.0))\n" +
                "                {\n" +
                "                    integral = Math.Max(-maxIntegral, Math.Min(maxIntegral, integral + error * dt));\n" +
                "                }\n" +
                "                double throttle = Math.Max(0.0, Math.Min(1.0, command + ki * integral));\n" +
                "                Vz.SetNavPitch(ctx, 90.0);\n" +
                "                craft.Inputs.Throttle = (float)throttle;\n" +
                "\n" +
                L.T("                // 控制每帧更新，CSV 以 20 Hz 为目标采样。先看过冲和稳定时间。\n", "                // Control every frame. Plot overshoot and settling time from the 20 Hz log.\n") +
                "                if (t >= next)\n" +
                "                {\n" +
                "                    Sample(rows, t, target, height, throttle);\n" +
                "                    count++;\n" +
                "                    if (count % 20 == 0) Flush(path, rows);\n" +
                "                    next = (Math.Floor(t * 20.0) + 1.0) / 20.0;\n" +
                "                }\n" +
                "                await 0;\n" +
                "            }\n" +
                "        }\n" +
                "        finally\n" +
                "        {\n" +
                "            craft.Inputs.Throttle = initialThrottle;\n" +
                "            Vz.UnlockHeading(ctx);\n" +
                "            Flush(path, rows);\n" +
                "        }\n" +
                "        return target - craft.Data.AltitudeAboveGroundLevel;\n",
                CsvHelpers, CsvUsings);
        }

        private static CodeTemplate Ascent()
        {
            return new CodeTemplate(
                L.T("上升 + 重力转弯", "Ascent and gravity turn"), "AscentAutopilot",
                L.T("向东转弯 · 按远地点关机", "Eastward pitch program · Apoapsis cutoff"),
                L.T("在点火或激活发射级后执行。需要姿态控制，分级由其他事件负责。", "Run after activating the launch stage. Provide attitude control and handle staging separately."),
                L.T("远地点达到目标返回 1，超时返回 0。结束时关油门并解除锁定，入轨还需圆化。", "Returns 1 at target apoapsis or 0 on timeout. Cuts throttle and unlocks. Circularize separately."),
                L.T("        // 目标为海拔米数，按当前星球调整。航向 90° 向东，俯仰 90° 向上。\n", "        // Set target apoapsis above sea level for this planet. Heading 90° is east.\n") +
                "        const double targetApo = 80000.0;\n" +
                "        const double heading = 90.0;\n" +
                "        const double turnStart = 1500.0;\n" +
                "        const double turnEnd = 45000.0;\n" +
                "        const double finalPitch = 10.0;\n" +
                "        const double timeout = 240.0;\n" +
                "\n" +
                "        var craft = ctx.Craft;\n" +
                "        double start = craft.TimeSinceLaunch;\n" +
                "        double pad = craft.Data.AltitudeAboveSeaLevel;\n" +
                "        try\n" +
                "        {\n" +
                "            while (craft.TimeSinceLaunch - start < timeout)\n" +
                "            {\n" +
                "                double apo = craft.Data.Orbit.ApoapsisAltitude;\n" +
                "                if (double.IsNaN(apo) || double.IsInfinity(apo)) return 0.0;\n" +
                "                if (apo >= targetApo) return 1.0;\n" +
                "\n" +
                L.T("                // 按相对发射点的爬升量转弯，避免飞越山谷时突然改变姿态。\n", "                // Use height gained above the pad so terrain changes do not steer the craft.\n") +
                "                double gain = craft.Data.AltitudeAboveSeaLevel - pad;\n" +
                "                double fraction = (gain - turnStart) / (turnEnd - turnStart);\n" +
                "                double u = Math.Max(0.0, Math.Min(1.0, fraction));\n" +
                "                double smooth = u * u * (3.0 - 2.0 * u);\n" +
                "                double pitch = 90.0 + (finalPitch - 90.0) * smooth;\n" +
                "                Vz.LockHeadingAngles(ctx, pitch, heading);\n" +
                "\n" +
                L.T("                // 最后 5 km 逐渐收油。若转弯过早，增大 turnStart 或 turnEnd。\n", "                // Taper in the last 5 km. Raise turnStart or turnEnd for a later turn.\n") +
                "                double throttle = Math.Max(0.15, Math.Min(1.0, (targetApo - apo) / 5000.0));\n" +
                "                craft.Inputs.Throttle = (float)throttle;\n" +
                "                await 0;\n" +
                "            }\n" +
                L.T("            Vz.LogMessage(ctx, \"上升超时，请检查推重比与分级。\");\n", "            Vz.LogMessage(ctx, \"Ascent timed out. Check thrust and staging.\");\n") +
                "            return 0.0;\n" +
                "        }\n" +
                "        finally\n" +
                "        {\n" +
                "            craft.Inputs.Throttle = 0.0f;\n" +
                "            Vz.UnlockHeading(ctx);\n" +
                "        }\n");
        }

        private static CodeTemplate Hover()
        {
            return new CodeTemplate(
                L.T("悬停（高度 + 垂直速度）", "Hover"), "HoverController",
                L.T("限速爬升 10 米并悬停", "Climb 10 m and hold altitude"),
                L.T("发动机启用后执行一次。适合能竖直起降的载具，先校准悬停油门。", "Run once with engines active on a vertical lift craft. Calibrate hover throttle first."),
                L.T("60 秒后恢复原油门并解锁，返回最终离地高度。水平漂移需单独控制。", "Restores initial throttle and unlocks after 60 s. Returns final AGL in meters. Control drift separately."),
                L.T("        // 升高量改为 0 即可保持调用时的高度。油门范围为 0 到 1。\n", "        // Use zero rise to hold the starting height. Throttle ranges from 0 to 1.\n") +
                "        const double riseMeters = 10.0;\n" +
                "        const double duration = 60.0;\n" +
                "        const double hover = 0.45;\n" +
                "        const double maxSpeed = 3.0;\n" +
                "        const double heightGain = 0.35;\n" +
                "        const double speedGain = 0.08;\n" +
                "\n" +
                "        var craft = ctx.Craft;\n" +
                "        double target = craft.Data.AltitudeAboveGroundLevel + riseMeters;\n" +
                "        double start = craft.TimeSinceLaunch;\n" +
                "        var initialThrottle = craft.Inputs.Throttle;\n" +
                "        try\n" +
                "        {\n" +
                "            while (craft.TimeSinceLaunch - start < duration)\n" +
                "            {\n" +
                L.T("                // 外环把高度误差换成期望速度，越接近目标，爬升越慢。\n", "                // Outer loop requests less climb speed as height error shrinks.\n") +
                "                double error = target - craft.Data.AltitudeAboveGroundLevel;\n" +
                "                double speed = Math.Max(-maxSpeed, Math.Min(maxSpeed, heightGain * error));\n" +
                "\n" +
                L.T("                // 内环用垂直速度修正油门。上下振荡时先减小 speedGain。\n", "                // Inner loop corrects throttle. Reduce speedGain if the craft oscillates.\n") +
                "                double speedError = speed - craft.Data.VerticalSurfaceVelocity;\n" +
                "                double throttle = hover + speedGain * speedError;\n" +
                "                Vz.SetNavPitch(ctx, 90.0);\n" +
                "                craft.Inputs.Throttle = (float)Math.Max(0.0, Math.Min(1.0, throttle));\n" +
                "                await 0;\n" +
                "            }\n" +
                "        }\n" +
                "        finally\n" +
                "        {\n" +
                "            craft.Inputs.Throttle = initialThrottle;\n" +
                "            Vz.UnlockHeading(ctx);\n" +
                "        }\n" +
                "        double height = craft.Data.AltitudeAboveGroundLevel;\n" +
                L.T("        Vz.LogMessage(ctx, \"悬停结束，离地 \" + height.ToString(\"F1\") + \" m\");\n", "        Vz.LogMessage(ctx, \"Hover ended at \" + height.ToString(\"F1\") + \" m\");\n") +
                "        return height;\n");
        }

        private static CodeTemplate Landing()
        {
            return new CodeTemplate(
                L.T("垂向着陆", "Vertical landing"), "LandingController",
                L.T("按高度减速 · 接地关机", "Slow the descent · Cut on contact"),
                L.T("在离地约 100 米、低速竖直下降时执行。先展开起落架并消除横向速度。", "Run near 100 m AGL in a slow vertical descent. Extend the gear and cancel lateral speed first."),
                L.T("接地关机返回 1，超时恢复原油门并返回 0。两种情况都会解除姿态锁定。", "Returns 1 and cuts throttle on contact. Timeout restores initial throttle and returns 0. Both unlock."),
                L.T("        // 速度参数填正数，单位 m/s。悬停油门取决于当地重力和剩余燃料。\n", "        // Use positive speeds in m/s. Tune hover for gravity and remaining fuel.\n") +
                "        const double fast = 6.0;\n" +
                "        const double soft = 0.7;\n" +
                "        const double slowBelow = 40.0;\n" +
                "        const double flareHeight = 5.0;\n" +
                "        const double hover = 0.45;\n" +
                "        const double speedGain = 0.08;\n" +
                "        const double timeout = 90.0;\n" +
                "\n" +
                "        var craft = ctx.Craft;\n" +
                "        double start = craft.TimeSinceLaunch;\n" +
                "        var initialThrottle = craft.Inputs.Throttle;\n" +
                "        try\n" +
                "        {\n" +
                "            while (!craft.Data.Grounded)\n" +
                "            {\n" +
                "                if (craft.TimeSinceLaunch - start >= timeout)\n" +
                "                {\n" +
                L.T("                    Vz.DisplayMessage(ctx, \"着陆超时，请接管油门。\", 4.0);\n", "                    Vz.DisplayMessage(ctx, \"Landing timed out. Take over throttle.\", 4.0);\n") +
                "                    return 0.0;\n" +
                "                }\n" +
                L.T("                // 40 米以上快速下降，5 米以下保持低速。高度从载具参考点测量。\n", "                // Blend from fast above 40 m to soft below 5 m. Allow for gear height.\n") +
                "                double height = craft.Data.AltitudeAboveGroundLevel;\n" +
                "                double fraction = (height - flareHeight) / (slowBelow - flareHeight);\n" +
                "                double u = Math.Max(0.0, Math.Min(1.0, fraction));\n" +
                "                double targetSpeed = -(soft + (fast - soft) * u);\n" +
                "\n" +
                L.T("                // 下降时速度为负。实际下降过快时误差为正，油门增加。\n", "                // Descent is negative. Falling too fast gives positive error and more thrust.\n") +
                "                double error = targetSpeed - craft.Data.VerticalSurfaceVelocity;\n" +
                "                double throttle = hover + speedGain * error;\n" +
                "                Vz.SetNavPitch(ctx, 90.0);\n" +
                "                craft.Inputs.Throttle = (float)Math.Max(0.0, Math.Min(1.0, throttle));\n" +
                "                await 0;\n" +
                "            }\n" +
                L.T("            Vz.LogMessage(ctx, \"已接地，关闭油门。\");\n", "            Vz.LogMessage(ctx, \"Ground contact. Throttle off.\");\n") +
                "            return 1.0;\n" +
                "        }\n" +
                "        finally\n" +
                "        {\n" +
                "            craft.Inputs.Throttle = craft.Data.Grounded ? 0.0f : initialThrottle;\n" +
                "            Vz.UnlockHeading(ctx);\n" +
                "        }\n");
        }

        private static CodeTemplate Circularize()
        {
            return new CodeTemplate(
                L.T("轨道圆化（示例）", "Circularize orbit"), "OrbitCircularizer",
                L.T("远地点前顺行点火 · 抬升近地点", "Prograde burn near apoapsis"),
                L.T("在上升段关机后、到达远地点前执行。需要可重启发动机和姿态控制。", "Run while coasting up to apoapsis. Use a restartable engine and attitude control."),
                L.T("近地点接近初始远地点返回 1，错过窗口或超时返回 0。接管后退出会关油门并解锁。", "Returns 1 near the initial apoapsis altitude or 0 on a missed burn. After control, cuts thrust and unlocks."),
                L.T("        // 提前量可从预计燃烧时长的一半开始调。高度单位为米，时间单位为秒。\n", "        // Start with half the expected burn duration as lead time. Use meters and seconds.\n") +
                "        const double lead = 15.0;\n" +
                "        const double tolerance = 500.0;\n" +
                "        const double maxWait = 600.0;\n" +
                "        const double maxBurn = 45.0;\n" +
                "\n" +
                "        var craft = ctx.Craft;\n" +
                "        var data = craft.Data;\n" +
                "        double apo = data.Orbit.ApoapsisAltitude;\n" +
                "        double eta = data.Orbit.ApoapsisTime;\n" +
                L.T("        // 排除地面、逃逸轨道和已经错过的窗口。静止也会出现垂直速度为零。\n", "        // Reject ground, escape paths and missed windows before taking control.\n") +
                "        if (data.Grounded || !(apo > tolerance) || !(data.Orbit.Eccentricity < 1.0) ||\n" +
                "            !(eta >= 0.0 && eta <= maxWait) || data.VerticalSurfaceVelocity < -1.0)\n" +
                "        {\n" +
                L.T("            Vz.LogMessage(ctx, \"请在上升滑行段调用圆化。\");\n", "            Vz.LogMessage(ctx, \"Start circularization on the coast up to apoapsis.\");\n") +
                "            return 0.0;\n" +
                "        }\n" +
                "\n" +
                L.T("        // 固定初始目标，避免燃烧时远地点变化导致目标一直移动。\n", "        // Keep the initial goal fixed as the orbit changes during the burn.\n") +
                "        double goal = apo - tolerance;\n" +
                "        if (data.Orbit.PeriapsisAltitude >= goal) return 1.0;\n" +
                "        double start = craft.TimeSinceLaunch;\n" +
                "        try\n" +
                "        {\n" +
                "            craft.Inputs.Throttle = 0.0f;\n" +
                "            while (true)\n" +
                "            {\n" +
                "                eta = craft.Data.Orbit.ApoapsisTime;\n" +
                "                if (!(eta >= 0.0) || craft.TimeSinceLaunch - start >= maxWait ||\n" +
                "                    craft.Data.VerticalSurfaceVelocity < -1.0) return 0.0;\n" +
                "                if (eta <= lead) break;\n" +
                "                Vz.LockHeading(ctx, craft.Data.Velocity.normalized);\n" +
                "                await 0;\n" +
                "            }\n" +
                "\n" +
                "            double ignition = craft.TimeSinceLaunch;\n" +
                "            while (craft.TimeSinceLaunch - ignition < maxBurn)\n" +
                "            {\n" +
                "                if (craft.Data.Grounded || !(craft.Data.Orbit.Eccentricity < 1.0)) return 0.0;\n" +
                L.T("                // 近地点在地表以下时游戏返回 NaN。先按零海拔估算剩余高度。\n", "                // A subsurface periapsis reads as NaN. Use sea level until it rises above ground.\n") +
                "                double peri = craft.Data.Orbit.PeriapsisAltitude;\n" +
                "                double gap = goal - (double.IsNaN(peri) ? 0.0 : peri);\n" +
                "                if (gap <= 0.0) return 1.0;\n" +
                "\n" +
                L.T("                // 与顺行方向夹角约 8° 以内再点火，最后 10 km 逐渐收油。\n", "                // Wait for alignment within about 8 degrees. Taper over the last 10 km.\n") +
                "                var direction = craft.Data.Velocity.normalized;\n" +
                "                Vz.LockHeading(ctx, direction);\n" +
                "                double alignment = UnityEngine.Vector3d.Dot(craft.Data.CraftForward, direction);\n" +
                "                double throttle = Math.Max(0.05, Math.Min(1.0, gap / 10000.0));\n" +
                "                craft.Inputs.Throttle = alignment >= 0.99 ? (float)throttle : 0.0f;\n" +
                "                await 0;\n" +
                "            }\n" +
                "            return 0.0;\n" +
                "        }\n" +
                "        finally\n" +
                "        {\n" +
                "            craft.Inputs.Throttle = 0.0f;\n" +
                "            Vz.UnlockHeading(ctx);\n" +
                "        }\n");
        }

        private static CodeTemplate MathNet()
        {
            return new CodeTemplate(
                L.T("MathNet 矩阵与统计", "MathNet matrices and statistics"), "MathNetDemo",
                L.T("最小二乘拟合 · 估算爬升速度", "Fit a line to estimate climb speed"),
                L.T("执行一次，用五组时间与高度样本估计爬升速度。可直接替换数组。", "Run once to estimate climb speed from five samples. Replace both arrays with your own data."),
                L.T("默认返回 1.8 m/s。日志显示拟合速度、平均高度和均方根误差。", "Returns 1.8 m/s for the sample data. Logs speed, mean altitude and RMS error."),
                L.T("        // 同一索引对应一次测量。时间单位为秒，高度单位为米。\n", "        // Pair each time in seconds with its height in meters at the same index.\n") +
                "        double[] time = { 0.0, 1.0, 2.0, 3.0, 4.0 };\n" +
                "        double[] height = { 100.0, 103.0, 104.0, 105.0, 108.0 };\n" +
                "        if (time.Length != height.Length || time.Length < 2)\n" +
                "        {\n" +
                L.T("            throw new ArgumentException(\"至少需要两对时间与高度。\");\n", "            throw new ArgumentException(\"Provide at least two matching time and height pairs.\");\n") +
                "        }\n" +
                "\n" +
                L.T("        // 拟合 h = h0 + v * t。矩阵第一列为 1，第二列为相对时间。\n", "        // Fit h = h0 + v * t. Each row contains 1 and elapsed seconds.\n") +
                "        var design = MathNet.Numerics.LinearAlgebra.Matrix<double>.Build.Dense(time.Length, 2);\n" +
                "        for (int i = 0; i < time.Length; i++)\n" +
                "        {\n" +
                "            if (i > 0 && time[i] <= time[i - 1])\n" +
                "            {\n" +
                L.T("                throw new ArgumentException(\"采样时间必须递增。\");\n", "                throw new ArgumentException(\"Sample times must increase.\");\n") +
                "            }\n" +
                "            design[i, 0] = 1.0;\n" +
                "            design[i, 1] = time[i] - time[0];\n" +
                "        }\n" +
                "        var samples = MathNet.Numerics.LinearAlgebra.Vector<double>.Build.DenseOfArray(height);\n" +
                "        var fit = design.QR().Solve(samples);\n" +
                "\n" +
                L.T("        // fit[0] 是起始高度，fit[1] 是平均爬升速度。残差越小，直线越贴近样本。\n", "        // fit[0] is starting height and fit[1] is climb speed. Smaller residuals mean a closer fit.\n") +
                "        var residual = samples - design * fit;\n" +
                "        double rms = residual.L2Norm() / Math.Sqrt(height.Length);\n" +
                "        double mean = MathNet.Numerics.Statistics.Statistics.Mean(height);\n" +
                "        Vz.LogMessage(ctx, string.Format(\n" +
                L.T("            \"爬升 {0:F2} m/s，平均高度 {1:F1} m，均方根误差 {2:F2} m\",\n", "            \"Climb {0:F2} m/s, mean {1:F1} m, RMS error {2:F2} m\",\n") +
                "            fit[1], mean, rms));\n" +
                "        return fit[1];\n", synchronous: true);
        }
    }
}
