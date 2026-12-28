using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Multiplayer
{
    internal sealed partial class MeridianStage
    {
        // Explicit shot boundaries. The camera and all actors sample the same clock,
        // including when the player pauses during a cut or skips the scene.
        static readonly float[][] Cuts={
            new[]{13f,25,32,40,48,55,65,78,85,100,115,121,127,135},
            new[]{18f,31,40,53,60,71,80},
            new[]{14f,25,37,50,63,80,93,105},
            new[]{12f,25,36,50,63,75,95},
            new[]{12f,25,42,55,68,80,94,105},
            new[]{18f,35,45,60,67,76,85,95,104,116,125,142,155,165,170,175,183}
        };
        internal float Exposure { get; private set; }

        void Place(string id,bool show,Vector3 at)
        {
            if(!props.TryGetValue(id,out var tr))return;
            if(tr.gameObject.activeSelf!=show)tr.gameObject.SetActive(show);
            if(show)tr.localPosition=at;
        }

        Material scatter;
        GameObject dust;
        // One draw per chapter for suspended silt and glows. Evaluate in camera
        // space from the same playhead as the actors so pausing never drifts.
        void BuildDrift(int chapter)
        {
            dust=Child("Marine snow",root.transform);
            scatter=new Material(Resources.Load<Shader>("LastSignal/SignalDrift"));
            var random=new System.Random(1994+chapter);
            float Unit()=>(float)random.NextDouble();
            const int motes=1490;
            int count=motes+(chapter==2?1:chapter==3 || chapter==5?24:0);
            var points=new Vector3[count*4];
            var corners=new Vector2[points.Length];
            var seeds=new Vector2[points.Length];
            var indices=new int[6*count];
            for(int i=0;i<count;i++)
            {
                bool glow=i>=motes;
                float angle=(i-motes)*PI/12;
                var p=glow?(chapter==2?V(.85f,1.07f,-.66f):V(4*Cos(angle),4+4*Sin(angle),-.77f)):
                    V(20*Unit()-10,11*Unit()-1,39*Unit()-22);
                var seed=glow?new Vector2(-1-i,chapter==2?.58f:1.37f):
                    new Vector2(126*Unit(),.009f+.028f*Unit());
                int start=i*4;
                for(int j=0;j<4;j++)
                {
                    points[start+j]=p;
                    corners[start+j]=new Vector2(j==0 || j==3?-1:1,j<2?-1:1);
                    seeds[start+j]=seed;
                }
                int k=6*i;
                indices[k]=indices[k+3]=start;
                indices[k+1]=start+1;
                indices[k+2]=indices[k+4]=start+2;
                indices[k+5]=start+3;
            }
            var mesh=new Mesh {name="Suspension",vertices=points,uv=corners,uv2=seeds,triangles=indices};
            mesh.bounds=new Bounds(Vector3.zero,V(28,28,52));
            meshes.Add(mesh);
            dust.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=dust.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=scatter;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void Direct(int chapter,float t)
        {
            bool deep=chapter is 2 or 3 || chapter==5 && (t<35 || t>=183) || chapter==0 && t>=127;
            bool chamber=chapter==5 && t>=35 && t<155;
            bool desk=chapter==0 && (t>=13 && t<25 || t>=55 && t<115) ||
                chapter==1 && t>=18 && t<80 || chapter==4 && t>=12 && t<105;
            bool surface=!deep && !chamber;
            bool home=chapter==5 && surface;
            bool reveal=chapter==5 && t>=125 && t<155;
            bool arch=chapter==3 || chapter==5 && t<155;
            float drift=Sin(t*.28f);
            float E(float a,float b)=>Ease(t,a,b);
            int shot=0;
            Exposure=1;
            foreach(float cut in Cuts[chapter])
            {
                if(t>=cut)shot++;
                // Cut directly between angles in the same place. Fade only on time or setting changes.
                bool transition=chapter switch {
                    0=>cut is 13 or 25 or 55 or 115 or 127,
                    1 or 4=>cut is 18 or 80 or 12 or 105,
                    5=>cut is 35 or 125 or 155 or 183,
                    _=>false
                };
                if(transition)Exposure=Min(Exposure,SmoothStep(.09f,1,Clamp01(Abs(t-cut)/.46f)));
            }
            var fog=deep?new Color(.024f,.205f,.25f):chamber?new Color(.048f,.099f,.171f):
                chapter==4?new Color(.71f,.39f,.34f):new Color(.8f,.87f,.92f);
            lens.backgroundColor=fog;
            float energy=chapter==2?.58f+.31f*Sin(t*2.6f):chapter==3?E(25,34)*(.58f+.22f*Sin(t*2)):
                arch?.21f+.74f*Window(t,117,126,137,144):0;
            if(dust)
            {
                dust.SetActive(!surface);
                scatter.SetFloat("_Clock",t);
                scatter.SetFloat("_Energy",energy);
            }
            var source=root.transform.position+(chapter==2?V(.85f,1.07f,-.66f):V(0,3.67f,-.73f));
            var emitter=new Vector4(source.x,source.y,source.z,energy*(chapter==2?1:9));
            foreach(var mat in paints.Values)
            {
                mat.SetColor("_Mist",fog);
                mat.SetFloat("_Fog",deep?.087f:chamber?.043f:.004f);
                mat.SetFloat("_Depth",deep?1:chamber?.43f:0);
                mat.SetFloat("_Clock",t);
                mat.SetVector("_Emitter",emitter);
            }
            if(paints.TryGetValue("Ice",out var ice))
                ice.SetFloat("_Glow",chapter==3?.08f+E(25,31)*(1.74f+.48f*Sin(t*2)):1.32f+.54f*Sin(t*2));
            if(paints.TryGetValue("Lamp",out var lamp))
                lamp.SetFloat("_Glow",desk?.85f+1.05f*Pow(Abs(Sin(t*2.3f)),5):1.38f);
            Sail(chapter,t,surface,desk);
            var reaction=ActingAt(chapter,t);
            Captain(chapter,t,surface,reaction);
            Swim(chapter,t,surface,reaction);
            Place("Dock",surface && !desk,V(0,.63f,0));
            Place("Harbor",surface && !desk,V(0,.63f,0));
            Place("Desk",desk,Vector3.up);
            Place("Kit",desk,Vector3.up);
            bool box=desk && chapter==0 && t>=55;
            Place("Case",box,V(-.29f,1,-.29f));
            Place("Lid",box,V(-.29f,1.13f,-.037f));
            if(box)props["Lid"].localRotation=Quaternion.Euler(101*E(56,59)-4*E(59,60)-97*E(76,78),0,0);
            Place("Radio",desk,V(.27f,1,.19f));
            float dial=chapter switch {0=>t-85,1=>t-31,_=>t-42};
            float tune=-.63f+1.34f*Ease(dial,.64f,2.2f)-.55f*Ease(dial,3.41f,4.05f)
                +.14f*Ease(dial,4.39f,4.84f)+.043f*Sin(dial*14)*Window(dial,1,1.5f,4.6f,5.3f);
            Place("Tuner",desk,V(.092f*tune,1,0));
            Place("Knob",desk,default);
            if(!desk)Place("Grip",false,default);
            Place("Photo",desk,Vector3.up);
            if(desk)
            {
                float lift=chapter==4?Window(t,56,60,66,68):chapter==0?Window(t,13,15,23,25):0;
                var knob=props["Knob"];
                var axle=V(.28f,.14f,-.263f);
                knob.localRotation=Quaternion.Euler(0,0,-98*tune);
                knob.localPosition=props["Radio"].localPosition+axle-knob.localRotation*axle;
                var pivot=V(.25f,.04f,-.36f);
                var card=props["Photo"];
                card.localRotation=Quaternion.Euler(-27*lift,0,4*lift);
                card.localPosition=Vector3.up+pivot-card.localRotation*pivot+V(-.042f,.176f,.014f)*lift;
                if(props.TryGetValue("Grip",out var grip))
                {
                    grip.localRotation=card.localRotation*Quaternion.Euler(0,6,0);
                    Place("Grip",lift>0,card.localPosition+card.localRotation*(pivot+V(-.177f,.013f,-.219f))+
                        V(-.038f,-.064f,-.27f)*(1-lift));
                }
            }
            Place("Wreck",true,default);
            Place("Salvage",true,default);
            var recorder=chapter==2?V(.85f,.71f,-.47f):V(0,-.034f,-2);
            Place("Beacon",true,recorder);
            Place("Instrument",true,recorder);
            void Reel(string id,float x,float rate)
            {
                if(!props.TryGetValue(id,out var reel))return;
                var hub=V(x,.154f,-.204f);
                reel.localRotation=Quaternion.Euler(0,0,rate*(Max(0,t-37)-.48f*(1-Exp(-Max(0,t-37)/.48f))));
                reel.localPosition=recorder+hub-reel.localRotation*hub;
            }
            Reel("Takeup",.65f,-87);
            Reel("Supply",.38f,-68);
            Place("Gate",arch,default);
            Place("Vault",arch,default);
            Place("Iris",arch,V(0,4,0));
            Place("Atlas",t>=50 && t<95,V(0,3.84f,-.74f));
            if(arch)
            {
                float open=chapter==5?E(118,133):E(25,48)*.24f;
                props["Iris"].localRotation=Quaternion.Euler(0,0,t*1.14f+open*132);
                props["Iris"].localScale=Vector3.one*(1+open*.47f);
                if(chapter==3)
                {
                    props["Atlas"].localScale=Vector3.one*Max(.004f,E(50,60)*(1-E(90,95)));
                    props["Atlas"].localRotation=Quaternion.Euler(0,17*Sin(t*.31f),t*2);
                }
            }
            Place("Vista",reveal || (deep && chapter!=2),V(0,-.07f,0));
            Place("Reef",reveal || (deep && chapter!=2),V(0,-.07f,0));
            bool passing=reveal || chapter==0 && deep || chapter==5 && t>=183 ||
                chapter==2 && t>=105 || chapter==3 && t>=95;
            float pass=reveal?E(125,155):chapter==0?E(126,151):chapter==2?E(105,120):chapter==3?E(95,105):E(182,196);
            // Keep the wings inside the frame and the head clear of the left-hand title.
            bool titles=chapter==0 || chapter==5 && t>=183;
            var crossing=titles?V(-5+11*Sin(pass*1.48f),3.7f+.47f*drift,8+3*pass):
                V(-7+14*pass,3.1f+.68f*drift,chapter==2?-6:7);
            Place("Ray",passing,crossing);
            if(passing)props["Ray"].localRotation=Quaternion.Euler(3*drift,
                titles?65-24*pass:84+7*drift,9*Sin(pass*PI*2-.72f));

            Vector3 eye,aim;
            float fov=43;
            Vector3 Aboard(float x,float y,float z)=>root.transform.InverseTransformPoint(boat.TransformPoint(V(x,y,z)));
            if(desk)
            {
                bool photo=chapter switch {0=>t<25 || t>=78 && t<85,1=>t>=60 && t<71,4=>t<25 || t>=55 && t<68,_=>false};
                bool letter=chapter==0 && t>=65 && t<78;
                bool chart=chapter==0 && t>=100 || chapter==4 && t>=68 && t<80;
                bool tuning=chapter==1 && shot is 2 or 4 || chapter==4 && shot is 3 or 6;
                aim=photo?props["Photo"].localPosition+props["Photo"].localRotation*V(.25f,.04f,-.36f):
                    letter?V(-.29f,1.04f,-.29f):chart?V(-.62f,1.04f,.319f):tuning?V(.41f,1.257f,-.031f):V(.27f,1.27f,0);
                eye=aim+(photo?V(.08f*drift,.57f,-.333f):letter || chart?V(.096f*drift,chart?.951f:.76f,-.24f):
                    tuning?V(.128f*drift,.07f,-.511f):V(-.21f+.34f*drift,.248f,-1.12f));
                if(chapter==0 && t>=55 && t<65 || chapter==1 && t>=71 || chapter==4 && t>=94)
                {
                    aim=V(-.03f,1.12f,0);
                    eye=V(.39f*drift,2.45f,-1.48f);
                    if(box)
                    {
                        aim=Vector3.Lerp(V(-.29f,1.12f,-.29f),aim,E(58,64));
                        eye=Vector3.Lerp(V(-.46f,1.89f,-1.03f),eye,E(57,64));
                    }
                }
            }
            else if(surface)
            {
                var hull=boat.localPosition;
                if(chapter==0 && t<13)
                {
                    float approach=E(-3,16);
                    eye=Vector3.Lerp(V(13,7.6f,17),V(6.84f,2.42f,6.9f),approach);
                    aim=Vector3.Lerp(V(-1,2.53f,-4),V(1.8f,1,-.85f),approach);
                }
                else if(chapter==0 && t<48)
                {
                    aim=Aboard(-.11f,1.091f,-.12f);
                    eye=t<32?Aboard(-.36f,1.23f,-1.52f+.084f*drift):
                        t<40?Aboard(-1.58f,1.125f,-1.22f):Aboard(-.8f,1.34f,-1.93f);
                    if(t<32)
                    {
                        float up=E(27,30.5f);
                        aim=Vector3.Lerp(Aboard(-.23f,.809f,-.369f),aim,up);
                        eye=Vector3.Lerp(Aboard(-.643f,1.005f,-1.14f),eye,up);
                    }
                    fov=t<32?42:48;
                    if(t>=40)
                    {
                        // Keep the beacon clear of his cap and the awning out of the reply.
                        float close=E(40,47.8f);
                        aim=Aboard(-.065f,1.159f,-.12f);
                        eye=Aboard(-.615f,1.268f,-1.65f+.095f*close);
                        fov=38;
                    }
                }
                else if(home && t>=175)
                {
                    float pull=E(175,179.8f),dive=E(179.8f,183);
                    eye=hull+V(-4-3*pull,3.6f+6*pull,-5-7*pull);
                    eye.y=Lerp(eye.y,-.19f,dive);
                    aim=hull+V(0,.91f-2*dive,0);
                    fov=52;
                }
                else if(home && t>=165)
                {
                    aim=t<170?Aboard(.23f,1.04f,-.049f):Aboard(.494f,1.24f,-.32f);
                    eye=t<170?Aboard(.12f,1.21f,1.54f+.13f*drift):Aboard(.404f,1.31f,.621f+.047f*drift);
                }
                else if(chapter==1 && t<18 || chapter==4 && t<12)
                {
                    float pan=chapter==1?E(0,18):E(0,12);
                    eye=V(12-pan,1.8f+1.1f*pan,8-3*pan);
                    aim=hull+V(-1.24f*(1-pan),.79f,1.55f*(1-pan));
                }
                else
                {
                    bool chase=chapter==0 && t>=121;
                    aim=hull+V(0,.88f,0);
                    eye=chase?hull+Vector3.Lerp(V(-6,3.3f,-7),V(-3,1.5f,-11),E(121,127)):
                        home?hull+V(8,3.18f,7+2*drift):V(10,2.95f,6)+V(1,.33f,.54f)*Max(0,hull.z-4);
                    if(chase)
                    {
                        float dip=E(125,127);
                        eye.y=Lerp(eye.y,-.19f,dip);
                        aim.y-=2.4f*dip;
                    }
                    fov=chase?55:47;
                }
            }
            else if(chapter==2)
            {
                aim=V(-2,1.34f,0);
                eye=V(-4+3*E(0,14),2.61f,-15+6*E(0,14));
                if(t>=14){eye=V(-5+5*E(14,25),1.31f,-5.2f);aim.x=-2;}
                if(t>=25)
                {
                    aim=t<37?V(1,1.42f,-.22f):t<50?V(1.08f,1.061f,-.52f):t<63?V(1.38f,.873f,-.66f):
                        t<80?V(.85f,1.078f,-.47f):t<93?V(.46f,.89f,-.57f):V(1,1.11f,-.52f);
                    eye=aim+V(.27f*drift,.213f,t<37?-2.49f:t<50?-1.44f:t<63?-.57f:t<80?-1.23f:t<93?-.72f:-1.95f);
                    if(t>=105){eye=V(1+drift,2,-2);aim=V(-1,2.91f,-8);}
                }
            }
            else if(chamber && !reveal)
            {
                aim=father.localPosition+V(0,1.71f,0);
                eye=t<45?V(1.36f,1.28f,-5.38f+E(35,45)):
                    t<60?aim+V(.268f+.11f*drift,.143f,-1.27f):
                    t<67?V(-1.23f,1.86f,-3.54f):t<76?V(2.36f,1.24f,-3.1f):
                    t<85?V(1.63f,1.83f,-3.11f):t<95?V(-1.42f,1.68f,-3.52f):
                    t<104?V(-1.89f,1.7f,-4.69f):t<116?V(1.72f,1.77f,-5.94f):V(0,2,-6.85f);
                if(t>=67 && t<95)
                {
                    float approach=E(68,72.3f);
                    aim=V(0,t<76?1.12f+.25f*approach:1.68f,-1.93f-.65f*approach);
                    if(t<76)eye=V(2.53f-.52f*approach,1.22f+.22f*approach,-2.91f-.4f*approach);
                    else eye+=V(.12f*drift,.04f*drift,.23f*drift);
                }
                if(t>=95 && t<104)
                {
                    aim=V(0,1.64f+.16f*E(99,104),-2.54f);
                    eye=V(-2.06f,1.72f,-3.41f-.36f*E(95,104));
                }
                if(t>=104)aim=V(0,2.06f+1.72f*E(104,125),0);
                fov=t>=104?64:t>=67 && t<76?62:46;
            }
            else
            {
                aim=V(0,3.79f,0);
                eye=V(.74f*drift,3.54f,-13);
                if(chapter==5 && t<35)
                    eye=V(t<18?1.09f:-2,3.7f,t<18?-24+8*E(0,18):-16+9*E(18,35));
                else if(reveal)
                {
                    eye=V(.81f*drift,3.7f,-11+16*E(125,155));
                    aim=V(0,4,14);
                }
                else if(chapter==3)
                {
                    eye=V(drift*1.7f,3.52f,t<12?-24+6*E(0,12):t<25?-16+5*E(12,25):t<50?-10:t<95?-7:-13);
                    if(t>=25 && t<36){eye=V(.43f,.731f,-3.86f);aim=V(0,.41f,-2);}
                    if(t>=63 && t<75){eye=V(-3,3.48f,-4.26f);aim=V(0,3.85f,-.74f);}
                }
                else
                {
                    aim=V(0,2.55f,9);
                    eye=V(drift*1.42f,4.5f-1.45f*pass,-5+8*pass);
                    if(titles)
                    {
                        eye=V(-1.4f+.8f*drift,6.7f-2.9f*pass,-9.8f+5.4f*pass);
                        aim=V(.72f*pass,3.5f,9);
                        fov=47;
                    }
                }
            }
            lens.transform.localPosition=eye;
            lens.transform.localRotation=Quaternion.LookRotation(aim-eye);
            lens.fieldOfView=fov;
        }
    }
}
