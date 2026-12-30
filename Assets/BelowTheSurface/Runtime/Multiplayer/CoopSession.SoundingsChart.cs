using System;
using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        // A personal course never issues helm commands or changes the crew's objectives.
        SoundingSheet soundingSheet;
        readonly IslandCourse islandTrack=new();
        Vector3 SailingMark(int id)=>id==TrackedSounding && !PersonalBearing && islandTrack.Found ?
            islandTrack.Next:SoundingPosition(id);
        internal bool SoundingsChartOpen { get; private set; }
        internal bool ChartDepthReady => soundingSheet?.Ready == true;
        internal int SelectedSounding { get; private set; }
        internal int TrackedSounding { get; private set; } = -1;
        float nextCourseReadout;
        string courseReadout;
        float courseTurn;

        Vector3 SoundingPosition(int id) => Soundings.Position(id,local.Profile.Boat.FirstDiveSite);
        bool PersonalBearing=>!local.Motor.HelmBoat && (local.Motor.IsSwimming || local.Motor.VisitingDeck);
        Vector3 SoundingOrigin=>PersonalBearing ? local.Body.position : local.Profile.Boat.transform.position;
        static string SoundingLabel(int id)=>id is 0 or 4 ? Soundings.Landmark(id):Soundings.Name(id);
        bool CanReadSoundings => !server && !Race && !leaving && !panel && !piloting && !ledgerOpen &&
            stage==null && local!=null && local.Motor && local.Motor.enabled && !local.Health.IsDead &&
            !local.Motor.InGuardianAttack && !local.Motor.Carried && !local.Inventory.IsOpen &&
            local.Profile && local.Profile.Boat && local.Profile.Catalog &&
            OceanRenderer.Active && OceanRenderer.Active.HasFloor;
        string ChartShortcut => !Race && !local.Motor.HelmInput && !local.Motor.MenuOpen && !local.Inventory.IsOpen
            ? Gamepad.current==null ? "    ·    F2   Dive chart" : "    ·    F2 / R3   Dive chart" : "";

        internal bool OpenSoundingsChart()
        {
            if(SoundingsChartOpen)return true;
            if(!CanReadSoundings || local.Motor.HelmInput || local.Motor.MenuOpen ||
               local.Inventory.MenuOpen || !local.Interaction.enabled)return false;
            soundingSheet ??= new SoundingSheet(this);
            SoundingsChartOpen=true;
            pendingJump=false;
            local.Inventory.MenuOpen=true;
            local.Motor.SetMenuOpen(true);
            local.Interaction.enabled=false;
            soundingSheet.Show(true);
            SelectSounding(TrackedSounding>=0 ? TrackedSounding : SelectedSounding);
            return true;
        }

        internal void SelectSounding(int id)
        {
            if((uint)id>=Soundings.Count)return;
            SelectedSounding=id;
            if(SoundingsChartOpen)soundingSheet.Select();
        }

        internal void TrackSounding(int id)
        {
            if(id< -1 || id>=Soundings.Count || Race)return;
            TrackedSounding=id;
            if(id>=0 && OceanRenderer.Active is {HasFloor:true} water)
                islandTrack.Plot(water.FloorSeed,SoundingOrigin,SoundingPosition(id));
            nextCourseReadout=0;
            if(SoundingsChartOpen)soundingSheet.Select();
        }

        internal void CloseSoundingsChart()
        {
            if(!SoundingsChartOpen)return;
            SoundingsChartOpen=false;
            soundingSheet.Show(false);
            if(panel || ledgerOpen || piloting || stage!=null || local==null)return;
            if(local.Inventory)local.Inventory.MenuOpen=false;
            if(local.Motor)local.Motor.SetMenuOpen(false);
            if(local.Interaction)local.Interaction.enabled=true;
        }

        internal void RefreshSoundingsChart()
        {
            if(!SoundingsChartOpen)return;
            if(!CanReadSoundings || local.Motor.HelmInput){ CloseSoundingsChart(); return; }
            soundingSheet.Refresh(OceanRenderer.Active);
        }

        bool SoundingKeys(Keyboard keys,bool escape)
        {
            var pad=Gamepad.current;
            bool toggle=keys?.f2Key.wasPressedThisFrame==true || pad?.rightStickButton.wasPressedThisFrame==true;
            if(!SoundingsChartOpen)
            {
                if(!toggle || escape || !Application.isFocused || !CanReadSoundings)return false;
                if(local.Motor.HelmBoat){ ToggleHelmChart(); return true; }
                return OpenSoundingsChart();
            }
            RefreshSoundingsChart();
            if(!SoundingsChartOpen || !Application.isFocused)return true;
            if(toggle || escape || pad?.buttonEast.wasPressedThisFrame==true)CloseSoundingsChart();
            else if(keys?.tabKey.wasPressedThisFrame==true || pad?.buttonNorth.wasPressedThisFrame==true)
                soundingSheet.ChangeScale();
            else if(keys?.enterKey.wasPressedThisFrame==true || pad?.buttonSouth.wasPressedThisFrame==true)
                soundingSheet.Follow();
            else if(keys?.backspaceKey.wasPressedThisFrame==true || pad?.buttonWest.wasPressedThisFrame==true)
                TrackSounding(-1);
            else
            {
                if(keys!=null)
                    for(int i=0;i<Soundings.LocalCount;i++)
                        if(keys[(Key)((int)Key.Digit1+i)].wasPressedThisFrame){ SelectSounding(i); return true; }
                if(keys?.rightArrowKey.wasPressedThisFrame==true || keys?.upArrowKey.wasPressedThisFrame==true ||
                   pad?.dpad.right.wasPressedThisFrame==true || pad?.dpad.up.wasPressedThisFrame==true)
                    soundingSheet.Step(1);
                else if(keys?.leftArrowKey.wasPressedThisFrame==true || keys?.downArrowKey.wasPressedThisFrame==true ||
                        pad?.dpad.left.wasPressedThisFrame==true || pad?.dpad.down.wasPressedThisFrame==true)
                    soundingSheet.Step(-1);
                float pan=pad?.rightStick.y.ReadValue() ?? 0;
                if(keys?.pageUpKey.isPressed==true)pan=1;
                if(keys?.pageDownKey.isPressed==true)pan=-1;
                if(Mathf.Abs(pan)>.18f)soundingSheet.Pan(-pan*Time.unscaledDeltaTime*370);
            }
            return true;
        }

        void DrawSoundingRoute()
        {
            if(Event.current.type!=EventType.Repaint || !CanReadSoundings || local.Motor.MenuOpen ||
               local.Inventory.MenuOpen || SoundingsChartOpen)return;
            bool helm=local.Motor.HelmBoat;
            var safe=Screen.safeArea;
            // Keep the course clear of the corner chart at the wheel. On foot leave
            // the bearing, depth gauge, pursuit strip and story objective clear.
            float x=safe.center.x, y=Screen.height-safe.yMax+
                (helm ? Mathf.Max(22,safe.height*.071f) : Mathf.Max(safe.height*.22f,safe.height*.145f+53));
            if(TrackedSounding<0)return;
            if(Time.unscaledTime>=nextCourseReadout)
            {
                nextCourseReadout=Time.unscaledTime+.1f;
                var motor=local.Motor;
                var direction=helm ? motor.HelmBoat.transform : motor.View ? motor.View : local.Body;
                var destination=SoundingPosition(TrackedSounding);
                if(!PersonalBearing)islandTrack.Advance(OceanRenderer.Active.FloorSeed,SoundingOrigin,destination);
                var delta=SailingMark(TrackedSounding)-SoundingOrigin;
                delta.y=0;
                float distance=delta.magnitude;
                courseTurn=Mathf.DeltaAngle(CurrentStudy.Heading(direction.forward),CurrentStudy.Heading(delta));
                bool leg=!PersonalBearing && islandTrack.turns.Count>0;
                courseReadout=leg ? $"{SoundingLabel(TrackedSounding)}   ·   Turn in {distance:N0} m   ·   {CurrentStudy.Compass(delta):000}°" :
                    distance<=9 ?
                    $"{Soundings.Landmark(TrackedSounding)}   ·   On site   ·   Target {Soundings.TargetDepth(TrackedSounding):N0} m" :
                    $"{SoundingLabel(TrackedSounding)}   ·   {distance:N0} m   ·   {CurrentStudy.Compass(delta):000}°";
                if(!leg && distance<=9)courseTurn=0;
            }
            float width=Mathf.Min(440,safe.width);
            var prior=GUI.color;
            GUI.color=new Color(.02f,.10f,.14f,.85f);
            GUI.DrawTexture(new Rect(x-width*.5f,y-18,width,36),Texture2D.whiteTexture);
            var matrix=GUI.matrix;
            var arrow=new Vector2(x-width*.5f+22,y);
            GUI.color=new Color(1,.78f,.36f);
            GUIUtility.RotateAroundPivot(courseTurn,arrow);
            GUI.DrawTexture(new Rect(arrow.x-1.5f,y-8,3,18),Texture2D.whiteTexture);
            GUIUtility.RotateAroundPivot(42,arrow+Vector2.down*9);
            GUI.DrawTexture(new Rect(arrow.x-1.5f,y-9,3,10),Texture2D.whiteTexture);
            GUIUtility.RotateAroundPivot(-84,arrow+Vector2.down*9);
            GUI.DrawTexture(new Rect(arrow.x-1.5f,y-9,3,10),Texture2D.whiteTexture);
            GUI.matrix=matrix;
            GUI.color=prior;
            InteractionText.Draw(new Rect(x-width*.5f+35,y-16,width-42,32),courseReadout);
        }

        static PanelSettings ChartPanel(CoopSession session,string name,out VisualElement root)
        {
            var theme=Resources.Load<PanelSettings>("LanternWatchPanel");
            var panel=theme?Instantiate(theme):ScriptableObject.CreateInstance<PanelSettings>();
            panel.themeStyleSheet=Resources.Load<ThemeStyleSheet>("LanternWatchTheme");
            panel.scaleMode=PanelScaleMode.ScaleWithScreenSize;
            panel.screenMatchMode=PanelScreenMatchMode.Expand;
            panel.referenceResolution=new Vector2Int(1280,720);
            panel.sortingOrder=98;
            var canvas=new GameObject(name);
            canvas.transform.SetParent(session.transform,false);
            canvas.SetActive(false);
            var document=canvas.AddComponent<UIDocument>();
            document.panelSettings=panel;
            canvas.SetActive(true);
            root=document.rootVisualElement;
            root.style.flexGrow=1;
            return panel;
        }

        sealed class SoundingSheet
        {
            const int W=788, H=768, View=506;
            static readonly Color Ink=new Color32(8,32,44,255), Night=new Color32(5,21,36,255),
                Teal=new Color32(18,61,74,255), Rule=new Color32(62,102,112,255),
                Paper=new Color32(255,244,217,255), Gold=new Color32(255,199,100,255),
                Aqua=new Color32(110,225,204,255), Mist=new Color32(187,217,224,255);

            readonly CoopSession owner;
            readonly PanelSettings panel;
            readonly VisualElement root, sheet, course, profile;
            readonly ScrollView viewport;
            readonly Image bed, suit;
            readonly Button track, clear, close;
            readonly Button[] stations=new Button[Soundings.Count];
            readonly Button[] pins=new Button[Soundings.LocalCount];
            readonly Label[] names=new Label[Soundings.LocalCount];
            readonly Button scale;
            readonly VisualElement atlas,places;
            readonly Image world;
            readonly Label compass;
            readonly Survey outer=new Survey(true);
            bool overview;
            readonly Label band,title,guide,equipped,readiness,target,recommended,distance,progress,number,departure,controls,sectionDepth,courseKey;
            readonly Font face;
            readonly float[] section=new float[121];
            readonly Survey survey=new Survey();
            readonly IslandCourse preview=new();
            internal bool Ready=>overview?outer.Ready:survey.Ready;
            Vector3 from;
            Vector2 point,origin;
            float peak,nextPlot;
            int index=>owner.SelectedSounding;

            static T Place<T>(VisualElement parent,T child,float x,float y,float w,float h) where T:VisualElement
            {
                var s=child.style;
                s.position=Position.Absolute;
                s.left=x;s.top=y;s.width=w;s.height=h;
                s.marginLeft=s.marginRight=s.marginTop=s.marginBottom=0;
                s.paddingLeft=s.paddingRight=s.paddingTop=s.paddingBottom=0;
                parent.Add(child);
                return child;
            }
            static VisualElement Box(VisualElement parent,float x,float y,float w,float h,Color color)
            {
                var box=Place(parent,new VisualElement{pickingMode=PickingMode.Ignore},x,y,w,h);
                box.style.backgroundColor=color;
                return box;
            }
            Label Text(VisualElement parent,float x,float y,float w,float h,int size,Color ink,string text="",
                bool display=false, TextAnchor align=TextAnchor.MiddleLeft)
            {
                var label=Place(parent,new Label(text){pickingMode=PickingMode.Ignore,enableRichText=false},x,y,w,h);
                var s=label.style;
                s.color=ink;s.fontSize=size;s.whiteSpace=WhiteSpace.Normal;s.unityTextAlign=align;
                if(display && face)s.unityFontDefinition=FontDefinition.FromFont(face);
                return label;
            }
            static void Border(IStyle s,Color c)
            {
                s.borderRightColor=s.borderLeftColor=s.borderTopColor=s.borderBottomColor=c;
            }
            static Button Action(VisualElement parent,float x,float y,float w,float h,string text,Action click,bool pin=false)
            {
                var b=Place(parent,new Button(click){text=text,focusable=false},x,y,w,h);
                var s=b.style;
                s.backgroundImage=StyleKeyword.None;
                s.backgroundColor=pin?Night:Teal;s.color=pin?Gold:Paper;
                s.borderLeftWidth=s.borderRightWidth=s.borderTopWidth=s.borderBottomWidth=pin?2:1;
                s.borderTopLeftRadius=s.borderBottomLeftRadius=s.borderTopRightRadius=s.borderBottomRightRadius=pin?19:6;
                s.fontSize=pin?19:16;s.unityFontStyleAndWeight=FontStyle.Bold;
                var edge=pin?Gold:Rule;
                Border(s,edge);
                b.RegisterCallback<PointerEnterEvent>(_=>Border(s,Paper));
                b.RegisterCallback<PointerLeaveEvent>(_=>Border(s,edge));
                return b;
            }

            static void StyleScroller(Scroller bar)
            {
                bar.style.width=14;
                bar.style.marginLeft=7;
                bar.style.backgroundColor=Ink;
                bar.lowButton.style.display=bar.highButton.style.display=DisplayStyle.None;
                var slider=bar.slider.style;
                slider.width=14;
                slider.marginLeft=slider.marginRight=slider.marginTop=slider.marginBottom=0;
                slider.borderLeftWidth=slider.borderRightWidth=slider.borderTopWidth=slider.borderBottomWidth=0;
                void Tint(string name,Color color)
                {
                    var piece=bar.Q(name);
                    if(piece==null)return;
                    var s=piece.style;
                    s.backgroundImage=StyleKeyword.None;
                    s.backgroundColor=color;
                    s.borderLeftWidth=s.borderRightWidth=s.borderTopWidth=s.borderBottomWidth=0;
                    s.borderTopLeftRadius=s.borderBottomLeftRadius=s.borderTopRightRadius=s.borderBottomRightRadius=6;
                }
                Tint("unity-tracker",Teal);
                Tint("unity-dragger",Aqua);
            }

            internal SoundingSheet(CoopSession session)
            {
                owner=session;
                panel=ChartPanel(session,"Soundings chart",out root);
                root.style.backgroundColor=Ink;
                root.style.alignItems=Align.Center;
                root.style.justifyContent=Justify.Center;
                sheet=new VisualElement {name="soundings-sheet"};
                sheet.style.width=1240;sheet.style.height=692;sheet.style.flexShrink=0;
                root.Add(sheet);
                face=Resources.Load<Font>("FredokaOne-Regular");
                Text(sheet,0,0,280,58,39,Paper,"Plot a dive",true);
                Text(sheet,258,5,740,24,15,Gold,"SOUNDINGS    /    SURFACE CHART").style.letterSpacing=2;
                controls=Text(sheet,258,30,625,25,16,Mist);
                scale=Action(sheet,902,8,178,42,"Ocean  [Tab]",ChangeScale);
                close=Action(sheet,1094,8,145,42,"",owner.CloseSoundingsChart);
                Box(sheet,0,67,1240,1,Rule);
                viewport=Place(sheet,new ScrollView(ScrollViewMode.Vertical){name="sounding-map",focusable=false},0,86,809,View);
                viewport.verticalScrollerVisibility=ScrollerVisibility.AlwaysVisible;
                viewport.horizontalScrollerVisibility=ScrollerVisibility.Hidden;
                StyleScroller(viewport.verticalScroller);
                var map=new VisualElement();
                map.style.width=W;map.style.height=H;map.style.flexShrink=0;map.style.backgroundColor=Teal;
                viewport.Add(map);
                bed=Place(map,new Image{scaleMode=ScaleMode.StretchToFill,pickingMode=PickingMode.Ignore},0,0,W,H);
                var grid=Box(map,0,0,W,H,Color.clear);
                grid.generateVisualContent+=DrawGrid;
                course=Box(map,0,0,W,H,Color.clear);
                course.generateVisualContent+=DrawCourse;
                departure=Text(map,0,0,112,24,15,Aqua,"",true,TextAnchor.MiddleCenter);
                departure.style.unityTextOutlineColor=Night;
                departure.style.unityTextOutlineWidth=2;
                for(int i=0;i<pins.Length;i++)
                {
                    int id=i;
                    pins[i]=Action(map,0,0,36,36,(i+1).ToString(),()=>owner.SelectSounding(id),true);
                    pins[i].name="sounding-"+(i+1);
                    names[i]=Text(map,0,0,204,28,17,Paper,SoundingLabel(i),true);
                    names[i].style.unityTextOutlineColor=Night;
                    names[i].style.unityTextOutlineWidth=2;
                }
                atlas=Box(sheet,0,86,809,View,Night);
                atlas.name="ocean-overview";
                world=Place(atlas,new Image{scaleMode=ScaleMode.StretchToFill,pickingMode=PickingMode.Ignore},0,0,View,View);
                places=Box(atlas,0,0,View,View,Color.clear);
                places.generateVisualContent+=DrawAtlas;
                Text(atlas,518,2,279,28,14,Aqua,"DEPTH AT THE DIVE MARK",true,TextAnchor.MiddleCenter);
                for(int i=0;i<stations.Length;i++)
                {
                    int site=i;
                    var text=$"{i+1:00}   {SoundingLabel(i)}    {Soundings.TargetDepth(i):N0} m";
                    stations[i]=Action(atlas,518,34+i*36,279,33,text,()=>owner.SelectSounding(site));
                    stations[i].style.fontSize=15;
                    if(i<8)continue;
                    var pos=WorldPoint(Soundings.Position(i));
                    var marker=Action(atlas,pos.x-16,pos.y-16,32,32,(site+1).ToString(),()=>owner.SelectSounding(site),true);
                    marker.style.fontSize=16;
                    var tag=Text(atlas,pos.x-76,pos.y-43,152,24,15,Paper,Soundings.Name(i),true,TextAnchor.MiddleCenter);
                    tag.style.unityTextOutlineColor=Night;
                    tag.style.unityTextOutlineWidth=2;
                }
                compass=Text(atlas,112,458,282,41,13,Paper,"",true,TextAnchor.MiddleCenter);
                compass.style.backgroundColor=RimColor;
                var rose=Box(sheet,12,99,56,56,Color.clear);
                rose.generateVisualContent+=DrawRose;
                Text(sheet,12,86,56,20,14,Paper,"N",true,TextAnchor.MiddleCenter);
                progress=Text(sheet,165,91,260,27,15,Paper,"",true,TextAnchor.MiddleCenter);
                courseKey=Text(sheet,0,600,168,32,16,Gold,"",true);
                Text(sheet,173,600,85,32,15,Mist,"Shallows");
                Box(sheet,248,613,384,7,Color.clear).generateVisualContent+=DrawKey;
                Text(sheet,642,600,133,32,15,Mist,"3,000 m");
                Action(sheet,0,644,123,42,"<    Previous",()=>Step(-1));
                number=Text(sheet,123,644,95,42,18,Gold,"",true,TextAnchor.MiddleCenter);
                Action(sheet,218,644,116,42,"Next    >",()=>Step(1));
                distance=Text(sheet,338,644,465,42,19,Aqua,"",true,TextAnchor.MiddleRight);

                const int side=836, span=404;
                band=Text(sheet,side,82,span,26,16,Aqua);
                title=Text(sheet,side,109,span,42,28,Paper,"",true);
                Box(sheet,side,161,span,1,Rule);
                suit=Place(sheet,new Image{scaleMode=ScaleMode.ScaleToFit},side,170,85,88);
                Text(sheet,side+96,173,133,28,14,Mist,"TARGET DEPTH");
                Text(sheet,side+235,173,169,28,14,Mist,"SUGGESTED SUIT");
                target=Text(sheet,side+96,199,143,42,24,Gold,"",true);
                recommended=Text(sheet,side+235,199,169,42,24,Gold,"",true);
                Box(sheet,side,265,span,1,Rule);
                guide=Text(sheet,side,275,span,70,18,Paper);
                Box(sheet,side,358,span,88,Teal);
                equipped=Text(sheet,side+15,362,span-30,30,17,Paper,"",true);
                readiness=Text(sheet,side+15,390,span-30,48,16,Aqua);
                Text(sheet,side,462,span,27,15,Mist,"SEAFLOOR ALONG THIS COURSE");
                profile=Box(sheet,side,498,span,94,Teal);
                profile.generateVisualContent+=DrawSection;
                sectionDepth=Text(profile,304,0,86,23,15,Gold,"",true,TextAnchor.MiddleRight);
                sectionDepth.style.unityTextOutlineColor=Night;
                sectionDepth.style.unityTextOutlineWidth=1.5f;
                Text(sheet,side,600,span,30,15,Mist,"Side view    /    Shallow depths enlarged for clarity");
                track=Action(sheet,side,644,224,42,"",Follow);
                track.style.backgroundColor=Gold;
                track.style.color=Ink;
                clear=Action(sheet,side+236,644,168,42,"",()=>owner.TrackSounding(-1));
            }

            internal void Show(bool open)
            {
                root.style.display=open?DisplayStyle.Flex:DisplayStyle.None;
                if(!open)return;
                bool pad=Gamepad.current!=null;
                var boat=owner.SoundingOrigin;
                overview=AbsRange(boat)>2100 || Mathf.Abs(boat.x)>720 || boat.z< -280;
                close.text=pad?"Close  [B]":"Close  [Esc]";
                clear.text=pad?"Clear  [X]":"Clear  [Backspace]";
            }
            internal void Dispose()
            {
                if(panel)Destroy(panel);
                survey.Dispose();
                outer.Dispose();
            }
            internal void Step(int by)=>owner.SelectSounding((index+by+Soundings.Count)%Soundings.Count);
            static float AbsRange(Vector3 p)=>Mathf.Max(Mathf.Abs(p.x),Mathf.Abs(p.z));
            internal void ChangeScale()
            {
                overview=!overview;
                if(!overview && index>=Soundings.LocalCount)owner.SelectSounding(8);
                else Select();
            }
            static Vector2 WorldPoint(Vector3 p)=>new Vector2(View/2f,View/2f)+
                new Vector2(p.x,-p.z)*(View/(2*ReturnCurrent.Start));
            static readonly Color RimColor=new Color32(5,21,36,218);
            void DrawAtlas(MeshGenerationContext ctx)
            {
                var pen=ctx.painter2D;
                var grid=new Color(.6f,.88f,.86f,.22f);
                for(int i=1;i<10;i++)
                {
                    float x=i*View*.1f;
                    Line(pen,new Vector2(x,0),new Vector2(x,View),grid);
                    Line(pen,new Vector2(0,x),new Vector2(View,x),grid);
                }
                var tip=WorldPoint(owner.SoundingPosition(index));
                var start=WorldPoint(from);
                start.x=Mathf.Clamp(start.x,6,View-6);
                start.y=Mathf.Clamp(start.y,6,View-6);
                foreach(var island in PassageAtlas.Islands)
                {
                    var c=WorldPoint(island.centre);
                    var axis=ChartArt.Radial(90+island.angle);
                    float a=island.a*View/(ReturnCurrent.Start*2),b=island.b*View/(ReturnCurrent.Start*2);
                    var across=new Vector2(-axis.y,axis.x);
                    pen.BeginPath();
                    for(int i=0;i<20;i++)
                    {
                        float t=2*Mathf.PI*i/20;
                        float r=island.Radius(t);
                        var v=c+(axis*(a*Mathf.Cos(t))+across*(b*Mathf.Sin(t)))*r;
                        if(i==0)pen.MoveTo(v);else pen.LineTo(v);
                    }
                    pen.ClosePath();
                    pen.strokeColor=new Color32(54,189,184,102);pen.lineWidth=3.2f;pen.Stroke();
                    pen.fillColor=new Color32(66,124,85,255);pen.Fill();
                    pen.strokeColor=new Color32(242,211,145,255);pen.lineWidth=1;pen.Stroke();
                }
                DrawLegs(pen,start,tip,true);
                for(int i=0;i<8;i++)
                {
                    var p=WorldPoint(owner.SoundingPosition(i));
                    Circle(pen,p,3.5f,Night,true);
                    Circle(pen,p,2,Paper,true);
                }
                Circle(pen,tip,index>=8?20:7,Night);
                Circle(pen,tip,index>=8?19:6,Gold);
                Circle(pen,start,6,Night,true);
                Circle(pen,start,4,Aqua,true);
            }
            internal void Follow()
            {
                owner.TrackSounding(index);
                owner.CloseSoundingsChart();
            }
            internal void Pan(float offset)=>Scroll(viewport.scrollOffset.y+offset);
            void Scroll(float value)=>viewport.scrollOffset=new Vector2(0,Mathf.Clamp(value,0,H-View));
            static Vector2 Plot(Vector3 p)=>new Vector2(
                Mathf.InverseLerp(-720,720,p.x)*W,Mathf.InverseLerp(2250,-280,p.z)*H);

            internal void Select()
            {
                int id=index;
                if(id>=Soundings.LocalCount)overview=true;
                bool pad=Gamepad.current!=null;
                scale.text=(overview?"Local":"Ocean")+(pad?"  [Y]":"  [Tab]");
                string other=overview?"the local map":$"all {Soundings.Count} dives";
                controls.text=pad ? $"Pick a dive with the D-pad. Press Y for {other}." :
                    $"Pick a dive with the arrows. Press Tab for {other}.";
                viewport.style.display=overview?DisplayStyle.None:DisplayStyle.Flex;
                atlas.style.display=overview?DisplayStyle.Flex:DisplayStyle.None;
                progress.text="";
                if(overview)for(int i=0;i<stations.Length;i++)
                {
                    bool chosen=i==id,tracked=owner.TrackedSounding==i;
                    stations[i].style.backgroundColor=chosen?Gold:tracked?Aqua:Teal;
                    stations[i].style.color=chosen || tracked?Night:Paper;
                }
                var player=owner.local.Profile;
                var outfit=player.Catalog.suits[Soundings.Suit(id)];
                float depth=Soundings.TargetDepth(id);
                band.text=$"{id+1:00}    /    {Soundings.Landmark(id).ToUpperInvariant()}     ·     {Soundings.Band(id)}";
                title.text=Soundings.Name(id);
                target.text=$"{depth:N0} m";
                recommended.text=outfit.displayName;
                suit.image=outfit.icon;
                guide.text=Soundings.Hint(id);
                float limit=player.DepthLimit;
                string rating=float.IsPositiveInfinity(limit) ? "Pressure balanced" : $"{limit:N0} m limit";
                equipped.text=$"Your suit   ·   {player.Suit.displayName}   ·   {rating}";
                readiness.style.color=limit>=depth ? Aqua : Gold;
                // A more air-efficient suit can be recommended even when an earlier
                // suit already has enough pressure resistance for the landing.
                if(limit<depth)
                {
                    var minimum=Array.Find(player.Catalog.suits,s=>s!=null && FishingProfile.LimitFor(s)>=depth);
                    readiness.text=minimum!=null && minimum.oxygenEfficiency<outfit.oxygenEfficiency ?
                        $"Sail on the surface. {minimum.displayName} handles this depth. {outfit.displayName} uses less air." :
                        $"Sail on the surface. Dive with {minimum?.displayName ?? outfit.displayName} or a higher tier.";
                }
                else readiness.text=outfit.oxygenEfficiency>player.Suit.oxygenEfficiency ?
                    $"Your suit handles this depth. {outfit.displayName} uses less air." :
                    "Your suit handles the target depth. Watch your air.";
                number.text=$"{id+1:00}  /  {Soundings.Count:00}";
                courseKey.text=owner.TrackedSounding==id ? "- - -    Tracking" : "- - -    Route preview";
                track.text=(owner.TrackedSounding==id ? "Resume route" : "Track course")+(Gamepad.current!=null?"  [A]":"  [Enter]");
                clear.SetEnabled(owner.TrackedSounding>=0);
                for(int i=0;i<pins.Length;i++)
                {
                    var p=Plot(owner.SoundingPosition(i));
                    var pin=pins[i].style;
                    pin.left=p.x-18; pin.top=p.y-18;
                    pin.backgroundColor=i==id ? Gold : i==owner.TrackedSounding ? Aqua : Night;
                    pin.color=i==id || i==owner.TrackedSounding ? Ink : Gold;
                    var label=names[i].style;
                    bool left=i is 2 or 3 or 6;
                    bool above=i is 7 or 8;
                    label.unityTextAlign=above?TextAnchor.MiddleCenter:left?TextAnchor.MiddleRight:TextAnchor.MiddleLeft;
                    label.left=above?p.x-102:left?p.x-229:p.x+25;
                    label.top=p.y-(above?54:i==3?24:14);
                    label.color=i==id ? Gold : Paper;
                }
                PlotCourse();
                if(overview)return;
                // On first attachment the ScrollView has not measured its content yet.
                Scroll(point.y-View*.5f);
                viewport.schedule.Execute(()=>Scroll(point.y-View*.5f));
            }

            internal void Refresh(OceanRenderer sea)
            {
                var chart=overview?outer:survey;
                if(!chart.Ready || !chart.Valid(sea))
                {
                    chart.Advance(sea);
                    progress.text=Ready?"":$"Charting depths   {chart.Percent}%";
                    if(chart.Ready)(overview?world:bed).image=chart.Map;
                }
                if(Time.unscaledTime<nextPlot)return;
                var move=owner.SoundingOrigin-from;move.y=0;
                if(move.sqrMagnitude>1)PlotCourse();
            }

            void PlotCourse()
            {
                from=owner.SoundingOrigin;
                nextPlot=Time.unscaledTime+.2f;
                var to=owner.SoundingPosition(index);
                preview.Plot(OceanRenderer.Active.FloorSeed,from,to);
                point=Plot(to);
                // Outside the sheet, intersect the course with its edge. Clamping
                // X and Z independently would send a long route to the wrong corner.
                var ray=new Vector2((from.x-to.x)*W/1440f,(to.z-from.z)*H/2530f);
                float t=1;
                if(ray.x!=0)t=Mathf.Min(t,((ray.x>0?W:0)-point.x)/ray.x);
                if(ray.y!=0)t=Mathf.Min(t,((ray.y>0?H:0)-point.y)/ray.y);
                origin=point+t*ray;
                departure.text=t<1?"Off chart":owner.PersonalBearing?"You":"Your boat";
                departure.style.left=Mathf.Clamp(origin.x-56,0,W-112);
                departure.style.top=Mathf.Min(H-25,origin.y+((point-origin).sqrMagnitude<1024?21:10));
                if(!preview.Found)courseKey.text="Leave shallows first";
                var legs=preview.turns;
                Vector3 End(int i)=>i<legs.Count?legs[i]:to;
                var start=from;start.y=to.y=0;
                float metres=Vector3.Distance(start,End(0));
                for(int i=0;i<legs.Count;i++)metres+=Vector3.Distance(legs[i],End(i+1));
                string bearing=legs.Count>0?"First leg":owner.PersonalBearing?"From you":"From boat";
                distance.text=metres<=9?"On site":
                    $"{bearing}    {CurrentStudy.Compass(End(0)-start):000}°    /    {metres:N0} m";
                peak=15;
                var sea=OceanRenderer.Active;
                int segment=0;
                float passed=0,length=Vector3.Distance(start,End(0));
                for(int i=0;i<section.Length;i++)
                {
                    float at=metres*i/(section.Length-1);
                    while(segment<legs.Count && at>passed+length)
                    {
                        passed+=length;
                        start=End(segment++);
                        length=Vector3.Distance(start,End(segment));
                    }
                    var sample=Vector3.Lerp(start,End(segment),(at-passed)/Mathf.Max(.0001f,length));
                    section[i]=Mathf.Max(0,Soundings.DepthAt(sea,sample.x,sample.z));
                    peak=Mathf.Max(peak,section[i]);
                }
                sectionDepth.text=$"{section[section.Length-1]:N0} m";
                // Place the depth above the whole final slope, including a steep drop.
                float top=94;
                for(int i=section.Length*3/4;i<section.Length;i++)top=Mathf.Min(top,Sample(i).y);
                sectionDepth.style.top=Mathf.Max(0,top-24);
                profile.MarkDirtyRepaint();
                course.MarkDirtyRepaint();
                places.MarkDirtyRepaint();
                float remaining=ReturnCurrent.Start-AbsRange(from);
                compass.text=!preview.Found?"Move out of the shallows to plot a course":remaining>0?$"Return current in {remaining:N0} m\nFollow the gold course.":
                    "Return current   ·   Turn back toward open water";
            }

            static void Line(Painter2D pen,Vector2 a,Vector2 b,Color color,float width=1)=>ChartArt.Line(pen,a,b,color,width);
            static void Circle(Painter2D pen,Vector2 c,float r,Color color,bool fill=false)=>ChartArt.Circle(pen,c,r,color,fill?0:1.5f);
            static void DrawGrid(MeshGenerationContext ctx)
            {
                var pen=ctx.painter2D;
                var ink=new Color(.8f,.92f,1,.16f);
                for(int x=6;x<W;x+=97)Line(pen,new Vector2(x,0),new Vector2(x,H),ink);
                for(int y=10;y<H;y+=88)Line(pen,new Vector2(0,y),new Vector2(W,y),ink);
            }
            static void DrawKey(MeshGenerationContext ctx)
            {
                for(int i=0;i<96;i++)
                {
                    float x=i*4+2;
                    Line(ctx.painter2D,new Vector2(x,0),new Vector2(x,7),Survey.Water(i/95f),5);
                }
            }
            static void DrawRose(MeshGenerationContext ctx)
            {
                var centre=new Vector2(28,28);
                Circle(ctx.painter2D,centre,26,Ink,true);
                ChartArt.Rose(ctx.painter2D,centre,27);
            }
            void DrawLegs(Painter2D pen,Vector2 start,Vector2 end,bool ocean)
            {
                if(!preview.Found)return;
                for(int i=0;i<=preview.turns.Count;i++)
                {
                    bool finish=i==preview.turns.Count;
                    var next=finish?end:ocean?WorldPoint(preview.turns[i]):Plot(preview.turns[i]);
                    var dir=(next-start).normalized;
                    float limit=(next-start).magnitude-(finish?(ocean?15:22):1);
                    for(float d=i==0?6:1;d<limit;d+=12)
                    {
                        var a=start+dir*d;var b=start+dir*Mathf.Min(d+7,limit);
                        Line(pen,a,b,Night,4);
                        Line(pen,a,b,Gold,2.5f);
                    }
                    if(!finish)Circle(pen,next,2.5f,Gold,true);
                    start=next;
                }
            }
            void DrawCourse(MeshGenerationContext ctx)
            {
                var pen=ctx.painter2D;
                DrawLegs(pen,origin,point,false);
                Circle(pen,point,23,Night);
                Circle(pen,point,22,Gold);
                Circle(pen,origin,8,Night,true);
                Circle(pen,origin,6,Aqua,true);
                Circle(pen,origin,3,Night,true);
            }
            Vector2 Sample(int i)=>new Vector2(i*404f/(section.Length-1),8+76*Mathf.Sqrt(section[i]/peak));
            void DrawSection(MeshGenerationContext ctx)
            {
                var pen=ctx.painter2D;
                for(int y=2;y<94;y+=4)
                    Line(pen,new Vector2(0,y),new Vector2(404,y),Survey.Water(.27f+y/150f),5);
                for(int i=1;i<=4;i++)
                    Line(pen,new Vector2(0,18*i),new Vector2(404,18*i),new Color(.8f,.9f,1,.19f));
                pen.BeginPath();pen.MoveTo(new Vector2(0,94));
                for(int i=0;i<section.Length;i++)pen.LineTo(Sample(i));
                pen.LineTo(new Vector2(404,94));pen.ClosePath();
                pen.fillColor=Night;pen.Fill();
                for(int offset=6;offset<=18;offset+=6)
                {
                    pen.BeginPath();
                    pen.MoveTo(new Vector2(0,Mathf.Min(93,Sample(0).y+offset)));
                    for(int i=1;i<section.Length;i++)
                    {
                        var p=Sample(i);
                        pen.LineTo(new Vector2(p.x,Mathf.Min(93,p.y+offset)));
                    }
                    pen.lineWidth=1;pen.strokeColor=new Color(.25f,.61f,.56f,.34f);pen.Stroke();
                }
                pen.BeginPath();pen.MoveTo(Sample(0));
                for(int i=1;i<section.Length;i++)pen.LineTo(Sample(i));
                pen.lineWidth=2.4f;pen.strokeColor=Aqua;pen.Stroke();
                Line(pen,new Vector2(398,0),new Vector2(398,Sample(section.Length-1).y),Gold);
                Circle(pen,new Vector2(398,Sample(section.Length-1).y),4,Gold,true);
            }
        }

        // Sample bedrock only once per ocean seed. Subdivide the colour raster,
        // not the expensive terrain calls, to draw continuous contour lines.
        sealed class Survey
        {
            readonly bool world;
            internal Survey(bool world=false)=>this.world=world;
            const int Across=192, Rows=244, Scale=3;
            const int Width=(Across-1)*Scale, Height=(Rows-1)*Scale;
            readonly float[] depths=new float[Across*Rows];
            Color32[] pixels;
            OceanRenderer ocean;
            int seed,sampled,painted;
            internal Texture2D Map { get; private set; }
            internal bool Ready=>Map;
            internal int Percent=>50*sampled/Rows+50*painted/Height;
            internal bool Valid(OceanRenderer sea)=>ocean==sea && seed==sea.FloorSeed;
            internal void Dispose()
            {
                if(Map)Destroy(Map);
                Map=null;
            }

            static readonly Color Foam=new Color32(117,212,188,255),Reef=new Color32(37,159,156,255),
                Shelf=new Color32(21,91,119,255),Slope=new Color32(17,52,85,255),
                Deep=new Color32(9,21,40,255),Shore=new Color32(203,187,127,255);
            internal static float Tone(float depth)=>depth<=0?-.01f:Mathf.Log10(1+depth*.1f)/2.47857f;
            internal static Color Palette(float t)=>t<=0?Shore:Water(t);
            internal static Color Water(float t)=>t<.18f?Color.Lerp(Foam,Reef,t/.18f):
                t<.48f?Color.Lerp(Reef,Shelf,(t-.18f)/.3f):
                t<.78f?Color.Lerp(Shelf,Slope,(t-.48f)/.3f):Color.Lerp(Slope,Deep,(t-.78f)/.22f);

            internal void Advance(OceanRenderer sea)
            {
                if(!Valid(sea))
                {
                    Dispose();
                    ocean=sea;seed=sea.FloorSeed;sampled=painted=0;
                    pixels=new Color32[Width*Height];
                }
                double until=Time.realtimeSinceStartupAsDouble+.0025;
                while(sampled<Rows)
                {
                    float z=Mathf.Lerp(world?-ReturnCurrent.Start:-280,world?ReturnCurrent.Start:2250,(float)sampled/(Rows-1));
                    for(int i=0;i<Across;i++)
                    {
                        float x=Mathf.Lerp(world?-ReturnCurrent.Start:-720,world?ReturnCurrent.Start:720,(float)i/(Across-1));
                        float d=Soundings.DepthAt(sea,x,z);
                        depths[sampled*Across+i]=Tone(d);
                    }
                    sampled++;
                    if(Time.realtimeSinceStartupAsDouble>=until)return;
                }
                while(painted<Height)
                {
                    Paint(painted++);
                    if(Time.realtimeSinceStartupAsDouble>=until)return;
                }
                Map=new Texture2D(Width,Height,TextureFormat.RGBA32,false){
                    name="Soundings contours",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
                Map.SetPixels32(pixels);
                Map.Apply(false,true);
                pixels=null;
            }

            void Paint(int row)
            {
                int y=row/Scale*Across;
                float by=(row%Scale+.5f)/Scale;
                for(int x=0;x<Across-1;x++)
                {
                    int i=y+x;
                    float a=depths[i], b=depths[i+1], c=depths[i+Across], d=depths[i+Across+1];
                    float left=Mathf.Lerp(a,c,by),right=Mathf.Lerp(b,d,by);
                    float width=Mathf.Clamp((Mathf.Abs(right-left)+Mathf.Abs(c-a))*6.4f,.009f,.32f);
                    for(int k=0;k<Scale;k++)
                    {
                        float t=Mathf.Lerp(left,right,(k+.5f)/Scale);
                        float iso=t*23;
                        float mix=Mathf.Clamp01(1-Mathf.Abs(iso-Mathf.Round(iso))/width);
                        // The ocean sheet covers 15 km. Emphasize deep relief
                        // there and reserve the fine contours for the local view.
                        Color ground=world ? Water(.53f+.57f*t) : Palette(t);
                        if(world)mix*=.10f;
                        else if(t<=0)
                        {
                            float cap=Mathf.Clamp01(-155*t-1.28f);
                            float grain=Mathf.PerlinNoise(.072f*(x*Scale+k),.094f*row);
                            ground=Color.Lerp(ground,new Color32(60,110,80,255),cap*(.48f+grain*.61f));
                        }
                        pixels[row*Width+x*Scale+k]=Color.Lerp(ground,new Color(.78f,.91f,.88f),mix*.42f);
                    }
                }
            }
        }
    }
}
