using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        int exhibitionNote;
        sealed class ExhibitionLaunch
        {
            readonly Transform room,deck;
            readonly Camera lens;
            readonly SaltLoft log;
            readonly Transform[] replicas=new Transform[3],screens=new Transform[3],visitors=new Transform[2];
            readonly Transform[] pennants=new Transform[3];
            readonly LineRenderer[] slips=new LineRenderer[2],wake=new LineRenderer[2];
            readonly Transform[] landings=new Transform[2];
            readonly Light lamp;
            readonly Material water,gold,blue;
            readonly LineRenderer timer;
            readonly Vector3[] rests=new Vector3[3];
            ExhibitionCrossing crossing;
            ExhibitionPlan plan;
            int demo,pilot,phase,stop,review;
            float clock,delta,watch;
            bool close;
            internal int Key{get;private set;}
            internal int Arrival=>demo+(crossing?.Side??0)*3;
            internal bool Finished=>phase==3;
            internal Transform Vessel=>deck;
            internal string Caption,Help;

            static Transform Part(string id,Transform parent,Vector3 p,float scale=1)
            {
                var t=FoundryPart(id,parent,p);
                t.localScale=Vector3.one*scale;
                return t;
            }
            static void Arc(LineRenderer line,Vector3 p,float size,float fraction)
            {
                int last=Mathf.Clamp(Mathf.RoundToInt(fraction*48),1,48);
                line.positionCount=last+1;
                for(int j=0;j<=last;j++)
                {
                    float a=j*Mathf.PI/24;
                    line.SetPosition(j,p+new Vector3(Mathf.Cos(a)*size,0,Mathf.Sin(a)*size));
                }
            }
            internal ExhibitionLaunch(Transform space,Camera camera,SaltLoft loft,int draft)
            {
                room=space;lens=camera;log=loft;Key=Mathf.Clamp(draft,0,26);
                demo=Mathf.Clamp(log.tourArrival,0,5)%3;
                deck=NewPart("Traveling exhibition",room,Vector3.zero);
                Part("StillwaterPontoon",deck,Vector3.zero).localScale=new Vector3(1.32f,1,.714f);
                if(lens)
                {
                    lens.farClipPlane=85;
                    lens.backgroundColor=new Color(.23f,.497f,.62f);
                    var sea=GameObject.CreatePrimitive(PrimitiveType.Quad);
                    sea.GetComponent<Collider>().enabled=false;
                    sea.transform.SetParent(room,false);
                    sea.transform.localPosition=new Vector3(0,-.663f,-6);
                    sea.transform.localRotation=Quaternion.Euler(90,0,0);
                    sea.transform.localScale=new Vector3(96,96,1);
                    water=new Material(Resources.Load<Shader>("Haven/SlackWater"));
                    sea.GetComponent<MeshRenderer>().sharedMaterial=water;
                }
                gold=ThreadColor(new Color(1,.685f,.199f,1.61f));
                blue=ThreadColor(new Color(.253f,.966f,1,1.34f));
                timer=FineLine(deck,gold,.041f,49);
                for(int i=0;i<2;i++)
                {
                    float x=i==0?-3.6f:3.6f;
                    var pier=landings[i]=NewPart("Visitor landing",room,new Vector3(x,0,6.98f));
                    Part("StillwaterPontoon",pier,Vector3.zero);
                    Part("StillwaterSail",pier,Vector3.forward*.82f);
                    Part("GuillemotBench",pier,Vector3.forward*1.33f,.74f);
                    var mark=slips[i]=FineLine(room,blue,.07f,49);
                    Arc(mark,new Vector3(x,-.626f,0),1.32f,1);
                    wake[i]=FineLine(deck,blue,.047f,14);
                    var body=visitors[i]=NewPart("Visitor",deck,Vector3.zero);
                    Part("StillwaterKeeper",body,Vector3.zero);
                    Part("StillwaterHelmet",body,Vector3.up*1.47f);
                    if(!lens)continue;
                    var island=Part("WayfarerIsland",room,new Vector3(i==0?-17:17,-.94f,8));
                    island.localScale=new Vector3(9,12,8);
                    if(i==0)Haven("OldLight",room,new Vector3(-17,.18f,8),.64f);
                }
                for(int i=0;i<3;i++)
                {
                    float x=(i-1)*2.21f;
                    Part("VesperTile",deck,new Vector3(x,0,-.39f)).localScale=new Vector3(1.54f,2.38f,1.54f);
                    screens[i]=Part("FolioStand",deck,Vector3.zero);
                    screens[i].localScale=new Vector3(2.55f,4.18f,2.21f);
                    replicas[i]=Part(i==0?"SwallowFloat":i==1?"SwallowBird":"NacreFan",deck,Vector3.zero);
                    if(i==2)TintStudy(replicas[i],10);
                    pennants[i]=Part("SwallowFloat",deck,new Vector3(x,.008f,-1.353f),.409f);
                }
                lamp=NewPart("Gallery lamp",deck,Vector3.up*2).gameObject.AddComponent<Light>();
                lamp.color=new Color(1,.78f,.5f);lamp.intensity=3.43f;lamp.range=3.25f;
                Design();
            }
            internal void Dispose(){if(water)Destroy(water);Destroy(gold);Destroy(blue);}
            void Design()
            {
                crossing=null;phase=stop=review=0;watch=delta=0;
                plan=new ExhibitionPlan(log,Key,demo);
                for(int i=0;i<3;i++)
                {
                    int item=plan.Item(i);
                    float x=(i-1)*2.21f;
                    rests[item]=new Vector3(x,item==1?.877f:.551f,-.39f);
                    bool open=i==plan.Clear;
                    screens[i].localPosition=new Vector3(x+(open?.759f:.31f),.001f,open?-.331f:.347f);
                    screens[i].localRotation=Quaternion.Euler(0,open?90:168,0);
                    pennants[i].gameObject.SetActive(item==demo);
                }
            }
            internal void Start(int assist)
            {
                crossing=new ExhibitionCrossing(plan.Group);phase=1;
                pilot=assist;delta=watch=0;stop=0;
            }
            void ReachPier()
            {
                if(!crossing.Landed){phase=4;return;}
                phase=2;plan=new ExhibitionPlan(log,Key,Arrival);watch=0;
            }
            static float WalkTime(int n)=>n==0?2.4f:1.19f;
            void Tour(float dt,bool skip)
            {
                watch+=dt;
                if(!skip && watch<WalkTime(stop)+plan.Seconds(plan.Stop(stop)))return;
                watch=0;
                if(stop==2){phase=3;review=plan.Focus(true);}
                else stop++;
            }
            internal void Tick(Keyboard kb)
            {
                float dt=Mathf.Min(.14f,Time.unscaledDeltaTime);
                clock+=dt;
                bool space=kb?.spaceKey.wasPressedThisFrame==true;
                if(kb?.fKey.wasPressedThisFrame==true)close=!close;
                if(kb?.rKey.wasPressedThisFrame==true)Design();
                if(phase==0 || phase==4)
                {
                    if(kb!=null)
                    {
                        int pick=kb.digit1Key.wasPressedThisFrame?0:kb.digit2Key.wasPressedThisFrame?1:
                            kb.digit3Key.wasPressedThisFrame?2:-1;
                        if(pick>=0){Key=TackleBook.Cycle(Key,pick);Design();}
                        if(kb.digit4Key.wasPressedThisFrame){demo=(demo+1)%3;Design();}
                        if(space)Start(-1);
                        else if(kb.qKey.wasPressedThisFrame)Start(0);
                        else if(kb.tKey.wasPressedThisFrame)Start(1);
                    }
                }
                else if(phase==1)
                {
                    int steer=kb==null?0:(kb.dKey.isPressed?1:0)-(kb.aKey.isPressed?1:0);
                    if(steer!=0)pilot=-1;
                    delta+=dt;
                    while(delta>=.05f && !crossing.Done){delta-=.05f;crossing.Move(steer,pilot);}
                    if(crossing.Done)ReachPier();
                }
                else if(phase==2)Tour(dt,space);
                else if(kb!=null)
                {
                    if(kb.aKey.wasPressedThisFrame)review=(review+2)%3;
                    if(kb.dKey.wasPressedThisFrame)review=(review+1)%3;
                    if(space)Start(crossing.Side);
                }
                Display();
            }
            void Display()
            {
                float t=(crossing?.step??0)/(float)ExhibitionCrossing.Duration;
                bool aboard=phase is 2 or 3;
                bool sailing=phase is 1 or 4;
                float x=crossing?.x??0;
                var p=new Vector3(x,.039f*Mathf.Sin(clock*1.8f),Mathf.Lerp(-16,0,t));
                deck.localPosition=p;
                deck.localRotation=Quaternion.Euler(.49f*Mathf.Sin(clock*1.51f),-90+
                    (phase==1?crossing.speed*6:0),.31f*Mathf.Sin(clock*1.3f));
                for(int i=0;i<2;i++)
                {
                    slips[i].gameObject.SetActive(sailing);
                    wake[i].gameObject.SetActive(phase==1);
                    if(phase==1)for(int j=0;j<14;j++)
                        wake[i].SetPosition(j,new Vector3(-3.83f-j*.35f,-.595f+.03f*Mathf.Cos(2*j+clock*4),
                            (i==0?-1:1)*(1.33f+j*.143f)));
                }
                int active=phase==3?review:phase==2?plan.Stop(stop):plan.Clear;
                float focus=(active-1)*2.21f;
                float dwell=phase==2?Mathf.Clamp01((watch-WalkTime(stop))/plan.Seconds(active)):1;
                Cases(active,aboard,dwell);
                Vector3 eye,look;
                if(sailing)
                {
                    eye=room.TransformPoint(new Vector3(0,18,-19+9*t));
                    look=room.TransformPoint(new Vector3(0,0,-8+8*t));
                    lens.fieldOfView=68;
                }
                else
                {
                    eye=deck.TransformPoint(close?new Vector3(focus+.56f,1.69f,-3.17f):new Vector3(.61f,3.71f,-6.02f));
                    look=deck.TransformPoint(new Vector3(close?focus:0,close?.972f:.626f,-.193f));
                    lens.fieldOfView=close?45:36;
                }
                lens.transform.position=eye;lens.transform.LookAt(look);
                Text(active,dwell);
            }
            void Cases(int active,bool aboard,float dwell,QuayTour tour=null)
            {
                float focus=(active-1)*2.21f;
                for(int i=0;i<3;i++)
                {
                    bool show=tour!=null && aboard?tour.Lit && tour.Showing==i:i==demo && (!aboard || plan.Item(active)==i);
                    replicas[i].localPosition=rests[i]+Vector3.up*(show && i==1?.055f*(1+Mathf.Sin(clock*4)):0);
                    replicas[i].localRotation=Quaternion.Euler(0,(i==1?-107:180)+(show?31*Mathf.Sin(clock*1.65f):0),0);
                    if(show && tour!=null && tour.Requested && tour.Gift)
                        replicas[i].localRotation*=Quaternion.Euler(i==2?12*Mathf.Sin(clock*2):0,0,i==1?23*Mathf.Sin(clock*4):0);
                }
                lamp.transform.localPosition=new Vector3(focus,2.31f,-1.06f);
                Arc(timer,new Vector3(focus,.026f,-.39f),.747f,dwell);
                for(int i=0;i<2;i++)
                {
                    var guest=visitors[i];
                    guest.gameObject.SetActive(aboard);
                    if(!aboard)continue;
                    float from=stop==0?5.86f:(plan.Stop(stop-1)-1)*2.21f;
                    float walk=Finished?1:Mathf.SmoothStep(0,1,Mathf.Clamp01((watch-.17f*i)/WalkTime(stop)));
                    float size=plan.Group==0?.684f:plan.Group==1?.933f:.856f;
                    guest.localScale=Vector3.one*(size-.048f*i);
                    guest.localPosition=new Vector3(Mathf.Lerp(from,focus,walk)+(i==0?-.519f:.519f),
                        walk<1?.038f*Mathf.Abs(Mathf.Sin(clock*9)):0,1.17f+.174f*i);
                    guest.localRotation=Quaternion.Euler(0,Mathf.Lerp(from>focus?90:-90,i==0?-19:19,walk),0);
                    if(tour==null)continue;
                    // Approach from the pontoon beside this rail. The starboard
                    // group walks around the last case before joining the aisle.
                    float side=tour.leg==1?-1:1;
                    float aisle=1.18f+.16f*i;
                    float shift=i==0?-.449f:.449f;
                    bool leaving=tour.stage==4;
                    if(stop==0 || leaving)
                    {
                        float progress=leaving?1-Mathf.Clamp01((tour.clock-.12f*i)/3.24f):
                            Mathf.Clamp01((watch-.12f*i)/tour.Walk);
                        var edge=new Vector3(2.29f+shift,0,side*3.14f);
                        var corner=new Vector3(2.875f+shift,0,aisle);
                        var rail=new Vector3(focus+shift,0,aisle);
                        float join=side==1?.29f:.47f;
                        guest.localPosition=progress<join?Vector3.Lerp(edge,corner,progress/join):
                            Vector3.Lerp(corner,rail,Mathf.InverseLerp(join,1,progress));
                        if(progress<1)guest.localRotation=Quaternion.Euler(0,(progress<join?
                            (side==1?0:180):90)+(leaving?180:0),0);
                        if(progress>0 && progress<1)guest.localPosition+=Vector3.up*(.054f*Mathf.Abs(Mathf.Sin(clock*9+i)));
                    }
                    if(leaving || !tour.Lit || tour.Watch<0)continue;
                    float engage=Mathf.SmoothStep(0,1,tour.Watch*2);
                    float nod=.5f+.5f*Mathf.Sin(4*clock+i);
                    if(plan.Group==0)guest.localPosition+=Vector3.up*(engage*.116f*nod);
                    else if(plan.Group==1)guest.localRotation*=Quaternion.Euler(-engage*(7+nod*12),0,0);
                    else guest.localPosition+=Vector3.back*engage*(.12f+nod*.27f);
                }
            }
            // The full launch reuses the room's cases and figures, but its hull,
            // visitor pontoons and slip lights float in the actual harbor.
            internal void AtSea(QuayTour route,Vector3 centre,float time)
            {
                if(route.journey && route.layout!=Key){Key=route.layout;Design();}
                plan=route.Plan;stop=route.stop;clock=time;watch=route.clock;
                bool watching=route.stage is 1 or 4;
                float wave=WaterHeightSampler.Sample(centre).height;
                centre.y=wave+.663f;
                float blend=1-Mathf.Exp(-17*Time.deltaTime);
                deck.position=(centre-deck.position).sqrMagnitude>16?centre:Vector3.Lerp(deck.position,centre,blend);
                deck.localRotation=Quaternion.Euler(.9f*Mathf.Sin(time),-90+route.lateral*3,1.42f*Mathf.Sin(time*.71f));
                for(int i=0;i<2;i++)
                {
                    var at=landings[i].position;
                    at.y=WaterHeightSampler.Sample(at).height+.663f;
                    landings[i].position=at;
                    landings[i].gameObject.SetActive(!route.journey);
                    slips[i].gameObject.SetActive(!route.journey && route.stage==0);
                    Vector3 p=room.TransformPoint(new Vector3(i==0?-3.6f:3.6f,0,0));
                    slips[i].transform.localPosition=Vector3.up*(WaterHeightSampler.Sample(p).height+.714f-room.position.y);
                    bool runs=Mathf.Abs(route.speed)>.46f;
                    wake[i].gameObject.SetActive(runs);
                    if(runs)for(int j=0;j<14;j++)
                        wake[i].SetPosition(j,new Vector3((route.speed<0?1:-1)*(3.83f+j*.35f),
                            -.594f+.028f*Mathf.Cos(2*j+clock*4),(i==0?-1:1)*(1.33f+j*.143f)));
                }
                int active=watching?route.Active:plan.Clear;
                Cases(active,watching,watching?Mathf.Clamp01(route.Watch/route.Dwell(active)):1,route.journey?route:null);
                lamp.intensity=watching && route.Lit?(route.Showing==0?7.43f+1.64f*Mathf.Sin(time*5):6.2f):3.43f;
                lamp.color=watching && route.Cue?new Color(.21f,1,.95f):new Color(1,.78f,.5f);
            }
            void Text(int active,float dwell)
            {
                string audience=SaltLoft.Audience[plan.Group],request=SaltLoft.Models[plan.Request];
                if(phase==0)
                {
                    Caption=audience+"   ·   Request "+request+"   ·   First "+SaltLoft.Models[plan.First]+
                        "   ·   Clear "+(plan.Clear+1)+"   ·   "+ExhibitionPlan.Reveals[demo];
                    Help="1 Audience   2 Order   3 Screen   4 Show   ·   F Detail   ·   Space Sail   ·   Q / T Tow";
                }
                else if(phase==1)
                {
                    Caption=ExhibitionPlan.Piers[plan.Group]+"   ·   "+(crossing.step<60?"Choose a lit slip":
                        Mathf.Abs(Mathf.Abs(crossing.x)-3.6f)<=1.32f?"Ease off the helm":"Steer into a ring");
                    Help="A / D   Steer   ·   Left visits 1 first   ·   Right visits 3 first   ·   R   Redesign";
                }
                else if(phase==2)
                {
                    Caption=audience+"   ·   Stop "+(stop+1)+"   ·   "+SaltLoft.Models[plan.Item(active)]+
                        (dwell<=0?"   ·   Arriving":"   ·   "+Mathf.CeilToInt(dwell*plan.Seconds(active))+" s");
                    Help="F   Detail   ·   Space   Next stop   ·   R   Redesign";
                }
                else if(phase==3)
                {
                    Caption=SaltLoft.Models[plan.Item(active)]+"   ·   "+plan.Seconds(active)+" s   ·   "+plan.Comment;
                    Help="Least seen "+SaltLoft.Models[plan.Missed]+"   ·   Score "+plan.Score+"   ·   A/D Review   E File   R Redesign   Space Replay";
                }
                else
                {
                    Caption="Missed the berth. Line up the centre of the deck with either ring.";
                    Help="Space   Sail again   ·   Q / T   Guided left / right   ·   R   Redesign";
                }
            }
        }
    }
}
