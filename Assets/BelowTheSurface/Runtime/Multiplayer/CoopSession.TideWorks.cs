using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.UIElements;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        int layoutCode,layoutSeed;
        bool enteringPlan;
        bool SafeWorks(DivePlot plot,bool includeHull)
        {
            if(includeHull && !KeepClear(plot.Pivot))return false;
            foreach(var other in peers.Values)
            {
                var d=other.Diver.Body.position-plot.bed;
                // Include a full upright diver below the frames and the
                // highest stair canopy. Surface traffic is safely above both.
                if(DivePlot.InWorkZone(d))return false;
            }
            return true;
        }
        bool SwimmerAt(Vector3 sensor)
        {
            if(local!=null && (local.Body.position-sensor).sqrMagnitude<9)return true;
            if(school.Replica)
            {
                foreach(var a in avatars.Values)if(a.Body && (a.Body.position-sensor).sqrMagnitude<9)return true;
            }
            else foreach(var p in peers.Values)if((p.Diver.Body.position-sensor).sqrMagnitude<9)return true;
            return false;
        }
        void ProjectLayout(DivePlot site,TideWorks plan)
        {
            if(!plotsAtSea.TryGetValue((MyBerth,yardRow),out var view) || !CanVisit(local) ||
                (local.Body.position-site.bed).sqrMagnitude>21*21)
            {Guide("Swim to this station before viewing the projection.");return;}
            view.ShowWorks(site,0,TideClock,this,(MyBerth,yardRow));
            var lens=NewPart("Survey glass",transform,Vector3.zero).gameObject.AddComponent<Camera>();
            lens.enabled=false;
            bool garden=plan.shape>0;
            var centre=site.bed+(garden?TideWorks.Reef:TideWorks.Offset)+Vector3.up*(garden?1.64f:.941f);
            lens.transform.position=centre+(garden?new Vector3(-2.257f,1.275f,-6.716f):new Vector3(3.72f,3.227f,-4.332f));
            lens.transform.LookAt(centre);
            lens.nearClipPlane=.065f;lens.farClipPlane=88;lens.aspect=16f/9;lens.fieldOfView=50;
            bool before=crop;
            try
            {
                StopViewing();crop=false;
                inspection=Expose(lens);
                if(!inspection)return;
                observing=9;
                ledger.Q("observatory").style.display=DisplayStyle.Flex;
                ledger.Q("house-shop").style.display=DisplayStyle.None;
                ledger.Q<Label>("inhabitant").text=TideWorks.Beds[plan.shape]+"   ·   Mill "+plan.Mill+"   /   Nursery "+(12-plan.Mill);
                ledger.Q<Button>("leave-pool").text="Return to workshop";
                var pane=ledger.Q<Image>("basin");
                pane.scaleMode=ScaleMode.ScaleToFit;pane.image=inspection;
            }
            finally{crop=before;Destroy(lens.gameObject);}
        }
        void PlanField(DivePlot site)
        {
            var line=new VisualElement();line.AddToClassList("line");
            // Retain an overflow character. Truncating a long paste to nine
            // digits can silently turn it into somebody else's valid plan.
            var code=petName=new TextField{maxLength=10};
            code.style.flexGrow=1;code.style.height=38;code.style.fontSize=19;
            var face=code.Q("unity-text-input");
            if(face!=null){face.style.backgroundColor=new Color(.039f,.141f,.184f);face.style.color=new Color(1,.916f,.79f);}
            line.Add(code);
            var button=new Button(()=>
            {
                if(!TideWorks.TryCode(code.value,out var key))
                {Guide("Check the nine digits on your construction plan.");return;}
                code.Blur();layoutSeed=site.seed;layoutCode=key;enteringPlan=false;FirstListing();
            }){text="Project"};
            button.AddToClassList("action");button.AddToClassList("gold");line.Add(button);rows.Add(line);
        }

        sealed partial class CoveView
        {
            Transform rig,bridge,axle,drum,platform,weight,rope,returnRope,shutter,bell;
            Transform[] vanes;
            Material millInk,reefInk,aeration;
            ParticleSystem spray;
            Light lamp;
            LineRenderer[] lines;
            int outputs;
            float stroke=-10f;
            void Machine()
            {
                rig=NewPart("Current workshop",root,TideWorks.Offset);
                Block(rig,new Vector3(0,.208f,0),new Vector3(3.217f,.223f,5.221f));
                Block(rig,new Vector3(0,.674f,-3.121f),new Vector3(.612f,1.371f,.433f));
                for(int s=-1;s<=1;s+=2)
                {
                    Block(rig,new Vector3(1.417f*s,.667f,0),new Vector3(.157f,.662f,4.676f));
                    Block(rig,new Vector3(-1.046f+s*.523f,1.412f,2.686f),new Vector3(.20f,2.46f,.194f));
                }
                Block(rig,new Vector3(-.761f,.982f,1.806f),new Vector3(1.181f,1.29f,1.145f));
                if(server)return;
                Transform Moving(string part,Vector3 localAt,Transform parent=null)
                {
                    var pivot=NewPart(part,parent?parent:rig,localAt);
                    FoundryPart(part,pivot,Vector3.zero);
                    return pivot;
                }
                FoundryPart("SluiceConsole",rig,new Vector3(0,0,-3.121f));
                FoundryPart("SluiceBed",rig,Vector3.zero);
                FoundryPart("SluiceHoist",rig,new Vector3(-1.046f,.173f,2.686f));
                vanes=new Transform[3];
                for(int j=0;j<3;j++)vanes[j]=Moving("SluiceBaffle",new Vector3(0,.38f,(j-.98f)*.864f));
                axle=Moving("SluiceWheel",new Vector3(-.761f,.99f,1.806f));
                drum=Moving("SluiceReel",new Vector3(-1.046f,2.426f,2.686f));
                platform=Moving("SluiceBasket",Vector3.zero);
                weight=Moving("SemaphoreWeight",Vector3.zero);
                rope=Moving("SemaphoreCord",Vector3.zero);
                returnRope=Moving("SemaphoreCord",Vector3.zero);
                bridge=Moving("SemaphoreBridge",new Vector3(.803f,.257f,2.546f));
                shutter=Moving("SemaphoreGate",Vector3.up*.749f,bridge);
                bell=Moving("SemaphoreBell",new Vector3(-.461f,2.394f,-.224f),bridge);
                lamp=NewPart("Pilot light",bridge,new Vector3(.513f,2.307f,-.426f)).gameObject.AddComponent<Light>();
                lamp.color=new Color(.44f,.982f,.827f);
                lamp.range=4.66f;
                spray=NewPart("Venturi jet",bridge,new Vector3(.298f,.286f,-.357f)).gameObject.AddComponent<ParticleSystem>();
                spray.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=spray.main;main.playOnAwake=false;main.startLifetime=1.32f;
                main.startSize=new ParticleSystem.MinMaxCurve(.021f,.081f);
                main.startSpeed=new ParticleSystem.MinMaxCurve(.08f,.39f);main.maxParticles=54;
                var shape=spray.shape;shape.shapeType=ParticleSystemShapeType.Sphere;shape.radius=.119f;
                var flow=spray.velocityOverLifetime;flow.enabled=true;flow.y=1.6f;
                var rate=spray.emission;rate.rateOverTime=36;
                aeration=new Material(Resources.Load<Shader>("DiveBubbles"));
                spray.GetComponent<ParticleSystemRenderer>().sharedMaterial=aeration;
                millInk=new Material(Resources.Load<Shader>("Haven/PloverLight"));
                millInk.SetColor("_Tint",new Color(1,.391f,.041f,1.192f));
                reefInk=new Material(millInk);
                reefInk.SetColor("_Tint",new Color(.052f,.966f,.729f,1.25f));
                lines=new LineRenderer[12];
                for(int j=0;j<lines.Length;j++)
                {
                    var line=lines[j]=NewPart("Tracer",rig,Vector3.zero).gameObject.AddComponent<LineRenderer>();
                    line.useWorldSpace=false;line.enabled=false;
                    line.positionCount=31;line.startWidth=.12f;line.endWidth=.077f;
                }
            }
            void Ribbons(TideWorks w,float time,double now)
            {
                bool on=w.tracing>now;
                for(int i=0;i<12;i++)
                {
                    var line=lines[i];line.enabled=on;
                    if(!on)continue;
                    line.sharedMaterial=i<w.Mill?millInk:reefInk;
                    float x=0;
                    for(int k=0;k<=30;k++)
                    {
                        int part=Mathf.Min(3,k/7);
                        int split=TideWorks.Flow(w.sluices,w.ebb,part);
                        float target=i<split?-1.147f+1.031f*(i+.5f)/split:
                            .116f+1.031f*(i-split+.5f)/(12-split);
                        x=k==0?target:Mathf.Lerp(x,target,.36f);
                        float y=.666f+.033f*Mathf.Sin(.53f*i+.743f*k-time*3.421f);
                        float z=(k*.143f-2.16f)*(w.ebb?-1:1);
                        line.SetPosition(k,new Vector3(x+.012f*Mathf.Cos(.718f*k-time*4.04f),y,z));
                    }
                }
            }
            static void DrawCord(Transform stringer,Vector3 start,Vector3 end)
            {
                var d=end-start;
                stringer.localPosition=start;
                stringer.localRotation=Quaternion.FromToRotation(Vector3.up,d.normalized);
                stringer.localScale=new Vector3(1,Mathf.Max(.015f,d.magnitude),1);
            }
            void RunMachine(TideWorks w,double now,float phase,float time,bool near)
            {
                for(int i=0;i<3;i++)
                {
                    int cut=w.Gate(i);
                    vanes[i].gameObject.SetActive(cut!=0);
                    var direction=Quaternion.Euler(0,cut==1?-48:cut==2?48:90,0);
                    vanes[i].localRotation=Quaternion.RotateTowards(vanes[i].localRotation,direction,366*Time.deltaTime);
                }
                axle.Rotate(Vector3.right,w.Mill*(w.ebb?11:-11)*Time.deltaTime,Space.Self);
                float t=w.Travel(now);
                drum.localRotation=Quaternion.Euler(0,0,-434*t);
                platform.localPosition=new Vector3(-1.046f,.368f+t*1.196f,2.226f);
                weight.localPosition=new Vector3(-1.309f,1.837f-t*1.196f,2.951f);
                weight.localScale=new Vector3(1,.57f+.412f*w.extra,1);
                DrawCord(rope,platform.localPosition+Vector3.up*.706f,drum.localPosition+new Vector3(.146f,0,-.157f));
                DrawCord(returnRope,weight.localPosition+Vector3.up*.091f,drum.localPosition+new Vector3(-.158f,0,.15f));
                Ribbons(w,time,now);
                int active=w.Signals(w.Read(near,phase,(long)now));
                shutter.localPosition=Vector3.MoveTowards(shutter.localPosition,Vector3.up*((active&1)!=0?1.523f:.749f),Time.deltaTime*1.39f);
                lamp.intensity=(active&2)!=0?2.463f:0;
                if((active&4)!=0 && (outputs&4)==0){DiveAudio.Play("Bell",.28f,bell.position);stroke=time;}
                // A replay or rejoined clock can precede the last strike.
                // Discard it before evaluating the damped swing.
                if(time<stroke)stroke=-10f;
                float age=time-stroke;
                bell.localRotation=age>=0f && age<5f?
                    Quaternion.Euler(0,0,22*Mathf.Sin(age*13)*Mathf.Exp(-2*age)):Quaternion.identity;
                if((active&8)!=0 && !spray.isPlaying)spray.Play();
                if((active&8)==0 && spray.isEmitting)spray.Stop();
                outputs=active;
            }
            internal void ShowWorks(DivePlot plot,float distance,float time,CoopSession game,(int,int) id)
            {
                bool active=plot.Landed && plot.Station;
                if(active && !rig)Machine();
                if(rig && rig.gameObject.activeSelf!=active)rig.gameObject.SetActive(active);
                if(active)
                {
                    var settings=plot.Workshop;
                    float phase=TideWorks.Pass(time,plot.seed);
                    double now=System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()*.001;
                    if(!server && distance<64*64)
                    {
                        if(!skate)Reserve(time,0);
                        skate.gameObject.SetActive(true);
                        skate.localPosition=TideWorks.Offset+TideWorks.SkateAt(phase);
                        skate.localRotation=Quaternion.LookRotation(new Vector3(2.62f*Mathf.Cos(phase),.582f*Mathf.Cos(phase*2),-2.335f*Mathf.Sin(phase)))*
                            Quaternion.Euler(0,0,9*Mathf.Sin(phase));
                        for(int i=0;i<4;i++)fins[i].localRotation=Quaternion.Euler(0,0,(i>=2?-1:1)*(16+8*(i%2))*Mathf.Sin(time*3.15f-i%2*.98f));
                        RunMachine(settings,now,phase,time,game.SwimmerAt(bridge.position+Vector3.up));
                    }
                    else if(!server)
                    {
                        if(spray.isPlaying)spray.Stop();
                        // No suspended dye or test lights left on the far
                        // model after a timed test expires out of range.
                        if(lines[0].enabled)foreach(var line in lines)line.enabled=false;
                        if(lamp.intensity>0)lamp.intensity=0;
                    }
                }
                ShowGarden(active?plot.Workshop:null,distance,game,id,plot);
            }
        }
    }
}
