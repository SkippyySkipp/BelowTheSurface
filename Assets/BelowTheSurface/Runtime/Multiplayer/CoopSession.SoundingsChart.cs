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
        internal bool SoundingsChartOpen { get; private set; }
        internal bool ChartDepthReady => soundingSheet?.Ready == true;
        internal int SelectedSounding { get; private set; }
        internal int TrackedSounding { get; private set; } = -1;
        float chartAtHelmUntil, nextCourseReadout;
        string courseReadout;
        float courseTurn;

        Vector3 SoundingPosition(int id) => Soundings.Position(id,local.Profile.Boat.FirstDiveSite);
        bool PersonalBearing=>local.Motor.IsSwimming || local.Motor.VisitingDeck;
        Vector3 SoundingOrigin=>PersonalBearing ? local.Body.position : local.Profile.Boat.transform.position;
        static string SoundingLabel(int id)=>id is 0 or 4 ? Soundings.Landmark(id):Soundings.Name(id);
        bool CanReadSoundings => !server && !Race && !leaving && !panel && !piloting && !ledgerOpen &&
            stage==null && local!=null && local.Motor && local.Motor.enabled && !local.Health.IsDead &&
            !local.Motor.InGuardianAttack && !local.Motor.Carried && !local.Inventory.IsOpen &&
            local.Profile && local.Profile.Boat && local.Profile.Catalog &&
            OceanRenderer.Active && OceanRenderer.Active.HasFloor;
        string ChartShortcut => !Race && !local.Motor.MenuOpen && !local.Inventory.IsOpen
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
                if(local.Motor.HelmInput){ chartAtHelmUntil=Time.unscaledTime+3; return true; }
                return OpenSoundingsChart();
            }
            RefreshSoundingsChart();
            if(!SoundingsChartOpen || !Application.isFocused)return true;
            if(toggle || escape || pad?.buttonEast.wasPressedThisFrame==true)CloseSoundingsChart();
            else if(keys?.enterKey.wasPressedThisFrame==true || pad?.buttonSouth.wasPressedThisFrame==true)
                soundingSheet.Follow();
            else if(keys?.backspaceKey.wasPressedThisFrame==true || pad?.buttonWest.wasPressedThisFrame==true)
                TrackSounding(-1);
            else
            {
                if(keys!=null)
                    for(int i=0;i<Soundings.Count;i++)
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
            // At the wheel the navigation instruments are hidden. On foot leave
            // the bearing, depth gauge, pursuit strip and story objective clear.
            float x=safe.center.x, y=Screen.height-safe.yMax+
                (helm ? Mathf.Max(22,safe.height*.071f) : Mathf.Max(safe.height*.22f,safe.height*.145f+53));
            if(helm && Time.unscaledTime<chartAtHelmUntil)
            {
                InteractionText.Draw(new Rect(safe.xMin,y-15,safe.width,30),"Leave the helm to open the dive chart.");
                return;
            }
            if(TrackedSounding<0)return;
            if(Time.unscaledTime>=nextCourseReadout)
            {
                nextCourseReadout=Time.unscaledTime+.1f;
                var motor=local.Motor;
                var direction=helm ? motor.HelmBoat.transform : motor.View ? motor.View : local.Body;
                var delta=SoundingPosition(TrackedSounding)-SoundingOrigin;
                delta.y=0;
                float distance=delta.magnitude;
                courseTurn=Mathf.DeltaAngle(CurrentStudy.Heading(direction.forward),CurrentStudy.Heading(delta));
                courseReadout=distance<=9 ?
                    $"{Soundings.Landmark(TrackedSounding)}   ·   On site   ·   Target {Soundings.TargetDepth(TrackedSounding):N0} m" :
                    $"{SoundingLabel(TrackedSounding)}   ·   {distance:N0} m   ·   {CurrentStudy.Compass(delta):000}°";
                if(distance<=9)courseTurn=0;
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
            readonly Button[] pins=new Button[Soundings.Count];
            readonly Label[] names=new Label[Soundings.Count];
            readonly Label band,title,guide,equipped,readiness,target,recommended,distance,progress,number,departure,controls,sectionDepth,courseKey;
            readonly Font face;
            readonly float[] section=new float[121];
            readonly Survey survey=new Survey();
            internal bool Ready=>survey.Ready;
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
                var theme=Resources.Load<PanelSettings>("LanternWatchPanel");
                panel=theme?Instantiate(theme):ScriptableObject.CreateInstance<PanelSettings>();
                panel.themeStyleSheet=Resources.Load<ThemeStyleSheet>("LanternWatchTheme");
                panel.scaleMode=PanelScaleMode.ScaleWithScreenSize;
                panel.screenMatchMode=PanelScreenMatchMode.Expand;
                panel.referenceResolution=new Vector2Int(1280,720);
                panel.sortingOrder=98;
                var canvas=new GameObject("Soundings chart");
                canvas.transform.SetParent(owner.transform,false);
                canvas.SetActive(false);
                var document=canvas.AddComponent<UIDocument>();
                document.panelSettings=panel;
                canvas.SetActive(true);
                root=document.rootVisualElement;
                root.style.flexGrow=1;
                root.style.backgroundColor=Ink;
                root.style.alignItems=Align.Center;
                root.style.justifyContent=Justify.Center;
                sheet=new VisualElement {name="soundings-sheet"};
                sheet.style.width=1240;sheet.style.height=692;sheet.style.flexShrink=0;
                root.Add(sheet);
                face=Resources.Load<Font>("FredokaOne-Regular");
                Text(sheet,0,0,280,58,39,Paper,"Plot a dive",true);
                Text(sheet,258,5,740,24,15,Gold,"SOUNDINGS    /    SURFACE CHART").style.letterSpacing=2;
                controls=Text(sheet,258,30,740,25,16,Mist);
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
                var rose=Box(sheet,16,110,72,72,Color.clear);
                rose.generateVisualContent+=DrawRose;
                Text(sheet,16,89,72,24,16,Paper,"N",true,TextAnchor.MiddleCenter);
                progress=Text(sheet,472,93,300,27,15,Paper,"",false,TextAnchor.MiddleRight);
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
                controls.text=pad
                    ? "Choose a pin with 1–9 or the D-pad. Scroll with the wheel or right stick."
                    : "Choose a pin with 1–9 or the arrow keys. Scroll with the wheel or Page Up / Down.";
                close.text=pad?"Close  [B]":"Close  [Esc]";
                clear.text=pad?"Clear  [X]":"Clear  [Backspace]";
            }
            internal void Dispose()
            {
                if(panel)Destroy(panel);
                survey.Dispose();
            }
            internal void Step(int by)=>owner.SelectSounding((index+by+pins.Length)%pins.Length);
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
                number.text=$"{id+1:00}  /  {pins.Length:00}";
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
                // On first attachment the ScrollView has not measured its content yet.
                Scroll(point.y-View*.5f);
                viewport.schedule.Execute(()=>Scroll(point.y-View*.5f));
            }

            internal void Refresh(OceanRenderer sea)
            {
                if(!Ready || !survey.Valid(sea))
                {
                    survey.Advance(sea);
                    progress.text=Ready?"":$"Charting depths   {survey.Percent}%";
                    if(Ready)bed.image=survey.Map;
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
                var delta=to-from;delta.y=0;
                distance.text=delta.magnitude<=9 ? "On site" :
                    $"{(owner.PersonalBearing?"From you":"From boat")}    {CurrentStudy.Compass(delta):000}°    /    {delta.magnitude:N0} m";
                peak=15;
                var sea=OceanRenderer.Active;
                for(int i=0;i<section.Length;i++)
                {
                    var sample=Vector3.Lerp(from,to,(float)i/(section.Length-1));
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
                var centre=new Vector2(36,36);
                Circle(ctx.painter2D,centre,34,Ink,true);
                ChartArt.Rose(ctx.painter2D,centre,35);
            }
            void DrawCourse(MeshGenerationContext ctx)
            {
                var pen=ctx.painter2D;
                var path=point-origin;
                float length=path.magnitude;
                var dir=path.normalized;
                for(float d=6;d<length-25;d+=14)
                {
                    var a=origin+d*dir;var b=a+8*dir;
                    Line(pen,a,b,Night,4);
                    Line(pen,a,b,Gold,2.6f);
                }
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
                    float z=Mathf.Lerp(-280,2250,(float)sampled/(Rows-1));
                    for(int i=0;i<Across;i++)
                    {
                        float x=Mathf.Lerp(-720,720,(float)i/(Across-1));
                        float d=Soundings.DepthAt(sea,x,z);
                        depths[sampled*Across+i]=d<=0?-.01f:Mathf.Log10(1+d*.1f)/2.47857f;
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
                        Color ground=t<=0 ? Shore : Water(t);
                        pixels[row*Width+x*Scale+k]=Color.Lerp(ground,new Color(.78f,.91f,.88f),mix*.42f);
                    }
                }
            }
        }
    }
}
