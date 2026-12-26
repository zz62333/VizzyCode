namespace Assets.Scripts.Vizzy.CodeUi
{
    using System.Collections.Generic;

    /// <summary>
    /// A collapsible group of code snippets in the explorer sidebar. A group can contain
    /// snippets directly and/or nested groups.
    /// </summary>
    internal sealed class VzSnippetGroup
    {
        public readonly string Title;
        public readonly bool Expanded;
        public readonly List<VzSnippet> Snippets = new List<VzSnippet>();
        public readonly List<VzSnippetGroup> Groups = new List<VzSnippetGroup>();

        // Preserve the order of Add and AddGroup even when row buttons are built lazily.
        public int PrecedingSnippetCount { get; private set; }

        public VzSnippetGroup(string title, bool expanded = true)
        {
            Title = title;
            Expanded = expanded;
        }

        public VzSnippetGroup Add(string trigger, string insert)
        {
            Snippets.Add(new VzSnippet(trigger, insert));
            return this;
        }

        public VzSnippetGroup AddGroup(string title, bool expanded = false)
        {
            VzSnippetGroup group = new VzSnippetGroup(title, expanded) { PrecedingSnippetCount = Snippets.Count };
            Groups.Add(group);
            return group;
        }
    }

    /// <summary>
    /// The explorer's "代码片段" catalog. The top-level order follows the native Vizzy
    /// toolbox: 程序流程 / 运算符 / 载具指令 / 载具信息 / 事件 / 变量 / 列表 /
    /// 自定义表达式 / 多功能显示屏, followed by the mod's MathNet helpers and ALGLIB
    /// optimization helpers.
    /// Labels mirror the native block names so they are easy to find; clicking a row inserts
    /// the C# template at the caret.
    /// </summary>
    internal static class VzSnippetCatalog
    {
        public static VzSnippetGroup[] ExplorerGroups => Build();

        private static VzSnippetGroup[] Build()
        {
            List<VzSnippetGroup> groups = new List<VzSnippetGroup>();
            groups.Add(BuildProgramFlow());
            groups.Add(BuildOperators());
            groups.Add(BuildCraftInstructions());
            groups.Add(BuildCraftInformation());
            groups.Add(BuildEvents());
            groups.Add(BuildVariables());
            groups.Add(BuildLists());
            groups.Add(BuildCustomExpressions());
            groups.Add(BuildMfd());
            groups.Add(BuildMathNet());
            groups.Add(BuildOptimization());
            return groups.ToArray();
        }

        private static VzSnippetGroup BuildProgramFlow()
        {
            VzSnippetGroup group = new VzSnippetGroup(L.T("程序流程", "Program flow"));

            group.AddGroup(L.T("等待", "Wait"))
                .Add(L.T("等一帧（await 0）", "Wait a frame (await 0)"), "await 0;")
                .Add(L.T("等 N 秒（await N）", "Wait N seconds (await N)"), "await 2.0;")
                .Add(L.T("等条件成立（await Vz.Until）", "Wait for condition (Vz.Until)"), "await Vz.Until(() => ctx.Craft.Data.AltitudeAboveGroundLevel > 1000.0);")
                .Add(L.T("等待直到（旧写法）", "Wait until (legacy)"), "Vz.WaitUntil(ctx, ctx.Craft.Data.AltitudeAboveGroundLevel > 1000.0);")
                .Add(L.T("等一帧（旧写法）", "Wait a frame (legacy)"), "Vz.WaitFrame(ctx);")
                .Add(L.T("等 N 秒（旧写法）", "Wait N seconds (legacy)"), "Vz.WaitSeconds(ctx, 2.0);");

            group.AddGroup(L.T("循环", "Loops"))
                .Add(L.T("重复 N 次", "Repeat N times"), "for (int i = 0; i < 10; i++)\n{\n    \n}")
                .Add(L.T("while 循环", "While loop"), "while (condition)\n{\n    \n}")
                .Add(L.T("for 循环", "For loop"), "for (int i = 0; i < n; i++)\n{\n    \n}")
                .Add(L.T("跳出循环", "Break"), "break;");

            group.AddGroup(L.T("条件", "Conditions"))
                .Add(L.T("如果 / 否则如果 / 否则", "If / else if / else"), "if (ctx.Craft.Data.Grounded)\n{\n    \n}\nelse if (ctx.Craft.Data.VerticalSurfaceVelocity > 0)\n{\n    \n}\nelse\n{\n    \n}")
                .Add("if / else", "if (condition)\n{\n    \n}\nelse\n{\n    \n}")
                .Add(L.T("条件表达式", "Conditional expression"), "(condition ? a : b)");

            group.AddGroup(L.T("消息", "Messages"))
                .Add(L.T("屏幕显示", "Show on screen"), "Vz.DisplayMessage(ctx, \"text\", 2.0);")
                .Add(L.T("本地日志", "Program log"), "Vz.LogMessage(ctx, \"text\");")
                .Add(L.T("飞行日志（新条目）", "Flight log (append)"), "Vz.LogFlight(ctx, \"text\");")
                .Add(L.T("飞行日志（覆盖更新）", "Flight log (update)"), L.T("Vz.LogFlightUpdate(ctx, \"状态\", \"text\");", "Vz.LogFlightUpdate(ctx, \"status\", \"text\");"))
                .Add(L.T("注释", "Comment"), L.T("// 在此填写说明\n", "// Add a comment here\n"))
                .Add(L.T("Debug.Log 输出", "Debug.Log output"), "Debug.Log(\"value = \" + value);");

            group.AddGroup(L.T("一次性执行", "Run once"))
                .Add(L.T("Vz.Once（防重复）", "Vz.Once"), "if (Vz.Once(ctx, \"key\"))\n{\n    \n}")
                .Add(L.T("重置 Vz.Once", "Reset Vz.Once"), "Vz.ResetOnce(ctx, \"key\");")
                .Add(L.T("重置全部 Vz.Once", "Reset all Vz.Once keys"), "Vz.ResetAllOnce(ctx);");

            return group;
        }

        private static VzSnippetGroup BuildOperators()
        {
            VzSnippetGroup group = new VzSnippetGroup(L.T("运算符", "Operators"));

            group.AddGroup(L.T("数值", "Numbers"))
                .Add(L.T("幂", "Power"), "Math.Pow(")
                .Add(L.T("取余", "Remainder"), "(10 % 3)")
                .Add(L.T("随机数（min..max）", "Random (min..max)"), "UnityEngine.Random.Range((float)min, (float)max)")
                .Add(L.T("最小值", "Minimum"), "Math.Min(")
                .Add(L.T("最大值", "Maximum"), "Math.Max(")
                .Add(L.T("绝对值", "Absolute value"), "Math.Abs(")
                .Add(L.T("向下取整", "Floor"), "Math.Floor(")
                .Add(L.T("向上取整", "Ceiling"), "Math.Ceiling(")
                .Add(L.T("取整", "Round"), "Math.Round(")
                .Add(L.T("平方根", "Square root"), "Math.Sqrt(")
                .Add(L.T("正弦", "Sine"), "Math.Sin(")
                .Add(L.T("余弦", "Cosine"), "Math.Cos(")
                .Add(L.T("正切", "Tangent"), "Math.Tan(")
                .Add(L.T("反正弦", "Arcsine"), "Math.Asin(")
                .Add(L.T("反余弦", "Arccosine"), "Math.Acos(")
                .Add(L.T("反正切", "Arctangent"), "Math.Atan(")
                .Add(L.T("自然对数", "Natural log"), "Math.Log(")
                .Add(L.T("常用对数", "Base 10 log"), "Math.Log10(")
                .Add(L.T("角度转弧度", "Degrees to radians"), "VzCodeMath.ToRadians(")
                .Add(L.T("弧度转角度", "Radians to degrees"), "VzCodeMath.ToDegrees(")
                .Add("atan2", "Math.Atan2(")
                .Add("π", "Math.PI");

            group.AddGroup(L.T("逻辑与比较", "Logic and comparisons"))
                .Add(L.T("且（&&）", "And (&&)"), "(a && b)")
                .Add(L.T("或（||）", "Or"), "(a || b)")
                .Add(L.T("非（!）", "Not (!)"), "!condition")
                .Add(L.T("等于（==）", "Equal (==)"), "(a == b)")
                .Add(L.T("不等于（!=）", "Not equal (!=)"), "(a != b)")
                .Add(L.T("小于（<）", "Less than (<)"), "(a < b)")
                .Add(L.T("小于等于（<=）", "At most (<=)"), "(a <= b)")
                .Add(L.T("大于（>）", "Greater than (>)"), "(a > b)")
                .Add(L.T("大于等于（>=）", "At least (>=)"), "(a >= b)");

            group.AddGroup(L.T("字符串", "Strings"))
                .Add(L.T("合并", "Join"), "String.Join(\", \", values)")
                .Add(L.T("长度", "Length"), "text.Length")
                .Add(L.T("第 N 个字符", "Nth character"), "text.Substring(0, 1)")
                .Add(L.T("子串", "Substring"), "text.Substring(0, 1)")
                .Add(L.T("包含", "Contains"), "text.Contains(\"...\")")
                .Add(L.T("格式化", "Format"), "String.Format(\"{0:F2}\", value)")
                .Add(L.T("解析数字", "Parse number"), "double.TryParse(text, out value)");

            group.AddGroup(L.T("友好格式（带单位）", "Format with units"))
                .Add(L.T("加速度", "Acceleration"), "ModApi.Math.Units.GetAccelerationString((float)ctx.Craft.Data.Acceleration.magnitude)")
                .Add(L.T("角速度", "Angular velocity"), "ModApi.Math.Units.GetAngularVelocityString((float)ctx.Craft.Data.AngularVelocity.magnitude)")
                .Add(L.T("坐标", "Coordinates"), "ModApi.Math.Units.GetCoordinatesString(Vz.PciToLatLong(ctx, ctx.Craft.Data.Position).ToVector3())")
                .Add(L.T("密度", "Density"), "ModApi.Math.Units.GetDensityString((float)ctx.Craft.Data.AtmosphereSample.AirDensity)")
                .Add(L.T("距离", "Distance"), "ModApi.Math.Units.GetDistanceString((float)ctx.Craft.Data.AltitudeAboveSeaLevel)")
                .Add(L.T("能量", "Energy"), "ModApi.Math.Units.GetEnergyString(1000f)")
                .Add(L.T("力", "Force"), "ModApi.Math.Units.GetForceString(ctx.Craft.Data.CurrentEngineThrust)")
                .Add(L.T("比冲", "Specific impulse"), "ModApi.Math.Units.GetIspString((float)ctx.Craft.Data.Performance.CurrentIsp)")
                .Add(L.T("质量", "Mass"), "ModApi.Math.Units.GetMassString(ctx.Craft.Data.CurrentMass)")
                .Add(L.T("功率", "Power"), "ModApi.Math.Units.GetPowerString(1000f)")
                .Add(L.T("压强", "Pressure"), "ModApi.Math.Units.GetPressureString((float)ctx.Craft.Data.AtmosphereSample.AirPressure)")
                .Add(L.T("温度", "Temperature"), "ModApi.Math.Units.GetTemperatureString((float)ctx.Craft.Data.AtmosphereSample.Temperature)")
                .Add(L.T("相对时间", "Relative time"), "ModApi.Math.Units.GetRelativeTimeString(ctx.Craft.TimeSinceLaunch)")
                .Add(L.T("时间（日期）", "Date and time"), "ModApi.Math.Units.GetStopwatchTimeString(ctx.Craft.TotalTime)")
                .Add(L.T("速度", "Speed"), "ModApi.Math.Units.GetVelocityString((float)ctx.Craft.Data.SurfaceVelocity.magnitude)");

            group.AddGroup(L.T("向量", "Vectors"))
                .Add(L.T("构造向量", "Create vector"), "new Vector3d(0.0, 0.0, 0.0)")
                .Add(L.T("X 分量", "X component"), "vec.x")
                .Add(L.T("Y 分量", "Y component"), "vec.y")
                .Add(L.T("Z 分量", "Z component"), "vec.z")
                .Add(L.T("长度", "Length"), "vec.magnitude")
                .Add(L.T("归一化", "Normalize"), "vec.normalized")
                .Add(L.T("夹角", "Angle"), "Vector3d.Angle(a, b)")
                .Add(L.T("限制向量长度", "Clamp magnitude"), "Vector3d.ClampMagnitude(ctx.Craft.Data.Velocity, 100.0)")
                .Add(L.T("叉积", "Cross product"), "Vector3d.Cross(a, b)")
                .Add(L.T("点积", "Dot product"), "Vector3d.Dot(a, b)")
                .Add(L.T("两点距离", "Distance"), "Vector3d.Distance(a, b)")
                .Add(L.T("分量最小值", "Component minimum"), "Vector3d.Min(ctx.Craft.Data.Velocity, Vector3d.zero)")
                .Add(L.T("分量最大值", "Component maximum"), "Vector3d.Max(ctx.Craft.Data.Velocity, Vector3d.zero)")
                .Add(L.T("投影", "Project"), "Vector3d.Project(v, onNormal)")
                .Add(L.T("逐分量缩放", "Scale components"), "Vector3d.Scale(ctx.Craft.Data.Velocity, new Vector3d(1, 0, 1))")
                .Add(L.T("零向量", "Zero vector"), "Vector3d.zero")
                .Add(L.T("向上", "Up"), "Vector3d.up")
                .Add(L.T("正前方", "Forward"), "Vector3d.forward")
                .Add(L.T("线性插值", "Linear interpolation"), "Vector3d.Lerp(a, b, t)")
                .Add(L.T("反射", "Reflect"), "Vector3d.Reflect(v, normal)");

            group.Add(L.T("求值 fUNk 表达式", "Evaluate fUNk expression"),
                    "var input = ctx.Craft.GetInputExpression(\"Throttle\");\nobject value;\ntry\n{\n    value = input.DynamicInvoke();\n}\nfinally\n{\n    ctx.Craft.ReleaseInputExpression(input);\n}")
                .Add(L.T("真", "True"), "true")
                .Add(L.T("假", "False"), "false");

            return group;
        }

        private static VzSnippetGroup BuildCraftInstructions()
        {
            VzSnippetGroup group = new VzSnippetGroup(L.T("载具指令", "Craft controls"));

            group.AddGroup(L.T("分级与激活组", "Stages and groups"))
                .Add(L.T("激活下一级", "Activate next stage"), "ctx.Craft.ActivateNextStage();")
                .Add(L.T("设置激活组", "Set activation group"), "ctx.Craft.SetActivationGroupState(1, true);");

            group.AddGroup(L.T("载具输入", "Craft inputs"))
                .Add(L.T("姿态 · 滚转输入", "Roll input"), "ctx.Craft.Inputs.Roll = (float)roll;")
                .Add(L.T("姿态 · 俯仰输入", "Pitch input"), "ctx.Craft.Inputs.Pitch = (float)pitch;")
                .Add(L.T("姿态 · 偏航输入", "Yaw input"), "ctx.Craft.Inputs.Yaw = (float)yaw;")
                .Add(L.T("节流阀 · 读取", "Read throttle"), "ctx.Craft.Inputs.Throttle")
                .Add(L.T("节流阀 · 设定", "Set throttle"), "ctx.Craft.Inputs.Throttle = (float)throttle;")
                .Add(L.T("节流阀 · 全开", "Full throttle"), "ctx.Craft.Inputs.Throttle = 1.0f;")
                .Add(L.T("节流阀 · 关闭", "Cut throttle"), "ctx.Craft.Inputs.Throttle = 0.0f;")
                .Add(L.T("节流阀 · 平滑", "Smooth throttle"), "ctx.Craft.Inputs.Throttle = (float)(0.85 * ctx.Craft.Inputs.Throttle + 0.15 * targetThrottle);")
                .Add(L.T("节流阀 · 限幅", "Limit throttle"), "ctx.Craft.Inputs.Throttle = (float)Math.Max(0.0, Math.Min(1.0, throttle));")
                .Add(L.T("节流阀 · 按高度", "Throttle by altitude"), "ctx.Craft.Inputs.Throttle = (float)Math.Max(0.0, Math.Min(1.0, (targetAltitude - ctx.Craft.Data.AltitudeAboveGroundLevel) * 0.05));")
                .Add(L.T("节流阀 · 垂直速度保持", "Hold vertical speed"), "double targetVs = -2.0;\ndouble vsError = targetVs - ctx.Craft.Data.VerticalSurfaceVelocity;\nctx.Craft.Inputs.Throttle = (float)Math.Max(0.0, Math.Min(1.0, ctx.Craft.Inputs.Throttle + vsError * 0.002));")
                .Add(L.T("刹车", "Brakes"), "ctx.Craft.Inputs.Brake = 1.0f;")
                .Add(L.T("滑块 1", "Slider 1"), "ctx.Craft.Inputs.Slider1 = 0.5f;")
                .Add(L.T("滑块 2", "Slider 2"), "ctx.Craft.Inputs.Slider2 = 0.5f;")
                .Add(L.T("滑块 3", "Slider 3"), "ctx.Craft.Inputs.Slider3 = 0.5f;")
                .Add(L.T("滑块 4", "Slider 4"), "ctx.Craft.Inputs.Slider4 = 0.5f;")
                .Add(L.T("平移 · 前后", "Translate forward / back"), "ctx.Craft.Inputs.TranslateForward = (float)forward;")
                .Add(L.T("平移 · 左右", "Translate left / right"), "ctx.Craft.Inputs.TranslateRight = (float)right;")
                .Add(L.T("平移 · 上下", "Translate up / down"), "ctx.Craft.Inputs.TranslateUp = (float)up;")
                .Add(L.T("平移 · 开关", "Toggle translation"), "ctx.Craft.Inputs.TranslationMode = true;");

            group.AddGroup(L.T("目标与航向", "Target and heading"))
                .Add(L.T("载具航向角", "Craft heading"), "Vz.SetNavHeading(ctx, 90.0);")
                .Add(L.T("载具俯仰角", "Craft pitch"), "Vz.SetNavPitch(ctx, 45.0);")
                .Add(L.T("锁定俯仰+航向", "Lock pitch and heading"), "Vz.LockHeadingAngles(ctx, 45.0, 90.0);")
                .Add(L.T("设置目标（名称）", "Set target by name"), L.T("Vz.SetTargetNode(ctx, \"名称\");", "Vz.SetTargetNode(ctx, \"name\");"))
                .Add(L.T("设置目标（坐标）", "Set target by position"), "Vz.SetTargetVector(ctx, new Vector3d(0.0, 0.0, 0.0));")
                .Add(L.T("解锁航向", "Unlock heading"), "Vz.UnlockHeading(ctx);")
                .Add(L.T("锁定顺行", "Lock prograde"), IndicatorLock("VelocityPrograde", "Vz.LockHeading(ctx, ctx.Craft.Data.Velocity);"))
                .Add(L.T("锁定逆行", "Lock retrograde"), IndicatorLock("VelocityRetrograde", "Vz.LockHeading(ctx, -ctx.Craft.Data.Velocity);"))
                .Add(L.T("锁定目标指示器", "Lock target indicator"), IndicatorLock("Target"))
                .Add(L.T("锁定机动节点方向", "Lock burn direction"), IndicatorLock("ManeuverNode"))
                .Add(L.T("锁定当前航向", "Lock current heading"), "Vz.LockCurrentHeading(ctx);")
                .Add(L.T("锁定航向（方向）", "Lock direction"), "Vz.LockHeading(ctx, new Vector3d(0.0, 0.0, 1.0));")
                .Add(L.T("锁定到坐标", "Lock to coordinates"), "Vz.LockHeadingToward(ctx, new Vector3d(0.0, 0.0, 0.0));")
                .Add(L.T("锁定到目标点", "Lock to target position"), "var target = ctx.Craft.Data.NavSphereTarget;\nif (target != null)\n{\n    Vz.LockHeadingToward(ctx, target.Position);\n}")
                .Add(L.T("是否锁定航向", "Heading locked"), "ctx.Craft.CraftScript.CraftNode.Controls.TargetHeading.HasValue");

            group.AddGroup("PID")
                .Add(L.T("设置俯仰 PID（P,I,D）", "Set pitch PID"), "Vz.SetPidPitch(ctx, 1.0, 0.0, 0.1);")
                .Add(L.T("设置滚转 PID（P,I,D）", "Set roll PID"), "Vz.SetPidRoll(ctx, 1.0, 0.0, 0.1);")
                .Add(L.T("读取俯仰 PID", "Read pitch PID"), "Vector3d pitchPid = Vz.GetPidPitch(ctx);")
                .Add(L.T("读取滚转 PID", "Read roll PID"), "Vector3d rollPid = Vz.GetPidRoll(ctx);");

            group.AddGroup(L.T("时间与载具切换", "Time and craft"))
                .Add(L.T("时间模式 · 暂停", "Pause"), "ctx.Craft.TimeMode = ModApi.Craft.Program.Craft.TimeModeType.Paused;")
                .Add(L.T("时间模式 · 慢动作", "Slow motion"), "ctx.Craft.TimeMode = ModApi.Craft.Program.Craft.TimeModeType.SlowMotion;")
                .Add(L.T("时间模式 · 正常", "Normal speed"), "ctx.Craft.TimeMode = ModApi.Craft.Program.Craft.TimeModeType.Normal;")
                .Add(L.T("时间模式 · 快进", "Fast forward"), "ctx.Craft.TimeMode = ModApi.Craft.Program.Craft.TimeModeType.FastForward;")
                .Add(L.T("时间加速（1 至 10）", "Time warp (1 to 10)"), "ctx.Craft.TimeMode = ModApi.Craft.Program.Craft.TimeModeType.TimeWarp1;")
                .Add(L.T("切换到载具（ID）", "Switch craft by ID"), "var craft = ctx.Craft.GetCraftNode(0);\nif (craft != null) ctx.Craft.SwitchToCraftNode(craft);")
                .Add(L.T("切换到载具（名称）", "Switch craft by name"), L.T("var craft = ctx.Craft.GetCraftNodeByName(\"载具名称\");\nif (craft != null) ctx.Craft.SwitchToCraftNode(craft);", "var craft = ctx.Craft.GetCraftNodeByName(\"craftName\");\nif (craft != null) ctx.Craft.SwitchToCraftNode(craft);"));

            const string camera = "ctx.Craft.SetCameraProperty(ModApi.Craft.Program.Craft.CameraProperty.";
            group.AddGroup(L.T("相机", "Camera"))
                .Add(L.T("X 轴旋转", "Rotate X"), camera + "RotationX, new ExpressionResult { NumberValue = 15.0 });")
                .Add(L.T("Y 轴旋转", "Rotate Y"), camera + "RotationY, new ExpressionResult { NumberValue = 45.0 });")
                .Add(L.T("倾斜", "Tilt"), camera + "Tilt, new ExpressionResult { NumberValue = 0.0 });")
                .Add(L.T("缩放", "Zoom"), camera + "Zoom, new ExpressionResult { NumberValue = 1.0 });")
                .Add(L.T("相机模式", "Camera mode"), camera + L.T("CameraMode, new ExpressionResult { TextValue = \"模式名称\" });", "CameraMode, new ExpressionResult { TextValue = \"modeName\" });"))
                .Add(L.T("相机编号（从 1 开始）", "Camera index (from 1)"), camera + "CameraModeIndex, new ExpressionResult { NumberValue = 1 });")
                .Add(L.T("目标偏移", "Target offset"), "ctx.Craft.CraftScript.CameraTargetOffset = Vector3.zero;");

            AddPartCommands(group.AddGroup(L.T("零件控制", "Part controls")));

            group.AddGroup(L.T("声音", "Sound"))
                .Add(L.T("播放蜂鸣", "Beep"), "ctx.Craft.PlayBeepSound(440f, 0.5f, 0.2f);")
                .Add(L.T("指定波形播放", "Play waveform"), "ctx.Craft.PlayBeepSound(440f, 0.5f, 0.2f, ModApi.Audio.BeepWaveform.Sine);")
                .Add(L.T("音符频率（Hz）", "Note frequency (Hz)"),
                    "string note = \"A\";\nint octave = 4;\nstring[] notes = { \"C\", \"C#\", \"D\", \"D#\", \"E\", \"F\", \"F#\", \"G\", \"G#\", \"A\", \"A#\", \"B\" };\nint key = Array.IndexOf(notes, note);\ndouble frequency = key < 0 ? 0.0 : 440.0 * Math.Pow(2.0, (key - 9) / 12.0 + octave - 4);")
                .Add(L.T("停止播放", "Stop sound"), "ctx.Craft.StopSound();")
                .Add(L.T("朗读文本", "Speak text"), "ctx.Craft.Speak(\"text\", 2f, 440f);");

            return group;
        }

        private static string IndicatorLock(string indicator, string background = null)
        {
            string code = "if (ctx.Craft.CraftScript.CraftNode?.IsPlayer == true)\n{\n" +
                "    ctx.Craft.NavSphere.LockedIndicator = ModApi.Flight.UI.NavSphereIndicatorType." + indicator + ";\n}";
            return background == null ? code : code + "\nelse\n{\n    " + background + "\n}";
        }

        // Re-evaluate the executing craft's assembly on each lookup, including after staging.
        private const string AssemblyPath = "ctx.Craft.CraftScript.Data.Assembly";
        private static string PartIdByName => "(" + AssemblyPath + L.T(".GetPartByName(\"零件名称\")?.Id ?? -1)", ".GetPartByName(\"partName\")?.Id ?? -1)");

        private static void AddPartCommands(VzSnippetGroup group)
        {
            const string activate = "if (!part.Data.Activated) part.Activate();";
            const string transfer = "ctx.Craft.SetPartFuelTransfer(part, ModApi.Craft.Parts.FuelTransferMode.";
            group.Add(L.T("激活零件", "Activate part"), PartCommand(activate))
                .Add(L.T("关闭零件", "Deactivate part"), PartCommand("if (part.Data.Activated) part.Deactivate();"))
                .Add(L.T("按名称激活零件", "Activate part by name"), PartCommand(activate, byName: true))
                .Add(L.T("相机聚焦零件", "Focus on part"), PartCommand("part.FocusCameraOnPart(true);"))
                .Add(L.T("取消聚焦", "Clear focus"), PartCommand("part.FocusCameraOnPart(false);"))
                .Add(L.T("修改零件名称", "Rename part"), PartCommand(L.T("part.Name = \"新名称\";", "part.Name = \"newName\";"), useScript: false))
                .Add(L.T("引爆零件（强度 0 至 1）", "Explode part (0 to 1)"), PartCommand("float power = 0.5f;\n        part.BodyScript?.ExplodePart(part, 10f * Mathf.Clamp01(power));"))
                .Add(L.T("燃料转移 · 排出", "Drain fuel"), PartCommand(transfer + "Drain);"))
                .Add(L.T("燃料转移 · 注入", "Fill fuel"), PartCommand(transfer + "Fill);"))
                .Add(L.T("燃料转移 · 停止", "Stop fuel transfer"), PartCommand(transfer + "None);"));
        }

        private static string PartCommand(string action, bool byName = false, bool useScript = true)
        {
            // A negative placeholder keeps an unedited command from acting on a real part.
            string lookup = byName ? L.T(".GetPartByName(\"零件名称\")", ".GetPartByName(\"partName\")") : ".GetPartById(-1)";
            return "{\n    var part = " + AssemblyPath + lookup + (useScript ? "?.PartScript" : "") + ";" +
                (byName ? "" : L.T(" // 将 -1 换成零件 ID", " // Replace -1 with the part ID")) +
                "\n    if (part != null)\n    {\n        " + action + "\n    }\n}";
        }

        private static void AddPartInformation(VzSnippetGroup group)
        {
            const string part = AssemblyPath + ".GetPartById(0)";
            group.Add(L.T("通过 ID 获取零件名称", "Part name by ID"), "(" + part + "?.Name ?? \"\")")
                .Add(L.T("质量（kg）", "Mass (kg)"), "((" + part + "?.Mass ?? 0f) * 100f)")
                .Add(L.T("干重（kg）", "Dry mass (kg)"), "((" + part + "?.PartMass.Dry ?? 0f) * 100f)")
                .Add(L.T("湿重（kg）", "Wet mass (kg)"), "((" + part + "?.PartMass.Wet ?? 0f) * 100f)")
                .Add(L.T("开关状态", "Active state"), "(" + part + "?.Activated ?? false)")
                .Add(L.T("零件类型", "Part type"), "(" + part + "?.PartType?.Name ?? \"\")")
                .Add(L.T("零件位置（PCI）", "Position (PCI)"), "var part = " + part + "?.PartScript;\nVector3d position = part == null ? Vector3d.zero : ctx.Craft.CraftScript.ReferenceFrame.FrameToPlanetPosition(part.Transform.position);")
                .Add(L.T("温度（K）", "Temperature (K)"), "(" + part + "?.PartScript?.Temperature ?? 0f)")
                .Add(L.T("阻力（N）", "Drag (N)"), "(" + part + "?.PartScript?.GetEstimatedDragForce() ?? 0f)")
                .Add(L.T("运行程序的零件 ID", "Program part ID"), "(ctx.Craft.ExecutingPart?.Id ?? -1)")
                .Add(L.T("最小零件 ID", "Minimum part ID"), "System.Linq.Enumerable.Min(" + AssemblyPath + ".Parts, part => part.Id)")
                .Add(L.T("最大零件 ID", "Maximum part ID"), "System.Linq.Enumerable.Max(" + AssemblyPath + ".Parts, part => part.Id)")
                .Add(L.T("浸没率", "Submerged fraction"), "(" + part + "?.PartScript?.WaterPhysics?.UnderWaterAmount ?? 0f)")
                .Add(L.T("通过零件名称获取零件 ID", "Part ID by name"), PartIdByName)
                .Add(L.T("零件局部向量 → PCI", "Part vector → PCI"), "ctx.Craft.ConvertLocalToPCI(" + part + "?.PartScript, Vector3.forward)")
                .Add(L.T("PCI → 零件局部向量", "PCI → part vector"), "ctx.Craft.ConvertPCIToLocal(" + part + "?.PartScript, ctx.Craft.Data.North)")
                .Add(L.T("按名称获取全部同名 ID", "All IDs by part name"),
                    "var partIds = new List<int>();\nforeach (var part in " + AssemblyPath + L.T(".Parts)\n{\n    if (string.Equals(part.Name, \"零件名称\", StringComparison.OrdinalIgnoreCase))\n        partIds.Add(part.Id);\n}", ".Parts)\n{\n    if (string.Equals(part.Name, \"partName\", StringComparison.OrdinalIgnoreCase))\n        partIds.Add(part.Id);\n}"))
                .Add(L.T("查找零件并判断是否存在", "Find part and check ID"),
                    "int partId = " + PartIdByName + L.T(";\nif (partId != -1)\n{\n    Vz.LogMessage(ctx, \"零件 ID = \" + partId);\n}", ";\nif (partId != -1)\n{\n    Vz.LogMessage(ctx, \"Part ID = \" + partId);\n}"))
                .Add(L.T("零件数量", "Part count"), AssemblyPath + ".Parts.Count")
                .Add(L.T("按 ID 获取零件对象", "Get part by ID"), part)
                .Add(L.T("零件是否存在", "Part exists"), "(" + part + " != null)");
        }

        private static void AddCraftQueries(VzSnippetGroup group)
        {
            const string craft = "ctx.Craft.GetCraftNode(0)";
            const string bounds = "var ship = " + craft + "?.CraftScript;\nVector3d corner = ship == null ? Vector3d.zero : (Vector3d)(ship.CalculateBounds().";
            group.Add(L.T("高度（ASL）", "Altitude (ASL)"), "(" + craft + "?.Altitude ?? 0.0)")
                .Add(L.T("已摧毁或不存在", "Destroyed or missing"), "(" + craft + "?.IsDestroyed ?? true)")
                .Add(L.T("是否接地", "Grounded"), "(" + craft + "?.InContactWithPlanet ?? false)")
                .Add(L.T("质量（kg）", "Mass (kg)"), "((" + craft + "?.CraftMass ?? 0f) * 100f)")
                .Add(L.T("通过 ID 获取载具名称", "Craft name by ID"), "(" + craft + "?.Name ?? \"\")")
                .Add(L.T("零件数量", "Part count"), "(" + craft + "?.CraftPartCount ?? 0)")
                .Add(L.T("所在行星", "Parent planet"), "(" + craft + "?.Parent?.Name ?? \"\")")
                .Add(L.T("位置（PCI）", "Position (PCI)"), "(" + craft + "?.Position ?? Vector3d.zero)")
                .Add(L.T("速度（PCI）", "Velocity (PCI)"), "(" + craft + "?.Velocity ?? Vector3d.zero)")
                .Add(L.T("是否为玩家载具", "Player craft"), "(" + craft + "?.IsPlayer ?? false)")
                .Add(L.T("包围盒最小点", "Bounds minimum"), bounds + "min - ship.CenterOfMass.position);")
                .Add(L.T("包围盒最大点", "Bounds maximum"), bounds + "max - ship.CenterOfMass.position);");
            AddOrbitQueries(group.AddGroup(L.T("按载具 ID 查轨道", "Orbit by craft ID")), craft);
            group.Add(L.T("通过载具名称获取载具 ID", "Craft ID by name"), L.T("(ctx.Craft.GetCraftNodeByName(\"载具名称\")?.NodeId ?? -1)", "(ctx.Craft.GetCraftNodeByName(\"craftName\")?.NodeId ?? -1)"))
                .Add(L.T("运行程序的载具 ID", "Program craft ID"), "(ctx.Craft.CraftScript.CraftNode?.NodeId ?? -1)")
                .Add(L.T("按 ID 获取载具对象", "Get craft by ID"), craft);
        }

        private static void AddOrbitQueries(VzSnippetGroup group, string node)
        {
            string orbit = "(" + node + "?.Orbit?.";
            group.Add(L.T("远点位置", "Apoapsis position"), orbit + "Apoapsis ?? Vector3d.zero)")
                .Add(L.T("近点位置", "Periapsis position"), orbit + "Periapsis ?? Vector3d.zero)")
                .Add(L.T("轨道周期", "Orbital period"), orbit + "Period ?? -1.0)")
                .Add(L.T("到远点时间", "Time to apoapsis"), orbit + "GetTimeToApoapsis() ?? -1.0)")
                .Add(L.T("到近点时间", "Time to periapsis"), orbit + "GetTimeToPeriapsis() ?? -1.0)")
                .Add(L.T("倾角（弧度）", "Inclination (rad)"), orbit + "Inclination ?? -1.0)")
                .Add(L.T("偏心率", "Eccentricity"), orbit + "Eccentricity ?? -1.0)")
                .Add(L.T("平近点角（弧度）", "Mean anomaly (rad)"), orbit + "MeanAnomaly ?? -1.0)")
                .Add(L.T("平均运动（弧度/秒）", "Mean motion (rad/s)"), orbit + "MeanMotion ?? -1.0)")
                .Add(L.T("近点幅角（弧度）", "Argument of periapsis (rad)"), orbit + "PeriapsisAngle ?? -1.0)")
                .Add(L.T("升交点赤经（弧度）", "Ascending node RA (rad)"), orbit + "RightAscensionOfAscendingNode ?? -1.0)")
                .Add(L.T("真近点角（弧度）", "True anomaly (rad)"), orbit + "TrueAnomaly ?? -1.0)")
                .Add(L.T("半长轴", "Semi-major axis"), orbit + "SemiMajorAxis ?? -1.0)")
                .Add(L.T("半短轴", "Semi-minor axis"), orbit + "SemiMinorAxis ?? -1.0)");
        }

        // Use the native Planet expression for list filtering and water configuration.
        private static string PlanetValue(string op, string result, string field = "ListValue",
            string name = "\"Droo\"")
        {
            return "var " + result + "Query = new ModApi.Craft.Program.Expressions.PlanetExpression();\n" +
                result + "Query.SetListValue(null, \"" + op + "\");\n" +
                result + "Query.InitializeExpressions(new ModApi.Craft.Program.Expressions.ConstantExpression(" + name + "));\n" +
                "var " + result + " = " + result + "Query.Evaluate(ctx)." + field + ";";
        }

        private static void AddPlanetQueries(VzSnippetGroup group)
        {
            const string planet = "ctx.Craft.GetPlanet(\"Droo\")";
            const string data = "(" + planet + "?.PlanetData?.";
            group.Add(L.T("行星质量", "Planet mass"), data + "Mass ?? 0.0)")
                .Add(L.T("半径", "Radius"), data + "Radius ?? 0.0)")
                .Add(L.T("是否有固体地面", "Solid surface"), data + "HasTerrainPhysics ?? false)")
                .Add(L.T("表面空气密度", "Surface air density"), data + "AtmosphereData?.SurfaceAirDensity ?? 0.0)")
                .Add(L.T("大气高度", "Atmosphere height"), data + "AtmosphereData?.Height ?? 0.0)")
                .Add(L.T("大气标高", "Scale height"), data + "AtmosphereData?.ScaleHeight ?? 0.0)")
                .Add(L.T("大气元素", "Atmospheric elements"), PlanetValue("atmosphereElements", "gasIds"))
                .Add(L.T("大气成分（质量分数）", "Atmospheric mass fractions"), PlanetValue("atmosphereComposition", "fractions"))
                .Add(L.T("水圈元素", "Hydrosphere elements"), PlanetValue("hydrosphereElement", "liquidId", "TextValue"))
                .Add(L.T("水圈密度", "Hydrosphere density"), PlanetValue("hydrosphereDensity", "liquidDensity", "NumberValue"))
                .Add(L.T("引力影响范围半径", "SOI radius"), "(" + planet + "?.SphereOfInfluence ?? 0.0)")
                .Add(L.T("太阳位置", "Sun position"), "(" + planet + "?.SolarPosition ?? Vector3d.zero)")
                .Add(L.T("子行星名称列表", "Child planet names"), PlanetValue("childPlanets", "childPlanets"))
                .Add(L.T("载具名称列表", "Craft names"), PlanetValue("crafts", "craftNames"))
                .Add(L.T("载具 ID 列表", "Craft IDs"), PlanetValue("craftids", "craftIds"))
                .Add(L.T("母天体名称", "Parent body name"), "(" + planet + "?.Parent?.Name ?? \"\")")
                .Add(L.T("地面建筑列表", "Surface structures"), PlanetValue("structures", "structures"))
                .Add(L.T("自转周期", "Rotation period"), PlanetValue("day", "dayLength", "NumberValue"))
                .Add(L.T("公转周期", "Revolution period"), "(" + planet + "?.Orbit?.Period ?? 0.0)")
                .Add(L.T("轨道速度", "Orbital speed"), "(" + planet + "?.Orbit?.Velocity ?? Vector3d.zero)");
            AddOrbitQueries(group.AddGroup(L.T("行星轨道", "Planet orbit")), planet);
            group.Add(L.T("按名称获取行星", "Planet by name"), planet)
                .Add(L.T("当前行星", "Current planet"), "ctx.Craft.CraftScript.CraftNode.Parent");
        }

        private static VzSnippetGroup BuildCraftInformation()
        {
            VzSnippetGroup group = new VzSnippetGroup(L.T("载具信息", "Craft information"));

            group.AddGroup(L.T("高度", "Altitude"))
                .Add(L.T("离地高度（AGL）", "Above ground (AGL)"), "ctx.Craft.Data.AltitudeAboveGroundLevel")
                .Add(L.T("海拔高度（ASL）", "Above sea level (ASL)"), "ctx.Craft.Data.AltitudeAboveSeaLevel")
                .Add(L.T("海床高度（ASF）", "Above sea floor (ASF)"), "ctx.Craft.Data.AltitudeAboveTerrain");

            group.AddGroup(L.T("轨道", "Orbit"))
                .Add(L.T("远地点高度", "Apoapsis altitude"), "ctx.Craft.Data.Orbit.ApoapsisAltitude")
                .Add(L.T("近地点高度", "Periapsis altitude"), "ctx.Craft.Data.Orbit.PeriapsisAltitude")
                .Add(L.T("到远地点时间", "Time until apoapsis"), "ctx.Craft.Data.Orbit.ApoapsisTime")
                .Add(L.T("到近地点时间", "Time until periapsis"), "ctx.Craft.Data.Orbit.PeriapsisTime")
                .Add(L.T("偏心率", "Eccentricity"), "ctx.Craft.Data.Orbit.Eccentricity")
                .Add(L.T("轨道倾角", "Orbital inclination"), "ctx.Craft.Data.Orbit.Inclination")
                .Add(L.T("轨道周期", "Orbital period"), "ctx.Craft.Data.Orbit.Period");

            group.AddGroup(L.T("大气", "Atmosphere"))
                .Add(L.T("空气密度", "Air density"), "ctx.Craft.Data.AtmosphereSample.AirDensity")
                .Add(L.T("大气压", "Air pressure"), "ctx.Craft.Data.AtmosphereSample.AirPressure")
                .Add(L.T("音速", "Speed of sound"), "ctx.Craft.Data.AtmosphereSample.SpeedOfSound")
                .Add(L.T("温度", "Temperature"), "ctx.Craft.Data.AtmosphereSample.Temperature")
                .Add(L.T("大气元素", "Atmospheric elements"), PlanetValue("atmosphereElements", "gasIds", "ListValue", "ctx.Craft.Data.Orbit.Parent.Name"))
                .Add(L.T("大气成分（质量分数）", "Atmospheric mass fractions"), PlanetValue("atmosphereComposition", "fractions", "ListValue", "ctx.Craft.Data.Orbit.Parent.Name"));

            group.AddGroup(L.T("性能", "Performance"))
                .Add(L.T("发动机推力", "Engine thrust"), "ctx.Craft.Data.CurrentEngineThrustUnscaled")
                .Add(L.T("质量", "Mass"), "ctx.Craft.Data.CurrentMassUnscaled")
                .Add(L.T("干重", "Dry mass"), "(ctx.Craft.Data.CurrentMass - ctx.Craft.Data.FuelMass) * 100.0")
                .Add(L.T("燃料质量", "Fuel mass"), "ctx.Craft.Data.FuelMass * 100.0")
                .Add(L.T("最大发动机推力", "Max engine thrust"), "ctx.Craft.Data.MaxActiveEngineThrustUnscaled")
                .Add(L.T("推重比（TWR）", "Thrust to weight (TWR)"), "ctx.Craft.Data.Performance.ThrustToWeightRatio")
                .Add(L.T("当前比冲", "Current specific impulse"), "ctx.Craft.Data.Performance.CurrentIsp")
                .Add(L.T("本级 ΔV", "Stage Δv"), "ctx.Craft.Data.Performance.DeltaVStage")
                .Add(L.T("本级燃烧时间", "Stage burn time"), "ctx.Craft.Data.Performance.RemainingBurnTime");

            group.AddGroup(L.T("燃料", "Fuel"))
                .Add(L.T("电池电量", "Battery charge"), "ctx.Craft.Data.RemainingBattery")
                .Add(L.T("本级燃料", "Stage fuel"), "ctx.Craft.Data.RemainingFuelInStage")
                .Add(L.T("单组元燃料", "Monopropellant"), "ctx.Craft.Data.RemainingMonopropellant")
                .Add(L.T("全部级燃料", "All stages"), "ctx.Craft.Data.Performance.FuelAllStagesPercentage");

            group.AddGroup(L.T("导航", "Navigation"))
                .Add(L.T("载具位置", "Craft position"), "ctx.Craft.Data.Position")
                .Add(L.T("目标位置", "Target position"), "(ctx.Craft.Data.NavSphereTarget == null ? Vector3d.zero : ctx.Craft.Data.NavSphereTarget.Position)")
                .Add(L.T("航向", "Heading"), "ctx.Craft.Data.Heading")
                .Add(L.T("俯仰角", "Pitch angle"), "ctx.Craft.Data.Pitch")
                .Add(L.T("玩家导航球目标航向", "Navball target heading"), "ctx.Craft.NavSphere.Heading")
                .Add(L.T("玩家导航球目标俯仰", "Navball target pitch"), "ctx.Craft.NavSphere.Pitch")
                .Add(L.T("倾斜角", "Bank angle"), "ctx.Craft.Data.BankAngle")
                .Add(L.T("迎角", "Angle of attack"), "ctx.Craft.Data.AngleOfAttack")
                .Add(L.T("侧滑角", "Sideslip"), "ctx.Craft.Data.SideSlip")
                .Add(L.T("北方", "North"), "ctx.Craft.Data.North")
                .Add(L.T("东方", "East"), "ctx.Craft.Data.East")
                .Add(L.T("载具滚转轴", "Roll axis"), "ctx.Craft.Data.CraftForward")
                .Add(L.T("载具俯仰轴", "Pitch axis"), "ctx.Craft.Data.CraftRight")
                .Add(L.T("载具偏航轴", "Yaw axis"), "ctx.Craft.Data.CraftUp");

            group.AddGroup(L.T("速度", "Speed"))
                .Add(L.T("表面速度", "Surface velocity"), "ctx.Craft.Data.SurfaceVelocity")
                .Add(L.T("轨道速度", "Orbital speed"), "ctx.Craft.Data.Velocity")
                .Add(L.T("目标速度", "Target velocity"), "(ctx.Craft.Data.NavSphereTarget == null ? Vector3d.zero : ctx.Craft.Data.NavSphereTarget.Velocity)")
                .Add(L.T("重力加速度", "Gravity"), "ctx.Craft.Data.Gravity")
                .Add(L.T("阻力加速度", "Drag acceleration"), "ctx.Craft.CraftScript.DragAcceleration")
                .Add(L.T("加速度", "Acceleration"), "ctx.Craft.Data.Acceleration")
                .Add(L.T("角速度", "Angular velocity"), "ctx.Craft.Data.AngularVelocity")
                .Add(L.T("横向速度", "Horizontal speed"), "ctx.Craft.Data.LateralSurfaceVelocity")
                .Add(L.T("垂直速度", "Vertical speed"), "ctx.Craft.Data.VerticalSurfaceVelocity")
                .Add(L.T("马赫数", "Mach number"), "ctx.Craft.Data.MachNumber");

            group.AddGroup(L.T("输入", "Inputs"))
                .Add(L.T("滚转", "Roll"), "ctx.Craft.Inputs.Roll")
                .Add(L.T("俯仰", "Pitch"), "ctx.Craft.Inputs.Pitch")
                .Add(L.T("偏航", "Yaw"), "ctx.Craft.Inputs.Yaw")
                .Add(L.T("节流阀", "Throttle"), "ctx.Craft.Inputs.Throttle")
                .Add(L.T("刹车", "Brakes"), "ctx.Craft.Inputs.Brake")
                .Add(L.T("滑块 1", "Slider 1"), "ctx.Craft.Inputs.Slider1")
                .Add(L.T("滑块 2", "Slider 2"), "ctx.Craft.Inputs.Slider2")
                .Add(L.T("滑块 3", "Slider 3"), "ctx.Craft.Inputs.Slider3")
                .Add(L.T("滑块 4", "Slider 4"), "ctx.Craft.Inputs.Slider4")
                .Add(L.T("前进位移", "Translate forward"), "ctx.Craft.Inputs.TranslateForward")
                .Add(L.T("右向位移", "Translate right"), "ctx.Craft.Inputs.TranslateRight")
                .Add(L.T("向上位移", "Translate up"), "ctx.Craft.Inputs.TranslateUp")
                .Add(L.T("平移模式", "Translation mode"), "ctx.Craft.Inputs.TranslationMode");

            group.AddGroup(L.T("杂项", "Other"))
                .Add(L.T("当前分级", "Current stage"), "(ctx.Craft.CraftScript.ActiveCommandPod == null ? 0.0 : ctx.Craft.CraftScript.ActiveCommandPod.CurrentStage)")
                .Add(L.T("分级级数", "Stage count"), "(ctx.Craft.CraftScript.ActiveCommandPod == null ? 0.0 : ctx.Craft.CraftScript.ActiveCommandPod.NumStages)")
                .Add(L.T("是否接地", "Grounded"), "ctx.Craft.Data.Grounded")
                .Add(L.T("太阳辐射", "Solar radiation"), "ctx.Craft.Data.SolarRadiationIntensity")
                .Add(L.T("用户相机位置", "Camera position"), "ModApi.Common.Game.Instance.FlightScene.ViewManager.GameView.GameCamera.PlanetPosition")
                .Add(L.T("用户相机朝向", "Camera forward"), "ctx.Craft.CraftScript.ReferenceFrame.FrameToPlanetVector(ModApi.Common.Game.Instance.FlightScene.ViewManager.GameView.GameCamera.Transform.forward)")
                .Add(L.T("用户相机上方向", "Camera up"), "ctx.Craft.CraftScript.ReferenceFrame.FrameToPlanetVector(ModApi.Common.Game.Instance.FlightScene.ViewManager.GameView.GameCamera.Transform.up)")
                .Add(L.T("俯仰 PID", "Pitch PID"), "ctx.Craft.PidGainsPitch")
                .Add(L.T("滚转 PID", "Roll PID"), "ctx.Craft.PidGainsRoll");

            group.AddGroup(L.T("时间", "Time"))
                .Add(L.T("帧间隔时间", "Frame delta"), "ctx.Craft.FrameDeltaTime")
                .Add(L.T("自发射以来时间", "Time since launch"), "ctx.Craft.TimeSinceLaunch")
                .Add(L.T("总时间", "Total time"), "ctx.Craft.TotalTime")
                .Add(L.T("加速倍数", "Warp factor"), "ModApi.Common.Game.Instance.FlightScene.TimeManager.CurrentMode.TimeMultiplier")
                .Add(L.T("真实时间", "Real time"), "(DateTime.Now - ModApi.Common.Game.Instance.StartTime).TotalSeconds");

            group.AddGroup(L.T("名称", "Names"))
                .Add(L.T("载具名", "Craft name"), "(ctx.Craft.CraftScript.CraftNode == null ? \"\" : ctx.Craft.CraftScript.CraftNode.Name)")
                .Add(L.T("行星名", "Planet name"), "ctx.Craft.Data.Orbit.Parent.Name")
                .Add(L.T("目标名", "Target name"), "(ctx.Craft.Data.NavSphereTarget == null ? \"\" : ctx.Craft.Data.NavSphereTarget.Name)")
                .Add(L.T("目标行星", "Target planet"), "(ctx.Craft.Data.NavSphereTarget == null ? \"\" : ctx.Craft.Data.NavSphereTarget.Parent.Name)");

            group.AddGroup(L.T("激活组", "Activation groups"))
                .Add(L.T("读取激活组", "Read activation group"), "ctx.Craft.GetActivationGroupState(1)");

            group.AddGroup(L.T("坐标转换", "Coordinates"))
                .Add(L.T("PCI → 经纬高（离地）", "PCI → lat/lon/AGL"), "Vector3d latLonAgl = Vz.PciToLatLong(ctx, ctx.Craft.Data.Position);")
                .Add(L.T("PCI → 经纬高（海平面）", "PCI → lat/lon/ASL"), "Vector3d latLonAsl = Vz.PciToLatLongAsl(ctx, ctx.Craft.Data.Position);")
                .Add(L.T("经纬高（离地） → PCI", "Lat/lon/AGL → PCI"), "Vector3d pci = Vz.LatLongToPci(ctx, 0.0, 0.0, 1000.0);")
                .Add(L.T("经纬高（海平面） → PCI", "Lat/lon/ASL → PCI"), "Vector3d pciAsl = Vz.LatLongAslToPci(ctx, 0.0, 0.0, 1000.0);")
                .Add(L.T("局部向量 → PCI", "Local vector → PCI"), "Vector3d pciDir = Vz.LocalVectorToPci(ctx, Vector3.forward);")
                .Add(L.T("PCI → 局部向量", "PCI → local vector"), "Vector3 localDir = Vz.PciVectorToLocal(ctx, pciDir);")
                .Add(L.T("局部点 → PCI", "Local point → PCI"), "Vector3d pciPoint = Vz.LocalPointToPci(ctx, Vector3.zero);")
                .Add(L.T("PCI → 局部点", "PCI → local point"), "Vector3 localPoint = Vz.PciPointToLocal(ctx, pciPoint);");

            group.AddGroup(L.T("地形与射线", "Terrain and rays"))
                .Add(L.T("地形颜色", "Terrain color"), "ctx.Craft.GetTerrainColor(new Vector3d(0.0, 0.0, 0.0))")
                .Add(L.T("地形高度", "Terrain elevation"), "ctx.Craft.GetTerrainHeight(new Vector3d(0.0, 0.0, 0.0))")
                .Add(L.T("射线投射（起点/方向为 PCI）", "Raycast (PCI)"),
                    @"int layerMask = -1543503872;
Vector3 origin = ctx.Craft.CraftScript.ReferenceFrame.PlanetToFramePosition(startPci);
Vector3 direction = ctx.Craft.CraftScript.ReferenceFrame.PlanetToFrameVector((Vector3)directionPci);
RaycastHit hitInfo;
Physics.Raycast(origin, direction, out hitInfo, 100000f, layerMask, QueryTriggerInteraction.Ignore);
Vector3d hit = hitInfo.collider == null ? Vector3d.zero : ctx.Craft.CraftScript.ReferenceFrame.FrameToPlanetPosition(hitInfo.point);");

            AddPlanetQueries(group.AddGroup(L.T("行星", "Planet")));
            AddPartInformation(group.AddGroup(L.T("零件（部件 ID 与属性）", "Part IDs and properties")));
            AddCraftQueries(group.AddGroup(L.T("载具 ID 与属性", "Craft IDs and properties")));

            return group;
        }

        private static VzSnippetGroup BuildEvents()
        {
            VzSnippetGroup group = new VzSnippetGroup(L.T("事件", "Events"));

            group.AddGroup(L.T("事件变量", "Event variables"))
                .Add(L.T("碰撞 · 部件名", "Collision part"), "string part = Vz.GetText(ctx, \"part\");")
                .Add(L.T("碰撞 · 对方", "Collision object"), "string other = Vz.GetText(ctx, \"other\");")
                .Add(L.T("碰撞 · 相对速度", "Relative speed"), "Vector3d velocity = Vz.GetVector(ctx, \"velocity\");")
                .Add(L.T("碰撞 · 冲量", "Collision impulse"), "double impulse = Vz.Get(ctx, \"impulse\");")
                .Add(L.T("爆炸 · 部件名", "Exploded part"), "string part = Vz.GetText(ctx, \"part\");")
                .Add(L.T("对接 · 载具A", "Docking craft A"), "string craftA = Vz.GetText(ctx, \"craftA\");")
                .Add(L.T("对接 · 载具B", "Docking craft B"), "string craftB = Vz.GetText(ctx, \"craftB\");")
                .Add(L.T("进入引力范围 · 行星", "Entered SOI of planet"), "string planet = Vz.GetText(ctx, \"planet\");")
                .Add(L.T("接收消息 · 文本数据", "Message text"), "string data = Vz.GetText(ctx, \"data\");")
                .Add(L.T("接收消息 · 数字数据", "Message number"), "double data = Vz.Get(ctx, \"data\");");

            group.AddGroup(L.T("广播消息", "Broadcast"))
                .Add(L.T("向本程序广播数字", "Number to program"),
                    L.T("ExpressionResult msg = new ExpressionResult();\nmsg.NumberValue = 42.0;\nctx.Craft.BroadcastMessage(ModApi.Craft.Program.Craft.BroadcastScope.Program, \"消息名\", msg);", "ExpressionResult msg = new ExpressionResult();\nmsg.NumberValue = 42.0;\nctx.Craft.BroadcastMessage(ModApi.Craft.Program.Craft.BroadcastScope.Program, \"message\", msg);"))
                .Add(L.T("向本载具广播文本", "Text to craft"),
                    L.T("ExpressionResult msg = new ExpressionResult();\nmsg.TextValue = \"text\";\nctx.Craft.BroadcastMessage(ModApi.Craft.Program.Craft.BroadcastScope.Craft, \"消息名\", msg);", "ExpressionResult msg = new ExpressionResult();\nmsg.TextValue = \"text\";\nctx.Craft.BroadcastMessage(ModApi.Craft.Program.Craft.BroadcastScope.Craft, \"message\", msg);"))
                .Add(L.T("向附近载具广播文本", "Text to nearby craft"),
                    L.T("ExpressionResult msg = new ExpressionResult();\nmsg.TextValue = \"text\";\nctx.Craft.BroadcastMessage(ModApi.Craft.Program.Craft.BroadcastScope.AllCrafts, \"消息名\", msg);", "ExpressionResult msg = new ExpressionResult();\nmsg.TextValue = \"text\";\nctx.Craft.BroadcastMessage(ModApi.Craft.Program.Craft.BroadcastScope.AllCrafts, \"message\", msg);"));

            return group;
        }

        private static VzSnippetGroup BuildVariables()
        {
            VzSnippetGroup group = new VzSnippetGroup(L.T("变量", "Variables"));

            group.AddGroup(L.T("当前作用域（优先本地，回退全局）", "Local, then global"))
                .Add(L.T("写入数字", "Set number"), "Vz.Set(ctx, \"name\", 0.0)")
                .Add(L.T("写入文本", "Set text"), "Vz.SetText(ctx, \"name\", \"text\")")
                .Add(L.T("写入向量", "Set vector"), "Vz.SetVector(ctx, \"name\", new Vector3d(0.0, 0.0, 1.0))")
                .Add(L.T("数字增加", "Increment number"), "Vz.Set(ctx, \"name\", Vz.Get(ctx, \"name\") + 1.0);")
                .Add(L.T("将变量设为用户输入", "Prompt for input"),
                    L.T("var request = ctx.Craft.RequestUserInput(\"请输入数值\", Vz.GetText(ctx, \"name\"));\nwhile (request == null)\n{\n    await 0;\n    request = ctx.Craft.RequestUserInput(\"请输入数值\", Vz.GetText(ctx, \"name\"));\n}\nawait Vz.Until(() => request.IsComplete);\nif (!request.IsCanceled) Vz.SetText(ctx, \"name\", request.Result);", "var request = ctx.Craft.RequestUserInput(\"Enter a number\", Vz.GetText(ctx, \"name\"));\nwhile (request == null)\n{\n    await 0;\n    request = ctx.Craft.RequestUserInput(\"Enter a number\", Vz.GetText(ctx, \"name\"));\n}\nawait Vz.Until(() => request.IsComplete);\nif (!request.IsCanceled) Vz.SetText(ctx, \"name\", request.Result);"))
                .Add(L.T("读取数字", "Get number"), "Vz.Get(ctx, \"name\")")
                .Add(L.T("读取文本", "Get text"), "Vz.GetText(ctx, \"name\")")
                .Add(L.T("读取向量", "Get vector"), "Vz.GetVector(ctx, \"name\")")
                .Add(L.T("读取变量对象", "Get variable object"), "Vz.GetVariable(ctx, \"name\")");

            group.AddGroup(L.T("全局变量", "Global variables"))
                .Add(L.T("写入全局数字", "Set global number"), "Vz.SetGlobal(ctx, \"name\", 0.0)")
                .Add(L.T("写入全局文本", "Set global text"), "Vz.SetGlobalText(ctx, \"name\", \"text\")")
                .Add(L.T("读取全局数字", "Get global number"), "Vz.GetGlobal(ctx, \"name\")")
                .Add(L.T("读取全局文本", "Get global text"), "Vz.GetGlobalText(ctx, \"name\")");

            return group;
        }

        private static VzSnippetGroup BuildLists()
        {
            VzSnippetGroup group = new VzSnippetGroup(L.T("列表", "Lists"));

            group.Add(L.T("添加到末尾", "Append"), "Vz.AddListItem(ctx, \"name\", 0.0);")
                .Add(L.T("插入到指定位置", "Insert at index"), "Vz.InsertListItem(ctx, \"name\", 0, 0.0);")
                .Add(L.T("移除指定位置", "Remove at index"), "Vz.RemoveListItemAt(ctx, \"name\", 0);")
                .Add(L.T("设置第 N 项", "Set item N"), "Vz.SetListItem(ctx, \"name\", 0, 0.0);")
                .Add(L.T("清空", "Clear"), "Vz.ClearList(ctx, \"name\");")
                .Add(L.T("排序（按文本）", "Sort by text"), "Vz.GetMutableList(ctx, \"name\").Sort((a, b) => a.StringValue.CompareTo(b.StringValue));\nVz.MarkListModified(ctx, \"name\");")
                .Add(L.T("反转", "Reverse"), "Vz.GetMutableList(ctx, \"name\").Reverse();\nVz.MarkListModified(ctx, \"name\");")
                .Add(L.T("初始化列表", "Initialize list"), "Vz.SetList(ctx, \"name\", values);")
                .Add(L.T("逗号分隔文本转列表", "CSV to list"), "var items = new List<ExpressionListItem>();\nforeach (string item in \"A, B, C\".Split(',')) items.Add(item.Trim());\nVz.SetList(ctx, \"name\", items);")
                .Add(L.T("读取第 N 项", "Get item N"), "Vz.GetListItem(ctx, \"name\", 0)")
                .Add(L.T("长度", "Length"), "Vz.GetListCount(ctx, \"name\")")
                .Add(L.T("查找索引（从 1 开始）", "Find index (from 1)"), L.T("(Vz.GetMutableList(ctx, \"name\").FindIndex(item => item.StringValue == \"目标值\") + 1)", "(Vz.GetMutableList(ctx, \"name\").FindIndex(item => item.StringValue == \"target\") + 1)"))
                .Add(L.T("读取列表（只读）", "Get read-only list"), "Vz.GetList(ctx, \"name\")")
                .Add(L.T("读取列表（可修改）", "Get mutable list"), "List<ExpressionListItem> list = Vz.GetMutableList(ctx, \"name\");")
                .Add(L.T("标记列表已修改", "Mark list modified"), "Vz.MarkListModified(ctx, \"name\");");

            return group;
        }

        private static VzSnippetGroup BuildMfd()
        {
            VzSnippetGroup group = new VzSnippetGroup(L.T("多功能显示屏", "Multi-function display"));

            const string create = "ctx.Craft.CreateMfdWidget(ModApi.Craft.Program.Craft.MfdWidgetType.";
            group.AddGroup(L.T("创建控件", "Create widgets"))
                .Add(L.T("创建椭圆", "Ellipse"), create + L.T("Sprite, \"控件名\", \"Ui/Sprites/Circle\");", "Sprite, \"widget\", \"Ui/Sprites/Circle\");"))
                .Add(L.T("创建标签控件", "Label widget"), create + L.T("Label, \"控件名\", null);", "Label, \"widget\", null);"))
                .Add(L.T("创建线段", "Line widget"), create + L.T("Line, \"控件名\", null);", "Line, \"widget\", null);"))
                .Add(L.T("创建仪表", "Gauge widget"), create + L.T("RadialGauge, \"控件名\", null);", "RadialGauge, \"widget\", null);"))
                .Add(L.T("创建矩形", "Rectangle"), create + L.T("Sprite, \"控件名\", \"Ui/Sprites/Common/White\");", "Sprite, \"widget\", \"Ui/Sprites/Common/White\");"))
                .Add(L.T("创建纹理", "Texture"), create + L.T("Texture, \"控件名\", null);", "Texture, \"widget\", null);"))
                .Add(L.T("创建姿态球", "Navball widget"), create + L.T("Navball, \"控件名\", null);", "Navball, \"widget\", null);"))
                .Add(L.T("创建地图", "Map widget"), create + L.T("Map, \"控件名\", null);", "Map, \"widget\", null);"));

            VzSnippetGroup layout = group.AddGroup(L.T("控件属性", "Widget properties"));
            AddWidgetProperty(layout, Widget, L.T("锚点位置", "Anchor position"), "AnchoredPosition", "Vector2.zero", "Vector2.zero");
            AddWidgetProperty(layout, Widget, L.T("最小锚点", "Min anchor"), "AnchorMin", "Vector2.zero", "Vector2.zero");
            AddWidgetProperty(layout, Widget, L.T("最大锚点", "Max anchor"), "AnchorMax", "Vector2.one", "Vector2.zero");
            AddWidgetProperty(layout, Widget, L.T("颜色", "Color"), "Color", "Vector3.one", "Vector3.zero");
            AddWidgetProperty(layout, Widget, L.T("不透明度", "Opacity"), "Opacity", "1f", "0f");
            AddWidgetProperty(layout, Widget, L.T("轴心", "Pivot"), "Pivot", "new Vector2(0.5f, 0.5f)", "Vector2.zero");
            AddWidgetProperty(layout, Widget, L.T("位置", "Position"), "LocalPosition", "new Vector2(0f, 0f)", "Vector2.zero");
            AddWidgetProperty(layout, Widget, L.T("旋转角", "Rotation"), "LocalRotation", "45f", "0f");
            AddWidgetProperty(layout, Widget, L.T("缩放", "Zoom"), "Scale", "Vector2.one", "Vector2.zero");
            AddWidgetProperty(layout, Widget, L.T("尺寸", "Size"), "Size", "new Vector2(120f, 40f)", "Vector2.zero");
            AddWidgetProperty(layout, Widget, L.T("可见性", "Visibility"), "Visible", "true", "false");

            VzSnippetGroup widgets = group.AddGroup(L.T("控件", "Widgets"));
            widgets.Add(L.T("获取控件", "Get widget"), L.T("var widget = ctx.Craft.GetMfdWidget(\"控件名\");", "var widget = ctx.Craft.GetMfdWidget(\"widget\");"))
                .Add(L.T("设置父控件", "Set parent"), Widget + L.T("?.SetParent(ctx.Craft.GetMfdWidget(\"父控件名\"), true);", "?.SetParent(ctx.Craft.GetMfdWidget(\"parent\"), true);"))
                .Add(L.T("设置锚点对齐", "Align anchors"), Widget + "?.SetAnchor(ModApi.Ui.Inspector.ElementAlignment.Center);")
                .Add(L.T("移到指定控件前面", "Move in front"), Widget + L.T("?.SetWidgetOrder(ctx.Craft.GetMfdWidget(\"目标控件\"), true);", "?.SetWidgetOrder(ctx.Craft.GetMfdWidget(\"target\"), true);"))
                .Add(L.T("移到指定控件后面", "Move behind"), Widget + L.T("?.SetWidgetOrder(ctx.Craft.GetMfdWidget(\"目标控件\"), false);", "?.SetWidgetOrder(ctx.Craft.GetMfdWidget(\"target\"), false);"))
                .Add(L.T("销毁控件", "Destroy widget"), Widget + "?.Destroy();")
                .Add(L.T("销毁全部控件", "Destroy all widgets"), "foreach (var child in ctx.Craft.GetMfdChildWidgets(null)) child.Destroy();")
                .Add(L.T("控件是否存在", "Widget exists"), "(" + Widget + " != null)")
                .Add(L.T("读取父控件名称", "Parent name"), "(" + Widget + "?.Parent?.Name ?? \"\")")
                .Add(L.T("局部坐标 → 显示坐标", "Local → display"), "(" + Widget + "?.ConvertLocalToDisplay(Vector3.zero) ?? Vector3.zero)")
                .Add(L.T("显示坐标 → 局部坐标", "Display → local"), "(" + Widget + "?.ConvertDisplayToLocal(Vector3.zero) ?? Vector3.zero)");

            VzSnippetGroup label = group.AddGroup(L.T("标签", "Label"));
            AddWidgetProperty(label, TypedWidget("Label"), L.T("文字", "Text"), "Text", "\"text\"", "\"\"");
            AddWidgetProperty(label, TypedWidget("Label"), L.T("字号", "Font size"), "FontSize", "18f", "0f");
            AddWidgetProperty(label, TypedWidget("Label"), L.T("自动调整大小", "Auto size"), "AutoSize", "true", "false");
            AddWidgetProperty(label, TypedWidget("Label"), L.T("文字对齐", "Text alignment"), "TextAlignment",
                "ModApi.Ui.Inspector.ElementAlignment.Center", "ModApi.Ui.Inspector.ElementAlignment.Center");

            string texture = TypedWidget("Texture");
            group.AddGroup(L.T("纹理绘制", "Texture drawing"))
                .Add(L.T("初始化纹理", "Initialize texture"), texture + "?.Initialize(128, 128);")
                .Add(L.T("设置像素", "Set pixel"), texture + "?.SetPixel(1, 1, Vector3.one, 1f);")
                .Add(L.T("绘制直线", "Draw line"), texture + "?.DrawLine(1, 1, 64, 64, Vector3.one, 1f);")
                .Add(L.T("绘制矩形", "Draw rectangle"), texture + "?.DrawBox(1, 1, 64, 32, Vector3.one, 1f);")
                .Add(L.T("绘制三角形", "Draw triangle"), texture + "?.DrawTri(new Vector3(1, 64, 32), new Vector3(1, 1, 64), Vector3.one, 1f);")
                .Add(L.T("读取像素颜色", "Pixel color"), "(" + texture + "?.GetPixel(1, 1) ?? Vector3.zero)")
                .Add(L.T("读取像素不透明度", "Pixel opacity"), "(" + texture + "?.GetPixelAlpha(1, 1) ?? 0f)")
                .Add(L.T("十六进制颜色转向量", "Hex color to vector"), "Color color;\nVector3d rgb = ColorUtility.TryParseHtmlString(\"#FF0000\", out color) ? new Vector3d(color.r, color.g, color.b) : Vector3d.zero;");

            VzSnippetGroup sprite = group.AddGroup(L.T("精灵图", "Sprite"));
            AddWidgetProperty(sprite, TypedWidget("Sprite"), L.T("填充方式", "Fill method"), "FillMethod", "\"Horizontal\"", "\"\"");
            AddWidgetProperty(sprite, TypedWidget("Sprite"), L.T("图标", "Icon"), "Icon", "\"Ui/Sprites/Circle\"", "\"\"");
            AddWidgetProperty(sprite, TypedWidget("Sprite"), L.T("填充量", "Fill amount"), "FillAmount", "0.5f", "0f");

            VzSnippetGroup gauge = group.AddGroup(L.T("仪表", "Gauge"));
            AddWidgetProperty(gauge, TypedWidget("Gauge"), L.T("背景颜色", "Background color"), "BackgroundColor", "Vector3.zero", "Vector3.zero");
            AddWidgetProperty(gauge, TypedWidget("Gauge"), L.T("填充颜色", "Fill color"), "FillColor", "Vector3.one", "Vector3.zero");
            AddWidgetProperty(gauge, TypedWidget("Gauge"), L.T("文字", "Text"), "Text", "\"50%\"", "\"\"");
            AddWidgetProperty(gauge, TypedWidget("Gauge"), L.T("文字颜色", "Text color"), "TextColor", "Vector3.one", "Vector3.zero");
            AddWidgetProperty(gauge, TypedWidget("Gauge"), L.T("数值", "Numbers"), "Value", "0.5f", "0f");

            VzSnippetGroup line = group.AddGroup(L.T("线段", "Line"));
            AddWidgetProperty(line, TypedWidget("Line"), L.T("线宽", "Width"), "Thickness", "2f");
            AddWidgetProperty(line, TypedWidget("Line"), L.T("长度", "Length"), "Length", "100f");
            line.Add(L.T("设置两端坐标", "Set endpoints"), TypedWidget("Line") + "?.SetLineEndPoints(Vector3.zero, new Vector3(100f, 50f, 0f));");

            VzSnippetGroup navball = group.AddGroup(L.T("姿态球", "Navball"));
            AddWidgetProperty(navball, TypedWidget("Navball"), L.T("顶部颜色", "Top color"), "TopColor", "new Vector3(0.2f, 0.5f, 1f)");
            AddWidgetProperty(navball, TypedWidget("Navball"), L.T("底部颜色", "Bottom color"), "BottomColor", "new Vector3(0.5f, 0.3f, 0.1f)");

            VzSnippetGroup map = group.AddGroup(L.T("地图", "Map"));
            AddWidgetProperty(map, TypedWidget("Map"), L.T("正北向上", "North up"), "NorthUp", "true");
            AddWidgetProperty(map, TypedWidget("Map"), L.T("缩放", "Zoom"), "Zoom", "1f");
            AddWidgetProperty(map, TypedWidget("Map"), L.T("手动模式", "Manual mode"), "ManualMode", "true");
            AddWidgetProperty(map, TypedWidget("Map"), L.T("行星", "Planet"), "PlanetName", "ctx.Craft.Data.Orbit.Parent.Name");
            AddWidgetProperty(map, TypedWidget("Map"), L.T("经纬度（手动）", "Manual lat/lon"), "Coordinates", "new Vector2d(0.0, 0.0)");
            AddWidgetProperty(map, TypedWidget("Map"), L.T("航向（手动）", "Manual heading"), "Heading", "90f");

            VzSnippetGroup events = group.AddGroup(L.T("控件事件", "Widget events"));
            AddWidgetEvent(events, L.T("拖动", "Drag"), "Drag");
            AddWidgetEvent(events, L.T("按下", "Press"), "PointerDown");
            AddWidgetEvent(events, L.T("抬起", "Release"), "PointerUp");
            AddWidgetEvent(events, L.T("点击", "Click"), "PointerClick");

            return group;
        }

        private static string Widget => L.T("ctx.Craft.GetMfdWidget(\"控件名\")", "ctx.Craft.GetMfdWidget(\"widget\")");

        private static string TypedWidget(string type)
        {
            return "(" + Widget + " as ModApi.Craft.Program.Craft.I" + type + "Widget)";
        }

        private static void AddWidgetProperty(VzSnippetGroup group, string widget, string title,
            string property, string example, string fallback = null)
        {
            // Scope the temporary so several settings can be inserted in the same method.
            group.Add(L.T("设置", "Set ") + title, "{\n    var widget = " + widget + ";\n    if (widget != null) widget." +
                property + " = " + example + ";\n}");
            if (fallback != null)
                group.Add(L.T("读取", "Get ") + title, "(" + widget + "?." + property + " ?? " + fallback + ")");
        }

        private static void AddWidgetEvent(VzSnippetGroup group, string title, string eventName)
        {
            string type = "ModApi.Flight.GameView.GameViewPointerEventType." + eventName;
            group.Add(title + L.T("时广播", " broadcast"), Widget + "?.SetEventHandler(" + type + L.T(", \"消息名\", \"数据\");", ", \"message\", \"data\");"))
                .Add(L.T("读取", "Get ") + title + L.T("消息名", " message"), "(" + Widget + "?.GetEventHandler(" + type + ") ?? \"\")");
        }

        private static VzSnippetGroup BuildCustomExpressions()
        {
            VzSnippetGroup group = new VzSnippetGroup(L.T("自定义表达式", "Custom expressions"));

            group.Add(L.T("调用表达式（任意结果）", "Call expression"), "Vz.Call(ctx, \"name\")")
                .Add(L.T("调用表达式（取数字）", "Call for number"), "Vz.CallNumber(ctx, \"name\")")
                .Add(L.T("直接调用同程序类（示例）", "Call static method"), "Helper.Run(ctx);")
                .Add(L.T("直接调用同程序实例（示例）", "Call instance method"), "new Helper().Run(ctx);");

            return group;
        }

        private static VzSnippetGroup BuildMathNet()
        {
            VzSnippetGroup group = new VzSnippetGroup(L.T("数学计算（MathNet）", "MathNet"));

            group.AddGroup(L.T("矩阵与向量", "Matrices and vectors"), true)
                .Add(L.T("创建矩阵", "Create matrix"),
                    "var A = MathNet.Numerics.LinearAlgebra.Matrix<double>.Build.DenseOfArray(new double[,] { { 2.0, 1.0 }, { 1.0, 3.0 } });")
                .Add(L.T("创建向量", "Create vector"),
                    "var v = MathNet.Numerics.LinearAlgebra.Vector<double>.Build.Dense(new[] { 3.0, 4.0 });")
                .Add(L.T("解线性方程组", "Solve linear system"),
                    L.T("var x = A.Solve(b);   // 解 A*x = b", "var x = A.Solve(b);   // Solve A*x = b"))
                .Add(L.T("求逆 / 行列式", "Inverse / determinant"),
                    "var inv = A.Inverse();\ndouble det = A.Determinant();")
                .Add(L.T("矩阵乘法", "Multiply matrices"),
                    "var C = A * B;")
                .Add(L.T("向量点积 / 范数", "Vector dot / norm"),
                    "double dot = v.DotProduct(w);\ndouble norm = v.L2Norm();");

            group.AddGroup(L.T("统计", "Statistics"))
                .Add(L.T("均值 / 标准差", "Mean / standard deviation"),
                    "double mean = MathNet.Numerics.Statistics.Statistics.Mean(values);\ndouble std = MathNet.Numerics.Statistics.Statistics.StandardDeviation(values);")
                .Add(L.T("中位数 / 四分位", "Median / quartiles"),
                    "double median = MathNet.Numerics.Statistics.Statistics.Median(values);\ndouble p75 = MathNet.Numerics.Statistics.Statistics.Percentile(values, 75);")
                .Add(L.T("相关系数", "Correlation"),
                    "double r = MathNet.Numerics.Statistics.Correlation.Pearson(xs, ys);");

            group.AddGroup(L.T("插值 / 积分 / 求根", "Interpolation and roots"))
                .Add(L.T("三次样条插值", "Cubic spline"),
                    "var spline = MathNet.Numerics.Interpolation.CubicSpline.InterpolateNatural(xs, ys);\ndouble y = spline.Interpolate(x);")
                .Add(L.T("辛普森积分", "Simpson integration"),
                    "double area = MathNet.Numerics.Integration.SimpsonRule.IntegrateComposite(t => t * t, 0.0, 1.0, 100);")
                .Add(L.T("Brent 求根", "Brent root search"),
                    "double root = MathNet.Numerics.RootFinding.Brent.FindRoot(t => t * t - 2.0, 0.0, 2.0);");

            group.AddGroup(L.T("FFT / 角度", "FFT and angles"))
                .Add(L.T("FFT（复数数组）", "FFT (complex array)"),
                    L.T("var data = new System.Numerics.Complex[n];\n// 填入数据 ...\nMathNet.Numerics.IntegralTransforms.Fourier.Forward(\n    data, MathNet.Numerics.IntegralTransforms.FourierOptions.Default);", "var data = new System.Numerics.Complex[n];\n// Insert data ...\nMathNet.Numerics.IntegralTransforms.Fourier.Forward(\n    data, MathNet.Numerics.IntegralTransforms.FourierOptions.Default);"))
                .Add(L.T("角度 <-> 弧度", "Degrees ↔ radians"),
                    "double rad = MathNet.Numerics.Trig.DegreeToRadian(deg);\ndouble deg2 = MathNet.Numerics.Trig.RadianToDegree(rad);");

            group.AddGroup(L.T("提示", "Tips"), true)
                .Add(L.T("System.Numerics 命名冲突", "System.Numerics conflicts"),
                    L.T(@"// 同时 using System.Numerics; 和 using MathNet.Numerics.LinearAlgebra;
// 会让 Vector<T> 产生歧义。需要 Complex 时写完整名称
// System.Numerics.Complex 即可，或使用类型别名。",
                        @"// Importing both System.Numerics and MathNet.Numerics.LinearAlgebra
// makes Vector<T> ambiguous. Use System.Numerics.Complex
// or a type alias when you need Complex."))
                .Add(L.T("飞行中注意分配", "In-flight allocations"),
                    L.T(@"// Matrix/Vector 的 Build 和 Solve 会分配对象；
// 不要每帧重建大矩阵。可在字段里缓存矩阵，只更新元素。",
                        @"// Build and Solve allocate objects. Cache large matrices as fields
// and update their elements instead of recreating them every frame."))
                .Add(L.T("与 ALGLIB 的分工", "When to use ALGLIB"),
                    L.T(@"// 优化（QP/L-BFGS）继续用 ALGLIB；
// 矩阵求解、统计、插值、FFT 用 MathNet 更方便。",
                        @"// Use ALGLIB for QP and L-BFGS optimization.
// Use MathNet for linear systems, statistics, interpolation and FFT."))
                .Add(L.T("MathNet.Filtering 暂未包含", "MathNet.Filtering unavailable"),
                    L.T(@"// 滤波包 MathNet.Filtering 0.7.0 仍引用 Numerics 4.9.1；
// 当前只打包 MathNet.Numerics 5.0.0，避免版本绑定问题。",
                        @"// MathNet.Filtering 0.7.0 depends on Numerics 4.9.1.
// This mod includes only MathNet.Numerics 5.0.0 to avoid version conflicts."));

            return group;
        }

        private static VzSnippetGroup BuildOptimization()
        {
            VzSnippetGroup group = new VzSnippetGroup(L.T("优化（ALGLIB）", "Optimization (ALGLIB)"));

            group.AddGroup(L.T("QP · 常用调用", "QP calls"), true)
                .Add(L.T("创建求解器", "Create solver"), "alglib.minqpstate qp;\nalglib.minqpcreate(6, out qp);")
                .Add(L.T("二次项 H", "Quadratic term H"), "alglib.minqpsetquadraticterm(qp, hessian, true);")
                .Add(L.T("线性项 f", "Linear term f"), "alglib.minqpsetlinearterm(qp, linear);")
                .Add(L.T("变量上下界（逐个）", "Bounds by variable"), "alglib.minqpsetbc(qp, lowerBounds, upperBounds);")
                .Add(L.T("变量上下界（统一）", "Uniform bounds"), "alglib.minqpsetbcall(qp, 0.0, 1.0);")
                .Add(L.T("线性约束（C, ct）", "Linear constraints (C, ct)"), "alglib.minqpsetlc(qp, constraints, kinds);")
                .Add(L.T("线性约束（两端）", "Two-sided constraints"), "alglib.minqpsetlc2dense(qp, A, lower, upper);")
                .Add(L.T("初始点（热启动）", "Warm start"), "alglib.minqpsetstartingpoint(qp, x0);")
                .Add(L.T("算法 · QuickQP（仅盒约束）", "QuickQP (bounds)"), "alglib.minqpsetalgoquickqp(qp, 1e-10, 0.0, 0.0, 0, true);")
                .Add(L.T("算法 · DenseIPM（一般线性约束）", "DenseIPM (linear)"), "alglib.minqpsetalgodenseipm(qp, 1e-10);")
                .Add(L.T("求解", "Solve"), "alglib.minqpoptimize(qp);")
                .Add(L.T("读取解与报告", "Read result and report"), "alglib.minqpreport report;\ndouble[] solution;\nalglib.minqpresults(qp, out solution, out report);");

            group.AddGroup(L.T("QP · 完整示例", "QP examples"), true)
                .Add(L.T("完整示例（盒约束）", "Box constraints"),
                    @"// min 0.5*x'Hx + f'x，0 <= x <= 1
double[,] H = new double[2, 2];
H[0, 0] = 2.0; H[1, 1] = 2.0;
double[] f = new double[] { -2.0, -4.0 };
alglib.minqpstate qp;
alglib.minqpcreate(2, out qp);
alglib.minqpsetquadraticterm(qp, H, true);
alglib.minqpsetlinearterm(qp, f);
alglib.minqpsetbcall(qp, 0.0, 1.0);
alglib.minqpsetstartingpoint(qp, new double[] { 0.0, 0.0 });
alglib.minqpsetalgoquickqp(qp, 1e-10, 0.0, 0.0, 0, true);
alglib.minqpoptimize(qp);
alglib.minqpreport report;
double[] solution;
alglib.minqpresults(qp, out solution, out report);")
                .Add(L.T("完整示例（一般线性约束）", "Linear constraints"),
                    @"// min 0.5*x'Hx + f'x
"
                    + L.T(@"// 约束：x0 + x1 = 1（ct=0），x0 - x1 <= 0（ct=-1），0 <= x <= 1", @"// Constraints: x0 + x1 = 1 (ct=0), x0 - x1 <= 0 (ct=-1), 0 <= x <= 1") + @"
double[,] H = new double[2, 2];
H[0, 0] = 2.0; H[1, 1] = 2.0;
double[] f = new double[] { -2.0, -4.0 };
double[,] C = new double[2, 3];
C[0, 0] = 1.0; C[0, 1] = 1.0; C[0, 2] = 1.0;   // x0 + x1 = 1
C[1, 0] = 1.0; C[1, 1] = -1.0; C[1, 2] = 0.0;  // x0 - x1 <= 0
"
                    + L.T(@"int[] ct = new int[] { 0, -1 };                 // 0 等式；>0 大于等于；<0 小于等于", @"int[] ct = new int[] { 0, -1 };                 // 0 equality, >0 greater than or equal, <0 less than or equal") + @"
alglib.minqpstate qp;
alglib.minqpcreate(2, out qp);
alglib.minqpsetquadraticterm(qp, H, true);
alglib.minqpsetlinearterm(qp, f);
alglib.minqpsetbcall(qp, 0.0, 1.0);
alglib.minqpsetlc(qp, C, ct);
alglib.minqpsetalgodenseipm(qp, 1e-10);
alglib.minqpoptimize(qp);
alglib.minqpreport report;
double[] solution;
alglib.minqpresults(qp, out solution, out report);")
                .Add(L.T("MPC 用法提示", "MPC tips"),
                    L.T(@"// MPC 常用写法：把未来 N 步控制量 u 作为优化变量。
// 目标写成 0.5*u'H*u + f'u，约束通常为 0 <= u <= 1。
// 每帧求解一次，只执行 solution[0] 写入节流阀，下一帧重新求解。",
                        @"// Use the next N control inputs u as MPC decision variables.
// Minimize 0.5*u'H*u + f'u, typically with 0 <= u <= 1.
// Solve each frame and apply only solution[0] to the throttle."));

            group.AddGroup(L.T("QP · 约束与排错", "QP troubleshooting"), true)
                .Add(L.T("ct 符号规则", "ct sign conventions"),
                    L.T(@"// minqpsetlc(qp, C, ct)：
// C 为 K 行 N+1 列，最后 1 列是右端项 b；
// ct[i] = 0  ->  C[i]·x = b
// ct[i] > 0  ->  C[i]·x >= b
// ct[i] < 0  ->  C[i]·x <= b",
                        @"// minqpsetlc(qp, C, ct):
// C has K rows and N+1 columns. Its last column is the right-hand side b.
// ct[i] = 0  ->  C[i]·x = b
// ct[i] > 0  ->  C[i]·x >= b
// ct[i] < 0  ->  C[i]·x <= b"))
                .Add(L.T("H 只填上三角", "Upper triangle of H"),
                    L.T(@"// H 必须对称（最好正定）。
// minqpsetquadraticterm(qp, H, true) 只读上三角，
// 只需填 H[i, j]（i <= j），下三角不用填。",
                        @"// H must be symmetric and preferably positive definite.
// minqpsetquadraticterm(qp, H, true) reads the upper triangle only.
// Fill H[i, j] for i <= j."))
                .Add(L.T("终止码判断", "Termination code"),
                    L.T(@"// report.terminationtype：>0 成功；7 精度到头；
// -3 约束不可行；-4 无下界；-5 求解器不匹配；-9 缩放失败。
if (report.terminationtype > 0)
{
    // 使用 solution
}",
                        @"// report.terminationtype > 0 signals success. 7 means precision limit.
// -3 infeasible, -4 unbounded, -5 incompatible solver, -9 scaling failed.
if (report.terminationtype > 0)
{
    // Use solution here
}"))
                .Add(L.T("每帧复用数组", "Reuse arrays per frame"),
                    L.T(@"// 每帧复用 H / f / C / start 等数组，
// 避免每帧 new 大数组造成 GC 抖动。",
                        @"// Reuse arrays such as H, f, C and start across frames
// to reduce garbage collection pauses."));

            group.AddGroup(L.T("L-BFGS · 常用调用", "L-BFGS calls"), true)
                .Add(L.T("创建求解器", "Create solver"), "alglib.minlbfgsstate state;\nalglib.minlbfgscreate(6, 6, x0, out state);")
                .Add(L.T("收敛条件", "Stopping conditions"), "alglib.minlbfgssetcond(state, 1e-10, 0.0, 0.0, 90);")
                .Add(L.T("求解（需梯度回调）", "Solve with gradient"), "alglib.minlbfgsoptimize(state, gradientCallback, null, null);")
                .Add(L.T("读取解与报告", "Read result and report"), "alglib.minlbfgsreport report;\ndouble[] x;\nalglib.minlbfgsresults(state, out x, out report);");

            group.AddGroup(L.T("L-BFGS · 完整示例", "L-BFGS example"), true)
                .Add(L.T("完整示例（解析梯度）", "Analytic gradient"),
                    @"// min f(x) = (x0-1)^2 + (x1-2)^2
double[] x = new double[] { 0.0, 0.0 };
alglib.minlbfgsstate state;
alglib.minlbfgscreate(2, 3, x, out state);
alglib.minlbfgssetcond(state, 1e-10, 0.0, 0.0, 100);
alglib.minlbfgsoptimize(state, delegate(double[] arg, ref double func, double[] grad, object obj)
{
    func = (arg[0] - 1.0) * (arg[0] - 1.0) + (arg[1] - 2.0) * (arg[1] - 2.0);
    grad[0] = 2.0 * (arg[0] - 1.0);
    grad[1] = 2.0 * (arg[1] - 2.0);
}, null, null);
alglib.minlbfgsreport report;
alglib.minlbfgsresults(state, out x, out report);")
                .Add(L.T("梯度回调签名", "Gradient callback"),
                    L.T(@"// 梯度回调：void Callback(double[] x, ref double func, double[] grad, object obj)
// func 写目标函数值；grad[i] 写 ∂f/∂x[i]。",
                        @"// Gradient callback: void Callback(double[] x, ref double func, double[] grad, object obj)
// Write the objective to func and the partial derivatives to grad[i]."));

            group.AddGroup(L.T("L-BFGS · 提示", "L-BFGS tips"), true)
                .Add(L.T("变量数与历史步数", "Variables and history"),
                    L.T(@"// minlbfgscreate(n, m, x, out state)：
// n = 变量个数，m = 历史步数（常用 3~10）。",
                        @"// minlbfgscreate(n, m, x, out state):
// n is the variable count. m is the history length, typically 3 to 10."))
                .Add(L.T("收敛条件", "Stopping conditions"),
                    L.T(@"// minlbfgssetcond(state, epsg, epsf, epsx, maxits)：
// epsg / epsf / epsx 全为 0 时自动选择停止条件。",
                        @"// minlbfgssetcond(state, epsg, epsf, epsx, maxits):
// Zero epsg, epsf and epsx let the solver choose when to stop."))
                .Add(L.T("结果判断", "Check result"),
                    L.T(@"// report.terminationtype > 0 表示成功。",
                        @"// report.terminationtype > 0 signals success."));

            return group;
        }
    }
}
