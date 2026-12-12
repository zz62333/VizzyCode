namespace Assets.Scripts.Vizzy
{
    using System;
    using System.Collections.Generic;
    using System.Text;
    using System.Text.RegularExpressions;
    using Assets.Scripts.Vizzy.CodeUi;
    using ModApi;
    using ModApi.Craft.Program;
    using ModApi.Ui;
    using TMPro;
    using global::UI.Xml;
    using UnityEngine;
    using UnityEngine.EventSystems;
    using UnityEngine.UI;

    /// <summary>
    /// Full-screen C# expression editor styled after Visual Studio Code: activity bar,
    /// explorer sidebar, editor tabs, breadcrumbs, syntax highlighting, line numbers,
    /// IntelliSense-style completion, a status bar and a problems panel.
    /// </summary>
    public class CustomExpressionDialog : MonoBehaviour
    {
        private const string LayoutXml = @"<?xml version='1.0' encoding='utf-8'?>
<XmlLayout xmlns='http://www.w3schools.com'>
  <Include path='Ui/Xml/Styles.xml' />
  <Panel id='panel' class='dialog-background' showAnimation='FadeIn' hideAnimation='FadeOut' animationDuration='0.1'>
    <RectTransform id='window' anchorMin='0.03 0.03' anchorMax='0.97 0.97' />
    <TextMeshPro id='font-probe' active='false' text='' font='{Ui.PrimaryFontPath}' fontSize='16' raycastTarget='false' />
  </Panel>
</XmlLayout>";

        private const float TitleBarHeight = 40f;
        private const float ActivityBarWidth = 46f;
        private const float SidebarWidth = 280f;
        private const float TabBarHeight = 36f;
        private const float BreadcrumbHeight = 24f;
        private const float StatusBarHeight = 24f;
        private const float ProblemsHeight = 130f;
        private const float DefaultCodeFontSize = 24f;

        private static readonly Regex Identifier = new Regex("^[A-Za-z_][A-Za-z0-9_]*$");

        private static readonly Color Transparent = new Color(0f, 0f, 0f, 0f);

        /// <summary>
        /// Rows of the explorer's "代码片段" section, grouped into Vz functions, craft
        /// information, flight controls (throttle, attitude, translation), vectors,
        /// optimization (ALGLIB QP / L-BFGS), common helpers and debug utilities. The
        /// label is Chinese; clicking a row inserts the code at the caret.
        /// </summary>
        private static readonly VzSnippet[] VzSnippets =
        {
            new VzSnippet("读取变量对象", "Vz.GetVariable(ctx, \"name\")"),
            new VzSnippet("读取数字变量", "Vz.Get(ctx, \"name\")"),
            new VzSnippet("写入数字变量", "Vz.Set(ctx, \"name\", 0.0)"),
            new VzSnippet("读取文本变量", "Vz.GetText(ctx, \"name\")"),
            new VzSnippet("写入文本变量", "Vz.SetText(ctx, \"name\", \"text\")"),
            new VzSnippet("读取向量变量", "Vz.GetVector(ctx, \"name\")"),
            new VzSnippet("写入向量变量", "Vz.SetVector(ctx, \"name\", new Vector3d(0.0, 0.0, 1.0))"),
            new VzSnippet("读取列表（只读）", "Vz.GetList(ctx, \"name\")"),
            new VzSnippet("读取列表（可修改）", "List<ExpressionListItem> list = Vz.GetMutableList(ctx, \"name\");"),
            new VzSnippet("标记列表已修改", "Vz.MarkListModified(ctx, \"name\");"),
            new VzSnippet("列表 · 长度", "Vz.GetListCount(ctx, \"name\")"),
            new VzSnippet("列表 · 读取元素", "Vz.GetListItem(ctx, \"name\", 0)"),
            new VzSnippet("列表 · 追加元素", "Vz.AddListItem(ctx, \"name\", 0.0);"),
            new VzSnippet("列表 · 插入元素", "Vz.InsertListItem(ctx, \"name\", 0, 0.0);"),
            new VzSnippet("列表 · 修改元素", "Vz.SetListItem(ctx, \"name\", 0, 0.0);"),
            new VzSnippet("列表 · 删除元素", "Vz.RemoveListItemAt(ctx, \"name\", 0);"),
            new VzSnippet("列表 · 清空", "Vz.ClearList(ctx, \"name\");"),
            new VzSnippet("写入列表变量", "Vz.SetList(ctx, \"name\", values)"),
            new VzSnippet("调用表达式", "Vz.Call(ctx, \"name\")"),
            new VzSnippet("调用表达式（取数字）", "Vz.CallNumber(ctx, \"name\")"),
            new VzSnippet("读取全局数字", "Vz.GetGlobal(ctx, \"name\")"),
            new VzSnippet("写入全局数字", "Vz.SetGlobal(ctx, \"name\", 0.0)"),
            new VzSnippet("读取全局文本", "Vz.GetGlobalText(ctx, \"name\")"),
            new VzSnippet("写入全局文本", "Vz.SetGlobalText(ctx, \"name\", \"text\")")
        };

        private static readonly VzSnippet[] VectorSnippets =
        {
            new VzSnippet("构造向量", "new Vector3d(0.0, 0.0, 0.0)"),
            new VzSnippet("零向量", "Vector3d.zero"),
            new VzSnippet("单位向上", "Vector3d.up"),
            new VzSnippet("正前方", "Vector3d.forward"),
            new VzSnippet("向量长度", "Vector3d.Magnitude("),
            new VzSnippet("归一化", "Vector3d.Normalize("),
            new VzSnippet("两点距离", "Vector3d.Distance("),
            new VzSnippet("点积", "Vector3d.Dot("),
            new VzSnippet("叉积", "Vector3d.Cross("),
            new VzSnippet("夹角", "Vector3d.Angle("),
            new VzSnippet("角度转弧度", "VzCodeMath.ToRadians("),
            new VzSnippet("弧度转角度", "VzCodeMath.ToDegrees("),
            new VzSnippet("线性插值", "Vector3d.Lerp("),
            new VzSnippet("投影", "Vector3d.Project("),
            new VzSnippet("反射", "Vector3d.Reflect(")
        };

        private static readonly VzSnippet[] OptimizationSnippets =
        {
            new VzSnippet("QP · 创建求解器", "alglib.minqpstate qp;\nalglib.minqpcreate(6, out qp);"),
            new VzSnippet("QP · 二次项", "alglib.minqpsetquadraticterm(qp, hessian, true);"),
            new VzSnippet("QP · 线性项", "alglib.minqpsetlinearterm(qp, linear);"),
            new VzSnippet("QP · 线性约束", "alglib.minqpsetlc(qp, constraints, kinds);"),
            new VzSnippet("QP · 变量边界", "alglib.minqpsetbc(qp, lowerBounds, upperBounds);"),
            new VzSnippet("QP · 初始点", "alglib.minqpsetstartingpoint(qp, x0);"),
            new VzSnippet("QP · 求解", "alglib.minqpoptimize(qp);"),
            new VzSnippet("QP · 读取解", "alglib.minqpreport qpReport;\nalglib.minqpresults(qp, out solution, out qpReport);"),
            new VzSnippet("L-BFGS · 创建求解器", "alglib.minlbfgsstate state;\nalglib.minlbfgscreate(6, 6, x0, out state);"),
            new VzSnippet("L-BFGS · 收敛条件", "alglib.minlbfgssetcond(state, 1e-10, 0.0, 0.0, 90);"),
            new VzSnippet("L-BFGS · 求解", "alglib.minlbfgsoptimize(state, gradient, null, null);"),
            new VzSnippet("L-BFGS · 读取解", "alglib.minlbfgsreport report;\nalglib.minlbfgsresults(state, out x, out report);")
        };

        /// <summary>
        /// Flight-control rows: everything that writes back into the craft's control
        /// inputs. Throttle rows are the "节流阀" helpers (read, set, smooth, clamp,
        /// altitude and vertical-speed control), followed by attitude, translation and
        /// brake inputs.
        /// </summary>
        private static readonly VzSnippet[] ControlSnippets =
        {
            new VzSnippet("节流阀 · 读取", "ctx.Craft.Inputs.Throttle"),
            new VzSnippet("节流阀 · 设定", "ctx.Craft.Inputs.Throttle = (float)throttle;"),
            new VzSnippet("节流阀 · 全开", "ctx.Craft.Inputs.Throttle = 1.0f;"),
            new VzSnippet("节流阀 · 关闭", "ctx.Craft.Inputs.Throttle = 0.0f;"),
            new VzSnippet("节流阀 · 平滑", "ctx.Craft.Inputs.Throttle = (float)(0.85 * ctx.Craft.Inputs.Throttle + 0.15 * targetThrottle);"),
            new VzSnippet("节流阀 · 限幅", "ctx.Craft.Inputs.Throttle = (float)Math.Max(0.0, Math.Min(1.0, throttle));"),
            new VzSnippet("节流阀 · 按高度", "ctx.Craft.Inputs.Throttle = (float)Math.Max(0.0, Math.Min(1.0, (targetAltitude - ctx.Craft.Data.AltitudeAboveGroundLevel) * 0.05));"),
            new VzSnippet("节流阀 · 垂直速度保持", "double targetVs = -2.0;\ndouble vsError = targetVs - ctx.Craft.Data.VerticalSurfaceVelocity;\nctx.Craft.Inputs.Throttle = (float)Math.Max(0.0, Math.Min(1.0, ctx.Craft.Inputs.Throttle + vsError * 0.002));"),
            new VzSnippet("姿态 · 俯仰输入", "ctx.Craft.Inputs.Pitch = (float)pitch;"),
            new VzSnippet("姿态 · 滚转输入", "ctx.Craft.Inputs.Roll = (float)roll;"),
            new VzSnippet("姿态 · 偏航输入", "ctx.Craft.Inputs.Yaw = (float)yaw;"),
            new VzSnippet("平移 · 前后", "ctx.Craft.Inputs.TranslateForward = (float)forward;"),
            new VzSnippet("平移 · 左右", "ctx.Craft.Inputs.TranslateRight = (float)right;"),
            new VzSnippet("平移 · 上下", "ctx.Craft.Inputs.TranslateUp = (float)up;"),
            new VzSnippet("平移 · 开关", "ctx.Craft.Inputs.TranslationMode = true;"),
            new VzSnippet("刹车", "ctx.Craft.Inputs.Brake = 1.0f;"),
            new VzSnippet("PID · 设置俯仰 (P,I,D)", "Vz.SetPidPitch(ctx, 1.0, 0.0, 0.1);"),
            new VzSnippet("PID · 设置滚转 (P,I,D)", "Vz.SetPidRoll(ctx, 1.0, 0.0, 0.1);"),
            new VzSnippet("PID · 读取俯仰", "Vector3d pitchPid = Vz.GetPidPitch(ctx);"),
            new VzSnippet("PID · 读取滚转", "Vector3d rollPid = Vz.GetPidRoll(ctx);")
        };

        private static readonly VzSnippet[] NavigationSnippets =
        {
            new VzSnippet("导航 · 设置目标（名称）", "Vz.SetTargetNode(ctx, \"名称\");"),
            new VzSnippet("导航 · 设置目标（坐标）", "Vz.SetTargetVector(ctx, new Vector3d(0.0, 0.0, 0.0));"),
            new VzSnippet("导航 · 锁定航向（方向）", "Vz.LockHeading(ctx, new Vector3d(0.0, 0.0, 1.0));"),
            new VzSnippet("导航 · 锁定到坐标", "Vz.LockHeadingToward(ctx, new Vector3d(0.0, 0.0, 0.0));"),
            new VzSnippet("导航 · 锁定到目标点", "var target = ctx.Craft.Data.NavSphereTarget;\nif (target != null)\n{\n    Vz.LockHeadingToward(ctx, target.Position);\n}"),
            new VzSnippet("导航 · 锁定当前航向", "Vz.LockCurrentHeading(ctx);"),
            new VzSnippet("导航 · 解锁航向", "Vz.UnlockHeading(ctx);"),
            new VzSnippet("导航 · 是否锁定向", "ctx.Craft.NavSphere.HeadingLocked"),
            new VzSnippet("导航 · 设置俯仰角", "Vz.SetNavPitch(ctx, 45.0);"),
            new VzSnippet("导航 · 设置航向角", "Vz.SetNavHeading(ctx, 90.0);"),
            new VzSnippet("导航 · 锁定俯仰+航向", "Vz.LockHeadingAngles(ctx, 45.0, 90.0);"),
            new VzSnippet("坐标 · 经纬高 → PCI", "Vector3d pci = Vz.LatLongToPci(ctx, 0.0, 0.0, 1000.0);"),
            new VzSnippet("坐标 · 经纬高(ASL) → PCI", "Vector3d pci = Vz.LatLongAslToPci(ctx, 0.0, 0.0, 1000.0);"),
            new VzSnippet("坐标 · PCI → 经纬高", "Vector3d latLonAgl = Vz.PciToLatLong(ctx, ctx.Craft.Data.Position);"),
            new VzSnippet("坐标 · PCI → 经纬高(ASL)", "Vector3d latLonAsl = Vz.PciToLatLongAsl(ctx, ctx.Craft.Data.Position);"),
            new VzSnippet("坐标 · 局部向量 → PCI", "Vector3d pciDir = Vz.LocalVectorToPci(ctx, Vector3.forward);"),
            new VzSnippet("坐标 · PCI → 局部向量", "Vector3 localDir = Vz.PciVectorToLocal(ctx, pciDir);"),
            new VzSnippet("坐标 · 局部点 → PCI", "Vector3d pciPoint = Vz.LocalPointToPci(ctx, Vector3.zero);"),
            new VzSnippet("坐标 · PCI → 局部点", "Vector3 localPoint = Vz.PciPointToLocal(ctx, pciPoint);")
        };

        /// <summary>
        /// The three message outputs (screen / local log / flight log) and the C#
        /// version of the "wait until" block.
        /// </summary>
        private static readonly VzSnippet[] MessageSnippets =
        {
            new VzSnippet("消息 · 屏幕显示", "Vz.DisplayMessage(ctx, \"text\", 2.0);"),
            new VzSnippet("消息 · 本地日志", "Vz.LogMessage(ctx, \"text\");"),
            new VzSnippet("消息 · 飞行日志（新条目）", "Vz.LogFlight(ctx, \"text\");"),
            new VzSnippet("消息 · 飞行日志（覆盖更新）", "Vz.LogFlightUpdate(ctx, \"状态\", \"text\");"),
            new VzSnippet("等待 · 条件完成", "Vz.WaitUntil(ctx, ctx.Craft.Data.AltitudeAboveGroundLevel > 1000.0);"),
            new VzSnippet("等待 · 零秒（让出一帧）", "Vz.WaitFrame(ctx);"),
            new VzSnippet("等待 · N 秒", "Vz.WaitSeconds(ctx, 2.0);"),
            new VzSnippet("一次性执行（防重复）", "if (Vz.Once(ctx, \"key\"))\n{\n    \n}"),
            new VzSnippet("协程 · 等一帧", "yield return 0;"),
            new VzSnippet("协程 · 等 N 秒", "yield return 2.0;")
        };

        private static readonly VzSnippet[] CommonSnippets =
        {
            new VzSnippet("显示消息", "ctx.Craft.DisplayMessage(\"text\", 2f)"),
            new VzSnippet("正弦函数", "Math.Sin("),
            new VzSnippet("余弦函数", "Math.Cos("),
            new VzSnippet("平方根", "Math.Sqrt("),
            new VzSnippet("幂运算", "Math.Pow("),
            new VzSnippet("反正切", "Math.Atan2("),
            new VzSnippet("自然对数", "Math.Log("),
            new VzSnippet("四舍五入", "Math.Round("),
            new VzSnippet("字符串格式化", "String.Format("),
            new VzSnippet("条件表达式", "(condition ? a : b)"),
            new VzSnippet("循环", "for (int i = 0; i < n; i++)\n{\n    \n}")
        };

        private static readonly VzSnippet[] DebugSnippets =
        {
            new VzSnippet("日志 · 输出", "Debug.Log(\"value = \" + value);"),
            new VzSnippet("消息 · 屏幕提示", "ctx.Craft.DisplayMessage(\"text\", 2f);"),
            new VzSnippet("声音 · 蜂鸣", "ctx.Craft.PlayBeepSound(440f, 0.5f, 0.2f);"),
            new VzSnippet("分级 · 下一级", "ctx.Craft.ActivateNextStage();"),
            new VzSnippet("激活组 · 设置", "ctx.Craft.SetActivationGroupState(1, true);"),
            new VzSnippet("激活组 · 读取", "ctx.Craft.GetActivationGroupState(1)")
        };

        private static readonly VzSnippet[] CraftInfoSnippets =
        {
            new VzSnippet("高度 · 离地高度", "ctx.Craft.Data.AltitudeAboveGroundLevel"),
            new VzSnippet("高度 · 地形高度", "ctx.Craft.Data.AltitudeAboveTerrain"),
            new VzSnippet("高度 · 海拔高度", "ctx.Craft.Data.AltitudeAboveSeaLevel"),
            new VzSnippet("性能 · 本级燃烧时间", "ctx.Craft.Data.Performance.RemainingBurnTime"),
            new VzSnippet("性能 · 当前推力", "ctx.Craft.Data.CurrentEngineThrustUnscaled"),
            new VzSnippet("性能 · 当前比冲", "ctx.Craft.Data.Performance.CurrentIsp"),
            new VzSnippet("性能 · 干质量", "(ctx.Craft.Data.CurrentMass - ctx.Craft.Data.FuelMass) * 100.0"),
            new VzSnippet("性能 · 燃料质量", "ctx.Craft.Data.FuelMass * 100.0"),
            new VzSnippet("性能 · 载具质量", "ctx.Craft.Data.CurrentMassUnscaled"),
            new VzSnippet("性能 · 最大推力", "ctx.Craft.Data.MaxActiveEngineThrustUnscaled"),
            new VzSnippet("性能 · 本级ΔV", "ctx.Craft.Data.Performance.DeltaVStage"),
            new VzSnippet("性能 · 推重比", "ctx.Craft.Data.Performance.ThrustToWeightRatio"),
            new VzSnippet("燃料 · 全部级燃料", "ctx.Craft.Data.Performance.FuelAllStagesPercentage"),
            new VzSnippet("燃料 · 电池电量", "ctx.Craft.Data.RemainingBattery"),
            new VzSnippet("燃料 · 本级燃料", "ctx.Craft.Data.RemainingFuelInStage"),
            new VzSnippet("燃料 · 单组元燃料", "ctx.Craft.Data.RemainingMonopropellant"),
            new VzSnippet("速度 · 目标速度", "(ctx.Craft.Data.NavSphereTarget == null ? Vector3d.zero : ctx.Craft.Data.NavSphereTarget.Velocity)"),
            new VzSnippet("速度 · 加速度", "ctx.Craft.Data.Acceleration"),
            new VzSnippet("速度 · 角速度", "ctx.Craft.Data.AngularVelocity"),
            new VzSnippet("速度 · 阻力加速度", "ctx.Craft.CraftScript.DragAcceleration"),
            new VzSnippet("速度 · 重力加速度", "ctx.Craft.Data.Gravity"),
            new VzSnippet("速度 · 横向速度", "ctx.Craft.Data.LateralSurfaceVelocity"),
            new VzSnippet("速度 · 马赫数", "ctx.Craft.Data.MachNumber"),
            new VzSnippet("速度 · 轨道速度", "ctx.Craft.Data.Velocity"),
            new VzSnippet("速度 · 表面速度", "ctx.Craft.Data.SurfaceVelocity"),
            new VzSnippet("速度 · 垂直速度", "ctx.Craft.Data.VerticalSurfaceVelocity"),
            new VzSnippet("输入 · 刹车", "ctx.Craft.Inputs.Brake"),
            new VzSnippet("输入 · 俯仰输入", "ctx.Craft.Inputs.Pitch"),
            new VzSnippet("输入 · 滚转输入", "ctx.Craft.Inputs.Roll"),
            new VzSnippet("输入 · 滑块1", "ctx.Craft.Inputs.Slider1"),
            new VzSnippet("输入 · 滑块2", "ctx.Craft.Inputs.Slider2"),
            new VzSnippet("输入 · 滑块3", "ctx.Craft.Inputs.Slider3"),
            new VzSnippet("输入 · 滑块4", "ctx.Craft.Inputs.Slider4"),
            new VzSnippet("输入 · 油门", "ctx.Craft.Inputs.Throttle"),
            new VzSnippet("输入 · 前后平移", "ctx.Craft.Inputs.TranslateForward"),
            new VzSnippet("输入 · 左右平移", "ctx.Craft.Inputs.TranslateRight"),
            new VzSnippet("输入 · 上下平移", "ctx.Craft.Inputs.TranslateUp"),
            new VzSnippet("输入 · 平移模式", "ctx.Craft.Inputs.TranslationMode"),
            new VzSnippet("输入 · 偏航输入", "ctx.Craft.Inputs.Yaw"),
            new VzSnippet("导航 · 攻角", "ctx.Craft.Data.AngleOfAttack"),
            new VzSnippet("导航 · 自动驾驶航向", "ctx.Craft.NavSphere.Heading"),
            new VzSnippet("导航 · 自动驾驶俯仰", "ctx.Craft.NavSphere.Pitch"),
            new VzSnippet("导航 · 倾转角", "ctx.Craft.Data.BankAngle"),
            new VzSnippet("导航 · 滚转轴", "ctx.Craft.Data.CraftForward"),
            new VzSnippet("导航 · 航向", "ctx.Craft.Data.Heading"),
            new VzSnippet("导航 · 俯仰轴", "ctx.Craft.Data.CraftRight"),
            new VzSnippet("导航 · 偏航轴", "ctx.Craft.Data.CraftUp"),
            new VzSnippet("导航 · 东方", "ctx.Craft.Data.East"),
            new VzSnippet("导航 · 北方", "ctx.Craft.Data.North"),
            new VzSnippet("导航 · 俯仰角", "ctx.Craft.Data.Pitch"),
            new VzSnippet("导航 · 载具位置", "ctx.Craft.Data.Position"),
            new VzSnippet("导航 · 侧滑角", "ctx.Craft.Data.SideSlip"),
            new VzSnippet("导航 · 目标位置", "(ctx.Craft.Data.NavSphereTarget == null ? Vector3d.zero : ctx.Craft.Data.NavSphereTarget.Position)"),
            new VzSnippet("轨道 · 远地点高度", "ctx.Craft.Data.Orbit.ApoapsisAltitude"),
            new VzSnippet("轨道 · 偏心率", "ctx.Craft.Data.Orbit.Eccentricity"),
            new VzSnippet("轨道 · 轨道倾角", "ctx.Craft.Data.Orbit.Inclination"),
            new VzSnippet("轨道 · 近地点高度", "ctx.Craft.Data.Orbit.PeriapsisAltitude"),
            new VzSnippet("轨道 · 轨道周期", "ctx.Craft.Data.Orbit.Period"),
            new VzSnippet("轨道 · 到远地点时间", "ctx.Craft.Data.Orbit.ApoapsisTime"),
            new VzSnippet("轨道 · 到近地点时间", "ctx.Craft.Data.Orbit.PeriapsisTime"),
            new VzSnippet("大气 · 空气密度", "ctx.Craft.Data.AtmosphereSample.AirDensity"),
            new VzSnippet("大气 · 气压", "ctx.Craft.Data.AtmosphereSample.AirPressure"),
            new VzSnippet("大气 · 音速", "ctx.Craft.Data.AtmosphereSample.SpeedOfSound"),
            new VzSnippet("大气 · 气温", "ctx.Craft.Data.AtmosphereSample.Temperature"),
            new VzSnippet("名称 · 载具名", "(ctx.Craft.CraftScript.CraftNode == null ? \"\" : ctx.Craft.CraftScript.CraftNode.Name)"),
            new VzSnippet("名称 · 星球名", "ctx.Craft.Data.Orbit.Parent.Name"),
            new VzSnippet("名称 · 目标名", "(ctx.Craft.Data.NavSphereTarget == null ? \"\" : ctx.Craft.Data.NavSphereTarget.Name)"),
            new VzSnippet("名称 · 目标星球", "(ctx.Craft.Data.NavSphereTarget == null ? \"\" : ctx.Craft.Data.NavSphereTarget.Parent.Name)"),
            new VzSnippet("其它 · 是否落地", "ctx.Craft.Data.Grounded"),
            new VzSnippet("其它 · 级数", "(ctx.Craft.CraftScript.ActiveCommandPod == null ? 0.0 : ctx.Craft.CraftScript.ActiveCommandPod.NumStages)"),
            new VzSnippet("其它 · 俯仰PID", "ctx.Craft.PidGainsPitch"),
            new VzSnippet("其它 · 滚转PID", "ctx.Craft.PidGainsRoll"),
            new VzSnippet("其它 · 太阳辐射", "ctx.Craft.Data.SolarRadiationIntensity"),
            new VzSnippet("其它 · 当前级", "(ctx.Craft.CraftScript.ActiveCommandPod == null ? 0.0 : ctx.Craft.CraftScript.ActiveCommandPod.CurrentStage)"),
            new VzSnippet("时间 · 帧时间", "ctx.Craft.FrameDeltaTime"),
            new VzSnippet("时间 · 起飞后时间", "ctx.Craft.TimeSinceLaunch"),
            new VzSnippet("时间 · 总时间", "ctx.Craft.TotalTime")
        };

        private XmlElement _panel;
        private RectTransform _window;
        private RectTransform _body;
        private RectTransform _activityBar;
        private RectTransform _sidebar;
        private RectTransform _editorGroup;
        private RectTransform _codeHost;
        private RectTransform _problemsPanel;
        private RectTransform _suggestionPanel;
        private RectTransform _tutorialOverlay;
        private RectTransform _tabBar;
        private RectTransform _breadcrumbBar;
        private RectTransform _statusBar;

        private TMP_InputField _nameInput;
        private TMP_InputField _classInput;
        private TMP_InputField _methodInput;
        private TMP_InputField _searchInput;
        private CodeEditorControl _editor;

        private TextMeshProUGUI _tabTitle;
        private TextMeshProUGUI _tabDirty;
        private TextMeshProUGUI _fileLabel;
        private TextMeshProUGUI _breadcrumbText;
        private TextMeshProUGUI _outlineClassText;
        private TextMeshProUGUI _outlineMethodText;
        private TextMeshProUGUI _compileStatusText;
        private TextMeshProUGUI _lineColumnText;
        private TextMeshProUGUI _problemsTitle;
        private TextMeshProUGUI _problemsBody;
        private TextMeshProUGUI _problemBadgeText;
        private TextMeshProUGUI _searchSummary;
        private TextMeshProUGUI _suggestionsTitle;

        private Image _problemBadge;
        private Image _compileStatusIcon;

        private Button _compileButton;
        private Button _cancelButton;
        private Button _saveButton;

        private readonly Dictionary<string, GameObject> _sidebarViews = new Dictionary<string, GameObject>();
        private readonly List<ActivityItem> _activityItems = new List<ActivityItem>();
        private readonly List<ExplorerSection> _explorerSections = new List<ExplorerSection>();
        private readonly List<GameObject> _searchResultRows = new List<GameObject>();
        private readonly List<GameObject> _suggestionRows = new List<GameObject>();
        private readonly List<VzSnippet> _suggestions = new List<VzSnippet>();

        private RectTransform _explorerView;
        private RectTransform _folderRow;
        private RectTransform _explorerDivider;
        private RectTransform _fileRow;
        private Image _folderChevron;
        private bool _folderExpanded = true;
        private ActivityItem _filesActivity;
        private ActivityItem _tutorialActivity;

        private Canvas _canvas;
        private Camera _uiCamera;

        private Action<string, string, string, string> _onApply;
        private CustomCSharpExpression _expression;
        private FlightProgram _program;

        private bool _initialized;
        private bool _initializeRequested;
        private bool _suppressFieldEvents;
        private bool _dirty;
        private bool _navigationCaptured;
        private bool _navigationWasEnabled;
        private int _focusCountdown;
        private string _lastSuggestionToken;
        private string _lastCompiledCode;
        private string _lastCompileError;
        private int _suggestionIndex;
        private int _suggestionStart;
        private int _suggestionEnd;

        /// <summary>
        /// Opens the editor for a new definition (<paramref name="expression"/> null) or an
        /// existing definition.
        /// </summary>
        public static void Show(
            CustomCSharpExpression expression,
            Action<string, string, string, string> onApply,
            Transform parent,
            FlightProgram program = null)
        {
            try
            {
                CustomExpressionDialog dialog =
                    Game.Instance.UserInterface.BuildUserInterfaceFromXml<CustomExpressionDialog>(
                        LayoutXml,
                        "vizzy-vscode-expression-dialog",
                        (d, c) => d.OnLayoutRebuilt((XmlLayout)c.XmlLayout),
                        parent);

                if (dialog != null)
                {
                    dialog.Initialize(expression, onApply, program);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("[VizzyCode] Failed to open the C# expression editor: " + ex);
            }
        }

        private void Initialize(
            CustomCSharpExpression expression,
            Action<string, string, string, string> onApply,
            FlightProgram program)
        {
            _expression = expression;
            _onApply = onApply;
            _program = program;
            _initializeRequested = true;

            if (_initialized)
            {
                ApplyInitialValues();
            }
        }

        private void OnLayoutRebuilt(XmlLayout layout)
        {
            if (_initialized || layout == null)
            {
                return;
            }

            _panel = layout.GetElementById("panel");
            XmlElement windowElement = layout.GetElementById("window");
            _window = windowElement == null ? null : windowElement.rectTransform;
            if (_panel == null || _window == null)
            {
                Debug.LogError("[VizzyCode] The VS Code editor layout could not find its root elements.");
                return;
            }

            _canvas = GetComponentInParent<Canvas>();
            _uiCamera = _canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? _canvas.worldCamera
                : null;

            TMP_Text fontProbe = layout.GetElementById<TMP_Text>("font-probe");
            if (fontProbe != null && fontProbe.font != null)
            {
                VsCodeTheme.SetGameFont(fontProbe.font);
            }

            BuildWindow();
            _initialized = true;

            if (_initializeRequested)
            {
                ApplyInitialValues();
            }
        }

        private void ApplyInitialValues()
        {
            string name = _expression == null || string.IsNullOrEmpty(_expression.Name)
                ? VizzyBlockRegistration.CSharpExpressionDefaultName
                : _expression.Name;
            string className = _expression == null || string.IsNullOrEmpty(_expression.ClassName)
                ? "MyExpression"
                : _expression.ClassName;
            string methodName = _expression == null
                ? "Evaluate"
                : (_expression.MethodName ?? string.Empty);
            string code = _expression == null || string.IsNullOrWhiteSpace(_expression.Code)
                ? BuildDefaultCode(className, methodName)
                : _expression.Code;

            _suppressFieldEvents = true;
            _nameInput.text = name;
            _classInput.text = className;
            _methodInput.text = methodName;
            _editor.SetText(code);
            _suppressFieldEvents = false;

            _dirty = false;
            _lastCompiledCode = null;
            _lastCompileError = null;
            UpdateDirtyVisual();
            UpdateFileLabels();
            UpdateCompileStatus("未编译", VsCodeTheme.StatusMuted);
            HideProblems();
            HideSuggestions();
            SuppressNavigation();

            if (_panel != null)
            {
                _panel.Show();
            }

            _focusCountdown = 4;
        }

        /// <summary>
        /// Builds the VS Code chrome. Everything below the XML root is constructed in
        /// code so the layout can be pixel-accurate and flat.
        /// </summary>
        private void BuildWindow()
        {
            Image background = _window.gameObject.GetComponent<Image>();
            if (background == null)
            {
                background = _window.gameObject.AddComponent<Image>();
            }

            background.color = VsCodeTheme.EditorBackground;
            background.sprite = null;
            background.raycastTarget = true;

            UiFactory.FontScale = Mathf.Clamp(
                GetEditorFontSize() / 18f,
                0.8f,
                1.5f);

            BuildTitleBar();
            _body = UiFactory.CreateRect("Body", _window);
            _body.anchorMin = Vector2.zero;
            _body.anchorMax = Vector2.one;
            _body.offsetMin = Vector2.zero;
            _body.offsetMax = new Vector2(0f, -TitleBarHeight);

            BuildActivityBar();
            BuildSidebar();
            BuildEditorGroup();
            BuildTutorialOverlay();
            ShowEditorView();
            HideSuggestions();

            if (_suggestionPanel != null)
            {
                _suggestionPanel.gameObject.SetActive(false);
            }
        }

        private void BuildTitleBar()
        {
            RectTransform titleBar = UiFactory.CreateRect("Title Bar", _window);
            titleBar.anchorMin = new Vector2(0f, 1f);
            titleBar.anchorMax = new Vector2(1f, 1f);
            titleBar.pivot = new Vector2(0.5f, 1f);
            titleBar.offsetMin = new Vector2(0f, -TitleBarHeight);
            titleBar.offsetMax = Vector2.zero;

            Image background = titleBar.gameObject.AddComponent<Image>();
            background.color = VsCodeTheme.TitleBarBackground;
            background.sprite = null;
            background.raycastTarget = true;

            Image logo = UiFactory.CreateImage(titleBar, "Logo", VsCodeTheme.Accent);
            logo.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            logo.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            logo.rectTransform.pivot = new Vector2(0f, 0.5f);
            logo.rectTransform.anchoredPosition = new Vector2(14f, 0f);
            logo.rectTransform.sizeDelta = new Vector2(15f, 15f);

            TextMeshProUGUI logoText = UiFactory.CreateText(
                logo.rectTransform,
                "Logo Text",
                "C#",
                VsCodeTheme.UiFont,
                8f,
                VsCodeTheme.TextBright,
                TextAlignmentOptions.Center);
            logoText.rectTransform.anchorMin = Vector2.zero;
            logoText.rectTransform.anchorMax = Vector2.one;
            logoText.rectTransform.offsetMin = Vector2.zero;
            logoText.rectTransform.offsetMax = Vector2.zero;

            TextMeshProUGUI title = UiFactory.CreateText(
                titleBar,
                "Title",
                "Vizzy 代码",
                VsCodeTheme.UiFont,
                12f,
                VsCodeTheme.TextPrimary,
                TextAlignmentOptions.Left);
            PlaceLeft(title.rectTransform, 38f, 0f, 140f, TitleBarHeight);

            TextMeshProUGUI subtitle = UiFactory.CreateText(
                titleBar,
                "Subtitle",
                "C# 表达式",
                VsCodeTheme.UiFont,
                10.5f,
                VsCodeTheme.TextMuted,
                TextAlignmentOptions.Left);
            PlaceLeft(subtitle.rectTransform, 132f, 0f, 150f, TitleBarHeight);

            _compileButton = CreateTitleButton(
                titleBar,
                "Compile Button",
                "编译",
                "编译",
                VsCodeTheme.StrongBorder,
                VsCodeTheme.Scale(VsCodeTheme.StrongBorder, 1.25f),
                176f,
                92f,
                Compile);
            _cancelButton = CreateTitleButton(
                titleBar,
                "Cancel Button",
                "取消",
                "取消",
                Transparent,
                VsCodeTheme.HoverBackground,
                96f,
                72f,
                Close);
            _saveButton = CreateTitleButton(
                titleBar,
                "Save Button",
                "保存",
                "保存",
                VsCodeTheme.Accent,
                VsCodeTheme.AccentHover,
                12f,
                76f,
                Save);
        }

        private Button CreateTitleButton(
            Transform parent,
            string name,
            string id,
            string label,
            Color background,
            Color hover,
            float right,
            float width,
            Action action)
        {
            Button button = UiFactory.CreateButton(
                parent,
                name,
                label,
                VsCodeTheme.UiFont,
                11.5f,
                background,
                hover,
                VsCodeTheme.TextBright,
                action);
            RectTransform rect = button.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(1f, 0.5f);
            rect.anchorMax = new Vector2(1f, 0.5f);
            rect.pivot = new Vector2(1f, 0.5f);
            rect.anchoredPosition = new Vector2(-right, 0f);
            rect.sizeDelta = new Vector2(width, 26f);
            return button;
        }

        private void BuildActivityBar()
        {
            _activityBar = UiFactory.CreateRect("Activity Bar", _body);
            _activityBar.anchorMin = new Vector2(0f, 0f);
            _activityBar.anchorMax = new Vector2(0f, 1f);
            _activityBar.pivot = new Vector2(0f, 0.5f);
            _activityBar.offsetMin = Vector2.zero;
            _activityBar.offsetMax = new Vector2(ActivityBarWidth, 0f);

            Image background = _activityBar.gameObject.AddComponent<Image>();
            background.color = VsCodeTheme.ActivityBarBackground;
            background.sprite = null;
            background.raycastTarget = true;

            _filesActivity = AddActivityItem("资源管理器", VsCodeIcon.Files, null, ShowEditorView, 0);
            _tutorialActivity = AddActivityItem("教程", VsCodeIcon.Book, null, ShowTutorialOverlay, 1);
            SelectActivity(_filesActivity);
        }

        private void ShowEditorView()
        {
            if (_tutorialOverlay != null)
            {
                _tutorialOverlay.gameObject.SetActive(false);
            }

            EnsureSidebarVisible();
            SetSidebarView("资源管理器");
            SelectActivity(_filesActivity);
        }

        private void ShowTutorialOverlay()
        {
            if (_tutorialOverlay != null)
            {
                _tutorialOverlay.gameObject.SetActive(true);
                _tutorialOverlay.SetAsLastSibling();
            }

            SelectActivity(_tutorialActivity);
        }

        private void EnsureSidebarVisible()
        {
            if (_sidebar != null)
            {
                _sidebar.gameObject.SetActive(true);
            }

            if (_editorGroup != null)
            {
                _editorGroup.offsetMin = new Vector2(ActivityBarWidth + SidebarWidth, 0f);
            }
        }

        private ActivityItem AddActivityItem(
            string name,
            VsCodeIcon icon,
            string view,
            Action action,
            int index)
        {
            RectTransform root = UiFactory.CreateRect(name, _activityBar);
            root.anchorMin = new Vector2(0f, 1f);
            root.anchorMax = new Vector2(0f, 1f);
            root.pivot = new Vector2(0f, 1f);
            root.anchoredPosition = new Vector2(3f, -(8f + Mathf.Max(0, index) * 44f));
            root.sizeDelta = new Vector2(40f, 38f);

            Image background = root.gameObject.AddComponent<Image>();
            background.color = Transparent;
            background.sprite = null;
            background.raycastTarget = true;

            Button button = root.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };

            HoverTint hover = root.gameObject.AddComponent<HoverTint>();
            hover.Target = background;
            hover.NormalColor = Transparent;
            hover.HoverColor = VsCodeTheme.HoverBackground;

            Image indicator = UiFactory.CreateImage(root, "Indicator", VsCodeTheme.Accent);
            indicator.rectTransform.anchorMin = new Vector2(0f, 0f);
            indicator.rectTransform.anchorMax = new Vector2(0f, 1f);
            indicator.rectTransform.pivot = new Vector2(0f, 0.5f);
            indicator.rectTransform.anchoredPosition = new Vector2(-3f, 0f);
            indicator.rectTransform.sizeDelta = new Vector2(2f, 0f);
            indicator.gameObject.SetActive(false);

            Image iconImage = UiFactory.CreateImage(root, "Icon", VsCodeTheme.TextMuted);
            iconImage.sprite = VsCodeIcons.Get(icon);
            iconImage.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            iconImage.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            iconImage.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            iconImage.rectTransform.anchoredPosition = Vector2.zero;
            iconImage.rectTransform.sizeDelta = new Vector2(23f, 23f);

            ActivityItem item = new ActivityItem
            {
                Root = root,
                Background = background,
                Icon = iconImage,
                Indicator = indicator,
                View = view,
                Action = action
            };
            _activityItems.Add(item);

            button.onClick.AddListener(() =>
            {
                if (item.Action != null)
                {
                    item.Action();
                    return;
                }

                SelectActivity(item);
                EnsureSidebarVisible();
                SetSidebarView(item.View);
            });

            return item;
        }

        private void SelectActivity(ActivityItem selected)
        {
            foreach (ActivityItem item in _activityItems)
            {
                bool active = item == selected && item.View != null;
                item.Icon.color = active ? VsCodeTheme.TextBright : VsCodeTheme.TextMuted;
                item.Indicator.gameObject.SetActive(active);
            }
        }

        private void SelectViewActivity(string view)
        {
            foreach (ActivityItem item in _activityItems)
            {
                if (item.View == view)
                {
                    SelectActivity(item);
                    return;
                }
            }
        }

        private void BuildSidebar()
        {
            _sidebar = UiFactory.CreateRect("Sidebar", _body);
            _sidebar.anchorMin = new Vector2(0f, 0f);
            _sidebar.anchorMax = new Vector2(0f, 1f);
            _sidebar.pivot = new Vector2(0f, 0.5f);
            _sidebar.offsetMin = new Vector2(ActivityBarWidth, 0f);
            _sidebar.offsetMax = new Vector2(ActivityBarWidth + SidebarWidth, 0f);

            Image background = _sidebar.gameObject.AddComponent<Image>();
            background.color = VsCodeTheme.SidebarBackground;
            background.sprite = null;
            background.raycastTarget = true;

            Image border = UiFactory.CreateImage(_sidebar, "Border", VsCodeTheme.PanelBorder);
            border.rectTransform.anchorMin = new Vector2(1f, 0f);
            border.rectTransform.anchorMax = new Vector2(1f, 1f);
            border.rectTransform.pivot = new Vector2(1f, 0.5f);
            border.rectTransform.anchoredPosition = Vector2.zero;
            border.rectTransform.sizeDelta = new Vector2(1f, 0f);

            BuildExplorerView();
        }

        private RectTransform CreateSidebarView(string name)
        {
            RectTransform view = UiFactory.CreateRect(name, _sidebar);
            view.anchorMin = Vector2.zero;
            view.anchorMax = Vector2.one;
            view.offsetMin = Vector2.zero;
            view.offsetMax = Vector2.zero;
            view.gameObject.SetActive(false);
            _sidebarViews[name] = view.gameObject;
            return view;
        }

        private void BuildExplorerView()
        {
            RectTransform view = CreateSidebarView("资源管理器");
            view.gameObject.SetActive(true);
            _explorerView = view;

            CreateSidebarHeader(view, "资源管理器");

            _folderRow = TopLeft(view, "Folder Row", 0f, 35f, SidebarWidth, 26f);
            Image folderBackground = _folderRow.gameObject.AddComponent<Image>();
            folderBackground.color = Transparent;
            folderBackground.sprite = null;
            folderBackground.raycastTarget = true;

            Button folderButton = _folderRow.gameObject.AddComponent<Button>();
            folderButton.targetGraphic = folderBackground;
            folderButton.transition = Selectable.Transition.None;
            folderButton.navigation = new Navigation { mode = Navigation.Mode.None };
            folderButton.onClick.AddListener(ToggleFolder);

            HoverTint folderHover = _folderRow.gameObject.AddComponent<HoverTint>();
            folderHover.Target = folderBackground;
            folderHover.NormalColor = Transparent;
            folderHover.HoverColor = VsCodeTheme.HoverBackground;

            _folderChevron = UiFactory.CreateImage(_folderRow, "Folder Chevron", VsCodeTheme.TextMuted);
            _folderChevron.sprite = VsCodeIcons.Get(VsCodeIcon.ChevronDown);
            _folderChevron.rectTransform.anchorMin = new Vector2(0f, 1f);
            _folderChevron.rectTransform.anchorMax = new Vector2(0f, 1f);
            _folderChevron.rectTransform.pivot = new Vector2(0f, 1f);
            _folderChevron.rectTransform.anchoredPosition = new Vector2(14f, -7f);
            _folderChevron.rectTransform.sizeDelta = new Vector2(11f, 11f);

            TextMeshProUGUI folderLabel = UiFactory.CreateText(
                _folderRow,
                "Folder Label",
                "C# 表达式",
                VsCodeTheme.UiFont,
                SidebarFont(12f),
                VsCodeTheme.TextPrimary,
                TextAlignmentOptions.Left);
            SetTopLeft(folderLabel.rectTransform, 31f, 0f, SidebarWidth - 45f, 26f);
            folderLabel.fontStyle = FontStyles.Bold;

            _fileRow = TopLeft(view, "File Row", 0f, 61f, SidebarWidth, 28f);
            Image fileBackground = _fileRow.gameObject.AddComponent<Image>();
            fileBackground.color = VsCodeTheme.SelectedBackground;
            fileBackground.sprite = null;
            fileBackground.raycastTarget = true;

            Image badge = CreateCSharpBadge(_fileRow, 22f, 7f, 15f);
            badge.name = "File Badge";

            _fileLabel = UiFactory.CreateText(
                _fileRow,
                "File Name",
                "MyExpression.cs",
                VsCodeTheme.UiFont,
                SidebarFont(12.5f),
                VsCodeTheme.TextBright,
                TextAlignmentOptions.Left);
            PlaceLeft(_fileLabel.rectTransform, 44f, 0f, SidebarWidth - 56f, 28f);

            _explorerDivider = CreateDivider(view, 89f);

            RectTransform expressionContent;
            CreateExplorerSection(view, "表达式", 138f, out expressionContent);
            _nameInput = CreatePropertyField(expressionContent, 0f, "块名称", "我的 C# 表达式");
            _classInput = CreatePropertyField(expressionContent, 46f, "类名", "MyExpression");
            _methodInput = CreatePropertyField(expressionContent, 92f, "入口方法", "Evaluate");

            RectTransform outlineContent;
            CreateExplorerSection(view, "大纲", 46f, out outlineContent);
            _outlineClassText = CreateSymbolRow(
                outlineContent, 0f, VsCodeTheme.CodeType, "C", "MyExpression", () => JumpToSymbol("class "));
            _outlineMethodText = CreateSymbolRow(
                outlineContent, 23f, VsCodeTheme.CodeFunction, "M", "Evaluate", () =>
                {
                    string methodName = _outlineMethodText == null ? "Evaluate" : _outlineMethodText.text;
                    NavigateToSymbol(methodName + "(");
                });

            RectTransform snippetsContent;
            CreateExplorerSection(view, "代码片段", 580f, out snippetsContent);

            RectTransform snippetList;
            CreateScrollArea(snippetsContent, 0f, 4f, out snippetList);
            CreateSnippetGroup(snippetList, "Vz 函数", VzSnippets);
            CreateSnippetGroup(snippetList, "载具信息", CraftInfoSnippets);
            CreateSnippetGroup(snippetList, "控制（节流阀）", ControlSnippets);
            CreateSnippetGroup(snippetList, "导航（目标/航向）", NavigationSnippets);
            CreateSnippetGroup(snippetList, "消息 / 等待", MessageSnippets);
            CreateSnippetGroup(snippetList, "向量", VectorSnippets);
            CreateSnippetGroup(snippetList, "优化（ALGLIB）", OptimizationSnippets);
            CreateSnippetGroup(snippetList, "常用", CommonSnippets);
            CreateSnippetGroup(snippetList, "调试", DebugSnippets);

            _nameInput.onValueChanged.AddListener(value => OnFieldChanged(false));
            _classInput.onValueChanged.AddListener(value => OnFieldChanged(true));
            _methodInput.onValueChanged.AddListener(value => OnFieldChanged(false));

            RelayoutExplorer();
        }

        private ExplorerSection CreateExplorerSection(
            RectTransform parent,
            string title,
            float contentHeight,
            out RectTransform content)
        {
            ExplorerSection section = new ExplorerSection
            {
                Title = title,
                ContentHeight = contentHeight,
                Expanded = true
            };

            RectTransform root = TopLeft(parent, "Section " + title, 0f, 0f, SidebarWidth, 26f + contentHeight);
            section.Root = root;

            RectTransform header = TopLeft(root, "Header", 0f, 0f, SidebarWidth, 26f);
            section.Header = header;

            Image background = header.gameObject.AddComponent<Image>();
            background.color = Transparent;
            background.sprite = null;
            background.raycastTarget = true;

            Button button = header.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => ToggleExplorerSection(section));

            HoverTint hover = header.gameObject.AddComponent<HoverTint>();
            hover.Target = background;
            hover.NormalColor = Transparent;
            hover.HoverColor = VsCodeTheme.HoverBackground;

            Image chevron = UiFactory.CreateImage(header, "Section Chevron", VsCodeTheme.TextMuted);
            chevron.sprite = VsCodeIcons.Get(VsCodeIcon.ChevronDown);
            chevron.rectTransform.anchorMin = new Vector2(0f, 1f);
            chevron.rectTransform.anchorMax = new Vector2(0f, 1f);
            chevron.rectTransform.pivot = new Vector2(0f, 1f);
            chevron.rectTransform.anchoredPosition = new Vector2(14f, -8f);
            chevron.rectTransform.sizeDelta = new Vector2(11f, 11f);
            section.Chevron = chevron;

            TextMeshProUGUI label = UiFactory.CreateText(
                header,
                "Section Label",
                title,
                VsCodeTheme.UiFont,
                SidebarFont(12f),
                VsCodeTheme.TextPrimary,
                TextAlignmentOptions.Left);
            SetTopLeft(label.rectTransform, 31f, 0f, SidebarWidth - 45f, 26f);
            label.fontStyle = FontStyles.Bold;

            content = TopLeft(root, "Content", 0f, 26f, SidebarWidth, contentHeight);
            section.Content = content;
            _explorerSections.Add(section);
            return section;
        }

        private void ToggleExplorerSection(ExplorerSection section)
        {
            section.Expanded = !section.Expanded;
            section.Content.gameObject.SetActive(section.Expanded);
            section.Chevron.sprite = VsCodeIcons.Get(
                section.Expanded ? VsCodeIcon.ChevronDown : VsCodeIcon.ChevronRight);
            RelayoutExplorer();
        }

        private void ToggleFolder()
        {
            _folderExpanded = !_folderExpanded;
            _folderChevron.sprite = VsCodeIcons.Get(
                _folderExpanded ? VsCodeIcon.ChevronDown : VsCodeIcon.ChevronRight);
            RelayoutExplorer();
        }

        private void RelayoutExplorer()
        {
            if (_explorerView == null || _folderRow == null || _fileRow == null)
            {
                return;
            }

            _folderRow.anchoredPosition = new Vector2(0f, -35f);

            bool expanded = _folderExpanded;
            _fileRow.gameObject.SetActive(expanded);
            if (_explorerDivider != null)
            {
                _explorerDivider.gameObject.SetActive(expanded);
            }

            if (expanded)
            {
                _fileRow.anchoredPosition = new Vector2(0f, -61f);
            }

            float y = expanded ? 98f : 61f;
            foreach (ExplorerSection section in _explorerSections)
            {
                float height = 26f + (section.Expanded ? section.ContentHeight : 0f);
                section.Root.gameObject.SetActive(true);
                section.Root.anchoredPosition = new Vector2(0f, -y);
                section.Root.sizeDelta = new Vector2(SidebarWidth, height);
                section.Content.gameObject.SetActive(section.Expanded);
                section.Chevron.sprite = VsCodeIcons.Get(
                    section.Expanded ? VsCodeIcon.ChevronDown : VsCodeIcon.ChevronRight);
                y += height + 4f;
            }
        }

        private float SidebarFont(float baseSize)
        {
            return baseSize;
        }

        private void BuildTutorialOverlay()
        {
            _tutorialOverlay = UiFactory.CreateRect("Tutorial Overlay", _body);
            _tutorialOverlay.anchorMin = Vector2.zero;
            _tutorialOverlay.anchorMax = Vector2.one;
            _tutorialOverlay.offsetMin = new Vector2(ActivityBarWidth, 0f);
            _tutorialOverlay.offsetMax = Vector2.zero;

            Image background = _tutorialOverlay.gameObject.AddComponent<Image>();
            background.color = VsCodeTheme.EditorBackground;
            background.sprite = null;
            background.raycastTarget = true;

            RectTransform header = UiFactory.CreateRect("Tutorial Header", _tutorialOverlay);
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = new Vector2(1f, 1f);
            header.pivot = new Vector2(0.5f, 1f);
            header.offsetMin = new Vector2(0f, -52f);
            header.offsetMax = Vector2.zero;

            Image headerBackground = header.gameObject.AddComponent<Image>();
            headerBackground.color = VsCodeTheme.TitleBarBackground;
            headerBackground.sprite = null;
            headerBackground.raycastTarget = true;

            TextMeshProUGUI title = UiFactory.CreateText(
                header,
                "Tutorial Title",
                "C# 表达式教程",
                VsCodeTheme.UiFont,
                18f,
                VsCodeTheme.TextBright,
                TextAlignmentOptions.Left);
            PlaceLeft(title.rectTransform, 20f, 0f, 500f, 52f);
            title.fontStyle = FontStyles.Bold;

            Button close = UiFactory.CreateButton(
                header,
                "Tutorial Close",
                "返回编辑器",
                VsCodeTheme.UiFont,
                12f,
                VsCodeTheme.StrongBorder,
                VsCodeTheme.Scale(VsCodeTheme.StrongBorder, 1.25f),
                VsCodeTheme.TextBright,
                ShowEditorView);
            RectTransform closeRect = close.GetComponent<RectTransform>();
            closeRect.anchorMin = new Vector2(1f, 0.5f);
            closeRect.anchorMax = new Vector2(1f, 0.5f);
            closeRect.pivot = new Vector2(1f, 0.5f);
            closeRect.anchoredPosition = new Vector2(-16f, 0f);
            closeRect.sizeDelta = new Vector2(118f, 30f);

            RectTransform content;
            CreateScrollArea(_tutorialOverlay, 64f, 12f, out content);

            TextMeshProUGUI text = UiFactory.CreateText(
                content,
                "Tutorial Body",
                BuildTutorialText(),
                VsCodeTheme.UiFont,
                14f,
                VsCodeTheme.TextPrimary,
                TextAlignmentOptions.TopLeft);
            text.enableWordWrapping = true;
            // Generic C# syntax (IReadOnlyList<ExpressionListItem>) must be shown literally,
            // so the tutorial body must not be parsed as rich text.
            text.richText = false;
            text.margin = new Vector4(22f, 10f, 22f, 16f);

            _tutorialOverlay.gameObject.SetActive(false);
        }

        private static string BuildTutorialText()
        {
            return
@"C# 表达式教程
Vz 函数全表：43 个函数，每个函数都配一段可直接运行的 C# 示例


【0. 示例外壳】
下面所有示例都写进入口方法。新建""我的 C# 表达式""时自带这段模板：

    using System;
    using System.Collections.Generic;
    using Assets.Scripts.Vizzy;
    using ModApi.Craft.Program;
    using UnityEngine;

    public sealed class MyExpression
    {
        public double Evaluate(IThreadContext ctx)
        {
            // 把示例复制到这里
            return 0.0;
        }
    }


【1. 数字变量：Vz.GetVariable / Vz.Get / Vz.Set】

    // 读取变量对象：数字、文本、向量、列表都用它
    Variable v = Vz.GetVariable(ctx, ""x"");
    double n = v.Value.NumberValue;
    string s = v.Value.TextValue;
    Vector3d p = v.Value.VectorValue;

    // 读取数字变量
    double x = Vz.Get(ctx, ""x"");

    // 写入数字变量
    Vz.Set(ctx, ""x"", 42.0);

    // 读改写：每帧加 1
    Vz.Set(ctx, ""x"", Vz.Get(ctx, ""x"") + 1.0);

    // Get / Set 先找当前调用栈里的本地变量，
    // 没有同名本地变量时才用（或新建）全局变量。


【2. 文本变量：Vz.GetText / Vz.SetText】

    string msg = Vz.GetText(ctx, ""msg"");
    Vz.SetText(ctx, ""msg"", ""hello"");

    // 读出来再拼回去
    Vz.SetText(ctx, ""msg"", Vz.GetText(ctx, ""msg"") + ""!"");


【3. 向量变量：Vz.GetVector / Vz.SetVector】

    Vector3d target = Vz.GetVector(ctx, ""target"");
    Vz.SetVector(ctx, ""target"", new Vector3d(0.0, 1000.0, 0.0));

    // 和载具当前位置算距离
    Vector3d here = ctx.Craft.CraftScript.FramePosition;
    double distance = (target - here).magnitude;


【4. 列表变量：Vz.GetList / GetMutableList / SetList】

    // 只读访问：IReadOnlyList 只能读，不能 Add/Remove/改元素
    IReadOnlyList<ExpressionListItem> items = Vz.GetList(ctx, ""items"");
    double sum = 0.0;
    for (int i = 0; i < items.Count; i++)
    {
        sum += items[i].NumberValue;
    }
    Debug.Log(""sum = "" + sum);

    // 原地修改：GetMutableList 返回真正的 List，改完必须 MarkListModified
    List<ExpressionListItem> mutable = Vz.GetMutableList(ctx, ""items"");
    mutable[0] = 42.0;                 // 改元素（数字）
    mutable.Add(""text"");               // 追加文本
    mutable.RemoveAt(mutable.Count - 1);
    Vz.MarkListModified(ctx, ""items"");

    // 或者用封装好的单步操作（会自动标记已修改）
    Vz.AddListItem(ctx, ""items"", 1.0);
    Vz.InsertListItem(ctx, ""items"", 0, ""first"");
    Vz.SetListItem(ctx, ""items"", 0, new Vector3d(0, 0, 1));
    Vz.RemoveListItemAt(ctx, ""items"", 0);
    int count = Vz.GetListCount(ctx, ""items"");
    ExpressionListItem first = Vz.GetListItem(ctx, ""items"", 0);
    Vz.ClearList(ctx, ""items"");

    // 整体替换：先构造再整体写入
    List<ExpressionListItem> output = new List<ExpressionListItem>();
    output.Add(1.0);                    // 数字
    output.Add(""text"");                 // 文本
    output.Add(new Vector3d(0, 0, 1));  // 向量
    Vz.SetList(ctx, ""items"", output);

    // ExpressionListItem 可以从 double / string / bool / Vector3d 隐式转换，
    // 所以 Add / Set 时可以直接传 1.0、""text"" 这类值。


【5. 全局变量：Vz.GetGlobal / Vz.SetGlobal / Vz.GetGlobalText / Vz.SetGlobalText】

    double total = Vz.GetGlobal(ctx, ""total"");
    Vz.SetGlobal(ctx, ""total"", total + 1.0);

    string pilot = Vz.GetGlobalText(ctx, ""pilot"");
    Vz.SetGlobalText(ctx, ""pilot"", ""Jeb"");

    // 全局变量在所有表达式、所有帧之间共享，
    // 适合做跨帧计数、模式开关、状态标记。


【6. 调用其它表达式：Vz.Call / Vz.CallNumber】

    // 完整结果：还能取 TextValue / VectorValue / BoolValue
    ExpressionResult result = Vz.Call(ctx, ""A"");
    double n = result.NumberValue;

    // 只要数字结果
    double value = Vz.CallNumber(ctx, ""A"");

    // ""A"" 是表达式块的名称（BLOCK NAME），不是类名。
    // 块名不存在时 Vz.Call 会抛 ArgumentException。


【7. Vz 函数速查】

    Vz.GetVariable(ctx, ""x"")          读变量对象 Variable
    Vz.Get(ctx, ""x"")                  读数字
    Vz.Set(ctx, ""x"", 1.0)             写数字
    Vz.GetText(ctx, ""x"")              读文本
    Vz.SetText(ctx, ""x"", ""hi"")        写文本
    Vz.GetVector(ctx, ""x"")            读向量
    Vz.SetVector(ctx, ""x"", v)         写向量
    Vz.GetList(ctx, ""x"")              读列表（只读 IReadOnlyList）
    Vz.GetMutableList(ctx, ""x"")       读列表（可修改 List）
    Vz.MarkListModified(ctx, ""x"")     原地修改后标记
    Vz.GetListCount(ctx, ""x"")         列表长度
    Vz.GetListItem(ctx, ""x"", 0)       读一个元素
    Vz.AddListItem(ctx, ""x"", 1.0)     追加元素
    Vz.InsertListItem(ctx, ""x"", 0, 1.0)  插入元素
    Vz.SetListItem(ctx, ""x"", 0, 1.0)  修改元素
    Vz.RemoveListItemAt(ctx, ""x"", 0)  删除元素
    Vz.ClearList(ctx, ""x"")            清空列表
    Vz.SetList(ctx, ""x"", list)        整体替换列表
    Vz.Call(ctx, ""A"")                 调用表达式，返回 ExpressionResult
    Vz.CallNumber(ctx, ""A"")           调用表达式，返回 double
    Vz.GetGlobal(ctx, ""x"")            读全局数字
    Vz.SetGlobal(ctx, ""x"", 1.0)       写全局数字
    Vz.GetGlobalText(ctx, ""x"")        读全局文本
    Vz.SetGlobalText(ctx, ""x"", ""hi"")  写全局文本
    Vz.SetTargetNode(ctx, ""name"")     按名称设置导航目标
    Vz.SetTargetVector(ctx, v)          按坐标设置导航目标
    Vz.LockHeading(ctx, v)              锁定航向到方向
    Vz.LockHeadingToward(ctx, point)    锁定航向朝向坐标点
    Vz.LockCurrentHeading(ctx)          锁定当前航向
    Vz.UnlockHeading(ctx)               解锁航向
    Vz.SetNavPitch(ctx, 45.0)           设置导航球俯仰角（度）
    Vz.SetNavHeading(ctx, 90.0)         设置导航球航向角（度）
    Vz.LockHeadingAngles(ctx, 45, 90)   同时设置俯仰角和航向角
    Vz.WaitUntil(ctx, cond)             条件不成立时等待（返回 false）
    Vz.WaitFrame(ctx)                   等待零秒（让出一帧）
    Vz.WaitSeconds(ctx, 2.0)            等待 N 秒（0 等于一帧）
    Vz.Once(ctx, ""key"")                 一次性执行（同 key 只 true 一次）
    Vz.ResetOnce(ctx, ""key"")            重置一次性标记
    Vz.ResetAllOnce(ctx)                重置全部一次性标记
    Vz.DisplayMessage(ctx, ""hi"", 2.0)  屏幕顶部显示消息
    Vz.LogMessage(ctx, ""hi"")           写入部件本地日志
    Vz.LogFlight(ctx, ""hi"")            飞行日志新增一条
    Vz.LogFlightUpdate(ctx, ""k"", ""hi"")  飞行日志按 key 覆盖更新
    Vz.GetPidPitch(ctx)                 读俯仰 PID（P,I,D）
    Vz.GetPidRoll(ctx)                  读滚转 PID（P,I,D）
    Vz.SetPidPitch(ctx, 1, 0, 0.1)      写俯仰 PID（P,I,D）
    Vz.SetPidRoll(ctx, 1, 0, 0.1)       写滚转 PID（P,I,D）
    Vz.LatLongToPci(ctx, lat, lon, agl) 经纬高 → PCI 位置
    Vz.LatLongAslToPci(ctx, lat, lon, asl)  经纬高(ASL) → PCI
    Vz.PciToLatLong(ctx, pci)           PCI → (纬度, 经度, 离地高)
    Vz.PciToLatLongAsl(ctx, pci)        PCI → (纬度, 经度, 海拔)
    Vz.LocalVectorToPci(ctx, v)         局部方向 → PCI 方向
    Vz.PciVectorToLocal(ctx, v)         PCI 方向 → 局部方向
    Vz.LocalPointToPci(ctx, p)          局部点 → PCI 位置
    Vz.PciPointToLocal(ctx, p)          PCI 位置 → 局部点


【8. 调用表达式并传参】
局部变量就是参数：压栈、建变量、调用、弹栈。

    ctx.PushStackFrame(null);
    try
    {
        ctx.CreateLocalVariable(""a"").Value.NumberValue = 10.0;
        ctx.CreateLocalVariable(""b"").Value.NumberValue = 2.0;
        return Vz.CallNumber(ctx, ""A"");
    }
    finally
    {
        ctx.PopStackFrame();
    }

被调用的 A 里用 Vz.Get(ctx, ""a"") 就能读到 10.0。


【9. 类之间直接调用】
程序里所有 C# 表达式会一起编译，B 可以直接使用 A 的类型：

    // A 的 public 静态方法
    double v1 = A.Add(1.0, 2.0);

    // A 的 public 实例方法
    A a = new A();
    double v2 = a.Add(1.0, 2.0);

A 的入口方法可以留空，当作工具类使用；
类和被调用的方法都必须是 public。


【10. 方形调用块】
自定义分类顶部有一个空的方形块：执行 [空槽]。
把圆形类块拖进空槽，运行完这个类后继续下一行；
空槽里也可以放一个写着类名或块名的文本。


【11. Vizzy 原生积木和 C# 的关系】
原生 Vizzy 积木（事件、循环、等待、设置输入等）不是 C# 类，
不能在 C# 里 new 出来，两者通过变量传递数据：

    积木写入变量  ->  C# 用 Vz.Get / Vz.GetText 等读取
    C# 写入变量  ->  积木用变量积木读取
    载具动作      ->  直接用 ctx.Craft 的接口（见下面几节）
    导航球角度    ->  Vz.SetNavPitch / SetNavHeading / LockHeadingAngles（见 19）
    等待条件      ->  Vz.WaitUntil（见 20）
    三种消息      ->  Vz.DisplayMessage / Vz.LogMessage / Vz.LogFlight（见 21）


【12. 常用载具数据】
左侧「代码片段 → 载具信息」列出了全部载具数值（最大推力、重力加速度等），点击即可插入。

    var craft = ctx.Craft.CraftScript;
    double asl = craft.CraftNode.Altitude;        // 海拔（米）
    double agl = craft.CraftNode.AltitudeAgl;     // 离地/水面高度
    double terrain = craft.CraftNode.AltitudeAboveTerrain;
    Vector3 pos = craft.FramePosition;            // 位置
    Vector3 vel = craft.FrameVelocity;            // 速度
    double mass = craft.Mass;                     // 质量
    Vector3 surfaceVel = craft.SurfaceVelocity;   // 表面速度
    Vector2d latLon = craft.CraftNode.LatLon;     // 纬度/经度
    bool grounded = craft.CraftNode.InContactWithPlanet;
    bool inWater = craft.CraftNode.InContactWithWater;
    Vector3d? touch = craft.CraftNode.GroundedSurfacePosition;
    Vector3d? touchVel = craft.CraftNode.GroundedSurfaceVelocity;


【13. 时间、输入、消息】

    double dt = ctx.DeltaTime;                    // 本帧时间
    double totalTime = ctx.Craft.TotalTime;       // 总任务时间
    double sinceLaunch = ctx.Craft.TimeSinceLaunch;
    var inputs = ctx.Craft.Inputs;                // 飞行输入
    double throttle = inputs.Throttle;

    Vz.DisplayMessage(ctx, ""hello"", 2.0);       // 屏幕显示 2 秒
    Vz.LogMessage(ctx, ""hello"");               // 部件本地日志
    Vz.LogFlight(ctx, ""hello"");                // 飞行日志
    ctx.Craft.PlayBeepSound(440f, 0.5f, 0.2f);    // 音高/音量/时长

    ctx.Craft.ActivateNextStage();                // 下一级
    ctx.Craft.SetActivationGroupState(1, true);   // 激活组
    bool active = ctx.Craft.GetActivationGroupState(1);


【14. 数学、向量、字符串】

    double angle = 1.0;
    double x = 2.0;
    double y = 3.0;

    double a = Math.Sin(angle);
    double b = Math.Sqrt(x * x + y * y);
    double c = Math.Min(x, y);
    double d = Math.Abs(x);
    double pi = Math.PI;

    Vector3 p1 = Vector3.zero;
    Vector3 p2 = Vector3.up;
    double dist = Vector3.Distance(p1, p2);
    Vector3 up = Vector3.up;              // 还有 Vector3.zero
    Vector3d dir = Vector3d.forward;      // Vector3d 的常量

    // 游戏里的向量是 UnityEngine.Vector3d（double 精度）
    Vector3d va = new Vector3d(1.0, 2.0, 3.0);
    Vector3d vb = Vz.GetVector(ctx, ""target"");
    double d1 = Vector3d.Distance(va, vb);
    double dot = Vector3d.Dot(va, vb);
    Vector3d cross = Vector3d.Cross(va, vb);
    Vector3d unit = (vb - va).normalized;
    double len = vb.magnitude;
    // Vector3（float）可隐式转 Vector3d；反向要显式转换：(Vector3)vb
    // 角度与弧度互转（编译器内置 VzCodeMath）
    double deg = 90.0;
    double rad = VzCodeMath.ToRadians(deg);   // 角度 -> 弧度
    double back = VzCodeMath.ToDegrees(rad);  // 弧度 -> 角度

    double parsed;
    if (double.TryParse(""1.5"", out parsed))
    {
        Debug.Log(""parsed = "" + parsed);
    }
    string text = String.Format(""t = {0:F2}"", ctx.Craft.TotalTime);


【15. 快捷键与编译】

    Tab             插入 4 个空格
    ( [ { ""         自动补全成对符号
    Ctrl + Space    显示补全建议
    Ctrl + Enter    编译
    Esc             关闭补全

编译按钮会一起检查整个程序里的所有 C# 表达式类。
这个教程页面覆盖代码编辑器，可以直接滚动阅读。


【16. 节流阀（油门）控制】
油门是 0..1 的浮点输入，直接写 ctx.Craft.Inputs.Throttle：

    double targetThrottle = 0.6;
    ctx.Craft.Inputs.Throttle = (float)targetThrottle;

    // 平滑：每帧向上次指令靠近 15%
    ctx.Craft.Inputs.Throttle =
        (float)(0.85 * ctx.Craft.Inputs.Throttle + 0.15 * targetThrottle);

    // 限幅到 0..1
    ctx.Craft.Inputs.Throttle = (float)Math.Max(0.0, Math.Min(1.0, throttle));

    // 按离地高度给油门：越低越小
    ctx.Craft.Inputs.Throttle = (float)Math.Max(0.0, Math.Min(1.0,
        (targetAltitude - ctx.Craft.Data.AltitudeAboveGroundLevel) * 0.05));

俯仰、滚转、偏航、平移和刹车同理：写 ctx.Craft.Inputs.Pitch / Roll /
Yaw / TranslateForward / TranslateRight / TranslateUp / TranslationMode / Brake。
左侧「代码片段 → 控制（节流阀）」里的每一行都可以直接点击插入。


【17. 凸优化（ALGLIB）】
mod 自带 ALGLIB，可以在表达式里直接求解凸二次规划（QP）：

    alglib.minqpstate qp;
    alglib.minqpcreate(6, out qp);
    alglib.minqpsetquadraticterm(qp, hessian, true);  // H（对称，上三角）
    alglib.minqpsetlinearterm(qp, linear);            // f
    alglib.minqpsetlc(qp, constraints, kinds);        // A x = b / A x <= b
    alglib.minqpoptimize(qp);
    alglib.minqpreport qpReport;
    alglib.minqpresults(qp, out solution, out qpReport);

无约束问题（例如凸问题的对偶）用 L-BFGS：

    alglib.minlbfgsstate state;
    alglib.minlbfgscreate(6, 6, x0, out state);
    alglib.minlbfgssetcond(state, 1e-10, 0.0, 0.0, 90);
    alglib.minlbfgsoptimize(state, gradientDelegate, null, null);
    alglib.minlbfgsreport report;
    alglib.minlbfgsresults(state, out x, out report);

minqp 的目标是 1/2 x^T H x + f^T x，约束用 minqpsetlc 的 ct（0 等式、1 不等式），
变量上下界用 minqpsetbc。左侧「代码片段 → 优化（ALGLIB）」有对应的单行模板。


【18. 设置目标与锁定航向】
对应 Vizzy 的「设置目标」「锁定航向至」积木：

    // 按名称设置导航目标（载具/天体/停机坪等目标名）
    Vz.SetTargetNode(ctx, ""DSC Landing Pad A"");

    // 按 PCI 坐标（行星中心惯性系）设置导航目标
    Vz.SetTargetVector(ctx, new Vector3d(0.0, 0.0, 0.0));

    // 锁定航向到某个 PCI 方向（单位矢量）
    Vz.LockHeading(ctx, new Vector3d(0.0, 0.0, 1.0));

    // 让载具朝向一个 PCI 坐标点：内部算 (point - 载具位置).normalized
    Vz.LockHeadingToward(ctx, new Vector3d(0.0, 0.0, 0.0));

    // 等价写法：先算单位向量，再锁定
    Vector3d dir = (new Vector3d(0.0, 0.0, 0.0) - ctx.Craft.Data.Position).normalized;
    Vz.LockHeading(ctx, dir);

    // 如果目标点在移动，每帧调用一次 LockHeadingToward 才会持续指向它。

    // 锁定当前朝向 / 取消锁定
    Vz.LockCurrentHeading(ctx);
    Vz.UnlockHeading(ctx);

    // 读取当前是否锁定
    bool locked = ctx.Craft.NavSphere.HeadingLocked;

注意：LockHeading 约束的是载具的前向轴（航向/俯仰），
单个向量不能确定绕该轴的滚转，所以滚转不受这个锁控制。
左侧「代码片段 → 导航（目标/航向）」里有这些模板。


【19. 导航球俯仰角 / 航向角】

对应原版「将载具 [俯仰/航向] 设为 (角度)」积木。角度单位是度，
和原版积木一样只对玩家载具有效（非玩家载具会写一条错误日志）。

    // 只改俯仰角，航向保持当前值（例如重力转弯的俯仰程序角）
    Vz.SetNavPitch(ctx, 60.0);

    // 只改航向角，俯仰保持当前值（例如发射方位角）
    Vz.SetNavHeading(ctx, 90.0);

    // 两个角一起设置
    Vz.LockHeadingAngles(ctx, 60.0, 90.0);

    // 读取当前目标角（度）
    double pitch = ctx.Craft.NavSphere.Pitch;
    double heading = ctx.Craft.NavSphere.Heading;

    // 解除锁定
    Vz.UnlockHeading(ctx);


【20. 等待条件完成】

Vz.WaitUntil 是「等待直到」积木的 C# 版，**一行**就能用：
条件不成立时，本帧执行到这里就结束（表达式内部抛出等待信号），下一帧从头重跑；
条件成立时才执行下一行。

    public double Evaluate(IThreadContext ctx)
    {
        // 一行等待：不成立就停在这里
        Vz.WaitUntil(ctx, ctx.Craft.Data.AltitudeAboveGroundLevel > 1000.0);

        // 只有条件成立才会执行到这里
        ctx.Craft.Inputs.Throttle = 0.0f;
        return 1.0;
    }

等待零秒 / 等待 N 秒（对应原版「等待 (0) 秒」积木），同样是一行：

    Vz.WaitFrame(ctx);          // 等一帧，下一帧继续
    Vz.WaitSeconds(ctx, 2.0);   // 等 2 秒（写 0 等于一帧）

注意：
- 等待期间整个表达式会从第一行重新执行，所以「等待之前」的代码每帧都会再跑一遍。
  一次性操作（点火、分级）用 Vz.Once 或全局变量守一次。
- 不要用 try/catch 把 WaitUntil/WaitFrame/WaitSeconds 包起来，否则等待会被吞掉。
- 这个等待依赖方形「执行」调用块；把圆形 C# 表达式直接放进原生「等待直到」积木
  也可以，条件返回非 0 即成立。


【20.1 等待会重复执行表达式】

WaitUntil / WaitFrame / WaitSeconds 只负责「停在这一行」；等待期间方形调用块会重新执行
整个 Evaluate，所以「等待之前」的代码每帧都会再跑一遍。一次性操作这样守：

    // Vz.Once 对同一个程序线程的同一个 key 只返回一次 true
    if (Vz.Once(ctx, ""launch""))
    {
        ctx.Craft.ActivateNextStage();
        ctx.Craft.Inputs.Throttle = 1f;
    }

    Vz.WaitUntil(ctx, cond);

    DoOnce();   // 条件成立后才执行这一次

    // 需要重来一次时：
    Vz.ResetOnce(ctx, ""launch"");
    // 或者一次清空全部：
    Vz.ResetAllOnce(ctx);

如果整个流程都是每帧控制，也可以不用等待，改成程序里的
「循环 → C# 调用 → 等待 0 秒」：每次 Evaluate 只做一帧的事。


【20.2 真正不重跑的写法：C# 协程】

入口方法返回 IEnumerable<double>，用 yield return 等待。下一帧从 yield 的下一行继续执行，
前面的代码不会重跑，局部变量也会保留。

    using System.Collections.Generic;

    public sealed class Flight
    {
        public IEnumerable<double> Evaluate(IThreadContext ctx)
        {
            Launch();                     // 只执行一次

            while (Agl < 60000.0)
            {
                Turn();                   // 每帧一次
                yield return 0;           // 等一帧，下一帧从下一行继续
            }

            ctx.Craft.Inputs.Throttle = 0f;
        }
    }

- yield return 0 等一帧；yield return 2.0 等 2 秒。
- 返回类型必须是 IEnumerable<double>（需要 using System.Collections.Generic）。
- 协程里不要再调用 WaitUntil / WaitFrame。
- 配合方形「执行」调用块使用；协程结束（方法返回）后调用块继续下一颗积木。


【21. 三种消息：显示 / 本地日志 / 飞行日志】

对应原版三个消息积木：

    // 显示：屏幕顶部提示，第二个参数是显示秒数
    Vz.DisplayMessage(ctx, ""上升段完成"", 3.0);

    // 本地日志：部件面板里「查看日志」能看到
    Vz.LogMessage(ctx, ""Apoapsis = "" + ctx.Craft.Data.Orbit.ApoapsisAltitude);

    // 飞行日志：每次调用新增一条
    Vz.LogFlight(ctx, ""点火"");

    // 飞行日志：用 key 覆盖同一条，适合每帧刷新的状态行
    Vz.LogFlightUpdate(ctx, ""ascent"", ""高度 "" + ctx.Craft.Data.AltitudeAboveGroundLevel);


【22. 修改载具 PID】

自动驾驶的姿态控制用两组 PID：俯仰和滚转。C# 可以直接改写当前指令舱的这两组增益，
和飞行界面里自动驾驶的 PID 滑块是同一份数据：

    // 读取当前值：x = P, y = I, z = D
    Vector3d pitchPid = Vz.GetPidPitch(ctx);
    Vector3d rollPid = Vz.GetPidRoll(ctx);

    // 写入：参数顺序就是 P, I, D
    Vz.SetPidPitch(ctx, 1.5, 0.2, 0.8);
    Vz.SetPidRoll(ctx, 1.0, 0.1, 0.5);

    // 也可以先算好再整体写入
    Vz.SetPidPitch(ctx, new Vector3d(p, i, d));

    // 按当前误差自适应（简单示例：误差大时加大 P）
    double error = ctx.Craft.NavSphere.Pitch - 45.0;
    Vz.SetPidPitch(ctx, 1.0 + Math.Abs(error) * 0.02, 0.1, 0.4);

限制：

- 游戏只暴露俯仰和滚转两个轴的写接口，没有偏航 PID。
- 改的是「当前指令舱」（ActiveCommandPod）的增益；没有指令舱时调用被静默忽略。
- 这是载具的姿态控制器参数，不是本表达式私有的 PID，同一载具上的所有程序共用。
- 值直接写入，不做校验和限幅（UI 滑块只限制手动输入范围）；从小的增益开始试，避免姿态发散。
- 每帧重复写没有意义，只在需要改变时写一次（可用 Vz.Once 或变量判断）。


【23. PCI 坐标转换】

PCI 是行星中心惯性系，ctx.Craft.Data.Position / Velocity 都在这个坐标系里。
有两类转换：经纬高 ↔ PCI 位置，以及载具局部系 ↔ PCI 方向/点。

    // 经纬度（度）+ 离地高度（米） -> PCI 位置（载具当前所在行星）
    Vector3d pci = Vz.LatLongToPci(ctx, 45.0, 90.0, 1000.0);
    Vz.SetTargetVector(ctx, pci);            // 例如把导航目标设到那个坐标

    // 海拔高度（ASL）版本
    Vector3d pci2 = Vz.LatLongAslToPci(ctx, 45.0, 90.0, 1200.0);

    // PCI 位置 -> (纬度, 经度, 离地高度)：x = 纬度, y = 经度, z = AGL
    Vector3d latLonAgl = Vz.PciToLatLong(ctx, ctx.Craft.Data.Position);
    // 海拔版本：Vz.PciToLatLongAsl(...)

    // 载具局部系 <-> PCI：向量版本只旋转，不加/减载具位置
    Vector3d rightDir = Vz.LocalVectorToPci(ctx, Vector3.right);
    Vector3 localDir = Vz.PciVectorToLocal(ctx, rightDir);

    // 点版本会加上/减去载具质心位置
    Vector3d hitPoint = Vz.LocalPointToPci(ctx, new Vector3(0f, 2f, 0f));
    Vector3 localHit = Vz.PciPointToLocal(ctx, hitPoint);

要点：

- 经纬高用的是「载具当前所在行星」（CraftNode.Parent），不是任意行星。
- AGL 的 z 是离地高度（有海洋时水面按海平面算），ASL 的 z 是海拔。
- 局部系原点是载具质心，轴就是载具质心 Transform 的 forward / right / up。
- 局部向量转换只做旋转；要转换坐标点（比如挂点、雷达位置）用 LocalPointToPci /
  PciPointToLocal，别自己再加减载具位置。
- 返回的局部向量是 float 的 Vector3，长距离计算建议直接用 PCI 的 Vector3d 做差。
";
        }

        private void BuildSearchView()
        {
            RectTransform view = CreateSidebarView("SEARCH");
            CreateSidebarHeader(view, "SEARCH");

            _searchInput = UiFactory.CreateInputField(
                view,
                "Search Input",
                VsCodeTheme.UiFont,
                11.5f,
                false,
                "Search in file",
                VsCodeTheme.InputBackground,
                VsCodeTheme.TextPrimary,
                VsCodeTheme.TextFaint,
                8f,
                4f);
            RectTransform inputRect = _searchInput.GetComponent<RectTransform>();
            SetTopLeft(inputRect, 14f, 42f, SidebarWidth - 28f, 26f);
            _searchInput.onValueChanged.AddListener(OnSearchChanged);

            _searchSummary = UiFactory.CreateText(
                view,
                "Search Summary",
                "Search the current file",
                VsCodeTheme.UiFont,
                10f,
                VsCodeTheme.TextMuted,
                TextAlignmentOptions.Left);
            SetTopLeft(_searchSummary.rectTransform, 14f, 74f, SidebarWidth - 28f, 18f);

            RectTransform content;
            CreateScrollArea(view, 96f, 10f, out content);
            content.gameObject.name = "Search Results";
        }

        private void BuildSourceControlView()
        {
            RectTransform view = CreateSidebarView("SOURCE CONTROL");
            CreateSidebarHeader(view, "SOURCE CONTROL");

            Image icon = UiFactory.CreateImage(view, "Source Control Icon", VsCodeTheme.TextFaint);
            icon.sprite = VsCodeIcons.Get(VsCodeIcon.SourceControl);
            icon.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            icon.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            icon.rectTransform.pivot = new Vector2(0.5f, 1f);
            icon.rectTransform.anchoredPosition = new Vector2(0f, -70f);
            icon.rectTransform.sizeDelta = new Vector2(42f, 42f);

            TextMeshProUGUI label = UiFactory.CreateText(
                view,
                "Source Control Text",
                "No source control providers registered.",
                VsCodeTheme.UiFont,
                11f,
                VsCodeTheme.TextMuted,
                TextAlignmentOptions.Center);
            label.rectTransform.anchorMin = new Vector2(0f, 1f);
            label.rectTransform.anchorMax = new Vector2(1f, 1f);
            label.rectTransform.pivot = new Vector2(0.5f, 1f);
            label.rectTransform.anchoredPosition = new Vector2(0f, -128f);
            label.rectTransform.sizeDelta = new Vector2(-40f, 32f);
            label.enableWordWrapping = true;
        }

        private void BuildApiView()
        {
            RectTransform view = CreateSidebarView("API REFERENCE");
            CreateSidebarHeader(view, "API REFERENCE");

            TextMeshProUGUI hint = UiFactory.CreateText(
                view,
                "Api Hint",
                "Click an entry to insert it at the caret.",
                VsCodeTheme.UiFont,
                9.5f,
                VsCodeTheme.TextMuted,
                TextAlignmentOptions.Left);
            SetTopLeft(hint.rectTransform, 14f, 42f, SidebarWidth - 28f, 18f);

            RectTransform content;
            CreateScrollArea(view, 64f, 8f, out content);
            content.gameObject.name = "Api Entries";

            foreach (VzSnippet snippet in VzApiSnippets.All)
            {
                CreateSnippetRow(content, snippet, false);
            }
        }

        private void BuildHelpView()
        {
            RectTransform view = CreateSidebarView("HELP");
            CreateSidebarHeader(view, "HELP");

            float y = 44f;
            CreateKeyRow(view, ref y, "Tab / Enter", "Accept suggestion / indent");
            CreateKeyRow(view, ref y, "Ctrl + Space", "Show suggestions");
            CreateKeyRow(view, ref y, "Ctrl + S", "Save expression");
            CreateKeyRow(view, ref y, "Ctrl + Enter", "编译");
            CreateKeyRow(view, ref y, "Esc", "Dismiss suggestions");

            y += 12f;
            TextMeshProUGUI about = UiFactory.CreateText(
                view,
                "About",
                "A Visual Studio Code inspired editor for Vizzy C# expressions.",
                VsCodeTheme.UiFont,
                10f,
                VsCodeTheme.TextMuted,
                TextAlignmentOptions.TopLeft);
            SetTopLeft(about.rectTransform, 14f, y, SidebarWidth - 28f, 48f);
            about.enableWordWrapping = true;
        }

        private void CreateKeyRow(RectTransform parent, ref float y, string key, string description)
        {
            TextMeshProUGUI keyText = UiFactory.CreateText(
                parent,
                "Key " + key,
                key,
                VsCodeTheme.CodeFont,
                9.5f,
                VsCodeTheme.TextPrimary,
                TextAlignmentOptions.TopLeft);
            SetTopLeft(keyText.rectTransform, 14f, y, 100f, 18f);

            TextMeshProUGUI descriptionText = UiFactory.CreateText(
                parent,
                "Description " + key,
                description,
                VsCodeTheme.UiFont,
                10f,
                VsCodeTheme.TextMuted,
                TextAlignmentOptions.TopLeft);
            SetTopLeft(descriptionText.rectTransform, 120f, y, SidebarWidth - 134f, 18f);

            y += 22f;
        }

        private void CreateSidebarHeader(RectTransform view, string title)
        {
            TextMeshProUGUI label = UiFactory.CreateText(
                view,
                title + " Header",
                title,
                VsCodeTheme.UiFont,
                SidebarFont(11.5f),
                VsCodeTheme.TextPrimary,
                TextAlignmentOptions.Left);
            SetTopLeft(label.rectTransform, 14f, 0f, SidebarWidth - 28f, 35f);

            CreateDivider(view, 35f);
        }

        private TMP_InputField CreatePropertyField(
            RectTransform parent,
            float y,
            string label,
            string placeholder)
        {
            TextMeshProUGUI text = UiFactory.CreateText(
                parent,
                label,
                label,
                VsCodeTheme.UiFont,
                SidebarFont(9.5f),
                VsCodeTheme.TextDim,
                TextAlignmentOptions.TopLeft);
            SetTopLeft(text.rectTransform, 14f, y, SidebarWidth - 28f, 14f);
            text.characterSpacing = 0.5f;

            TMP_InputField input = UiFactory.CreateInputField(
                parent,
                label,
                VsCodeTheme.UiFont,
                SidebarFont(12.5f),
                false,
                placeholder,
                VsCodeTheme.InputBackground,
                VsCodeTheme.TextPrimary,
                VsCodeTheme.TextFaint,
                8f,
                3f);
            SetTopLeft(input.GetComponent<RectTransform>(), 14f, y + 16f, SidebarWidth - 28f, 26f);
            return input;
        }

        private TextMeshProUGUI CreateSymbolRow(
            RectTransform parent,
            float y,
            Color color,
            string letter,
            string label,
            Action onClick)
        {
            RectTransform row = TopLeft(parent, "Symbol " + label, 14f, y, SidebarWidth - 28f, 21f);
            Image background = row.gameObject.AddComponent<Image>();
            background.color = Transparent;
            background.sprite = null;
            background.raycastTarget = true;

            Button button = row.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            if (onClick != null)
            {
                button.onClick.AddListener(() => onClick());
            }

            HoverTint hover = row.gameObject.AddComponent<HoverTint>();
            hover.Target = background;
            hover.NormalColor = Transparent;
            hover.HoverColor = VsCodeTheme.HoverBackground;

            Image badge = UiFactory.CreateImage(row, "Badge", color);
            badge.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            badge.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            badge.rectTransform.pivot = new Vector2(0f, 0.5f);
            badge.rectTransform.anchoredPosition = new Vector2(4f, 0f);
            badge.rectTransform.sizeDelta = new Vector2(14f, 14f);

            TextMeshProUGUI badgeText = UiFactory.CreateText(
                badge.rectTransform,
                "Badge Letter",
                letter,
                VsCodeTheme.UiFont,
                SidebarFont(8.5f),
                VsCodeTheme.EditorBackground,
                TextAlignmentOptions.Center);
            badgeText.rectTransform.anchorMin = Vector2.zero;
            badgeText.rectTransform.anchorMax = Vector2.one;
            badgeText.rectTransform.offsetMin = Vector2.zero;
            badgeText.rectTransform.offsetMax = Vector2.zero;
            badgeText.fontStyle = FontStyles.Bold;

            TextMeshProUGUI text = UiFactory.CreateText(
                row,
                "Symbol Name",
                label,
                VsCodeTheme.UiFont,
                SidebarFont(12f),
                VsCodeTheme.TextPrimary,
                TextAlignmentOptions.Left);
            PlaceLeft(text.rectTransform, 24f, 0f, SidebarWidth - 70f, 21f);
            return text;
        }

        private void CreateSnippetGroup(RectTransform parent, string title, VzSnippet[] snippets)
        {
            List<GameObject> rows = new List<GameObject>();
            bool expanded = true;
            Image chevron = null;

            Action toggle = () =>
            {
                expanded = !expanded;
                for (int i = 0; i < rows.Count; i++)
                {
                    if (rows[i] != null)
                    {
                        rows[i].SetActive(expanded);
                    }
                }

                if (chevron != null)
                {
                    chevron.sprite = VsCodeIcons.Get(
                        expanded ? VsCodeIcon.ChevronDown : VsCodeIcon.ChevronRight);
                }

                // The list uses a VerticalLayoutGroup + ContentSizeFitter; rebuild now so
                // the following rows never keep last frame's one-line-offset positions.
                LayoutRebuilder.ForceRebuildLayoutImmediate(parent);
            };

            chevron = CreateSnippetHeader(parent, title, toggle);
            foreach (VzSnippet snippet in snippets)
            {
                RectTransform row = CreateSnippetRow(parent, snippet, true);
                rows.Add(row == null ? null : row.gameObject);
            }
        }

        private Image CreateSnippetHeader(RectTransform parent, string title, Action onClick)
        {
            RectTransform row = UiFactory.CreateRect("Snippet Header " + title, parent);
            LayoutElement layout = row.gameObject.AddComponent<LayoutElement>();
            layout.preferredHeight = 24f;
            layout.minHeight = 24f;

            Image background = row.gameObject.AddComponent<Image>();
            background.color = Transparent;
            background.sprite = null;
            background.raycastTarget = true;

            Button button = row.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            if (onClick != null)
            {
                button.onClick.AddListener(() => onClick());
            }

            HoverTint hover = row.gameObject.AddComponent<HoverTint>();
            hover.Target = background;
            hover.NormalColor = Transparent;
            hover.HoverColor = VsCodeTheme.HoverBackground;

            Image chevron = UiFactory.CreateImage(row, "Snippet Chevron", VsCodeTheme.TextMuted);
            chevron.sprite = VsCodeIcons.Get(VsCodeIcon.ChevronDown);
            chevron.rectTransform.anchorMin = new Vector2(0f, 1f);
            chevron.rectTransform.anchorMax = new Vector2(0f, 1f);
            chevron.rectTransform.pivot = new Vector2(0f, 1f);
            chevron.rectTransform.anchoredPosition = new Vector2(8f, -7f);
            chevron.rectTransform.sizeDelta = new Vector2(9f, 9f);

            TextMeshProUGUI text = UiFactory.CreateText(
                row,
                "Snippet Header Label",
                title,
                VsCodeTheme.UiFont,
                SidebarFont(11.5f),
                VsCodeTheme.TextMuted,
                TextAlignmentOptions.Left);
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = new Vector2(22f, 0f);
            text.rectTransform.offsetMax = new Vector2(-4f, 0f);
            text.fontStyle = FontStyles.Bold;
            return chevron;
        }

        private RectTransform CreateSnippetRow(RectTransform parent, VzSnippet snippet, bool manual)
        {
            RectTransform row = UiFactory.CreateRect("Snippet " + snippet.Trigger, parent);
            LayoutElement layout = row.gameObject.AddComponent<LayoutElement>();
            layout.preferredHeight = 21f;
            layout.minHeight = 21f;

            Image background = row.gameObject.AddComponent<Image>();
            background.color = Transparent;
            background.sprite = null;
            background.raycastTarget = true;

            Button button = row.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => InsertSnippet(snippet));

            HoverTint hover = row.gameObject.AddComponent<HoverTint>();
            hover.Target = background;
            hover.NormalColor = Transparent;
            hover.HoverColor = VsCodeTheme.HoverBackground;

            TextMeshProUGUI text = UiFactory.CreateText(
                row,
                "Snippet Label",
                snippet.Trigger,
                VsCodeTheme.CodeFont,
                SidebarFont(12f),
                VsCodeTheme.CodeVariable,
                TextAlignmentOptions.Left);
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = new Vector2(10f, 0f);
            text.rectTransform.offsetMax = new Vector2(-4f, 0f);
            return row;
        }

        private void BuildEditorGroup()
        {
            _editorGroup = UiFactory.CreateRect("Editor Group", _body);
            _editorGroup.anchorMin = Vector2.zero;
            _editorGroup.anchorMax = Vector2.one;
            _editorGroup.offsetMin = new Vector2(ActivityBarWidth + SidebarWidth, 0f);
            _editorGroup.offsetMax = Vector2.zero;

            Image background = _editorGroup.gameObject.AddComponent<Image>();
            background.color = VsCodeTheme.EditorBackground;
            background.sprite = null;
            background.raycastTarget = true;

            BuildTabBar();
            BuildBreadcrumbs();
            BuildStatusBar();
            BuildProblemsPanel();
            BuildCodeHost();
        }

        private void BuildTabBar()
        {
            _tabBar = UiFactory.CreateRect("Tab Bar", _editorGroup);
            _tabBar.anchorMin = new Vector2(0f, 1f);
            _tabBar.anchorMax = new Vector2(1f, 1f);
            _tabBar.pivot = new Vector2(0.5f, 1f);
            _tabBar.offsetMin = new Vector2(0f, -TabBarHeight);
            _tabBar.offsetMax = Vector2.zero;

            Image background = _tabBar.gameObject.AddComponent<Image>();
            background.color = VsCodeTheme.TabBarBackground;
            background.sprite = null;
            background.raycastTarget = true;

            RectTransform tab = UiFactory.CreateRect("Tab", _tabBar);
            tab.anchorMin = new Vector2(0f, 0f);
            tab.anchorMax = new Vector2(0f, 1f);
            tab.pivot = new Vector2(0f, 0.5f);
            tab.offsetMin = Vector2.zero;
            tab.offsetMax = new Vector2(210f, 0f);

            Image tabBackground = tab.gameObject.AddComponent<Image>();
            tabBackground.color = VsCodeTheme.TabActiveBackground;
            tabBackground.sprite = null;
            tabBackground.raycastTarget = true;

            Image accent = UiFactory.CreateImage(tab, "Tab Accent", VsCodeTheme.Accent);
            accent.rectTransform.anchorMin = new Vector2(0f, 1f);
            accent.rectTransform.anchorMax = new Vector2(1f, 1f);
            accent.rectTransform.pivot = new Vector2(0.5f, 1f);
            accent.rectTransform.anchoredPosition = Vector2.zero;
            accent.rectTransform.sizeDelta = new Vector2(0f, 2f);

            CreateCSharpBadge(tab, 12f, 10f, 15f);

            _tabTitle = UiFactory.CreateText(
                tab,
                "Tab Title",
                "MyExpression.cs",
                VsCodeTheme.UiFont,
                11.5f,
                VsCodeTheme.TextBright,
                TextAlignmentOptions.Left);
            PlaceLeft(_tabTitle.rectTransform, 32f, 0f, 150f, TabBarHeight);

            _tabDirty = UiFactory.CreateText(
                tab,
                "Dirty Dot",
                "●",
                VsCodeTheme.UiFont,
                9f,
                VsCodeTheme.TextPrimary,
                TextAlignmentOptions.Center);
            PlaceRight(_tabDirty.rectTransform, 10f, 0f, 12f, TabBarHeight);
            _tabDirty.gameObject.SetActive(false);

            Image bottomBorder = UiFactory.CreateImage(_tabBar, "Tab Bar Border", VsCodeTheme.EditorBackground);
            bottomBorder.rectTransform.anchorMin = new Vector2(0f, 0f);
            bottomBorder.rectTransform.anchorMax = new Vector2(1f, 0f);
            bottomBorder.rectTransform.pivot = new Vector2(0.5f, 0f);
            bottomBorder.rectTransform.anchoredPosition = Vector2.zero;
            bottomBorder.rectTransform.sizeDelta = new Vector2(0f, 1f);
        }

        private void BuildBreadcrumbs()
        {
            _breadcrumbBar = UiFactory.CreateRect("Breadcrumbs", _editorGroup);
            _breadcrumbBar.anchorMin = new Vector2(0f, 1f);
            _breadcrumbBar.anchorMax = new Vector2(1f, 1f);
            _breadcrumbBar.pivot = new Vector2(0.5f, 1f);
            _breadcrumbBar.offsetMin = new Vector2(0f, -TabBarHeight - BreadcrumbHeight);
            _breadcrumbBar.offsetMax = new Vector2(0f, -TabBarHeight);

            _breadcrumbText = UiFactory.CreateText(
                _breadcrumbBar,
                "Breadcrumb Text",
                "C# 表达式  › MyExpression.cs  › MyExpression  › Evaluate",
                VsCodeTheme.UiFont,
                10.5f,
                VsCodeTheme.TextDim,
                TextAlignmentOptions.Left);
            _breadcrumbText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _breadcrumbText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _breadcrumbText.rectTransform.offsetMin = new Vector2(14f, 0f);
            _breadcrumbText.rectTransform.offsetMax = new Vector2(-14f, 0f);
            _breadcrumbText.overflowMode = TextOverflowModes.Ellipsis;
        }

        private void BuildStatusBar()
        {
            _statusBar = UiFactory.CreateRect("Status Bar", _editorGroup);
            _statusBar.anchorMin = new Vector2(0f, 0f);
            _statusBar.anchorMax = new Vector2(1f, 0f);
            _statusBar.pivot = new Vector2(0.5f, 0f);
            _statusBar.offsetMin = Vector2.zero;
            _statusBar.offsetMax = new Vector2(0f, StatusBarHeight);

            Image background = _statusBar.gameObject.AddComponent<Image>();
            background.color = VsCodeTheme.StatusBarBackground;
            background.sprite = null;
            background.raycastTarget = true;

            TextMeshProUGUI file = UiFactory.CreateText(
                _statusBar,
                "Status File",
                "C# 表达式",
                VsCodeTheme.UiFont,
                10.5f,
                VsCodeTheme.TextBright,
                TextAlignmentOptions.Left);
            PlaceLeft(file.rectTransform, 12f, 0f, 110f, StatusBarHeight);

            _compileStatusIcon = UiFactory.CreateImage(_statusBar, "Compile Status Icon", VsCodeTheme.TextMuted);
            _compileStatusIcon.sprite = VsCodeIcons.Get(VsCodeIcon.Check);
            _compileStatusIcon.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            _compileStatusIcon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            _compileStatusIcon.rectTransform.pivot = new Vector2(0f, 0.5f);
            _compileStatusIcon.rectTransform.anchoredPosition = new Vector2(126f, 0f);
            _compileStatusIcon.rectTransform.sizeDelta = new Vector2(10f, 10f);
            _compileStatusIcon.gameObject.SetActive(false);

            _compileStatusText = UiFactory.CreateText(
                _statusBar,
                "Compile Status",
                "未编译",
                VsCodeTheme.UiFont,
                10.5f,
                VsCodeTheme.TextBright,
                TextAlignmentOptions.Left);
            PlaceLeft(_compileStatusText.rectTransform, 141f, 0f, 220f, StatusBarHeight);

            _lineColumnText = UiFactory.CreateText(
                _statusBar,
                "Line Column",
                "行 1, 列 1",
                VsCodeTheme.UiFont,
                10.5f,
                VsCodeTheme.TextBright,
                TextAlignmentOptions.Right);
            PlaceRight(_lineColumnText.rectTransform, 100f, 0f, 110f, StatusBarHeight);

            _problemBadge = UiFactory.CreateImage(_statusBar, "Problem Badge", VsCodeTheme.Error);
            _problemBadge.rectTransform.anchorMin = new Vector2(1f, 0.5f);
            _problemBadge.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            _problemBadge.rectTransform.pivot = new Vector2(1f, 0.5f);
            _problemBadge.rectTransform.anchoredPosition = new Vector2(-10f, 0f);
            _problemBadge.rectTransform.sizeDelta = new Vector2(82f, 18f);
            _problemBadge.raycastTarget = true;

            Button badgeButton = _problemBadge.gameObject.AddComponent<Button>();
            badgeButton.targetGraphic = _problemBadge;
            badgeButton.transition = Selectable.Transition.None;
            badgeButton.navigation = new Navigation { mode = Navigation.Mode.None };
            badgeButton.onClick.AddListener(ShowProblemsFromBadge);

            _problemBadgeText = UiFactory.CreateText(
                _problemBadge.rectTransform,
                "Problem Badge Text",
                "1 个错误",
                VsCodeTheme.UiFont,
                9.5f,
                VsCodeTheme.TextBright,
                TextAlignmentOptions.Center);
            _problemBadgeText.rectTransform.anchorMin = Vector2.zero;
            _problemBadgeText.rectTransform.anchorMax = Vector2.one;
            _problemBadgeText.rectTransform.offsetMin = Vector2.zero;
            _problemBadgeText.rectTransform.offsetMax = Vector2.zero;

            _problemBadge.gameObject.SetActive(false);
        }

        private void BuildProblemsPanel()
        {
            _problemsPanel = UiFactory.CreateRect("Problems", _editorGroup);
            _problemsPanel.anchorMin = new Vector2(0f, 0f);
            _problemsPanel.anchorMax = new Vector2(1f, 0f);
            _problemsPanel.pivot = new Vector2(0.5f, 0f);
            _problemsPanel.offsetMin = new Vector2(0f, StatusBarHeight);
            _problemsPanel.offsetMax = new Vector2(0f, StatusBarHeight + ProblemsHeight);

            Image background = _problemsPanel.gameObject.AddComponent<Image>();
            background.color = VsCodeTheme.EditorBackground;
            background.sprite = null;
            background.raycastTarget = true;
            _problemsPanel.gameObject.AddComponent<RectMask2D>();

            Image topBorder = UiFactory.CreateImage(_problemsPanel, "Problems Border", VsCodeTheme.StrongBorder);
            topBorder.rectTransform.anchorMin = new Vector2(0f, 1f);
            topBorder.rectTransform.anchorMax = new Vector2(1f, 1f);
            topBorder.rectTransform.pivot = new Vector2(0.5f, 1f);
            topBorder.rectTransform.anchoredPosition = Vector2.zero;
            topBorder.rectTransform.sizeDelta = new Vector2(0f, 1f);

            _problemsTitle = UiFactory.CreateText(
                _problemsPanel,
                "Problems Title",
                "问题",
                VsCodeTheme.UiFont,
                10.5f,
                VsCodeTheme.TextBright,
                TextAlignmentOptions.Left);
            SetTopLeft(_problemsTitle.rectTransform, 14f, 0f, 140f, 26f);

            Button close = UiFactory.CreateButton(
                _problemsPanel,
                "Problems Close",
                "×",
                VsCodeTheme.UiFont,
                14f,
                Transparent,
                VsCodeTheme.HoverBackground,
                VsCodeTheme.TextPrimary,
                HideProblems);
            RectTransform closeRect = close.GetComponent<RectTransform>();
            closeRect.anchorMin = new Vector2(1f, 1f);
            closeRect.anchorMax = new Vector2(1f, 1f);
            closeRect.pivot = new Vector2(1f, 1f);
            closeRect.anchoredPosition = new Vector2(-8f, -2f);
            closeRect.sizeDelta = new Vector2(22f, 22f);

            _problemsBody = UiFactory.CreateText(
                _problemsPanel,
                "Problems Body",
                string.Empty,
                VsCodeTheme.CodeFont,
                10.5f,
                VsCodeTheme.Error,
                TextAlignmentOptions.TopLeft);
            _problemsBody.rectTransform.anchorMin = new Vector2(0f, 0f);
            _problemsBody.rectTransform.anchorMax = new Vector2(1f, 1f);
            _problemsBody.rectTransform.offsetMin = new Vector2(14f, 10f);
            _problemsBody.rectTransform.offsetMax = new Vector2(-14f, -28f);
            _problemsBody.enableWordWrapping = true;

            _problemsPanel.gameObject.SetActive(false);
        }

        private void BuildCodeHost()
        {
            _codeHost = UiFactory.CreateRect("Code Host", _editorGroup);
            _codeHost.anchorMin = Vector2.zero;
            _codeHost.anchorMax = Vector2.one;
            _codeHost.offsetMin = new Vector2(0f, StatusBarHeight);
            _codeHost.offsetMax = new Vector2(0f, -TabBarHeight - BreadcrumbHeight);

            RectTransform editorRect = UiFactory.CreateRect("Editor", _codeHost);
            editorRect.anchorMin = Vector2.zero;
            editorRect.anchorMax = Vector2.one;
            editorRect.offsetMin = Vector2.zero;
            editorRect.offsetMax = Vector2.zero;

            _editor = editorRect.gameObject.AddComponent<CodeEditorControl>();
            _editor.Initialize(VsCodeTheme.CodeFont, GetEditorFontSize());
            _editor.TextChanged += OnEditorTextChanged;
            _editor.KeyHandler = HandleEditorKey;
        }

        private void BuildSuggestionPanel()
        {
            _suggestionPanel = UiFactory.CreateRect("Suggestions", _codeHost);
            _suggestionPanel.anchorMin = new Vector2(0f, 0f);
            _suggestionPanel.anchorMax = new Vector2(0f, 0f);
            _suggestionPanel.pivot = new Vector2(0f, 0f);
            _suggestionPanel.anchoredPosition = new Vector2(CodeEditorControl.GutterWidth + 8f, 8f);
            _suggestionPanel.sizeDelta = new Vector2(380f, 120f);

            Image background = _suggestionPanel.gameObject.AddComponent<Image>();
            background.color = VsCodeTheme.SidebarBackground;
            background.sprite = null;
            background.raycastTarget = true;

            Outline outline = _suggestionPanel.gameObject.AddComponent<Outline>();
            outline.effectColor = VsCodeTheme.StrongBorder;
            outline.effectDistance = new Vector2(1f, 1f);

            _suggestionsTitle = UiFactory.CreateText(
                _suggestionPanel,
                "Suggestions Title",
                "SUGGESTIONS",
                VsCodeTheme.UiFont,
                8.5f,
                VsCodeTheme.TextMuted,
                TextAlignmentOptions.Left);
            SetTopLeft(_suggestionsTitle.rectTransform, 10f, 2f, 160f, 20f);

            TextMeshProUGUI hint = UiFactory.CreateText(
                _suggestionPanel,
                "Suggestions Hint",
                "Tab to insert",
                VsCodeTheme.UiFont,
                8.5f,
                VsCodeTheme.TextMuted,
                TextAlignmentOptions.Right);
            hint.rectTransform.anchorMin = new Vector2(1f, 1f);
            hint.rectTransform.anchorMax = new Vector2(1f, 1f);
            hint.rectTransform.pivot = new Vector2(1f, 1f);
            hint.rectTransform.anchoredPosition = new Vector2(-10f, -2f);
            hint.rectTransform.sizeDelta = new Vector2(120f, 20f);

            _suggestionPanel.gameObject.SetActive(false);
        }

        private void OnEditorTextChanged(string code)
        {
            MarkDirty();
            if (!string.IsNullOrEmpty(_lastCompiledCode) && _lastCompiledCode != code)
            {
                UpdateCompileStatus("已修改", VsCodeTheme.StatusWarning);
            }
        }

        private void OnFieldChanged(bool updateFileName)
        {
            if (_suppressFieldEvents)
            {
                return;
            }

            MarkDirty();
            if (updateFileName)
            {
                UpdateFileLabels();
            }
            else
            {
                UpdateFileLabels();
            }
        }

        private void MarkDirty()
        {
            _dirty = true;
            UpdateDirtyVisual();
        }

        private void UpdateDirtyVisual()
        {
            if (_tabDirty != null)
            {
                _tabDirty.gameObject.SetActive(_dirty);
            }
        }

        private void UpdateFileLabels()
        {
            string className = GetIdentifierText(_classInput, "MyExpression");
            string methodName = GetIdentifierText(_methodInput, "Evaluate");
            string fileName = SanitizeFileName(className) + ".cs";

            if (_tabTitle != null)
            {
                _tabTitle.text = fileName;
            }

            if (_fileLabel != null)
            {
                _fileLabel.text = fileName;
            }

            if (_breadcrumbText != null)
            {
                _breadcrumbText.text = "C# 表达式  › " + fileName + "  › " + className + "  › " + methodName;
            }

            if (_outlineClassText != null)
            {
                _outlineClassText.text = className;
            }

            if (_outlineMethodText != null)
            {
                _outlineMethodText.text = methodName;
            }
        }

        private static string GetIdentifierText(TMP_InputField input, string fallback)
        {
            if (input == null || string.IsNullOrEmpty(input.text) || !Identifier.IsMatch(input.text.Trim()))
            {
                return fallback;
            }

            return input.text.Trim();
        }

        private static string SanitizeFileName(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return "MyExpression";
            }

            StringBuilder builder = new StringBuilder(value.Length);
            foreach (char c in value)
            {
                if (char.IsLetterOrDigit(c) || c == '_')
                {
                    builder.Append(c);
                }
            }

            return builder.Length == 0 ? "MyExpression" : builder.ToString();
        }

        private void UpdateCompileStatus(string text, Color color)
        {
            if (_compileStatusText != null)
            {
                _compileStatusText.text = text;
                _compileStatusText.color = color;
            }

            if (_compileStatusIcon != null)
            {
                bool show = !string.IsNullOrEmpty(text) && text != "未编译" && text != "已修改";
                _compileStatusIcon.gameObject.SetActive(show);
                _compileStatusIcon.color = color;
            }
        }

        private void OnSearchChanged(string value)
        {
            RebuildSearchResults(value);
        }

        private void RebuildSearchResults(string query)
        {
            foreach (GameObject row in _searchResultRows)
            {
                if (row != null)
                {
                    row.SetActive(false);
                    Destroy(row);
                }
            }

            _searchResultRows.Clear();

            RectTransform content = FindChild<RectTransform>(_sidebarViews["SEARCH"].transform, "Search Results");
            if (content == null)
            {
                return;
            }

            if (string.IsNullOrEmpty(query) || query.Length < 2)
            {
                if (_searchSummary != null)
                {
                    _searchSummary.text = "Type at least two characters";
                }

                return;
            }

            string code = _editor == null ? string.Empty : _editor.Text;
            string[] lines = code.Split('\n');
            int count = 0;
            int startIndex = 0;

            for (int line = 0; line < lines.Length && count < 40; line++)
            {
                int match = lines[line].IndexOf(query, StringComparison.OrdinalIgnoreCase);
                if (match >= 0)
                {
                    int lineStart = startIndex;
                    string text = lines[line].TrimStart();
                    if (text.Length > 52)
                    {
                        text = text.Substring(0, 49) + "...";
                    }

                    CreateSearchResultRow(content, line + 1, text, lineStart + match);
                    count++;
                }

                startIndex += lines[line].Length + 1;
            }

            if (_searchSummary != null)
            {
                _searchSummary.text = count == 0
                    ? "No results"
                    : count + (count == 1 ? " result" : " results");
            }
        }

        private void CreateSearchResultRow(RectTransform content, int lineNumber, string text, int caretIndex)
        {
            RectTransform row = UiFactory.CreateRect("Result " + lineNumber, content);
            LayoutElement layout = row.gameObject.AddComponent<LayoutElement>();
            layout.preferredHeight = 22f;
            layout.minHeight = 22f;

            Image background = row.gameObject.AddComponent<Image>();
            background.color = Transparent;
            background.sprite = null;
            background.raycastTarget = true;

            Button button = row.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() =>
            {
                if (_editor != null)
                {
                    _editor.MoveCaretTo(caretIndex);
                }
            });

            HoverTint hover = row.gameObject.AddComponent<HoverTint>();
            hover.Target = background;
            hover.NormalColor = Transparent;
            hover.HoverColor = VsCodeTheme.HoverBackground;

            TextMeshProUGUI lineText = UiFactory.CreateText(
                row,
                "Line",
                lineNumber.ToString(),
                VsCodeTheme.CodeFont,
                9.5f,
                VsCodeTheme.TextMuted,
                TextAlignmentOptions.Right);
            lineText.rectTransform.anchorMin = new Vector2(0f, 0f);
            lineText.rectTransform.anchorMax = new Vector2(0f, 1f);
            lineText.rectTransform.pivot = new Vector2(0f, 0.5f);
            lineText.rectTransform.anchoredPosition = Vector2.zero;
            lineText.rectTransform.sizeDelta = new Vector2(30f, 0f);

            TextMeshProUGUI label = UiFactory.CreateText(
                row,
                "Result Text",
                text,
                VsCodeTheme.CodeFont,
                9.5f,
                VsCodeTheme.TextPrimary,
                TextAlignmentOptions.Left);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(36f, 0f);
            label.rectTransform.offsetMax = new Vector2(-4f, 0f);
            label.overflowMode = TextOverflowModes.Ellipsis;

            _searchResultRows.Add(row.gameObject);
        }

        private void NavigateToSymbol(string symbol)
        {
            if (_editor == null || _editor.Input == null)
            {
                return;
            }

            int index = _editor.Text.IndexOf(symbol, StringComparison.Ordinal);
            if (index >= 0)
            {
                _editor.MoveCaretTo(index);
            }
        }

        private void JumpToSymbol(string symbol)
        {
            NavigateToSymbol(symbol);
        }

        private void InsertSnippet(VzSnippet snippet)
        {
            if (_editor == null || snippet == null)
            {
                return;
            }

            HideSuggestions();
            _editor.InsertAtCaret(snippet.Insert);
            _editor.Focus();
        }

        private static VzSnippet FindSnippet(string trigger)
        {
            foreach (VzSnippet snippet in VzApiSnippets.All)
            {
                if (string.Equals(snippet.Trigger, trigger, StringComparison.Ordinal))
                {
                    return snippet;
                }
            }

            return new VzSnippet(trigger, trigger);
        }

        private void SetSidebarView(string view)
        {
            if (string.IsNullOrEmpty(view))
            {
                return;
            }

            foreach (KeyValuePair<string, GameObject> entry in _sidebarViews)
            {
                entry.Value.SetActive(entry.Key == view);
            }

            if (view != "SEARCH" && _searchResultRows.Count > 0)
            {
                // keep results cached; nothing to do
            }

            if (view == "SEARCH" && _searchInput != null)
            {
                _searchInput.ActivateInputField();
            }
        }

        private void Update()
        {
            if (!_initialized)
            {
                return;
            }

            // Tab moves the UI selection to the next control when navigation is enabled,
            // which removed focus (and the caret) from the code editor. Keep navigation
            // disabled for as long as the dialog is open.
            if (_panel != null && EventSystem.current != null &&
                EventSystem.current.sendNavigationEvents)
            {
                EventSystem.current.sendNavigationEvents = false;
            }

            if (_focusCountdown > 0)
            {
                _focusCountdown--;
                if (_focusCountdown == 0 && _editor != null)
                {
                    _editor.Focus();
                }
            }
        }

        private void LateUpdate()
        {
            if (!_initialized)
            {
                return;
            }

            int line;
            int column;
            if (_editor != null)
            {
                _editor.GetLineColumn(out line, out column);
                if (_lineColumnText != null)
                {
                    string status = "行 " + line + ", 列 " + column;
                    if (_lineColumnText.text != status)
                    {
                        _lineColumnText.text = status;
                    }
                }
            }
        }

        private bool PointerOverSuggestionPanel()
        {
            if (_suggestionPanel == null)
            {
                return false;
            }

            return RectTransformUtility.RectangleContainsScreenPoint(
                _suggestionPanel,
                Input.mousePosition,
                _uiCamera);
        }

        private bool HandleEditorKey(Event current)
        {
            if (!_initialized || _editor == null || _panel == null)
            {
                return false;
            }

            if (current.keyCode == KeyCode.Tab)
            {
                // Let TMP_InputField insert its tab character; HandleInputChanged expands
                // every tab to four spaces and moves the caret with it. Inserting the four
                // spaces here as well produced eight spaces per press.
                if (EventSystem.current != null)
                {
                    // Tab is also the UI navigation key; keep it from moving the selection
                    // away from the code editor (which hid the caret until the next click).
                    EventSystem.current.sendNavigationEvents = false;
                }

                _focusCountdown = 1;
                return false;
            }

            if ((current.control || current.command) && !current.alt &&
                current.keyCode == KeyCode.V)
            {
                // Insert the clipboard with a single edit. TMP would otherwise fall back to
                // its character-by-character paste, which freezes on large snippets.
                string clipboard = null;
                try
                {
                    clipboard = GUIUtility.systemCopyBuffer;
                }
                catch (Exception)
                {
                }

                if (_editor.PasteText(clipboard))
                {
                    return true;
                }
            }

            if (current.character != '\0' &&
                !current.control &&
                !current.command &&
                !current.alt &&
                HandleAutoPair(current.character))
            {
                return true;
            }

            return false;
        }

        private bool HandleAutoPair(char typed)
        {
            if (_editor == null || _editor.Input == null)
            {
                return false;
            }

            char close;
            if (TryGetPair(typed, out close))
            {
                string text = _editor.Text;
                int caret = _editor.CaretPosition;
                int anchor = _editor.Input.selectionAnchorPosition;
                int focus = _editor.Input.selectionFocusPosition;
                int start = Mathf.Min(anchor, focus);
                int end = Mathf.Max(anchor, focus);

                if (start != end)
                {
                    string selected = text.Substring(start, end - start);
                    _editor.ReplaceRange(start, end, typed + selected + close, true);
                    return true;
                }

                if (caret < text.Length && text[caret] == close)
                {
                    _editor.MoveCaretTo(caret + 1);
                    return true;
                }

                _editor.InsertAtCaret(new string(new[] { typed, close }));
                _editor.MoveCaretTo(caret + 1);
                return true;
            }

            if (IsClosingCharacter(typed))
            {
                string text = _editor.Text;
                int caret = _editor.CaretPosition;
                if (caret < text.Length && text[caret] == typed)
                {
                    _editor.MoveCaretTo(caret + 1);
                    return true;
                }
            }

            return false;
        }

        private static bool TryGetPair(char typed, out char close)
        {
            switch (typed)
            {
                case '(':
                    close = ')';
                    return true;
                case '[':
                    close = ']';
                    return true;
                case '{':
                    close = '}';
                    return true;
                case '"':
                    close = '"';
                    return true;
                case '\'':
                    close = '\'';
                    return true;
                default:
                    close = '\0';
                    return false;
            }
        }

        private static bool IsClosingCharacter(char typed)
        {
            return typed == ')' || typed == ']' || typed == '}';
        }

        private bool HasSuggestions
        {
            get
            {
                return _suggestions.Count > 0 && _suggestionPanel != null &&
                       _suggestionPanel.gameObject.activeSelf;
            }
        }

        private void UpdateSuggestions(bool force)
        {
            if (_editor == null || _editor.Input == null || _suggestionPanel == null)
            {
                return;
            }

            if (!_editor.IsFocused || string.IsNullOrEmpty(_editor.Text))
            {
                if (!force)
                {
                    HideSuggestions();
                    return;
                }
            }

            int start;
            string token = _editor.GetCurrentToken(out start);
            if (!force && token.Length < 2)
            {
                HideSuggestions();
                return;
            }

            if (!force && (_editor.Input.selectionAnchorPosition != _editor.Input.selectionFocusPosition))
            {
                HideSuggestions();
                return;
            }

            List<VzSnippet> found;
            if (force && token.Length < 2)
            {
                found = new List<VzSnippet>();
                for (int i = 0; i < VzApiSnippets.All.Length && found.Count < 6; i++)
                {
                    found.Add(VzApiSnippets.All[i]);
                }
            }
            else
            {
                found = VzApiSnippets.Find(token, 6);
            }

            if (found.Count == 0)
            {
                HideSuggestions();
                return;
            }

            bool same = found.Count == _suggestions.Count && token == _lastSuggestionToken;
            if (same)
            {
                for (int i = 0; i < found.Count && same; i++)
                {
                    same = found[i] == _suggestions[i];
                }
            }

            _suggestionStart = start;
            _suggestionEnd = _editor.CaretPosition;
            _lastSuggestionToken = token;

            if (!same)
            {
                _suggestions.Clear();
                _suggestions.AddRange(found);
                _suggestionIndex = 0;
                RebuildSuggestionRows();
            }

            _suggestionPanel.gameObject.SetActive(true);
            RectTransform rect = _suggestionPanel;
            rect.sizeDelta = new Vector2(380f, 28f + _suggestions.Count * 20f + 4f);

            if (_suggestionsTitle != null)
            {
                _suggestionsTitle.text = force && token.Length < 2
                    ? "SUGGESTIONS"
                    : "SUGGESTIONS - " + token;
            }
        }

        private void RebuildSuggestionRows()
        {
            foreach (GameObject row in _suggestionRows)
            {
                if (row != null)
                {
                    row.SetActive(false);
                    Destroy(row);
                }
            }

            _suggestionRows.Clear();

            for (int i = 0; i < _suggestions.Count; i++)
            {
                int index = i;
                VzSnippet snippet = _suggestions[i];
                RectTransform row = TopLeft(_suggestionPanel, "Suggestion " + i, 0f, 26f + i * 20f, 380f, 20f);

                Image background = row.gameObject.AddComponent<Image>();
                background.color = i == _suggestionIndex ? VsCodeTheme.SuggestionSelected : Transparent;
                background.sprite = null;
                background.raycastTarget = true;

                Button button = row.gameObject.AddComponent<Button>();
                button.targetGraphic = background;
                button.transition = Selectable.Transition.None;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                VzSnippet captured = snippet;
                button.onClick.AddListener(() =>
                {
                    AcceptSuggestion(captured);
                });

                TextMeshProUGUI label = UiFactory.CreateText(
                    row,
                    "Suggestion Label",
                    snippet.Trigger,
                    VsCodeTheme.CodeFont,
                    10f,
                    i == _suggestionIndex ? VsCodeTheme.TextBright : VsCodeTheme.TextPrimary,
                    TextAlignmentOptions.Left);
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.offsetMin = new Vector2(10f, 0f);
                label.rectTransform.offsetMax = new Vector2(-4f, 0f);

                _suggestionRows.Add(row.gameObject);
            }
        }

        private void AcceptSuggestion(VzSnippet snippet)
        {
            if (_editor == null || snippet == null)
            {
                return;
            }

            int start = _suggestionStart;
            int end = _suggestionEnd;
            HideSuggestions();
            _editor.ReplaceRange(start, end, snippet.Insert, true);
            HideSuggestions();
            _editor.Focus();
        }

        private void HideSuggestions()
        {
            if (_suggestionPanel != null)
            {
                _suggestionPanel.gameObject.SetActive(false);
            }

            _suggestions.Clear();
            _lastSuggestionToken = null;
        }

        private void Compile()
        {
            HideSuggestions();

            string className = NormalizeIdentifier(_classInput == null ? null : _classInput.text, null);
            string rawMethod = _methodInput == null ? string.Empty : _methodInput.text.Trim();
            bool library = string.IsNullOrEmpty(rawMethod);
            string methodName = library ? string.Empty : NormalizeIdentifier(rawMethod, null);
            if (className == null)
            {
                ShowCompileFailure("类名必须是合法的 C# 标识符。");
                return;
            }

            if (!library && methodName == null)
            {
                ShowCompileFailure("方法名必须是合法的 C# 标识符。");
                return;
            }

            string code = _editor == null ? string.Empty : _editor.Text;
            if (string.IsNullOrEmpty(code))
            {
                ShowCompileFailure("代码为空。");
                return;
            }

            string error;
            try
            {
                error = _program != null
                    ? CSharpExpressionCompiler.CheckProgram(_program, code, className, methodName)
                    : CSharpExpressionCompiler.Check(code, className, methodName);
            }
            catch (Exception ex)
            {
                error = "编译器异常：" + ex.Message;
            }

            if (string.IsNullOrEmpty(error))
            {
                _lastCompiledCode = code;
                _lastCompileError = null;
                UpdateCompileStatus("编译成功", VsCodeTheme.StatusSuccess);
                HideProblems();
                return;
            }

            ShowCompileFailure(error);
            _lastCompiledCode = code;
        }

        private void ShowCompileFailure(string error)
        {
            _lastCompileError = error;
            UpdateCompileStatus("编译失败", VsCodeTheme.StatusError);
            ShowProblems(error);
        }

        private void ShowProblems(string error)
        {
            if (_problemsPanel == null || _problemsBody == null)
            {
                return;
            }

            string[] lines = (error ?? "未知编译错误。").Split('\n');
            List<string> errors = new List<string>();
            int count = 0;
            foreach (string line in lines)
            {
                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                errors.Add(line.Trim());
                if (line.IndexOf("error CS", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    count++;
                }
            }

            if (errors.Count == 0)
            {
                errors.Add("未知编译错误。");
            }

            if (count == 0)
            {
                count = 1;
            }

            if (_problemsTitle != null)
            {
                _problemsTitle.text = "问题  " + count;
            }

            _problemsBody.text = string.Join("\n", errors.ToArray(), 0, Mathf.Min(errors.Count, 6));
            _problemsPanel.gameObject.SetActive(true);

            if (_problemBadge != null)
            {
                _problemBadge.gameObject.SetActive(true);
                _problemBadgeText.text = count + " 个错误";
            }

            if (_codeHost != null)
            {
                _codeHost.offsetMin = new Vector2(0f, StatusBarHeight + ProblemsHeight);
            }
        }

        private void HideProblems()
        {
            if (_problemsPanel != null)
            {
                _problemsPanel.gameObject.SetActive(false);
            }

            if (_problemBadge != null)
            {
                _problemBadge.gameObject.SetActive(false);
            }

            if (_codeHost != null)
            {
                _codeHost.offsetMin = new Vector2(0f, StatusBarHeight);
            }
        }

        private void ShowProblemsFromBadge()
        {
            if (!string.IsNullOrEmpty(_lastCompileError))
            {
                ShowProblems(_lastCompileError);
            }
        }

        private void Save()
        {
            HideSuggestions();

            string className = NormalizeIdentifier(_classInput == null ? null : _classInput.text, null);
            string rawMethod = _methodInput == null ? string.Empty : _methodInput.text.Trim();
            bool library = string.IsNullOrEmpty(rawMethod);
            string methodName = library ? string.Empty : NormalizeIdentifier(rawMethod, null);
            if (className == null)
            {
                ShowProblems("类名必须是合法的 C# 标识符。");
                return;
            }

            if (!library && methodName == null)
            {
                ShowProblems("方法名必须是合法的 C# 标识符。");
                return;
            }

            string code = _editor == null ? string.Empty : _editor.Text;
            if (string.IsNullOrEmpty(code))
            {
                ShowProblems("代码为空。");
                return;
            }

            if (!Regex.IsMatch(code, @"\bclass\s+" + Regex.Escape(className) + @"\b"))
            {
                ShowProblems("代码必须定义类 " + className + "。");
                return;
            }

            if (!library && !Regex.IsMatch(code, @"\b" + Regex.Escape(methodName) + @"\s*\("))
            {
                ShowProblems("代码必须定义方法 " + methodName + "。");
                return;
            }

            string name = _nameInput == null ? string.Empty : _nameInput.text;
            if (string.IsNullOrEmpty(name))
            {
                name = VizzyBlockRegistration.CSharpExpressionDefaultName;
            }

            Action<string, string, string, string> callback = _onApply;
            _onApply = null;
            _dirty = false;
            UpdateDirtyVisual();

            if (callback != null)
            {
                callback(name, className, methodName, code);
            }

            Close();
        }

        private static string NormalizeIdentifier(string value, string fallback)
        {
            if (string.IsNullOrEmpty(value) || !Identifier.IsMatch(value.Trim()))
            {
                return fallback;
            }

            return value.Trim();
        }

        private static float GetEditorFontSize()
        {
            try
            {
                ModSettings settings = ModSettings.Instance;
                if (settings != null && settings.EditorFontSize != null)
                {
                    return Mathf.Clamp(settings.EditorFontSize.Value, 12f, 32f);
                }
            }
            catch (Exception)
            {
                // The settings category may not be initialized yet while the mod loads.
            }

            return DefaultCodeFontSize;
        }

        internal static string BuildDefaultCode(string className, string methodName)
        {
            return
                "using System;\n" +
                "using System.Collections.Generic;\n" +
                "using Assets.Scripts.Vizzy;\n" +
                "using ModApi.Craft.Program;\n" +
                "using UnityEngine;\n" +
                "\n" +
                "public sealed class " + className + "\n" +
                "{\n" +
                "    public double " + methodName + "(IThreadContext ctx)\n" +
                "    {\n" +
                "        // VZ 变量（优先本地，找不到再用全局）：\n" +
                "        //   Vz.Get(ctx, \"name\") / Vz.Set(ctx, \"name\", value)\n" +
                "        // 全局：Vz.GetGlobal(ctx, \"name\") / Vz.SetGlobal(...)\n" +
                "        // 调用另一个 C# 表达式：Vz.Call(ctx, \"name\")\n" +
                "        return 0.0;\n" +
                "    }\n" +
                "}\n";
        }

        private void Close()
        {
            HideSuggestions();
            RestoreNavigation();
            if (_panel == null)
            {
                Destroy(gameObject);
                return;
            }

            _panel.Hide(false, delegate
            {
                if (this != null)
                {
                    gameObject.SetActive(false);
                    Destroy(gameObject);
                }
            });
        }

        private void OnDestroy()
        {
            RestoreNavigation();
        }

        private void SuppressNavigation()
        {
            if (_navigationCaptured || EventSystem.current == null)
            {
                return;
            }

            _navigationWasEnabled = EventSystem.current.sendNavigationEvents;
            EventSystem.current.sendNavigationEvents = false;
            _navigationCaptured = true;
        }

        private void RestoreNavigation()
        {
            if (!_navigationCaptured)
            {
                return;
            }

            _navigationCaptured = false;
            if (EventSystem.current != null)
            {
                EventSystem.current.sendNavigationEvents = _navigationWasEnabled;
            }
        }

        private static RectTransform TopLeft(Transform parent, string name, float x, float y, float width, float height)
        {
            RectTransform rect = UiFactory.CreateRect(name, parent);
            SetTopLeft(rect, x, y, width, height);
            return rect;
        }

        private static void SetTopLeft(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void PlaceLeft(RectTransform rect, float x, float centerOffset, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(x, centerOffset);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void PlaceRight(RectTransform rect, float right, float centerOffset, float width, float height)
        {
            rect.anchorMin = new Vector2(1f, 0.5f);
            rect.anchorMax = new Vector2(1f, 0.5f);
            rect.pivot = new Vector2(1f, 0.5f);
            rect.anchoredPosition = new Vector2(-right, centerOffset);
            rect.sizeDelta = new Vector2(width, height);
        }

        private RectTransform CreateDivider(RectTransform parent, float y)
        {
            Image divider = UiFactory.CreateImage(parent, "Divider", VsCodeTheme.PanelBorder);
            RectTransform rect = divider.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -y);
            rect.sizeDelta = new Vector2(0f, 1f);
            return rect;
        }

        private static Image CreateCSharpBadge(Transform parent, float x, float y, float size)
        {
            Image badge = UiFactory.CreateImage(parent, "C# Badge", VsCodeTheme.Accent);
            RectTransform rect = badge.rectTransform;
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(x, 0f);
            rect.sizeDelta = new Vector2(size, size);

            TextMeshProUGUI text = UiFactory.CreateText(
                rect,
                "Badge Text",
                "C#",
                VsCodeTheme.UiFont,
                7f,
                VsCodeTheme.TextBright,
                TextAlignmentOptions.Center);
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = Vector2.zero;
            text.rectTransform.offsetMax = Vector2.zero;
            text.fontStyle = FontStyles.Bold;
            return badge;
        }

        private void CreateScrollArea(RectTransform parent, float top, float bottom, out RectTransform content)
        {
            RectTransform viewport = UiFactory.CreateRect("Viewport", parent);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(0f, bottom);
            viewport.offsetMax = new Vector2(0f, -top);
            viewport.gameObject.AddComponent<RectMask2D>();

            Image background = viewport.gameObject.AddComponent<Image>();
            background.color = Transparent;
            background.sprite = null;
            background.raycastTarget = true;

            ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;

            content = UiFactory.CreateRect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0f, 0f);

            VerticalLayoutGroup layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            layout.spacing = 0f;
            layout.padding = new RectOffset(0, 0, 4, 4);

            ContentSizeFitter fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.content = content;
        }

        private static T FindChild<T>(Transform parent, string name) where T : Component
        {
            Transform child = parent.Find(name);
            return child == null ? null : child.GetComponent<T>();
        }

        private sealed class ActivityItem
        {
            public RectTransform Root;
            public Image Background;
            public Image Icon;
            public Image Indicator;
            public string View;
            public Action Action;
        }

        private sealed class ExplorerSection
        {
            public RectTransform Root;
            public RectTransform Header;
            public RectTransform Content;
            public Image Chevron;
            public string Title;
            public float ContentHeight;
            public bool Expanded;
        }
    }
}

