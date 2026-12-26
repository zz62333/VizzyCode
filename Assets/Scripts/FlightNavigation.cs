using System;
using System.Threading;
using System.Threading.Tasks;
using Assets.Scripts.Flight.MapView;
using Assets.Scripts.Flight.MapView.Automation;
using Assets.Scripts.Flight.MapView.Items;
using Assets.Scripts.Flight.MapView.Orbits.Chain.ManeuverNodes;
using Assets.Scripts.Flight.Sim;
using ModApi.Craft;
using ModApi.Flight.MapView;
using ModApi.Flight.Sim;
using UnityEngine;
using Api = ModApi.Common.Game;
using static System.Math;

namespace Assets.Scripts.Vizzy.Launch
{
    public sealed partial class LaunchController
    {
        private IOrbitNode destination, previewDestination;
        private RouteSearch routes;
        private Route choice;
        private Task<RouteSearch> task;
        private CancellationTokenSource cancellation;
        private ManeuverNodeScript preview,armedNode;
        private NodeNavigator armedNavigator;
        private ICraftNode armedCraft;
        private bool autoWarp;
        private double previewTime;
        private int previewFrame;
        private string previewLabel;
        private double plannedArrival, journeyArrival;
        private bool plannedFlyBy, journeyFlyBy, arrived;
        private IOrbitNode journeyTarget;
        private ICraftNode journeyShip;
        private double Now=>Craft?.Orbit?.Time??0;
        private MapViewScript Map=>scene?.ViewManager?.MapViewManager?.MapView as MapViewScript;
        private MapPlayerCraft Player
        {
            get
            {
                var p=Map?.PlayerCraft;
                return p!=null&&p.IsInitialized&&p.OrbitInfo?.OrbitNode==Craft?p:null;
            }
        }
        private ManeuverNodeScript Next=>Player?.ChainNodeManager?.FirstIncompleteManeuverNode;
        private bool BusyWithNode=>armedNavigator!=null||(Next!=null&&Player.NodeNavigator.AutoBurn);
        private static D3 Read(Vector3d v)=>new D3(v.x,v.y,v.z);
        private static Vector3d WriteVector(D3 v)=>new Vector3d(v.X,v.Y,v.Z);
        private static Track Snapshot(IOrbit o)=>new Track(new State(Read(o.Position),Read(o.Velocity)),o.U,o.Time);
        private static double SafeRadius(IPlanetNode n)
        {
            var p=n.PlanetData;
            return p.Radius+(p.AtmosphereData!=null&&p.AtmosphereData.HasPhysicsAtmosphere?p.AtmosphereData.Height+p.SeaLevel:0);
        }
        private bool Supported(IOrbitNode n)
        {
            if(n?.Orbit==null||n==Craft||n==origin||n.Parent==null)return false;
            if(n is ICraftNode ship)return n.Parent==origin&&!ship.IsDestroyed&&!ship.InContactWithPlanet;
            return n is IPlanetNode&&(n.Parent==origin||n.Parent==origin.Parent);
        }

        private void UseSelected()
        {
            var n=Map?.MapViewInspector?.SelectedItem?.OrbitNode;
            if(!Supported(n))n=scene.FlightSceneUI.NavSphere.Target?.OrbitNode;
            if(!Supported(n)){Message(L.T("请在地图选卫星、同行星系天体或同主星载具", "Choose a moon, a body in this system or a craft orbiting the same body"));return;}
            string name=L.T("地图目标", "Map target");
            foreach(var p in places)if(p.Value==n)name=p.Key;
            ChooseDestination(n,name);
        }

        private void ChooseDestination(IOrbitNode n,string name)
        {
            destinationName=name;
            if(n==destination)return;
            CancelSearch();destination=n;
            if(n is IPlanetNode p)arrivalKm=Max(100,Ceiling((SafeRadius(p)-p.PlanetData.Radius)/1000)+20);
        }

        private void OpenMap()
        {
            if(!scene.ViewManager.MapViewManager.IsInForeground)scene.ViewManager.ToggleMapView();
        }

        private void Focus(bool target)
        {
            if(target&&!Supported(destination)){Message(L.T("请先选择目的地", "Select a destination"));return;}
            Locate(target?destination:null);
        }

        private void Locate(IOrbitNode target)
        {
            OpenMap();
            var map=Map;
            if(map?.ItemRegistry==null){Message(L.T("地图加载中，请稍后重试", "Map loading. Try again later"));return;}
            ICameraFocusable item=Player;
            if(target!=null)
            {
                item=null;
                if(target is IPlanetNode body)item=map.ItemRegistry.GetPlanet(body);
                else foreach(var c in map.ItemRegistry.Crafts)if(c.OrbitInfo?.OrbitNode==target){item=c as ICameraFocusable;break;}
                if(item!=null&&target!=Craft?.Parent)scene.FlightSceneUI.SetCurrentTarget(target);
            }
            if(item==null){Message(L.T("地图尚未找到该目标", "Target unavailable on map"));return;}
            map.SetCameraFocus(item,CameraTransitionSpeed.Medium,true);
        }

        private void CancelSearch()
        {
            if(cancellation!=null){cancellation.Cancel();cancellation.Dispose();cancellation=null;}
            task=null;choice=null;routes=null;navStatus=L.T("等待搜索", "Waiting for search");
        }

        private void Search()
        {
            CancelSearch();
            if(Craft?.Orbit==null||Craft.InContactWithPlanet||Running||BusyWithNode||
                Craft.Orbit.PeriapsisDistance<=SafeRadius(origin))
            {Message(L.T("请先进入大气层外的稳定停泊轨道", "Enter a stable parking orbit above the atmosphere"));return;}
            if(!Supported(destination)){Message(L.T("请选择可转移的目标", "Choose a reachable target"));return;}
            var planet=destination as IPlanetNode;
            bool inter=destination.Parent!=origin;
            var ship=Snapshot(Craft.Orbit);
            var from=inter?Snapshot(origin.Orbit):ship;
            var to=Snapshot(destination.Orbit);
            double radius=planet==null?0:planet.PlanetData.Radius+arrivalKm*1000;
            if(planet!=null&&radius<=SafeRadius(planet)){Message(L.T("目标近点需高于大气层", "Target periapsis must be above the atmosphere"));return;}
            if(!OrbitPilot.Finite(radius+delayMinutes+spanHours))throw new ArgumentException(L.T("请检查转移参数", "Check transfer parameters"));
            var search=new RouteSearch(ship,from,to,Now,Max(30,delayMinutes*60),spanHours*3600,
                planet==null?0:planet.PlanetData.Mass*6.67384E-11,planet?.SphereOfInfluence??0,
                radius,inter?origin.SphereOfInfluenceExitDistance:0,SafeRadius(origin),SafeRadius(destination.Parent),flyBy);
            cancellation=new CancellationTokenSource();
            var token=cancellation.Token;
            navStatus=L.T("搜索 48 × 24 个窗口…", "Searching 48 × 24 windows…");
            task=Task.Run(()=>search.Run(token),token);
        }

        private void TickNavigation()
        {
            if(journeyTarget!=null)
            {
                if(journeyShip!=Craft||(journeyTarget is ICraftNode n&&n.IsDestroyed))EndJourney();
                else if(!arrived&&Craft.Parent==journeyTarget)
                {
                    arrived=true;
                    Message(journeyFlyBy?L.T("已进入飞掠目标引力范围", "Entered flyby SOI"):L.T("已抵达目标引力范围，可在节点执行页规划捕获", "Entered target SOI. Plan capture under Node execution"));
                }
            }
            if(armedNavigator!=null)
            {
                try{WatchBurn();}
                catch(Exception ex){Disarm(true);Debug.LogError("[VZCode] Burn: "+ex);}
            }
            if(task!=null&&task.IsCompleted)
            {
                var done=task;task=null;
                cancellation.Dispose();cancellation=null;
                if(done.IsFaulted){Debug.LogError(done.Exception);navStatus=L.T("搜索失败，请检查轨道", "Search failed. Check your orbit");return;}
                if(done.IsCanceled)return;
                routes=done.Result;
                if(routes.Count==0){navStatus=L.T("无可行解，请调整时间范围", "No route found. Adjust the time span");return;}
                navStatus=routes.Count+L.T(" 个可行窗口", " viable windows");
                SelectRoute(routes.Picks[0]);
            }
            // Check the actual UT after the game's chain and revolution counter update.
            if(preview!=null&&previewFrame>0&&Time.frameCount>=previewFrame&&Next==preview)
            {
                previewFrame=0;
                if(Abs(preview.GetTimeToNode(true,true)-previewTime)>Max(2,Craft.Orbit.Period*.001))
                {
                    Message(L.T("地图节点时间与方案不符，请移除预览并重算", "Node time differs from plan. Remove preview and recalculate"));
                    previewLabel=L.T("时间偏移", "Time offset");
                }
            }
        }

        private void SelectRoute(Route r)
        {
            if(r==null||routes==null)return;
            choice=r;OrbitChart.Paint(chart,routes,r);
        }

        private void PreviewRoute()
        {
            if(choice==null||!Supported(destination)){Message(L.T("请重新搜索", "Search again"));return;}
            double ut=choice.Start,wait=ut-Now;
            if(wait<10){Message(L.T("窗口已过或临近，请重算", "Window closing or passed. Recalculate"));return;}
            var future=Snapshot(Craft.Orbit).At(ut);
            var original=routes.Ship.At(ut);
            var arrival=ut+choice.Flight;
            if((future.R-original.R).Length>Max(100,original.R.Length*.0002)||
                (future.V-original.V).Length>1||
                (Snapshot(destination.Orbit).At(arrival).R-routes.To.At(arrival).R).Length>Max(100,1e-4*routes.TargetSoi))
            {Message(L.T("轨道已变化，请重新搜索", "Orbit changed. Search again"));return;}
            var at=new Orbit(Craft.Orbit);
            at.AdvanceTime(wait%Craft.Orbit.Period,ut);
            PutNode(at.TrueAnomaly,ut,WriteVector(choice.Burn),L.T("转移至 ", "Transfer to ")+destination.Name,destination);
        }

        private void SimpleNode(int op)
        {
            var o=Craft?.Orbit;
            if(o==null||Craft.InContactWithPlanet||Running){Message(L.T("请先进入飞行轨道", "Enter orbit first"));return;}
            bool hyper=o.Eccentricity>=1;
            if(hyper&&(op!=1||Vector3d.Dot(o.Position,o.Velocity)>=0))
            {Message(L.T("逃逸轨道仅支持在前方近点捕获", "On escape trajectories, capture at the upcoming periapsis only"));return;}
            double nu=(op==0||op==3)?o.TrueAnomalyAtApoapsis:0;
            bool ascending=false;
            if(op==4)
            {
                double ta=OrbitMath.GetTimeAtTrueAnomaly(o,o.TrueAnomalyOfAscendingNode);
                double td=OrbitMath.GetTimeAtTrueAnomaly(o,o.TrueAnomalyOfDescendingNode);
                ascending=(ta<Now+10?ta+o.Period:ta)<(td<Now+10?td+o.Period:td);
                nu=ascending?o.TrueAnomalyOfAscendingNode:o.TrueAnomalyOfDescendingNode;
            }
            var at=new Orbit(o,nu);
            double ut=at.Time,r=at.Position.magnitude;
            if(ut<Now+10&&!hyper)ut+=o.Period;
            if(r<=SafeRadius(origin)){Message(L.T("点火位置过低", "Burn altitude too low"));return;}
            var up=at.Position.normalized;
            double radial=Vector3d.Dot(at.Velocity,up);
            var horizontal=at.Velocity-up*radial;
            Vector3d desired;
            if(op==4)
            {
                var east=Vector3d.Cross(up,Vector3d.up).normalized;
                var north=Vector3d.Cross(east,up).normalized;
                double angle=newInc*OrbitPilot.Deg;
                desired=up*radial+(east*Cos(angle)+north*((ascending?1:-1)*Sin(angle)))*horizontal.magnitude;
            }
            else
            {
                double other=op<2?r:origin.PlanetData.Radius+1000*newApsis;
                if(other<=SafeRadius(origin)||other>=origin.SphereOfInfluence||
                    (op==2&&other<r)||(op==3&&other>r))
                {Message(L.T("请核对目标高度、远近点顺序和引力范围", "Check target altitude, apsides and SOI"));return;}
                desired=horizontal.normalized*Sqrt(o.U*(2/r-2/(r+other)));
            }
            var labels=new[]{L.T("远点圆化", "Circularize at Ap"),L.T("近点圆化", "Circularize at Pe"),L.T("改变远点", "Change apoapsis"),L.T("改变近点", "Change periapsis"),L.T("调整倾角", "Change inclination")};
            PutNode(nu,ut,desired-at.Velocity,labels[op],null);
        }

        private bool CanManeuver()
        {
            var v=Api.Instance.GameState.Validator;
            return !v.IsCareerMode||v.IsItemAvailable("Map.Maneuver");
        }

        private void PutNode(double nu,double ut,Vector3d dv,string label,IOrbitNode target)
        {
            if(Running||BusyWithNode){Message(L.T("请先停止现有自动控制", "Stop active guidance first"));return;}
            if(!CanManeuver()){Message(L.T("生涯模式尚未解锁机动节点", "Maneuver nodes locked in career mode"));return;}
            if(!OrbitPilot.Finite(nu+ut+dv.magnitude)||dv.magnitude<.01||ut<Now+5)
            {Message(L.T("无需点火或节点时间不足", "No burn needed or not enough time"));return;}
            OpenMap();
            var p=Player;
            if(p?.ManeuverNodeManager==null||!p.ManeuverNodeManager.ManeuverNodeCreationEnabled)
            {Message(L.T("请等待地图就绪后重试", "Wait for the map and try again"));return;}
            if(p.NodeNavigator.AutoBurn){Message(L.T("预览前请关闭原版自动点火", "Disable auto burn before preview"));return;}
            if(p.ChainNodeManager.FirstManeuverNode!=null)
            {Message(L.T("已有机动节点，请先处理或移除本次预览", "Resolve existing nodes or remove this preview first"));return;}
            var encounter=p.ChainNodeManager.FirstEncounter;
            if(encounter!=null&&encounter.GetTimeToNode(true,true)<ut)
            {Message(L.T("点火前会切换引力范围，请稍后重算", "SOI change before burn. Recalculate later"));return;}
            var o=Craft.Orbit;
            double first=OrbitMath.GetTimeAtTrueAnomaly(o,nu);
            int cycles=o.Eccentricity<1?(int)Round((ut-first)/o.Period):0;
            if(cycles<0||Abs(first+(cycles==0?0:cycles*o.Period)-ut)>2||
                (cycles>0&&o.PeriapsisDistance<=SafeRadius(origin)))
            {Message(L.T("无法在当前轨道安排该窗口", "Window unavailable on this orbit"));return;}
            var node=p.ManeuverNodeManager.AddManeuverNode(p.OrbitInfo,nu,dv,false);
            if(node==null){Message(L.T("地图未能创建节点", "Could not create map node"));return;}
            preview=node;previewDestination=target;previewTime=ut;previewFrame=Time.frameCount+8;previewLabel=label;
            if(target!=null){plannedArrival=ut+choice.Flight;plannedFlyBy=routes.FlyBy;}
            if(cycles>0)node.ReferenceOrbitPeriod=cycles;
            if(target!=null)scene.FlightSceneUI.SetCurrentTarget(target);
            Map.SetCameraFocus(p,CameraTransitionSpeed.Medium,true);
            page=Pages[3];
            Message(L.T("已创建地图节点 · ", "Map node created · ")+label+L.T(" · 尚未执行", " · pending"));
        }

        private void RemovePreview()
        {
            if(preview==null||Next!=preview||BusyWithNode||preview.ExecutionComplete)
            {Message(L.T("只可移除当前未执行的 VZ 预览", "Only the pending VZ preview can be removed"));return;}
            foreach(var link in Player.ChainNodeManager.ChainNodes)
                if(link is ManeuverNodeScript m&&m!=preview){Message(L.T("还有其他节点，请在地图中手动处理", "Handle other nodes on the map"));return;}
            var old=preview;old.Delete();preview=null;previewDestination=null;previewFrame=0;
            Message(L.T("已移除预览", "Preview removed"));
        }

        private string NodeInfo()
        {
            var n=Next;
            return n==null?L.T("暂无待执行节点", "No pending node"):Duration(n.GetTimeToNode(true,false))+"  ·  "+Speed(n.DeltaVMag);
        }

        private string ExecutionStatus()
        {
            if(armedNavigator!=null)return autoWarp?L.T("加速中", "Warping"):armedNavigator.AutoBurnInProgress?L.T("点火中", "Burning"):L.T("等待转向 / 点火", "Orienting / waiting for burn");
            if(Next==null)return L.T("手动 / C#", "Manual / C#");
            if(Player.NodeNavigator.AutoBurn)return L.T("原版自动点火已开启", "Auto burn on");
            return Next==preview?previewLabel:L.T("原版地图节点", "Map node");
        }

        private string EncounterInfo()
        {
            if(!(previewDestination is IPlanetNode body))return L.T("到达后需自行匹配速度", "Match velocity manually on arrival");
            var chain=Player?.ChainNodeManager?.ChainNodes;
            if(chain!=null)foreach(var entry in chain)
            {
                var item=entry.OrbitNode;
                if(item.Parent!=body)continue;
                double r=item.Orbit.PeriapsisDistance;
                if(r<=SafeRadius(body))return L.T("危险 · 近点过低", "Danger · low periapsis");
                return body.Name+L.T("  近点 ", "  Pe ")+Km(r-body.PlanetData.Radius)+" km";
            }
            return L.T("未确认遭遇 · 请检查轨迹", "Encounter unconfirmed · check path");
        }

        // Track an itinerary only after the stock navigator reports actual completion.
        // Never use the planned arrival impulse on the post-flight orbit.
        private void Completed(ManeuverNodeScript node)
        {
            if(!ReferenceEquals(node,armedNode)||!ReferenceEquals(node,preview)||armedCraft!=Craft)return;
            if(previewDestination==null)
            {
                if(journeyTarget!=null&&Craft.Parent==journeyTarget&&previewLabel==L.T("近点圆化", "Circularize at Pe"))EndJourney();
                return;
            }
            journeyShip=Craft;journeyTarget=previewDestination;
            journeyArrival=plannedArrival;journeyFlyBy=plannedFlyBy;arrived=false;
            preview=null;previewDestination=null;previewFrame=0;
            CancelSearch();
        }

        private void EndJourney()
        {
            journeyTarget=null;journeyShip=null;arrived=false;
        }

        private string JourneyInfo()
        {
            if(journeyTarget==null)return "—";
            if(journeyTarget is ICraftNode n)
                return Craft.Parent==n.Parent?L.T("相距 ", "Distance ")+Km((n.Position-Craft.Position).magnitude)+" km":L.T("已离开共同主星", "Left common parent");
            if(Craft.Parent!=journeyTarget)return arrived?L.T("已离开目标引力范围", "Left target SOI"):L.T("预计抵达 ", "ETA ")+Duration(journeyArrival-Now);
            var o=Craft.Orbit;
            if(o.PeriapsisDistance<=SafeRadius(Craft.Parent))return L.T("近点过低，请先修正", "Correct low periapsis first");
            if(o.Eccentricity>=1&&Vector3d.Dot(o.Position,o.Velocity)>=0)return L.T("已过近点", "Passed periapsis");
            return L.T("近点 ", "Pe ")+Km(o.PeriapsisDistance-Craft.Parent.PlanetData.Radius)+" km";
        }

        private void Arm()
        {
            if(Running||BusyWithNode||!CanManeuver()){Message(L.T("请检查自动控制状态或生涯权限", "Check guidance and career access"));return;}
            var node=Next;
            if(node==null||node.Orphaned||node.ExecutionComplete||node.DeltaVMag<.01||!node.CanStartAutoBurn||
                !ReferenceEquals(Player.ChainNodeManager.FirstNonCraftNode,node))
            {Message(L.T("请先进入节点所在轨道", "Enter the orbit containing the node"));return;}
            if(scene.TimeManager.Paused||scene.TimeManager.CurrentMode.WarpMode||!Craft.IsPhysicsEnabled||
                Craft.CraftScript?.FlightData==null||Craft.CraftScript.FlightData.MaxActiveEngineThrust<=0||
                Craft.Controls==null||Craft.Controls.Throttle>.001)
            {Message(L.T("请恢复常速，激活发动机并收油", "Return to 1×, activate engines and cut throttle"));return;}
            if(node==preview&&Abs(node.GetTimeToNode(true,true)-previewTime)>Max(2,Craft.Orbit.Period*.001))
            {Message(L.T("预览时间已偏移，请重算", "Preview time changed. Recalculate"));return;}
            node.UpdateBurnInfo();
            double eta=node.GetTimeToNode(true,false);
            if(!(eta>Max(3,node.BurnData.TimeToInitiateBurn+2))){Message(L.T("剩余时间不足，请重新规划", "Insufficient time. Replan"));return;}
            if(!node.Locked)node.LockNode();
            if(!node.Locked){Message(L.T("节点未锁定", "No node locked"));return;}
            armedNavigator=Player.NodeNavigator;armedNode=node;armedCraft=Craft;
            node.ExecutionCompleted+=Completed;
            armedNavigator.ResetAutoBurn(false);
            armedNavigator.AutoBurn=true;
            Message(L.T("已接管下一节点 · 加速需另行点击", "Next node locked. Select warp separately"));
        }

        private void Warp()
        {
            if(armedNavigator==null||armedNode==null||armedNavigator.AutoBurnInProgress||scene.TimeManager.Paused)return;
            autoWarp=!autoWarp;
            if(!autoWarp)scene.TimeManager.SetNormalSpeedMode();
        }

        private void WatchBurn()
        {
            bool same=armedCraft==Craft;
            var input=Api.Instance.Inputs;
            bool cancel=input!=null&&(input.KillThrottle.GetButtonDownIfEnabled()||input.FullThrottle.GetButtonDownIfEnabled());
            if(!same||armedNode==null||armedNode!=Next||armedNode.ExecutionComplete||!armedNode.Locked||
                !armedNavigator.AutoBurn||Player?.NodeNavigator!=armedNavigator||cancel)
            {
                Disarm(false);
                if(same)Message(L.T("节点引导结束，已交还控制", "Guidance complete. Control returned"));
                return;
            }
            if(autoWarp&&!scene.TimeManager.Paused)
            {
                if(armedNavigator.AutoBurnInProgress){scene.TimeManager.SetNormalSpeedMode();autoWarp=false;return;}
                double buffer=Max(30,Max(armedNode.BurnData.TimeToInitiateTurn,armedNode.BurnData.TimeToInitiateBurn)+15);
                if(NodeNavigator.WarpToPosition(scene.TimeManager,armedNode.GetTimeToNode(true,false),buffer,false,.65))
                    autoWarp=false;
            }
        }

        private void Disarm(bool notify)
        {
            var nav=armedNavigator;
            if(!ReferenceEquals(armedNode,null))armedNode.ExecutionCompleted-=Completed;
            bool same=armedCraft==Craft&&Craft!=null;
            armedNavigator=null;armedNode=null;armedCraft=null;
            if(autoWarp&&scene?.TimeManager!=null)scene.TimeManager.SetNormalSpeedMode();
            autoWarp=false;
            if(nav!=null)
            {
                nav.AutoBurn=false;
                nav.ResetAutoBurn(same);
                if(same)scene.FlightSceneUI?.NavSphere?.UnlockHeading();
            }
            if(notify)Message(L.T("已停止执行并交还控制", "Execution stopped. Control returned"));
        }
    }
}
