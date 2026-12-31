using BelowTheSurface.Boats;
using BelowTheSurface.Ocean;
using UnityEngine;
using UnityEngine.UIElements;
using static BelowTheSurface.Player.ChartArt;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        // One non-interactive panel for both forms of helm navigation.
        // Releasing the controls or hiding the chart hides every child immediately.
        sealed partial class HelmChart
        {
            readonly SkyPin[] pins=new SkyPin[4];
            Camera lens;

            void BuildSky()
            {
                var font=Resources.Load<Font>("FredokaOne-Regular");
                for(int i=0;i<pins.Length;i++)pins[i]=new SkyPin(root,font,i==0);
            }

            sealed class SkyPin
            {
                readonly VisualElement tag,point;
                readonly Label title,caption,depthLine;
                readonly Color accent;
                readonly bool course;
                readonly float height;
                internal readonly float width;
                internal Rect bounds;
                int side,id=-1,metres=-1;
                string action;
                float depth=-1;
                bool rated;

                internal SkyPin(VisualElement root,Font font,bool primary)
                {
                    course=primary;
                    width=primary?158:152;
                    height=primary?44:32;
                    accent=primary?Gold:Mint;
                    tag=Place(root,new VisualElement{name=primary?"helm-target":"helm-site"},0,0,width,height);
                    var s=tag.style;
                    s.backgroundColor=(Color)new Color32(6,27,41,primary?(byte)239:(byte)222);
                    Round(s,7);
                    s.borderTopWidth=s.borderBottomWidth=s.borderLeftWidth=s.borderRightWidth=1;
                    s.borderTopColor=s.borderBottomColor=s.borderLeftColor=s.borderRightColor=accent;
                    Label Row(int y,int size,Color tint)
                    {
                        var text=Place(tag,new Label(),0,y,width-2,14);
                        if(font)text.style.unityFontDefinition=FontDefinition.FromFont(font);
                        text.style.unityTextAlign=TextAnchor.MiddleCenter;
                        text.style.fontSize=size;
                        text.style.color=tint;
                        return text;
                    }
                    title=Row(0,primary?13:12,Paper);
                    depthLine=Row(14,11,Paper);
                    depthLine.name="helm-depth";
                    if(primary)
                    {
                        caption=Row(27,11,accent);
                        caption.name="helm-distance";
                    }
                    point=Place(tag,new VisualElement(),width*.5f-13,height-2,24,24);
                    point.generateVisualContent+=DrawPointer;
                    Show(false);
                }

                internal void Show(bool show)=>tag.style.display=show?DisplayStyle.Flex:DisplayStyle.None;

                internal void Set(int site,string cue,int distance,float x,float y,int turn,float diveDepth,bool canDive)
                {
                    bounds=new Rect(x-width*.5f,y,width,height+16);
                    tag.style.left=bounds.x;
                    tag.style.top=y;
                    Show(true);
                    if(side!=turn)
                    {
                        side=turn;
                        point.style.left=turn<0?-23:turn>0?width-3:width*.5f-13;
                        point.style.top=turn==0?height-2:height*.5f-13;
                        point.MarkDirtyRepaint();
                    }
                    // A co-op upgrade can change the rating while the boat is
                    // stationary. Keep it independent of the distance readout.
                    if(depth!=diveDepth || rated!=canDive)
                    {
                        depth=diveDepth;
                        rated=canDive;
                        string status=rated?"<color=#87F2BB>Suit OK</color>":"<color=#FFAB96>Upgrade suit</color>";
                        depthLine.text=$"{depth:#,0.#} m deep · {status}";
                    }
                    if(site!=id)
                    {
                        id=site;
                        title.text=site==0?"First dive buoy":SoundingLabel(site);
                    }
                    if(!course || metres==distance && action==cue)return;
                    action=cue;
                    metres=distance;
                    caption.text=metres==0?cue:$"{cue} · {metres:N0} m";
                }

                void DrawPointer(MeshGenerationContext ctx)
                {
                    var pen=ctx.painter2D;
                    Vector2 tail=side==0?new(12,0):new(12-11*side,12);
                    var d=side==0?Vector2.up:new Vector2(side,0);
                    var wing=new Vector2(-d.y,d.x);
                    for(int j=0;j<2;j++)
                    {
                        Color ink=j==0?Navy:accent;
                        float w=j==0?4:2;
                        Line(pen,tail,tail+d*13,ink,w);
                        for(int i=-1;i<=1;i+=2)
                            Line(pen,tail+d*14,tail+d*8+wing*(i*6),ink,w);
                    }
                }
            }

            void UpdateSky(BoatPrefab wheel)
            {
                // An explicitly tracked guardian hint takes priority over other sky
                // labels. The minimap itself stays visible and continues updating.
                if (owner.local.Interaction.HelmGuideVisible)
                {
                    foreach (var pin in pins) pin.Show(false);
                    return;
                }
                var view=owner.local.Motor.View;
                if(!lens || lens.transform!=view)lens=view?view.GetComponent<Camera>():null;
                if(!lens)
                {
                    foreach(var pin in pins)pin.Show(false);
                    return;
                }

                float unit=Max(.01f,Min(Screen.width/1280f,Screen.height/720f));
                var safe=Screen.safeArea;
                float left=safe.xMin/unit+Size+58,right=safe.xMax/unit-38;
                float top=(Screen.height-safe.yMax)/unit+18;
                float height=safe.height/unit;
                float limit=owner.local.Profile.DepthLimit;
                bool lesson=owner.local.Profile.NeedsDiveSite;
                int active=lesson?0:owner.TrackedSounding;
                if(!lesson && active>=0)
                    owner.islandTrack.Advance(ocean.FloorSeed,world,owner.SoundingPosition(active));

                // Project through the local pilot's actual camera, including free
                // look. Lift each point above the horizon along its own bearing.
                bool Plot(int slot,int id,Vector3 target,bool turn)
                {
                    var delta=target-world;
                    delta.y=0;
                    int metres=CeilToInt(delta.magnitude);
                    bool arrived=slot==0 && !turn && (lesson?wheel.InDiveZone:metres<=9);
                    target.y=lens.transform.position.y;
                    var v=arrived?new Vector3(.5f,.5f,1):lens.WorldToViewportPoint(target);
                    var pin=pins[slot];
                    float x=v.x*Screen.width/unit;
                    float edge=pin.width*.5f;
                    int side=v.z<=0 ? (Vector3.Dot(lens.transform.right,delta)<0?-1:1) :
                        x<left+edge?-1:x>right-edge?1:0;
                    if(slot!=0 && side!=0)return false;
                    if(side!=0)x=side<0?left+edge:right-edge;
                    float y=top+Clamp((1-v.y)*Screen.height/unit-158,20,height*.19f);
                    if(side!=0)y=top+height*.14f;
                    for(int j=0;j<slot;j++)
                    {
                        if(j==0 && active<0)continue;
                        var box=pins[j].bounds;
                        if(x+edge+18>box.xMin && x-edge-18<box.xMax)return false;
                    }
                    float depth=owner.SoundingDepth(id);
                    bool canDive=depth<limit;
                    string cue=arrived?(lesson?"Let go here":canDive?"Dive here":"On site"):side<0?"Look left":
                        side>0?"Look right":turn?"Next turn":"Sail here";
                    pin.Set(id,cue,arrived?0:metres,x,y,side,depth,canDive);
                    return true;
                }
                if(active>=0)
                    Plot(0,active,lesson?owner.SoundingPosition(0):owner.SailingMark(active),
                        !lesson && owner.islandTrack.Found && owner.islandTrack.turns.Count>0);
                else pins[0].Show(false);

                // The first trip always has a single unambiguous buoy. Once
                // learned, give the deep sites priority over nearby soundings.
                int next=1;
                if(!lesson)
                    for(int i=Soundings.Count-1;i>0 && next<pins.Length;i--)
                    {
                        if(i==active)continue;
                        var at=owner.SoundingPosition(i);
                        if(Soundings.TargetDepth(i)<700 && (at-world).sqrMagnitude>650*650)continue;
                        if(Plot(next,i,at,false))next++;
                    }
                for(int i=next;i<pins.Length;i++)pins[i].Show(false);
            }
        }
    }
}
