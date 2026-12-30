using BelowTheSurface.Boats;
using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using static BelowTheSurface.Player.ChartArt;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        HelmChart helmChart;
        BoatPrefab lastWheel;
        bool tuckedAway;
        internal bool HelmChartVisible=>helmChart?.Visible==true;

        // The helm key is also used when leaving or boarding. Only the confirmed
        // driver gets a chart, and hiding it lasts for this turn at the wheel.
        internal void RefreshHelmChart()
        {
            var wheel=local!=null && local.Motor ? local.Motor.HelmBoat:null;
            if(lastWheel!=wheel || !wheel)tuckedAway=false;
            lastWheel=wheel;
            if(!wheel || tuckedAway || !CanReadSoundings || SoundingsChartOpen ||
               local.Motor.MenuOpen || local.Inventory.MenuOpen)
            {
                helmChart?.Show(false);
                return;
            }
            helmChart??=new HelmChart(this);
            helmChart.Show(true);
            helmChart.Tick(wheel,OceanRenderer.Active);
        }

        internal void ToggleHelmChart()
        {
            if(local==null || !local.Motor || !local.Motor.HelmBoat)return;
            lastWheel=local.Motor.HelmBoat;
            tuckedAway=!tuckedAway;
            RefreshHelmChart();
        }

        sealed partial class HelmChart
        {
            const int Radius=104, Size=2*Radius, Samples=128, Step=4;
            const float Metres=205, Scale=Radius/Metres;
            static readonly Vector2 Hub=new(Radius,Radius);
            static readonly Color Rim=new Color32(7,29,43,248), Brass=new Color32(239,176,83,255);
            readonly CoopSession owner;
            readonly PanelSettings panel;
            readonly VisualElement root,frame,dial;
            readonly Image bed;
            readonly Label heading,bottom;
            readonly Texture2D map;
            readonly Color32[] pixels=new Color32[Samples*Samples];
            Vector2 centre,plotting,position;
            Vector3 world;
            float course,refresh;
            OceanRenderer ocean;
            int seed,row;
            bool ready;
            internal bool Visible {get;private set;}

            static T Place<T>(VisualElement box,T v,float x,float y,float w,float h) where T:VisualElement
            {
                var s=v.style;
                v.pickingMode=PickingMode.Ignore;
                s.position=Position.Absolute;
                s.marginLeft=s.marginTop=s.marginRight=s.marginBottom=0;
                s.paddingLeft=s.paddingTop=s.paddingRight=s.paddingBottom=0;
                s.left=x;s.top=y;s.width=w;s.height=h;
                box.Add(v);
                return v;
            }
            static void Round(IStyle s,float r)=>s.borderTopLeftRadius=s.borderTopRightRadius=
                s.borderBottomLeftRadius=s.borderBottomRightRadius=r;

            internal HelmChart(CoopSession session)
            {
                owner=session;
                panel=ChartPanel(session,"Helm chart",out root);
                root.pickingMode=PickingMode.Ignore;
                BuildSky();
                frame=Place(root,new VisualElement{name="helm-chart"},16,16,Size,Size+34);
                var well=Place(frame,new VisualElement(),6,6,Size-12,Size-12);
                Round(well.style,Radius-6);
                well.style.overflow=Overflow.Hidden;
                well.style.backgroundColor=(Color)new Color32(19,84,105,255);
                map=new Texture2D(Samples,Samples,TextureFormat.RGBA32,false)
                {
                    name="Nearshore contours",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear
                };
                bed=Place(well,new Image{scaleMode=ScaleMode.StretchToFill},0,0,Samples*Step*Scale,Samples*Step*Scale);
                dial=Place(frame,new VisualElement(),0,0,Size,Size);
                dial.generateVisualContent+=Draw;
                var font=Resources.Load<Font>("FredokaOne-Regular");
                Label Caption(string text,int x,int y,int width,int size,Color ink)
                {
                    var label=Place(frame,new Label(text),x,y,width,24);
                    var s=label.style;
                    if(font)s.unityFontDefinition=FontDefinition.FromFont(font);
                    s.color=ink;s.fontSize=size;s.unityTextAlign=TextAnchor.MiddleCenter;
                    s.unityTextOutlineColor=Navy;s.unityTextOutlineWidth=1.5f;
                    return label;
                }
                Caption("N",Radius-12,5,24,16,Gold);
                Caption("S",Radius-12,Size-29,24,13,Paper);
                Caption("E",Size-27,Radius-12,24,13,Paper);
                Caption("W",3,Radius-12,24,13,Paper);
                var strip=Place(frame,new VisualElement(),8,Size+3,Size-16,29);
                strip.style.backgroundColor=Rim;
                Round(strip.style,14);
                heading=Caption("",12,Size+5,60,16,Paper);
                bottom=Caption("",68,Size+5,78,15,Mint);
                Caption(Gamepad.current==null?"F2":"R3",151,Size+5,39,13,Gold);
            }

            internal void Dispose()
            {
                if(panel)Destroy(panel);
                if(map)Destroy(map);
            }

            internal void Show(bool visible)
            {
                if(Visible==visible)return;
                Visible=visible;
                root.style.display=visible?DisplayStyle.Flex:DisplayStyle.None;
                refresh=0;
            }

            // Plot a larger square than the lens. Scroll it under the pointer
            // while the next square is sampled offscreen in bounded batches.
            void SurveyLocal()
            {
                float gap=(position-centre).sqrMagnitude;
                if(ready && gap<32*32 && row==0)return;
                if(row==0 || (position-plotting).sqrMagnitude>52*52)
                {
                    row=0;
                    plotting=new Vector2(RoundToInt(position.x/Step),RoundToInt(position.y/Step))*Step;
                }
                double until=Time.realtimeSinceStartupAsDouble+.0008;
                do
                {
                    float z=plotting.y+(row+.5f-Samples*.5f)*Step;
                    for(int i=0;i<Samples;i++)
                    {
                        float x=plotting.x+(i+.5f-Samples*.5f)*Step;
                        float t=Survey.Tone(Soundings.DepthAt(ocean,x,z));
                        float iso=t*18;
                        var color=Survey.Palette(t);
                        if(t<=0)
                        {
                            var interior=SmoothStep(0,1,Clamp01(-PassageAtlas.Distance(x,z)/12));
                            color=Color.Lerp(color,new Color32(56,104,72,255),interior*(.62f+.38f*PerlinNoise(x*.074f,z*.074f)));
                        }
                        if(t>0)color=Color.Lerp(color,Paper,.16f*Clamp01(1-Abs(iso-Mathf.Round(iso))*10));
                        pixels[row*Samples+i]=color;
                    }
                }while(++row<Samples && Time.realtimeSinceStartupAsDouble<until);
                if(row!=Samples)return;
                map.SetPixels32(pixels);
                map.Apply(false,false);
                centre=plotting;row=0;ready=true;
                bed.image=map;
            }
            internal void Tick(BoatPrefab wheel,OceanRenderer sea)
            {
                var tr=wheel.transform;
                world=tr.position;
                position=new Vector2(world.x,world.z);
                course=CurrentStudy.Heading(tr.forward);
                if(ocean!=sea || seed!=sea.FloorSeed || ready && (position-centre).sqrMagnitude>70*70)
                {
                    seed=sea.FloorSeed;ocean=sea;
                    ready=false;row=0;bed.image=null;refresh=0;
                }
                UpdateSky(wheel);
                SurveyLocal();
                if(ready)
                {
                    const float corner=Radius-6-Samples*.5f*Step*Scale;
                    bed.style.left=corner+(centre.x-position.x)*Scale;
                    bed.style.top=corner+(position.y-centre.y)*Scale;
                }
                if(Time.unscaledTime>=refresh)
                {
                    var safe=Screen.safeArea;
                    float unit=Max(.01f,Min(Screen.width/1280f,Screen.height/720f));
                    frame.style.left=16+safe.xMin/unit;
                    frame.style.top=16+(Screen.height-safe.yMax)/unit;
                    refresh=Time.unscaledTime+.16f;
                    heading.text=$"{CurrentStudy.Compass(tr.forward):000}°";
                    float depth=sea.Settings.waterLevel-Seafloor.Height(world);
                    bottom.text=$"{Max(0,depth):N0} m";
                }
                dial.MarkDirtyRepaint();
            }
            Vector2 Offset(Vector3 point)=>new Vector2(point.x-world.x,world.z-point.z)*Scale;

            void Draw(MeshGenerationContext ctx)
            {
                var p=ctx.painter2D;
                Circle(p,Hub,Radius-6,Rim,11);
                Circle(p,Hub,Radius-2,Brass,2);
                Circle(p,Hub,Radius-11,Brass,1.3f);
                for(int i=0;i<48;i++)
                {
                    var d=Radial(i*7.5f);
                    Line(p,Hub+d*(Radius-10),Hub+d*(Radius-(i%3==0?17:13)),i%3==0?Gold:Steel,1.3f);
                }
                // Distance rings and a faint scrolling graticule give a scale
                // even while crossing long reaches with no landmarks in sight.
                var grid=new Color(.02f,.17f,.25f,.22f);
                Circle(p,Hub,100*Scale,grid,1);
                void Rule(float value,bool east)
                {
                    float d=(Mathf.Repeat(value+50,100)-50)*Scale;
                    for(int n=-2;n<=2;n++)
                    {
                        float offset=d+n*100*Scale;
                        if(Abs(offset)>Radius-13)continue;
                        float length=Sqrt((Radius-13)*(Radius-13)-offset*offset);
                        var centre=Hub+(east?Vector2.right:Vector2.up)*offset;
                        var line=(east?Vector2.up:Vector2.right)*length;
                        Line(p,centre-line,centre+line,grid,1);
                    }
                }
                Rule(-world.x,true); Rule(world.z,false);
                var home=owner.HomePort(owner.current);
                if(home!=null && Offset(home.coast).sqrMagnitude>23*23)
                {
                    var h=Hub+Vector2.ClampMagnitude(Offset(home.coast),74);
                    Circle(p,h,9,Navy);
                    Triangle(p,h+new Vector2(-6,-1),h+new Vector2(0,-6),h+new Vector2(6,-1),Mint);
                    Line(p,h+new Vector2(-3,2),h+new Vector2(3,2),Mint,4);
                }
                int active=owner.local.Profile.NeedsDiveSite?0:owner.TrackedSounding;
                for(int i=0;i<Soundings.Count;i++)
                {
                    var v=Offset(i==active && owner.local.Profile.NeedsDiveSite ?
                        owner.SoundingPosition(0):owner.SailingMark(i));
                    if(i!=active && v.sqrMagnitude<70*70)
                    {
                        Circle(p,Hub+v,5,Navy);
                        Circle(p,Hub+v,3,i==0?Coral:Paper);
                    }
                    if(i!=active)continue;
                    var to=Vector2.ClampMagnitude(v,68);
                    var dir=to.normalized;
                    for(float n=19;n<to.magnitude-11;n+=11)
                    {
                        Line(p,Hub+n*dir,Hub+(n+6)*dir,Navy,4);
                        Line(p,Hub+n*dir,Hub+(n+6)*dir,Gold,2);
                    }
                    var target=Hub+to;
                    Circle(p,target,8,Navy);
                    Circle(p,target,5.5f,Gold,2);
                    Circle(p,target,2,i==0?Coral:Paper);
                }
                var bow=Radial(course);
                var side=new Vector2(bow.y,-bow.x);
                void Hull(float r,Color c)=>Triangle(p,Hub+bow*r,Hub+(-bow*.62f+side*.59f)*r,Hub+(-bow*.62f-side*.59f)*r,c);
                Hull(16,Navy);Hull(12,White);
                Triangle(p,Hub-bow*2,Hub-bow*9+side*6,Hub-bow*9-side*6,Navy);
            }
        }
    }
}
