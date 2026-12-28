using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        static string FerryTask(PilotSketch b,FarSound s)=>b.FerryStage(s) switch
        {
            1=>"Wait for the paddle wheels to stop",
            2=>"Choose the passenger or the case",
            3=>PilotSketch.Loads[b.ferryLoad]+"   ·   Follow by boat or swim",
            4=>PilotSketch.Loads[b.ferryLoad]+"   ·   Match its seal",
            _=>"Ring either landing bell to call the ferry"
        };
        static string FerryPrompt(int action,PilotSketch b)=>action switch
        {
            6 or 7=>"Call Oystercatcher   ·   "+PilotSketch.Landings[action-6],
            8 or 9=>"Send   ·   "+PilotSketch.Loads[b.Offered(action-8)]+"   ·   "+PilotSketch.Landings[1-b.ferrySide],
            _=>"Sign for "+PilotSketch.Loads[b.ferryLoad]+"   ·   "+PilotSketch.Seals[action-10]+" seal"
        };
        static Vector3 FerryPlatform(FarSound s,int side)
        {
            Vector3 p=PilotSketch.Wharf(s,side);
            p.y=WaterHeightSampler.Sample(p).height+.264f;
            return p;
        }
        static string FerryReading(Transform eye,PilotSketch b,FarSound s)
        {
            if(!b.FerryOpen(s))return "Oystercatcher   ·   Answer the pilot at Gull Cut";
            int stage=b.FerryStage(s),side=b.ferrySide;
            if(stage==0)side=(eye.position-PilotSketch.Wharf(s,0)).sqrMagnitude<
                (eye.position-PilotSketch.Wharf(s,1)).sqrMagnitude?0:1;
            string timing=stage is 1 or 3?"   ·   "+Mathf.Max(0,Mathf.CeilToInt((b.ferryStart+b.ferryDuration-FulmarLine.Clock)*.001f))+" s":"";
            return PilotSketch.Landings[side]+"   ·   "+FerryTask(b,s)+timing+"   ·   "+SignalBearing(eye,PilotSketch.Wharf(s,side));
        }
        static Vector3 FerryTarget(int action)=>action switch
        {
            6 or 7=>new Vector3(0,.319f,0),
            8=>new Vector3(0,1.09f,-.878f),
            9=>new Vector3(0,.278f,.878f),
            _=>new Vector3(-.322f,.329f,(action-11)*1.199f)
        };
        static int FerryFocus(Diver d,PilotSketch b,FarSound s)
        {
            if(!b.FerryOpen(s) || d.Vitals.HeadUnderwater || !CanTakeSeat(d) || d.Motor.RaftSeat || d.Health.Critical ||
                (d.Body.position-s.teeth).sqrMagnitude>33*33)return 0;
            Transform eye=d.Motor.View;
            int focus=0;
            float closest=.908f;
            Quaternion axes=Quaternion.LookRotation(s.Sightline);
            for(int action=6;action<=12;action++)
            {
                if(!b.FerryAction(s,action))continue;
                int side=action<=7?action-6:b.ferrySide;
                Vector3 delta=FerryPlatform(s,side)+axes*FerryTarget(action)-eye.position;
                if(delta.sqrMagnitude>4.6f*4.6f)continue;
                float dot=Vector3.Dot(delta.normalized,eye.forward);
                if(dot<=closest)continue;
                focus=action;closest=dot;
            }
            return focus;
        }

        sealed partial class PacketView
        {
            Transform wharves,passenger,freight,pilot,gangway;
            readonly Transform[] platforms=new Transform[2],bells=new Transform[2],stamps=new Transform[3];
            readonly Light[] calls=new Light[2];

            void BuildFerry()
            {
                wharves=NewPart("Gull Cut ferry service",root,Vector3.zero);
                Transform Fit(string name,Transform parent,Vector3 point,float size)
                {
                    var part=FoundryPart(name,parent,point);
                    part.localScale=Vector3.one*size;
                    return part;
                }
                Transform Sailor(string title,float size)
                {
                    var body=NewPart(title,wharves,Vector3.zero);
                    Fit("StillwaterKeeper",body,Vector3.zero,1);
                    Fit("StillwaterHelmet",body,Vector3.up*1.47f,1);
                    body.localScale=Vector3.one*size;
                    return body;
                }
                for(int i=0;i<2;i++)
                {
                    var platform=platforms[i]=NewPart(PilotSketch.Landings[i],wharves,Vector3.zero);
                    Fit("StillwaterPontoon",platform,Vector3.zero,1).localScale=new Vector3(.278f,.396f,.639f);
                    bells[i]=Fit("SpratBell",platform,FerryTarget(6),1.61f);
                    var lamp=calls[i]=NewPart("Landing signal",platform,new Vector3(-.353f,.846f,.149f)).gameObject.AddComponent<Light>();
                    lamp.range=2.83f;
                    lamp.color=i==0?new Color(1,.64f,.208f):new Color(.189f,.904f,1);
                }
                for(int i=0;i<3;i++)
                {
                    var seal=stamps[i]=NewPart(PilotSketch.Seals[i]+" seal",wharves,Vector3.zero);
                    if(i==0)Fit("SpratBell",seal,Vector3.up*.33f,1.72f);
                    if(i==1)Fit("MatchbookLens",seal,Vector3.zero,6.43f).localRotation=Quaternion.Euler(0,90,0);
                    if(i==2)
                    {
                        Fit("SwallowWheel",seal,Vector3.up*.336f,.806f).localRotation=Quaternion.Euler(0,0,90);
                        Fit("RedstartPin",seal,Vector3.zero,.65f);
                    }
                }
                pilot=Sailor("Pilot",.91f);
                passenger=Sailor("Passenger",.947f);
                freight=Fit("PuffinCase",wharves,Vector3.zero,1.53f);
                gangway=Fit("MatchbookTray",wharves,Vector3.zero,1);
                gangway.name="Brass boarding ramp";
            }
            void RunFerry(FarSound site,PilotSketch b,float time)
            {
                if(!wharves)BuildFerry();
                if(!wharves.gameObject.activeSelf)wharves.gameObject.SetActive(true);
                int stage=b.FerryStage(site);
                int side=stage==0?0:b.ferrySide;
                var axis=Quaternion.LookRotation(site.Sightline);
                float course=b.Course(site,time);
                var centre=Vector3.Lerp(PilotSketch.Landing(site,0),PilotSketch.Landing(site,1),course);
                centre.y=WaterHeightSampler.Sample(centre).height;
                packet.SetPositionAndRotation(centre,axis*Quaternion.Euler(1.56f*Mathf.Sin(time),0,2.34f*Mathf.Sin(1.7f*time)));
                // A double-ended packet can back out of the cut. Rolling angle is
                // proportional to the water covered, including braking and reverse.
                for(int i=0;i<2;i++)
                {
                    wheels[i].localRotation=Quaternion.Euler(course*30.2f/.674f*Mathf.Rad2Deg,0,0);
                    platforms[i].SetPositionAndRotation(FerryPlatform(site,i),axis);
                    bells[i].gameObject.SetActive(stage==0 || stage==1 && i==side || stage==2 && i!=side);
                    calls[i].intensity=stage!=0 && i!=side?.238f:1.12f+.387f*Mathf.Sin(time*2);
                }
                pilot.SetPositionAndRotation(packet.TransformPoint(new Vector3(.293f,.48f,-1.787f)),
                    packet.rotation*Quaternion.Euler(0,17*Mathf.Sin(time*.61f),0));
                for(int i=0;i<3;i++)
                {
                    stamps[i].gameObject.SetActive(stage==4 && (b.ferryMistakes&1<<i)==0);
                    if(stage==4)stamps[i].SetPositionAndRotation(platforms[side].TransformPoint(
                        FerryTarget(i+10)-Vector3.up*.329f),axis);
                }
                // The two-second transfers happen at rest. Approach the bow
                // along the pontoon before crossing, clear of the paddle boxes.
                float f=stage==3?b.Fraction(time):stage==4?1:0;
                bool unloading=f>.5f;
                bool loading=stage==2;
                float transfer=Mathf.Clamp01(Mathf.Min(f,1-f)*8);
                var pier=platforms[loading || unloading?side:1-side];
                var pierEnd=pier.TransformPoint(new Vector3(-.126f,.063f,1.317f));
                var bowEnd=packet.TransformPoint(new Vector3(.244f,.834f,1.429f));
                var aboard=packet.TransformPoint(new Vector3(-.103f,.492f,1.573f));
                bool lowered=stage>=2 && transfer<1;
                gangway.gameObject.SetActive(lowered);
                if(lowered)
                {
                    var span=pierEnd-bowEnd;
                    float reach=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.887f,1,transfer));
                    var angle=Quaternion.FromToRotation(axis*Vector3.right,span.normalized)*axis;
                    gangway.SetPositionAndRotation(pierEnd-span*(reach*.5f)-angle*Vector3.up*.082f,angle);
                    gangway.localScale=new Vector3(span.magnitude*reach/.386f,2.43f,4.02f);
                }
                for(int kind=0;kind<2;kind++)
                {
                    var item=kind==0?passenger:freight;
                    bool visible=loading || stage>=3 && b.ferryLoad/3==kind;
                    item.gameObject.SetActive(visible);
                    if(!visible)continue;
                    var from=pier.TransformPoint(unloading?new Vector3(.307f,0,0):new Vector3(0,0,FerryTarget(8+kind).z));
                    float step=Mathf.InverseLerp(.857f,1,transfer);
                    Vector3 pos=transfer<.367f?Vector3.Lerp(from,pierEnd,transfer/.367f):
                        transfer<.857f?Vector3.Lerp(pierEnd,bowEnd,(transfer-.367f)/.49f):Vector3.Lerp(bowEnd,aboard,step);
                    float lift=kind==0?.036f*Mathf.Abs(Mathf.Sin(transfer*Mathf.PI*9)):transfer*(1-transfer)*.38f;
                    var turn=unloading?90:-90;
                    var facing=Quaternion.Slerp(axis,axis*Quaternion.Euler(0,turn,0),Mathf.InverseLerp(.244f,.41f,transfer));
                    item.SetPositionAndRotation(pos+Vector3.up*lift,Quaternion.Slerp(facing,packet.rotation,step));
                }
            }
        }
    }
}
