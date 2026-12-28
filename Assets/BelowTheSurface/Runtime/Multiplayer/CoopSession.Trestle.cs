using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        internal sealed partial class PackVista
        {
            readonly Transform space;
            readonly Material sky;
            readonly Transform horizon;
            readonly Camera lens;
            internal readonly int game;
            readonly Transform[] joint=new Transform[6],piston=new Transform[6],toe=new Transform[6],canvas=new Transform[4];
            readonly Vector3[] fixedFeet=new Vector3[6];
            Transform crown,market,rocks,load,pilot;
            float angle,reach,walk,fold;
            int prior,travelState;
            readonly int type,layout,style;
            float spin;
            internal PackVista(Transform room,Camera camera,PackRun r)
            {
                space=room;lens=camera;game=r.game;design=r.model;type=r.Type;layout=r.Layout;style=r.Style;
                prior=r.leg;travelState=r.phase;
                if(!lens)
                {
                    RaiseMarket(r);
                    return;
                }
                lens.fieldOfView=36;lens.farClipPlane=90;
                sky=StudioSky(lens,game==2 || game==7?2:game==3 || game==5?1:0);
                horizon=lens.transform.GetChild(lens.transform.childCount-1);
                var sun=keyLight=NewPart("Shaft",room,new Vector3(-3.8f,6.93f,-5.72f)).gameObject.AddComponent<Light>();
                sun.color=new Color(1,.799f,.57f);sun.range=21;sun.intensity=62;
                var fill=rimLight=NewPart("Backscatter",room,new Vector3(4.37f,3.25f,2.732f)).gameObject.AddComponent<Light>();
                fill.color=new Color(.243f,.801f,1);fill.range=15;fill.intensity=31;
                if(game==0)RaiseMarket(r);
                else BuildSet(r);
                Draw(r,0);
            }
            Transform Fit(string name,Transform parent,Vector3 pos,float size=1,float yaw=0)
            {
                var part=FoundryPart(name,parent,pos);
                part.localScale=Vector3.one*size;
                part.localRotation=Quaternion.Euler(0,180+yaw,0);
                return part;
            }
            void Aim(Vector3 eye,Vector3 focus)
            {
                lens.transform.localPosition=eye;
                lens.transform.LookAt(space.TransformPoint(focus));
            }
            static Vector3 Socket(int i)=>new((i<3?-1:1)*(i%3==1?2.681f:2.232f),-.316f,(i%3-1)*2.413f);
            void RaiseMarket(PackRun r)
            {
                angle=r.List*8;
                fold=r.second;
                crown=NewPart("Trim",space,Vector3.up*1.32f);
                Fit("TrestleCrown",crown,Vector3.zero);
                market=NewPart("Stalls",crown,Vector3.zero);
                for(int i=0;i<4;i++)
                {
                    float side=i<2?-1:1;
                    var bench=stands[i]=NewPart("Vendor",market,new Vector3(side*(layout==2?1.636f:1.428f),.027f,(i%2*2-1)*1.529f));
                    bench.localRotation=Quaternion.Euler(0,side*(layout==1?74:90),0);
                    Fit("TrestleStall",bench,Vector3.zero);
                    canvas[i]=Fit("TrestleCover",bench,Vector3.up*1.359f);
                    if(style>0 && (i+style)%2==0)TintStudy(canvas[i],style==1?38:25);
                }
                pilot=Fit("TrestlePilot",market,Vector3.back*1.587f,type==1?.794f:1);
                BuildPromenade(r);
                load=Fit("TrestleRam",crown,new Vector3(0,.28f,-2.716f),.728f);
                load.localRotation=Quaternion.Euler(0,0,90);
                for(int i=0;i<6;i++)
                {
                    joint[i]=Fit("TrestleThigh",space,Vector3.zero);
                    piston[i]=Fit("TrestleRam",space,Vector3.zero);
                    toe[i]=Fit("TrestleFoot",space,Vector3.zero);
                    fixedFeet[i]=new Vector3((i<3?-1:1)*(type==2?4.22f:3.892f),-1.533f,(i%3-1)*2.89f);
                }
                if(!lens)return;
                rocks=NewPart("Fault line",space,Vector3.zero);
                for(int i=0;i<16;i++)
                {
                    var ledge=Fit("CinchWall",rocks,new Vector3(i%2==0?-3.216f:3.216f,-1.74f,(i/2-3)*3.147f),1.36f);
                    TintStudy(ledge,21);
                    var fan=Fit(i%3==0?"NacreFan":"CormorantKelp",rocks,
                        new Vector3(i%2==0?-5.326f:5.769f,-1.817f,(i/2-3)*3.147f),.778f+.143f*Mathf.Cos(i));
                    TintStudy(fan,i%3==0?33:37);
                }
                for(int i=0;i<6;i++)Fit("OspreyStack",rocks,new Vector3(2.64f*(i-2.51f),-2.37f,7.845f+Mathf.Cos(i)),.57f+.226f*Mathf.Sin(i*8));
            }
            // Two rigid links with a fixed-length upper arm. Compute the knee in the plane facing outboard.
            static Vector3 Knee(Vector3 socket,Vector3 pad,float side,float length)
            {
                var chord=pad-socket;
                float span=Mathf.Max(.01f,chord.magnitude);
                var axis=chord/span;
                Vector3 pole=Vector3.ProjectOnPlane(new Vector3(side,1.644f,0),axis).normalized;
                float reach=Mathf.Clamp((span*span+2.042f*2.042f-length*length)/(2*span),-2.042f,2.042f);
                return socket+axis*reach+pole*Mathf.Sqrt(Mathf.Max(0,2.042f*2.042f-reach*reach));
            }
            static void Link(Transform obj,Vector3 a,Vector3 b,float size)
            {
                var bar=b-a;
                obj.localPosition=a;
                obj.localRotation=Quaternion.FromToRotation(Vector3.up,bar.normalized);
                obj.localScale=new Vector3(1,bar.magnitude/size,1);
            }
            void Stride(PackRun r,float dt)
            {
                float t=Time.unscaledTime;
                bool atGate=r.phase!=0;
                if(r.leg!=prior || travelState!=r.phase)
                {
                    if(r.phase==1 || r.leg>prior && !r.done)walk+=1;
                    if(r.leg<prior){reach=walk=0;}
                    prior=r.leg;travelState=r.phase;
                }
                reach=Mathf.MoveTowards(reach,walk,dt*.611f);
                angle=Mathf.MoveTowards(angle,atGate || r.done?0:r.List*8,dt*12.71f);
                fold=Mathf.MoveTowards(fold,r.second,dt*1.76f);
                crown.localRotation=Quaternion.Euler(.83f*Mathf.Sin(t*1.74f),0,angle);
                crown.localPosition=Vector3.up*((type==1?1.027f:1.324f)+.053f*Mathf.Sin(reach*Mathf.PI*4));
                market.localPosition=Vector3.left*(.0054f*angle);
                load.localPosition=Vector3.MoveTowards(load.localPosition,new Vector3((r.first-1)*.779f+.716f,.287f,-2.716f),dt*1.63f);
                for(int j=0;j<4;j++)canvas[j].localScale=new Vector3(1-.173f*fold,1-.791f*fold,1-.883f*fold);
                float cycle=Mathf.Repeat(reach,1);
                if(rocks)rocks.localPosition=Vector3.back*reach*StepLength;
                for(int i=0;i<6;i++)
                {
                    float side=i<3?-1:1;
                    float shift=i%2==1?.5f:0;
                    float u=Mathf.Clamp01((cycle-shift)*2);
                    float lift=.487f*Mathf.Sin(Mathf.PI*u);
                    var pad=fixedFeet[i]+Vector3.up*lift+Vector3.forward*((Mathf.SmoothStep(0,1,u)-cycle)*1.097f);
                    if(!lens)
                    {
                        var point=space.TransformPoint(pad);
                        point.y=Seafloor.Height(point);
                        pad.y=space.InverseTransformPoint(point).y+.226f+lift;
                    }
                    var socket=crown.localPosition+crown.localRotation*Socket(i);
                    float length=Mathf.Max(2.176f,(socket-pad).magnitude-1.824f);
                    var pivot=Knee(socket,pad,side,length);
                    Link(joint[i],socket,pivot,2.042f);
                    Link(piston[i],pivot,pad,2.176f);
                    toe[i].localPosition=pad;
                    toe[i].localRotation=Quaternion.Euler(16*lift,0,side*8*lift);
                }
                float yaw=-.672f+.083f*Mathf.Sin(t*.236f)+spin;
                Promenade(r,dt);
                if(!lens || Walking)return;
                if(r.Council && r.choice>1)
                {
                    // Keep both samples in frame even with angled market rows.
                    Vector3 Sample(float height,float depth)=>space.InverseTransformPoint(
                        stands[3].TransformPoint(new Vector3(0,height,depth)));
                    Aim(Sample(1.168f,-1.713f),Sample(.868f,-.266f));
                    return;
                }
                Aim(new Vector3(14.69f*Mathf.Sin(yaw),4.375f,-14.69f*Mathf.Cos(yaw)),Vector3.up*.163f);
            }
            internal void Orbit(float change){spin+=change;}
            internal void Draw(PackRun run,float dt)
            {
                if(game==0)Stride(run,dt);else UpdateSet(run,dt);
            }
            internal void Dispose(){LeaveDistrict();DisposeSet();RemoveWatchPart(horizon);if(sky)Destroy(sky);}
        }
        static Material StudioSky(Camera lens,float water)
        {
            var quad=GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name="Distant water";
            quad.GetComponent<Collider>().enabled=false;
            quad.transform.SetParent(lens.transform,false);
            float distance=lens.farClipPlane*.8f;
            quad.transform.localPosition=Vector3.forward*distance;
            float h=2.014f*distance*Mathf.Tan(lens.fieldOfView*Mathf.Deg2Rad*.5f);
            quad.transform.localScale=new Vector3(h*lens.aspect,h,1);
            var material=new Material(Resources.Load<Shader>("Haven/PassBackdrop"));
            material.SetFloat("_Salt",water);
            quad.GetComponent<MeshRenderer>().sharedMaterial=material;
            return material;
        }
    }
}
