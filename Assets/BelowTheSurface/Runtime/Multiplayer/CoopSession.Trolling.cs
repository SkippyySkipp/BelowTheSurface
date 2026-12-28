using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        sealed class Fly
        {
            internal readonly Transform pin;
            readonly Transform tail;
            internal readonly int code;
            internal Fly(Transform holder,int rig,float size)
            {
                code=rig;
                pin=NewPart("Swivel",holder,Vector3.zero);
                pin.localScale=Vector3.one*size;
                FoundryPart("Cormorant"+TackleBook.Heads[TackleBook.Shell(rig)],pin,Vector3.zero);
                tail=NewPart("Tinsel",pin,new Vector3(0,0,-.294f));
                FoundryPart("Cormorant"+TackleBook.Tails[TackleBook.Tail(rig)],tail,Vector3.zero);
                if(rig>=TackleBook.Basic)
                {
                    // Stern lashings flex with the skirt. A sinker or another fly
                    // is never added to the inventory for this visual detail.
                    for(int j=-1;j<=1;j+=2)
                    {
                        var braid=FoundryPart("Cormorant"+TackleBook.Tails[(rig-27+2)%3],tail,
                            new Vector3(.014f*j,.008f,-.023f));
                        braid.localRotation=Quaternion.Euler(rig==28?26:-7,j*(rig==27?18:11),j*13);
                        braid.localScale=new Vector3(.38f,.43f,rig==28?.61f:.97f);
                    }
                }
                for(int i=0;i<=TackleBook.Knot(rig);i++)
                    FoundryPart("CormorantSinker",pin,new Vector3(0,-.093f,.062f-.142f*i));
            }
            internal void Swim(float time,float roll)
            {
                float t=time*TackleBook.TailBeat(code);
                tail.localRotation=Quaternion.Euler(7*Mathf.Sin(t*.76f),17*Mathf.Sin(t),3*Mathf.Cos(t*2));
                pin.localRotation=Quaternion.Euler(3*Mathf.Sin(t*.612f)+4*TackleBook.Knot(code),9*Mathf.Sin(t*.57f),
                    12*Mathf.Cos(t*.8f)+roll*time*268);
            }
        }
        static LineRenderer FineLine(Transform parent,Material paint,float gauge,int count)
        {
            var line=NewPart("Monofilament",parent,Vector3.zero).gameObject.AddComponent<LineRenderer>();
            line.useWorldSpace=false;
            line.startWidth=line.endWidth=gauge;
            line.numCornerVertices=3;
            line.positionCount=count;
            line.sharedMaterial=paint;
            return line;
        }
        static Material ThreadColor(Color color)
        {
            var m=new Material(Resources.Load<Shader>("Haven/PloverLight"));
            m.SetColor("_Tint",color);
            return m;
        }

        // Casting and course hold go through the tender's existing host input and heartbeat.
        // The pinned expedition boat, its sea passage and its bell are independent.
        static float Rim(int hull,float speed)=>1.228f+.188f*hull+.154f*speed;
        static void TrackWake(Launch launch,int hull,int code,float dt)=>TrackLawWake(launch,hull,code,dt,0);
        static void TrackLawWake(Launch launch,int hull,int code,float dt,int law)
        {
            float weight=code switch{27=>-.042f,28=>.383f,29=>.179f,_=>TackleBook.Knot(code)*.146f};
            float rate=launch.rudder;
            float skim=launch.speed*.326f+.108f*hull;
            launch.edge=Rim(hull,launch.speed)+TackleBook.WakeDrift(law,.131f*Mathf.Sin(launch.rolling*1.13f+hull));
            launch.rolling+=dt;
            launch.bias=Mathf.Clamp(launch.bias+launch.nudge*dt*2.71f,-1.482f,2.48f);
            float target=skim+launch.bias+TackleBook.WakePull(law,rate*(1.113f+.213f*hull),weight);
            launch.hook=Mathf.Lerp(launch.hook,target,1-Mathf.Exp(-dt*3.82f));
            bool active=launch.speed>2.36f && launch.depth<.246f && Mathf.Abs(launch.edge-launch.hook)<.493f;
            launch.bite=Mathf.Clamp(launch.bite+dt*(active?1:-.57f),0,5);
        }
        void TendFly(Peer peer,Launch l,float dt)
        {
            if(!l.line)return;
            var h=peer.Diver.Profile.Harbor;
            var log=h.Tackle;
            if(!TackleBook.Legal(log.rig) || (log.saved&(1<<log.rig))==0 || h.vessel is <1 or >5)
            {l.line=false;return;}
            int law=l.hold>0?h.offing?.ActiveLaw??0:0;
            if(law==0)TrackWake(l,h.vessel,log.rig,dt);
            else TrackLawWake(l,h.vessel,log.rig,dt,law);
            if(l.bite<5 || l.rolling<6)return;
            l.line=false;
            var fish=PelagicCatalog.All[(h.vessel-1)*25+(log.rig+log.Landed(h.vessel)+h.vessel*3)%14];
            var catchData=new FishCatch(fish,.31f+.021f*h.vessel,.21f){origin=1};
            catchData.Identify();
            if(!peer.Diver.Inventory.AddSpecimen(fish,catchData))
            {Tell(l.id,"Your pack is full. The fish swam clear.");return;}
            log.Wake(h.vessel,law);
            peer.Diver.Profile.SaveHarbor();nextHarbor=0;
            Tell(l.id,"On the wake   ·   "+fish.DisplayName+(law==0?"":$"   ·   {SidePass.Laws[law-1]}   ·   {HarborLog.Bits(log.wakeMarks)}/15"));
        }
        Transform wakeRoot,edgeMarker;
        Material foamLine,flyLine;
        LineRenderer outside,inside,trollString;
        Fly skipper;
        void FinishWake()
        {
            if(wakeRoot)Destroy(wakeRoot.gameObject);
            if(foamLine)Destroy(foamLine);
            if(flyLine)Destroy(flyLine);
            skipper=null;
        }
        void DisplayWake(Berth b,Transform ship)
        {
            if(Race || b.book.Tackle.saved==0)return;
            if(!launches.TryGetValue(b.id,out var state) || !state.line)
            {
                if(wakeRoot)wakeRoot.gameObject.SetActive(false);
                instruments.text+="    G   Trail lure";
                return;
            }
            if(!wakeRoot)
            {
                wakeRoot=NewPart("Trailing line",transform,Vector3.zero);
                foamLine=ThreadColor(new Color(.366f,.871f,1,1.4f));
                flyLine=ThreadColor(new Color(1,.697f,.21f,1.54f));
                outside=FineLine(wakeRoot,foamLine,.176f,17);
                inside=FineLine(wakeRoot,foamLine,.061f,17);
                trollString=FineLine(wakeRoot,flyLine,.039f,17);
                skipper=new Fly(wakeRoot,b.book.Tackle.rig,.634f);
                edgeMarker=NewPart("Striker",wakeRoot,Vector3.zero);
                var striker=PelagicBody.Create((b.book.vessel-1)*25+1,edgeMarker).transform;
                striker.localScale=Vector3.one*FishSchool.ModelScale(.59f);
            }
            wakeRoot.gameObject.SetActive(true);
            wakeRoot.SetPositionAndRotation(ship.position,Quaternion.Euler(0,state.yaw,0));
            int available=b.book.offing?.ActiveLaw??0;
            int law=state.hold>0?available:0;
            Vector3 OnWave(float x,float z,float rise)
            {
                var w=wakeRoot.TransformPoint(new Vector3(x,0,z));
                w.y=WaterHeightSampler.Sample(w).height+rise;
                return wakeRoot.InverseTransformPoint(w);
            }
            for(int j=0;j<=16;j++)
            {
                float f=j/16f;
                float x=Mathf.Lerp(.927f,state.edge,f)+.059f*Mathf.Sin(j+Time.time*5.3f);
                outside.SetPosition(j,OnWave(x,-2-4.51f*f,.068f));
                inside.SetPosition(j,OnWave(x-.229f,-2-4.51f*f,.063f));
                trollString.SetPosition(j,OnWave(state.hook*f,-2-4.51f*f,.108f+.834f*(1-f)*(1-f)+(law==1?.162f*f:0)));
            }
            skipper.pin.localPosition=trollString.GetPosition(16);
            skipper.Swim(Time.time,0);
            edgeMarker.localPosition=OnWave(state.edge,-7.77f+.167f*state.bite,law==1?.046f:-.097f);
            edgeMarker.localRotation=Quaternion.Euler(0,law==3?180:0,0);
            instruments.text=$"G   Reel in    Q / E   Trim    H   Hold {state.hold:0.0}s    Edge {state.hook-state.edge:+0.0;-0.0;0} m    Bite {state.bite:0.0} / 5    K   Recall";
            if(available>0)
            {
                string gear=available==1?"Lift":available==2?"Shade":"Reverse";
                instruments.text=$"G   Reel    Q/E   Trim    H   {gear} {state.hold:0.0}s    Edge {state.hook-state.edge:+0.0;-0.0;0} m    Bite {state.bite:0.0}/5    K   Recall";
            }
        }
    }
}
