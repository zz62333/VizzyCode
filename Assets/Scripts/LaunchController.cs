using System;
using System.Collections.Generic;
using ModApi.Craft;
using ModApi.Craft.Parts;
using ModApi.Craft.Parts.Modifiers.Propulsion;
using ModApi.Flight;
using ModApi.GameLoop;
using ModApi.GameLoop.Interfaces;
using ModApi.Ui;
using ModApi.Ui.Inspector;
using UnityEngine;
using Api = ModApi.Common.Game;

namespace Assets.Scripts.Vizzy.Launch
{
    // One instance per flight. Closing the inspector must not turn off guidance.
    public sealed partial class LaunchController : MonoBehaviour, IFlightFixedUpdate
    {
        private static IUserInterface installed;
        private IFlightScene scene;
        private ICraftNode owner;
        private ICommandPod pod;
        private OrbitPilot pilot;
        private double altitudeKm, inclination, turnMeters = 400;
        private bool south, autoStage = true, registered, stagePending;
        private string status = L.T("手动 / C#", "Manual / C#");
        private int stageNumber;
        private double stageAge, dryTime, noThrustTime, conflictTime, lastPower, elapsed;
        private bool writing;
        private readonly List<PartData> nextMotors = new List<PartData>();
        private bool Running => pilot != null;
        public bool StartMethodCalled { get; set; }
        private readonly string[] Labels =  { L.T("垂直上升", "Vertical ascent"), L.T("转弯上升", "Gravity turn"), L.T("滑行", "Coast"), L.T("远点圆化", "Circularize"), L.T("关机复核", "Verify orbit"), L.T("入轨完成", "In orbit"), L.T("已停止", "Stopped") };

        internal static void Install()
        {
            var ui = Api.Instance.UserInterface;
            if (installed == ui) return;
            ui.AddBuildInspectorPanelAction("FlightView", _ =>
            {
                var setting = ModSettings.Instance?.OrbitPlanning;
                if (setting != null && setting.Value && !setting.PendingChange)
                    SetOrbitPlanningEnabled(true);
            });
            installed = ui;
        }

        internal static void SetOrbitPlanningEnabled(bool active)
        {
            try
            {
                var flight = Api.Instance?.FlightScene;
                if (flight == null || flight.GameObject == null) return;
                var c = flight.GameObject.GetComponent<LaunchController>();
                if (!active)
                {
                    // OnDestroy also releases guidance, cancels searches and removes the sidebar button.
                    if (c != null) Destroy(c);
                    return;
                }
                if (c == null) c = flight.GameObject.AddComponent<LaunchController>();
                if (!c.registered)
                {
                    c.scene = flight;
                    c.Defaults();
                    flight.GameLoop.Register(c);
                    c.registered = true;
                }
                c.retry = 0;
            }
            catch (Exception ex) { Debug.LogError("[VZCode] FlightView: " + ex); }
        }

        private ICraftNode Craft => scene?.CraftNode;
        private double Latitude => Craft == null ? 0 :
            Math.Asin(Math.Max(-1, Math.Min(1, Craft.Position.normalized.y))) / OrbitPilot.Deg;
        private double Minimum => Math.Ceiling(Math.Abs(Latitude) * 100) / 100;
        private double Atmosphere
        {
            get
            {
                var p = Craft?.Parent?.PlanetData;
                return p?.AtmosphereData != null && p.AtmosphereData.HasPhysicsAtmosphere ?
                    p.AtmosphereData.Height + p.SeaLevel : 0;
            }
        }

        private void Defaults()
        {
            altitudeKm = Math.Max(100, Math.Ceiling((Atmosphere + 20000) / 10000) * 10);
            inclination = Minimum;
        }

        private string Apses()
        {
            var node = Craft;
            if (node?.Orbit == null || node.Parent == null || node.InContactWithPlanet) return "—  /  —";
            double radius = node.Parent.PlanetData.Radius;
            return Km(node.Orbit.ApoapsisDistance - radius) + " / " + Km(node.Orbit.PeriapsisDistance - radius);
        }

        private static string Km(double h) => OrbitPilot.Finite(h) && h >= 0 ? (h / 1000).ToString("0.00") : "—";
        private void ReadOnlyWhileRunning(ItemModel m)
        {
            m.UpdateAction = item => item.Enabled = !Running;
        }

        private GroupModel AddPanel(InspectorModel model)
        {
            var group = new GroupModel(L.T("VZCode · 自动发射", "VZCode · Auto launch"), "VZCode.OrbitLaunch");
            group.Add(new TextModel(L.T("飞行模式", "Flight mode"), () => Running ?
                (stagePending ? L.T("正在分级", "Staging") : Labels[(int)pilot.Phase]) : status));
            group.Add(new TextModel(L.T("远 / 近点 km", "Ap / Pe km"), Apses));
            group.Add(new TextModel(L.T("倾角", "Inclination"), () => Craft?.Orbit == null || Craft.InContactWithPlanet ?
                L.T("直达 ", "Direct from ") + Minimum.ToString("0.##") + L.T("° 起", "°") : (Craft.Orbit.Inclination / OrbitPilot.Deg).ToString("0.00") + "°"));
            var height = group.Add(new NumericInputModel(L.T("圆轨高度 km", "Orbit altitude km"), () => altitudeKm,
                x => { if (!Running) altitudeKm = x; }, 1, 1000000, x => x.ToString("0.###")));
            height.Tooltip = L.T("与原版轨道面板同一基准。目标应高于大气层。", "Same reference as the orbit panel. Set above the atmosphere.");
            ReadOnlyWhileRunning(height);
            var inc = group.Add(new NumericInputModel(L.T("目标倾角 °", "Inclination °"), () => inclination,
                x => { if (!Running) inclination = x; }, 0, 180, x => x.ToString("0.##")));
            inc.Tooltip = L.T("默认取发射纬度绝对值。90° 为极轨，超过 90° 为逆行。", "Defaults to absolute latitude. 90° is polar, above 90° is retrograde.");
            ReadOnlyWhileRunning(inc);
            var turn = group.Add(new NumericInputModel(L.T("转弯起点 m", "Turn start m"), () => turnMeters,
                x => { if (!Running) turnMeters = x; }, 0, 100000, x => x.ToString("0")));
            turn.Tooltip = L.T("相对发射点高度。升速不足时保持垂直。", "Height above launch site. Stay vertical if climbing too slowly.");
            ReadOnlyWhileRunning(turn);
            ReadOnlyWhileRunning(group.Add(new ToggleModel(L.T("向南入轨", "Launch south"), () => south,
                x => { if (!Running) south = x; }, L.T("同一倾角可选向北或向南发射。", "Choose north or south for the same inclination."))));
            ReadOnlyWhileRunning(group.Add(new ToggleModel(L.T("自动分级", "Auto stage"), () => autoStage,
                x => { if (!Running) autoStage = x; }, L.T("耗尽后按装配顺序分级，并跟随可识别的上面级。请勿在动力级混排载荷。", "Stage in assembly order on depletion and follow the upper stage. Separate payload and engine staging."))));
            group.Add(new TextModel(L.T("指令", "Command"), () => pilot == null ? "—" :
                pilot.Phase == Leg.Coast ? L.T("圆化前 ", "Circularize in ") + Math.Max(0,pilot.BurnIn).ToString("0.0") + " s" :
                string.Format(L.T("俯仰 {0:0}°  油门 {1:P0}", "Pitch {0:0}°  Throttle {1:P0}"), pilot.Pitch, lastPower), null, null, () => Running));
            group.Add(new TextButtonModel(L.T("点火并入轨", "Launch to orbit"), b => Begin(), null, () => !Running)).Tooltip =
                L.T("接管当前火箭。请先停用同时控制姿态、分级或油门的脚本。", "Takes control. Disable other attitude, staging or throttle scripts first.");
            group.Add(new TextButtonModel(L.T("中止并关机", "Abort and cut throttle"), b => Stop(L.T("手动 / C#", "Manual / C#"), L.T("已中止，控制交还玩家", "Aborted. Control returned")), null, () => Running));
            model.AddGroup(group, Math.Min(1, model.Groups.Count));
            return group;
        }

        private void Message(string text)
        {
            scene?.FlightSceneUI?.ShowMessage("VZCode · " + text, false, 4f);
        }

        private void Begin()
        {
            if (Running) return;
            try
            {
                if (BusyWithNode) { Message(L.T("请先停止节点执行", "Stop node execution first")); return; }
                var n = Craft;
                var data = n?.CraftScript?.FlightData;
                var command = n?.CraftScript?.ActiveCommandPod;
                if (command == null || command.IsEva || n.IsDestroyed || !n.IsPhysicsEnabled ||
                    data == null || n.Controls == null || scene.FlightSceneUI?.NavSphere == null || n.Parent == null)
                { Message(L.T("当前载具不可控", "Craft unavailable")); return; }
                if (scene.TimeManager.Paused || scene.TimeManager.CurrentMode.WarpMode)
                { Message(L.T("请先恢复正常飞行", "Resume normal flight first")); return; }
                if (data.SurfaceVelocityMagnitude > 3 || (!data.Grounded && data.AltitudeAboveGroundLevel > 200))
                { Message(L.T("请在发射台启动", "Start from the launch pad")); return; }
                double radius = n.Parent.PlanetData.Radius;
                double start = n.Position.magnitude - radius;
                string error = OrbitPilot.Check(altitudeKm * 1000, inclination, start, turnMeters, Latitude,
                    Atmosphere, n.Parent.SphereOfInfluence - radius);
                if (error != null) { Message(error); return; }
                nextMotors.Clear();
                bool ignite = data.MaxActiveEngineThrust <= 0;
                if (ignite && !Permitted(n, command, true))
                { Message(L.T("请将发动机放在首个点火级，并检查分级", "Check staging. Engines must be in the first ignition stage")); return; }
                owner = n;
                pod = command;
                pilot = new OrbitPilot(altitudeKm * 1000, inclination, start, turnMeters, south);
                stageAge = dryTime = conflictTime = elapsed = noThrustTime = lastPower = 0;
                stageNumber = pod.CurrentStage;
                stagePending = writing = false;
                scene.FlightSceneUI.NavSphere.UnlockHeading();
                scene.FlightSceneUI.NavSphere.LockHeading(90, 90);
                if (ignite && !Activate()) return;
                Write(1);
                Message(L.T("点火 · 目标 ", "Launch · target ") + altitudeKm.ToString("0.##") + L.T(" km 圆轨", " km orbit"));
            }
            catch (Exception ex) { Fault(ex); }
        }

        // Inspect only the active pod's next commands, just as CommandPodScript does.
        // Never fire an isolated payload release, terminal separator, chute or landing gear.
        private bool Permitted(ICraftNode n, ICommandPod p, bool ignition)
        {
            nextMotors.Clear();
            bool split = false;
            for (int i = 0; i < 3 && p.CurrentStage + i <= p.NumStages; i++)
            {
                bool separator = false;
                foreach (var part in n.CraftScript.Data.Assembly.Parts)
                {
                    if (part.CommandPod != p.Part || part.Activated || part.ActivationStage != p.CurrentStage+i ||
                        !part.Config.SupportsActivation) continue;
                    switch (part.Config.StageActivationType)
                    {
                        case StageActivationType.None: break;
                        case StageActivationType.Engine:
                            // Several non-propulsive parts also use the game's Engine category.
                            if (part.PartScript?.GetModifierWithInterface<IReactionEngine>() == null ||
                                part.PartType.Id == "IonEngine1") return false;
                            nextMotors.Add(part);
                            break;
                        case StageActivationType.Detacher:
                        case StageActivationType.Fairing: separator = true; break;
                        default: return false;
                    }
                }
                split |= separator;
                if (nextMotors.Count != 0)
                {
                    if (!split || ignition) nextMotors.Clear();
                    return true;
                }
                if (ignition || !separator) return false;
            }
            return false;
        }

        // The launch command disc may be on the booster. Track actual engine part
        // references across the split. Never select a craft by proximity or by name.
        private bool FollowUpperStage()
        {
            if (nextMotors.Count == 0) return true;
            if (stageAge > 1.2) { nextMotors.Clear(); return true; }
            ICraftNode target = null;
            foreach (var motor in nextMotors)
            {
                var node = motor.PartScript?.CraftScript?.CraftNode;
                if (motor.IsDestroyed || node == null || (target != null && node != target))
                { Stop(L.T("分级停止", "Staging stopped"), L.T("上面级不明确，请手动接管", "Upper stage unclear. Take control")); return false; }
                target = node;
            }
            if (target == owner && Craft == owner) return true;
            var upper = nextMotors[0].PartScript.CommandPod;
            if (upper == null || upper.IsEva || target.IsDestroyed || !target.IsPhysicsEnabled ||
                upper.Part.PartScript?.CraftScript?.CraftNode != target)
            { Stop(L.T("分级停止", "Staging stopped"), L.T("上面级缺少可用控制舱", "No active control pod on upper stage")); return false; }
            if (Craft != owner && Craft != target && Craft?.CraftScript?.ActiveCommandPod != pod)
            { Stop(L.T("已中止", "Aborted"), L.T("载具已切换", "Craft changed")); return false; }
            if (Craft != target || target.CraftScript.ActiveCommandPod != upper)
            {
                if (Craft?.CraftScript?.ActiveCommandPod != pod ||
                    !scene.ChangePlayersActiveCommandPodImmediate(upper, target))
                { Stop(L.T("分级停止", "Staging stopped"), L.T("无法切换至上面级", "Cannot switch to upper stage")); return false; }
            }
            if (pod != upper)
            {
                pod.Controls.Throttle = 0;
                pod.Controls.TargetHeading = null;
            }
            owner = target;
            pod = upper;
            stageNumber = upper.CurrentStage;
            stageAge = dryTime = noThrustTime = 0;
            stagePending = true;
            nextMotors.Clear();
            Message(L.T("已跟随上面级", "Following upper stage"));
            return true;
        }

        private bool Activate()
        {
            int before = pod.CurrentStage;
            pod.ActivateStage();
            if (pod.CurrentStage == before) { Stop(L.T("分级受阻", "Staging blocked"), L.T("分级未获准，已停止", "Staging denied. Stopped")); return false; }
            stageNumber = pod.CurrentStage;
            stagePending = true;
            stageAge = dryTime = noThrustTime = 0;
            return true;
        }

        private void Write(double power)
        {
            if (!OrbitPilot.Finite(power)) throw new ArithmeticException("Throttle");
            lastPower = Math.Max(0, Math.Min(1, power));
            pod.Controls.Throttle = (float)lastPower;
            writing = true;
        }

        private void Update()
        {
            TickWindow();
            if (!Running) return;
            try
            {
                if (scene.TimeManager.CurrentMode.WarpMode) { Stop(L.T("已中止", "Aborted"), L.T("时间跃迁，自动发射已停止", "Time jump. Auto launch stopped")); return; }
                var inputs = Api.Instance.Inputs;
                if (inputs != null && (inputs.KillThrottle.GetButtonDownIfEnabled() ||
                    inputs.FullThrottle.GetButtonDownIfEnabled()))
                    Stop(L.T("手动 / C#", "Manual / C#"), L.T("已交还控制", "Control returned"), !inputs.FullThrottle.GetButtonDownIfEnabled());
            }
            catch (Exception ex) { Fault(ex); }
        }

        public void FlightFixedUpdate(in FlightFrameData frame)
        {
            if (!Running || frame.IsPaused || frame.IsWarping || frame.DeltaTimeWorld <= 0) return;
            try { Advance(frame.DeltaTimeWorld); }
            catch (Exception ex) { Fault(ex); }
        }

        private void Advance(double dt)
        {
            if (!FollowUpperStage()) return;
            var n = Craft;
            if (n == null || n.IsDestroyed || n.CraftScript?.ActiveCommandPod != pod ||
                !n.IsPhysicsEnabled || (n != owner && !stagePending))
            { Stop(L.T("已中止", "Aborted"), L.T("载具或控制舱已切换", "Craft or control pod changed")); return; }
            owner = n;
            var data = n.CraftScript.FlightData;
            var nav = scene.FlightSceneUI.NavSphere;
            elapsed += dt;
            stageAge += dt;
            if (stageNumber != pod.CurrentStage)
            {
                stageNumber = pod.CurrentStage;
                stageAge = dryTime = noThrustTime = 0;
                stagePending = true;
            }
            if (writing && !stagePending && Math.Abs(pod.Controls.Throttle-lastPower) > .02)
            {
                conflictTime += dt;
                if (conflictTime > .16) { Stop(L.T("手动 / C#", "Manual / C#"), L.T("检测到其他油门输入，已退出", "Other throttle input detected. Stopped"), false); return; }
            }
            else conflictTime = 0;
            if (data.CurrentMass <= 0 || n.Orbit == null || n.Parent == null || nav == null)
            { Stop(L.T("已中止", "Aborted"), L.T("载具数据不可用", "Craft data unavailable")); return; }
            double max = data.MaxActiveEngineThrust / data.CurrentMass;
            double actual = data.CurrentEngineThrust / data.CurrentMass;
            if (stagePending && max > .01 && stageAge > .35) stagePending = false;
            var orbit = n.Orbit;
            double radius = n.Parent.PlanetData.Radius;
            var s = new FlightSample
            {
                Dt = dt, Radius = radius, Mu = orbit.U, Height = n.Position.magnitude - radius,
                Apo = orbit.ApoapsisDistance - radius, Peri = orbit.PeriapsisDistance - radius,
                TimeToApo = orbit.GetTimeToApoapsis(), Latitude = Latitude,
                Inclination = orbit.Inclination / OrbitPilot.Deg,
                UpSpeed = data.VerticalSurfaceVelocity, EastSpeed = Vector3d.Dot(n.Velocity, data.East),
                NorthSpeed = Vector3d.Dot(n.Velocity, data.North), AvailableAcceleration = max,
                ActualAcceleration = actual, SpoolTime = data.WeightedThrottleResponseTime
            };
            var previous = pilot.Phase;
            pilot.Tick(s);
            if (pilot.Phase == Leg.Failed) { Stop(L.T("未达标", "Off target"), pilot.Failure); return; }
            if (pilot.Phase == Leg.Complete) { Stop(L.T("入轨完成", "In orbit"), L.T("圆化完成 · ", "Circularized · ") + Apses() + " km"); return; }
            if (previous != pilot.Phase) Message(Labels[(int)pilot.Phase]);
            if (!OrbitPilot.Finite(pilot.Pitch + pilot.Heading)) throw new ArithmeticException("Heading");
            nav.LockHeading((float)pilot.Pitch, (float)pilot.Heading);
            bool needsPower = pilot.Throttle > .001;
            dryTime = needsPower && max <= .01 && actual <= .01 ? dryTime + dt : 0;
            if (dryTime > .35 && stageAge > 1.2)
            {
                Write(0);
                if (!autoStage)
                {
                    if (dryTime > 1 && dryTime - dt <= 1) Message(L.T("请手动分级", "Stage manually"));
                    if (dryTime > 20) Stop(L.T("已中止", "Aborted"), L.T("等待手动分级超时", "Manual staging timed out"));
                    return;
                }
                if (elapsed < 3 && data.AltitudeAboveGroundLevel < 50)
                { Stop(L.T("点火失败", "Ignition failed"), L.T("未检测到可用推力", "No available thrust")); return; }
                if (!Permitted(n, pod, false)) { Stop(L.T("分级停止", "Staging stopped"), L.T("没有可用的后续动力级，请手动检查", "No powered stage left. Check staging")); return; }
                if (!Activate()) return;
                Message(L.T("自动分级 · ", "Auto stage · ") + stageNumber);
                return;
            }
            noThrustTime = pilot.Throttle > .3 && max > .01 && actual < .01 ? noThrustTime + dt : 0;
            if (noThrustTime > 5) { Stop(L.T("推力异常", "Thrust error"), L.T("未产生推力，请检查发动机", "No thrust. Check engines")); return; }
            Write(pilot.Throttle);
        }

        private void Stop(string state, string reason, bool cut = true)
        {
            if (!Running) return;
            pilot = null;
            status = state;
            try
            {
                if (cut && pod?.Controls != null) pod.Controls.Throttle = 0;
                if (owner == Craft && Craft?.CraftScript?.ActiveCommandPod == pod)
                    scene.FlightSceneUI?.NavSphere?.UnlockHeading();
                else if (pod?.Controls != null) pod.Controls.TargetHeading = null;
            }
            finally { owner = null; pod = null; nextMotors.Clear(); writing = stagePending = false; }
            if (reason != null) Message(reason);
        }

        private void Fault(Exception ex)
        {
            Debug.LogError("[VZCode] Launch: " + ex);
            Stop(L.T("已中止", "Aborted"), L.T("自动发射异常，请检查日志", "Auto launch error. Check log"));
        }

        private void OnDestroy()
        {
            try { Stop(L.T("手动 / C#", "Manual / C#"), null); }
            finally
            {
                try { CloseWindow(); }
                finally { if (registered) scene?.GameLoop?.Unregister(this); }
            }
        }
    }
}
