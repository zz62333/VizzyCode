using System;
using System.Collections.Generic;
using Assets.Scripts.Flight.UI;
using ModApi.Craft;
using ModApi.Flight.Sim;
using ModApi.Ui;
using ModApi.Ui.Inspector;
using UnityEngine;
using UnityEngine.UI;
using Api = ModApi.Common.Game;

namespace Assets.Scripts.Vizzy.Launch
{
    public sealed partial class LaunchController
    {
        private readonly string[] Pages = {L.T("发射入轨", "Launch"),L.T("轨道机动", "Maneuvers"),L.T("转移导航", "Transfers"),L.T("节点执行", "Node execution")};
        private readonly string[] Modes = {L.T("省燃料", "Economy"),L.T("均衡", "Balanced"),L.T("早到", "Earliest")};
        private readonly Dictionary<string,IOrbitNode> places=new Dictionary<string,IOrbitNode>();
        private string page=L.T("发射入轨", "Launch"), destinationName, navStatus=L.T("选目标后搜索", "Select a target to search");
        private float retry, nextError;
        private IInspectorPanel window;
        private ICraftNode windowShip;
        private IPlanetNode origin;
        private Image launcher;
        private Texture2D icon,chart;
        private bool reopen;
        private double newApsis=200,newInc,arrivalKm=100,delayMinutes=3,spanHours;
        private bool flyBy;

        private void AttachButton()
        {
            var root=scene?.FlightSceneUI?.Transform;
            if(!root)return;
            var ctl=root.GetComponentInChildren<NavPanelController>(true);
            if(!ctl)ctl=UnityEngine.Object.FindObjectOfType<NavPanelController>(true);
            var existing=ctl?((IXmlLayoutController)ctl).XmlLayout?.GetElementById("nav-sphere-translation")?.RectTransform:null;
            if(!existing)
            {
                foreach(var t in root.GetComponentsInChildren<RectTransform>(true))
                    if(t.name=="NavPanel.ToggleTranslationMode"){existing=t;break;}
            }
            if(!existing)return;
            AppendButton(existing);
        }

        private void AppendButton(RectTransform existing)
        {
            if(!icon)icon=OrbitChart.Symbol();
            var o=new GameObject("VZCode.FlightComputer",typeof(RectTransform),typeof(CanvasRenderer),
                typeof(Image),typeof(Button),typeof(LayoutElement));
            o.layer=existing.gameObject.layer;
            var rt=(RectTransform)o.transform;
            rt.SetParent(existing.parent,false);
            rt.SetAsLastSibling();
            float size=existing.rect.width>=28&&existing.rect.width<=64?existing.rect.width:40;
            rt.sizeDelta=new Vector2(size,size);
            var le=o.GetComponent<LayoutElement>();
            le.preferredWidth=le.minWidth=le.preferredHeight=le.minHeight=size;
            launcher=o.GetComponent<Image>();
            var original=existing.GetComponent<Image>();
            if(original){launcher.sprite=original.sprite;launcher.type=original.type;}
            var b=o.GetComponent<Button>();
            b.targetGraphic=launcher;
            var colors=b.colors;
            colors.highlightedColor=new Color(1.32f,1.38f,1.45f,1);
            colors.pressedColor=new Color(.62f,.9f,1,1);
            b.colors=colors;
            b.onClick.AddListener(()=>Guard(TogglePanel));
            OrbitChart.Fill(rt,"VZ • Orbit",icon,3).raycastTarget=false;
            PaintButton();
            LayoutRebuilder.MarkLayoutForRebuild((RectTransform)existing.parent);
            Debug.Log("[VZCode] Flight computer added after NavPanel controls.");
        }

        private void PaintButton()
        {
            if(launcher)launcher.color=window!=null&&window.Visible
                ?new Color(.03f,.45f,.58f,1):new Color(.15f,.235f,.31f,.93f);
        }

        private void TickWindow()
        {
            if(!registered)return;
            try
            {
                if(!launcher&&Time.unscaledTime>=retry)
                {
                    retry=Time.unscaledTime+1;
                    AttachButton();
                }
                if(window!=null&&(windowShip!=Craft||origin!=Craft?.Parent))
                {
                    reopen=window.Visible;
                    var old=window;window=null;old.Close();
                    destination=null;preview=null;previewDestination=null;
                    CancelSearch();
                    navStatus=L.T("已切换轨道环境", "Orbit changed");
                }
                if(reopen&&Craft?.Parent!=null){reopen=false;TogglePanel();}
                TickNavigation();
                // The native panel updates visibility for rows and headers, not their groups.
                if(window!=null&&window.Visible)RefreshPages(window.Model);
            }
            catch(Exception ex)
            {
                if(Time.unscaledTime>=nextError)
                {
                    nextError=Time.unscaledTime+10;
                    Debug.LogError("[VZCode] Flight window: "+ex);
                }
            }
        }

        private static void RefreshPages(InspectorModel model)
        {
            foreach(var g in model.Groups)g.UpdateVisbility();
        }

        private void CloseWindow()
        {
            CancelSearch();
            if(armedNavigator!=null)Disarm(false);
            if(launcher)Destroy(launcher.gameObject);
            if(icon)Destroy(icon);
            if(chart)Destroy(chart);
            window?.Close();window=null;
        }

        private void Guard(Action action)
        {
            try{action();}
            catch(ArgumentException e){Message(e.Message);}
            catch(Exception e)
            {
                Debug.LogError("[VZCode] Flight command: "+e);
                Message(L.T("操作未完成，请检查地图与载具状态", "Check the map and craft status"));
            }
        }

        private void TogglePanel()
        {
            if(window!=null){window.Visible=!window.Visible;PaintButton();return;}
            if(Craft?.Parent==null){Message(L.T("等待载具加载", "Waiting for craft"));return;}
            windowShip=Craft;origin=Craft.Parent;
            if(!chart)chart=OrbitChart.CreateTexture();
            var model=BuildWindowModel();
            window=Api.Instance.UserInterface.CreateInspectorPanel(model,new InspectorPanelCreationInfo
            {
                CanClose=true,CanPin=false,PanelMaxHeight=.8f,PanelWidth=358,Resizable=true,
                StartPosition=InspectorPanelCreationInfo.InspectorStartPosition.UpperRight,
                StartOffset=new Vector2(-125,-82)
            });
            window.CloseButtonClicked+=p=>{p.Visible=false;PaintButton();};
            window.Closed+=p=>{if(window==p)window=null;PaintButton();};
            window.Visible=true;PaintButton();
        }

        private InspectorModel BuildWindowModel()
        {
            var model=new InspectorModel("VZCode.Navigation",L.T("VZCode  ·  飞行计算机", "VZCode  ·  Flight computer")){SizeOptionListsToContent=true};
            model.Add(new DropdownModel(L.T("功能", "Page"),()=>page,s=>page=s,Pages));
            model.Add(new TextModel(L.T("当前载具", "Craft"),()=>Craft?.Name??"—"));
            model.Add(new TextModel(L.T("飞行引导", "Guidance"),()=>Running?Labels[(int)pilot.Phase]:"—",null,null,()=>Running&&page!=Pages[0]));
            model.Add(new TextButtonModel(L.T("中止发射并关机", "Abort launch and cut throttle"),b=>Stop(L.T("手动 / C#", "Manual / C#"),L.T("已交还控制", "Control returned")),null,
                ()=>Running&&page!=Pages[0]){Style=ButtonModel.ButtonStyle.Warning});
            model.Add(new TextButtonModel(L.T("停止节点执行", "Stop executing node"),b=>Guard(()=>Disarm(true)),null,
                ()=>armedNavigator!=null){Style=ButtonModel.ButtonStyle.Warning});
            AddPanel(model).DetermineVisibility=()=>page==Pages[0];
            OrbitPage(model);
            NavigationPage(model);
            ExecutePage(model);
            RefreshPages(model);
            return model;
        }

        private TextButtonModel Press(GroupModel g,string title,Action command,Func<bool> show=null,bool primary=false)
        {
            return g.Add(new TextButtonModel(title,b=>Guard(command),null,show)
            {Style=primary?ButtonModel.ButtonStyle.Primary:ButtonModel.ButtonStyle.Default});
        }
        private void OrbitPage(InspectorModel model)
        {
            var g=model.AddGroup(new GroupModel(L.T("轨道机动 · 地图预览", "Maneuver preview")){DetermineVisibility=()=>page==Pages[1]});
            g.Add(new TextModel(L.T("远 / 近点 km", "Ap / Pe km"),Apses));
            g.Add(new TextModel(L.T("当前倾角", "Inclination"),()=>Craft?.Orbit==null?"—":(Craft.Orbit.Inclination/OrbitPilot.Deg).ToString("0.00")+"°"));
            Press(g,L.T("在远点圆化", "Circularize at apoapsis"),()=>SimpleNode(0));
            Press(g,L.T("在近点圆化 / 捕获", "Circularize / capture at periapsis"),()=>SimpleNode(1));
            g.Add(new NumericInputModel(L.T("目标高度 km", "Altitude km"),()=>newApsis,v=>newApsis=v,1,100000000,v=>v.ToString("0.###")));
            Press(g,L.T("近点点火 · 改远点", "Burn at Pe to change Ap"),()=>SimpleNode(2));
            Press(g,L.T("远点点火 · 改近点", "Burn at Ap to change Pe"),()=>SimpleNode(3));
            g.Add(new NumericInputModel(L.T("目标倾角 °", "Inclination °"),()=>newInc,v=>newInc=v,0,180,v=>v.ToString("0.##")));
            Press(g,L.T("在下一交点调整倾角", "Change inclination at next node"),()=>SimpleNode(4));
        }

        private void AddPlace(IOrbitNode n)
        {
            if(n==null||n==Craft||n==origin||n.Orbit==null||places.ContainsValue(n))return;
            string name=n.Name;int i=1;
            while(places.ContainsKey(name))name=n.Name+" ("+(++i)+")";
            places.Add(name,n);
        }
        private void NavigationPage(InspectorModel model)
        {
            places.Clear();
            if(origin!=null)foreach(var n in origin.ChildPlanets)AddPlace(n);
            if(origin?.Parent!=null)foreach(var n in origin.Parent.ChildPlanets)AddPlace(n);
            string custom=L.T("地图目标", "Map target");
            if(destination==null)foreach(var p in places){destination=p.Value;break;}
            destinationName=custom;
            foreach(var p in places)if(p.Value==destination)destinationName=p.Key;
            var names=new List<string>(places.Keys){custom};
            var g=model.AddGroup(new GroupModel(L.T("转移导航", "Transfers")){DetermineVisibility=()=>page==Pages[2]});
            g.Add(new DropdownModel(L.T("目的地", "Destination"),()=>destinationName,s=>{
                if(places.TryGetValue(s,out var dest))ChooseDestination(dest,s);
                else Guard(UseSelected);
            },names));
            Press(g,L.T("读取地图选中项 / 导航目标", "Use map selection or nav target"),UseSelected);
            g.Add(new TextModel(L.T("航线", "Route"),()=>(origin?.Name??"—")+" → "+(destination?.Name??L.T("待选", "None"))));
            Press(g,L.T("在地图定位目标", "Focus target on map"),()=>Focus(true));
            g.Add(new NumericInputModel(L.T("到达近点 km", "Arrival Pe km"),()=>arrivalKm,v=>{if(v!=arrivalKm){arrivalKm=v;CancelSearch();}},
                1,100000000,v=>v.ToString("0.##")){DetermineVisibility=()=>destination is IPlanetNode,
                Tooltip=L.T("从天体半径算起。高于大气层，且位于目标引力范围内。", "Altitude above the body radius. Stay above the atmosphere and inside the SOI.")});
            g.Add(new ToggleModel(L.T("只飞掠", "Flyby only"),()=>flyBy,v=>{if(v!=flyBy){flyBy=v;CancelSearch();}},
                L.T("飞掠只比较出发消耗。关闭时同时估算到达圆化或速度匹配的消耗。", "Compare only departure cost for flybys. Otherwise include capture or velocity matching.")));
            g.Add(new NumericInputModel(L.T("最早出发 min", "Depart after (min)"),()=>delayMinutes,v=>{if(v!=delayMinutes){delayMinutes=v;CancelSearch();}},
                .5,1e8,v=>v.ToString("0.##")));
            g.Add(new NumericInputModel(L.T("搜索跨度 h", "Span (h)"),()=>spanHours,v=>{if(v!=spanHours){spanHours=v;CancelSearch();}},
                0,1e7,v=>v==0?L.T("自动", "Auto"):v.ToString("0.##")){Tooltip=L.T("从最早出发算起。填 0 自动估算会合周期。", "Measured from earliest departure. Enter 0 to estimate the synodic period.")});
            Press(g,L.T("搜索转移窗口", "Find transfer windows"),Search,()=>task==null,true);
            Press(g,L.T("取消搜索", "Cancel search"),CancelSearch,()=>task!=null);
            g.Add(new TextModel(L.T("规划", "Plan"),()=>navStatus));

            var result=model.AddGroup(new GroupModel(L.T("路线比较 · 预计 Δv / 到达用时", "Routes · Δv / arrival time"))
                {DetermineVisibility=()=>page==Pages[2]&&choice!=null});
            for(int k=0;k<3;k++)
            {
                int i=k;
                var b=Press(result,Modes[i],()=>SelectRoute(routes.Picks[i]));
                b.UpdateAction=m=>{
                    var r=routes?.Picks[i];
                    if(r!=null)b.Label=(choice==r?"●  ":"")+Modes[i]+"    "+Speed(r.Cost)+"    "+Duration(r.Start+r.Flight-Now);
                };
            }
            var canvas=result.Add(new SpacerModel(OrbitChart.GridHeight,false){PreferredHeight=OrbitChart.GridHeight});
            canvas.ElementCreated+=e=>OrbitChart.AddGrid(e.GameObject.transform,chart,
                (x,y)=>Guard(()=>{
                    var r=routes?.Cells[y*RouteSearch.W+x];
                    if(r!=null)SelectRoute(r);else Message(L.T("此格没有可行航线", "No viable route here"));
                }));
            result.Add(new TextModel(L.T("点图选路线", "Pick on chart"),()=>L.T("青色省燃料 · 橙色高消耗", "Cyan low · orange high")));
            result.Add(new TextModel(L.T("→ 出发", "→ Departure"),()=>routes==null?"—":Duration(routes.First-Now)+" – "+Duration(routes.First+routes.Span-Now)));
            result.Add(new TextModel(L.T("↑ 航程", "↑ Duration"),()=>routes==null?"—":Duration(routes.Short)+" – "+Duration(routes.Long)));
            result.Add(new TextModel(L.T("等待 / 航程", "Wait / trip"),()=>choice==null?"—":Duration(choice.Start-Now)+" / "+Duration(choice.Flight)));
            result.Add(new TextModel(L.T("出发 / 到达", "Depart / arrive"),()=>choice==null?"—":Speed(choice.Burn.Length)+" / "+(flyBy?L.T("飞掠", "Flyby"):Speed(choice.ArrivalDv))));
            Press(result,L.T("在地图预览出发节点", "Preview departure node"),PreviewRoute,null,true);
        }

        private void ExecutePage(InspectorModel model)
        {
            var g=model.AddGroup(new GroupModel(L.T("下一机动节点", "Next maneuver node"))
                {DetermineVisibility=()=>page==Pages[3]||(page!=Pages[0]&&(Next!=null||journeyTarget!=null))});
            g.Add(new TextModel(L.T("目的地", "Destination"),()=>journeyTarget?.Name??"—",null,null,()=>journeyTarget!=null));
            g.Add(new TextModel(L.T("航程", "Trip"),JourneyInfo,null,null,()=>journeyTarget!=null));
            Press(g,L.T("定位航程目标", "Focus destination"),()=>Locate(journeyTarget),()=>journeyTarget!=null);
            Press(g,L.T("按当前轨道预览近点捕获", "Preview capture on current orbit"),()=>SimpleNode(1),
                ()=>journeyTarget!=null&&journeyTarget==Craft?.Parent&&!journeyFlyBy&&Next==null);
            Press(g,L.T("结束航程提示", "End trip hints"),EndJourney,()=>journeyTarget!=null);
            g.Add(new TextModel(L.T("节点", "Node"),NodeInfo));
            g.Add(new TextModel(L.T("状态", "Status"),ExecutionStatus));
            g.Add(new TextModel(L.T("地图复核", "Map review"),EncounterInfo,null,null,()=>preview!=null&&previewDestination!=null&&Next==preview));
            Press(g,L.T("地图定位载具", "Focus craft on map"),()=>Focus(false));
            Press(g,L.T("移除本次预览", "Remove preview"),RemovePreview,()=>preview!=null&&armedNavigator==null);
            Press(g,L.T("执行下一节点", "Execute next node"),Arm,()=>armedNavigator==null&&Next!=null,true)
                .Tooltip=L.T("锁定第一个待执行节点，调用原版自动点火。不会自动跳时或执行后续节点。", "Use the built-in auto burn for the first pending node. Time warp and later nodes are manual.");
            Press(g,L.T("加速到节点前", "Warp to before node"),Warp,()=>armedNavigator!=null&&!autoWarp&&!armedNavigator.AutoBurnInProgress);
            Press(g,L.T("退出加速 · 保留执行", "End warp and keep guidance"),Warp,()=>armedNavigator!=null&&autoWarp);
        }

        private static string Speed(double dv)=>dv.ToString("0.#")+" m/s";
        private static string Duration(double t)
        {
            if(!OrbitPilot.Finite(t))return "—";
            if(t<0)return L.T("已过", "Elapsed ");
            if(t<60)return t.ToString("0")+"s";
            if(t<3600)return (int)(t/60)+"m "+(int)(t%60)+"s";
            if(t<86400)return (int)(t/3600)+"h "+(int)(t/60%60)+"m";
            return (int)(t/86400)+"d "+(int)(t/3600%24)+"h";
        }
    }
}
