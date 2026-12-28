using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        PacketView packet;
        int stormState=-1;
        static int PhaseOfFront()
        {
            var sea=OceanRenderer.Active;
            return sea && sea.vault?.sound is FarSound site && sea.StormStrength>.01f?
                site.StormStage(sea.SquallTime,sea.SquallDuration):0;
        }
        static string StageLabel(int index,bool fastened)=>index switch
        {
            1=>"Lash down the cargo",
            2=>"Sample the moving eye",
            3=>fastened?"Trace the sheltered skate":"Look for the displaced skate",
            _=>"Await the next front"
        };
        static Vector3 SampleSpot(FarSound site,int stage,PilotSketch s)
        {
            var sea=OceanRenderer.Active;
            return site.FrontPoint(stage,sea.SquallTime,sea.SquallDuration,s.Secured(site));
        }
        // Keep the shared clock running even when every diver is outside
        // the view distance. Otherwise returning at the same phase reuses a storm.
        void AdvancePacket(FarSound site,int front)
        {
            if(front>0 && (site.galeSerial<=0 || stormState==0 || stormState>front))
            {
                site.galeSerial=Mathf.Max(1,site.galeSerial+1);
                SaveCut();
            }
            stormState=front;
            long now=FulmarLine.Clock;
            foreach(var pair in peers)
            {
                var d=pair.Value.Diver;
                if(!pair.Value.Harbor.arrived || d?.Profile?.Harbor?.pilotBook is not PilotSketch b || b.world!=site.seed)continue;
                if(b.ResumeFerry(site,now,TideClock) || b.Arrive(site,now,TideClock))
                {b.revision++;d.Profile.Harbor.quayRevision++;d.Profile.SaveHarbor();nextHarbor=0;}
                if(b is not {first:>0,returning:0,safe:1 or 2} || b.Helping ||
                    d.Health.IsDead || !d.Profile.AtHarbor && SeaRange(d.Body.position,site.teeth)<42)continue;
                b.returning=1;b.revision++;d.Profile.SaveHarbor();nextHarbor=0;
            }
        }
        void UpdatePacket(FarSound site)
        {
            if(server || local==null || OwnBerth?.book==null)return;
            int front=PhaseOfFront();
            var h=OwnBerth.book;
            var path=h.Sketch;
            bool show=!local.Profile.AtHarbor && path.world==site.seed && (path.sailed>0 || h.passagePin==12) &&
                (local.Body.position-site.teeth).sqrMagnitude<121*121;
            if(!show)
            {
                if(packet!=null)packet.root.gameObject.SetActive(false);
                return;
            }
            packet??=new PacketView(transform);
            packet.Run(site,path,TideClock,h.passagePin==12?front:0);
        }
        static int PacketFocus(Diver d,PilotSketch trail,FarSound s)
        {
            if(d==null || d.Health.IsDead || d.Profile.AtHarbor || d.Profile.OverLimit ||
               d.Motor.IsSwimming && d.Vitals.OxygenNormalized<.19f ||
               d.Motor.InGuardianAttack || d.Motor.Carried || d.Motor.Carrying ||
               d.Motor.Struggling || !d.Motor.enabled || s.teeth==default || trail.world!=s.seed)return 0;
            var eye=d.Motor.View;
            if(d.Profile.Harbor.passagePin==12)
            {
                int phase=PhaseOfFront();
                if(phase==0 || s.galeSerial<=0 || (trail.InStorm(s)&(1<<(phase-1)))!=0)return 0;
                if(phase==3 && !d.Vitals.HeadUnderwater)return 0;
                if(Aimed(eye,SampleSpot(s,phase,trail),phase==2?6.2f:4.1f,.896f))return 2+phase;
                return 0;
            }
            for(int i=1;i<=2;i++)
                if(trail.Available(i,Now) && (i==1?!d.Vitals.HeadUnderwater:d.Vitals.HeadUnderwater) &&
                   Aimed(eye,trail.Job(s,i,trail.leg),4.55f,.91f))return i;
            return FerryFocus(d,trail,s);
        }
        string PacketPrompt(FarSound site,bool pressed)
        {
            var trail=OwnBerth.book.pilotBook;
            if(trail==null)return null;
            int which=PacketFocus(local,trail,site);
            if(which==0)return null;
            if(which>=6)
            {
                if(pressed)PortCommand(25,which,trail.revision,trail.FerryStage(site));
                return $"[{local.Interaction.InteractKey}] "+FerryPrompt(which,trail);
            }
            if(pressed)PortCommand(25,which,trail.revision,which>2?site.galeSerial:trail.leg);
            string text=which>2?StageLabel(which-2,trail.Secured(site)):trail.Helping?trail.Instruction:
                which==1?trail.first==0?"Help the ferry":"Attach a tow":trail.first==0?"Follow the skate":"Lift the trap";
            return $"[{local.Interaction.InteractKey}] "+text;
        }
        void PacketOrder(int id,Peer p,CoopInput input,FarSound site)
        {
            var d=p.Diver;
            var h=d.Profile.Harbor;
            var s=h.Sketch;
            if(d.Health.IsDead || d.Motor.InGuardianAttack || site.teeth==default || h!=p.Harbor.card.book ||
                input.revision!=s.revision || Time.unscaledTime<p.NextDiveAction)return;
            p.NextDiveAction=Time.unscaledTime+.32f;
            int which=input.specimen;
            string outcome;
            if(input.slot==24)
            {
                if(which is not (12 or 13 or 16) || s.sailed==0 || s.world!=site.seed || which==16 && !s.FerryOpen(site))return;
                h.Pin(h.passagePin==which?0:which);
                outcome=h.passagePin==0?"Bearing cleared.":which==12?"Now tracking the weather at Ship’s Teeth.":
                    which==16?"Gull Cut   ·   Oystercatcher service.":"Two calls on the shoal.";
            }
            else if(input.slot==25 && which is >=6 and <=12 && input.aquarium==s.FerryStage(site) &&
                PacketFocus(d,s,site)==which)
            {
                outcome=s.CargoAction(site,which,FulmarLine.Clock,TideClock);
                if(outcome==null)return;
                h.Pin(16);
                if(d==local){d.Interaction.PlayDiveAction(false);DiveAudio.Play("LiftRatchet",.32f);}
            }
            else if(input.slot==25 && which is >=1 and <=5 && PacketFocus(d,s,site)==which)
            {
                if(which>2)
                {
                    if(!s.Sample(site,which-2,input.aquarium))return;
                    outcome=site.StormName+"   ·   "+(which==3?"Cargo secure. Watch the eastern pocket in the wake.":
                        which==4?"Pressure recorded. Watch the wake.":s.Secured(site)?"The shelter held.":"Skate found beyond the broken mooring.");
                }
                else
                {
                    if(!s.Answer(site,which,input.aquarium,Now))return;
                    h.Pin(s.Helping?13:0);
                    outcome=s.Helping?s.Instruction:which==1?"Oystercatcher is sailing. Track the ferry at Ship’s Teeth to call her.":"Fresh skate tracks at the feeding ground.";
                }
                if(d==local){d.Interaction.PlayDiveAction(false);DiveAudio.Play(which==1?"LiftRatchet":"EchoBlip",.35f);}
            }
            else return;
            s.revision++;h.quayRevision++;d.Profile.SaveHarbor();nextHarbor=0;
            Tell(id,outcome);
        }
        string PacketReading(Transform eye,PilotSketch path,FarSound s,bool weather)
        {
            if(weather)
            {
                int stage=PhaseOfFront();
                if(stage==0)return "Ship’s Teeth   ·   "+OceanRenderer.Active.Report.Next;
                string name=s.StormName+"   ·   ";
                if((path.InStorm(s)&(1<<(stage-1)))!=0)return name+(stage==1?"Secured. Eye approaching.":stage==2?"Eye sampled. Follow the wake.":"Track recorded.");
                return name+StageLabel(stage,path.Secured(s))+"   ·   "+SignalBearing(eye,SampleSpot(s,stage,path));
            }
            int pick=path.Helping?path.follow:path.first==2?1:2;
            if(!path.Available(pick,Now))return path.safe==3?"Both calls answered":path.returning==0?"Leave the shoal and return later.":
                $"Return to the shoal in {Mathf.Max(0,path.turn-Now):0} s";
            if(path.first==0)return "Ferry above   /   skate below   ·   "+SignalBearing(eye,s.Gap(0)+s.Sightline*5.8f);
            return path.Instruction+"   ·   "+SignalBearing(eye,path.Job(s,pick,path.leg));
        }

        sealed partial class PacketView
        {
            internal readonly Transform root;
            readonly Transform packet,tender,animal,mooring,marker,trap;
            readonly Transform[] wheels=new Transform[2],wings=new Transform[4],pressure=new Transform[6];
            internal PacketView(Transform parent)
            {
                root=NewPart("Crossing",parent,Vector3.zero);
                packet=NewPart("Oystercatcher",root,Vector3.zero);
                FoundryPart("OystercatcherPacket",packet,Vector3.zero);
                for(int i=0;i<2;i++)
                {
                    wheels[i]=NewPart("Paddle",packet,new Vector3(i==0?1.287f:-1.287f,.194f,.124f));
                    FoundryPart("OystercatcherWheel",wheels[i],Vector3.zero);
                }
                tender=NewPart("Towing crew",root,Vector3.zero);
                FoundryPart("WrenHull",tender,Vector3.zero);FoundryPart("WrenMotor",tender,new Vector3(0,.1f,-1.368f));
                animal=NewPart("Thornback",root,Vector3.zero);
                FoundryPart("SkateBody",animal,Vector3.zero);
                for(int k=0;k<2;k++)
                {
                    var joint=wings[k*2]=NewPart("Pectoral",animal,Vector3.zero);
                    joint.localScale=new Vector3(k==0?1:-1,1,1);
                    FoundryPart("SkateRoot",joint,Vector3.zero);
                    var tip=wings[k*2+1]=NewPart("Distal",joint,Vector3.right*.736f);
                    FoundryPart("SkateTip",tip,Vector3.zero);
                }
                trap=FoundryPart("SpratTrap",root,Vector3.zero);
                mooring=FoundryPart("VellumFloat",root,Vector3.zero);
                marker=FoundryPart("VellumFloat",root,Vector3.zero);
                for(int j=0;j<6;j++)
                {
                    var pin=pressure[j]=FoundryPart("VellumFloat",root,Vector3.zero);
                    pin.localScale=Vector3.one*.69f;
                }
            }
            internal void Run(FarSound s,PilotSketch b,float t,int front)
            {
                if(!root.gameObject.activeSelf)root.gameObject.SetActive(true);
                bool weather=front>0;
                bool ferry=(b.safe&1)!=0;
                bool feeding=(b.safe&2)!=0;
                bool boat=!weather && (ferry || b.Available(1,Now));
                bool fish=front==3 || !weather && (feeding || b.Available(2,Now));
                packet.gameObject.SetActive(boat);tender.gameObject.SetActive(boat && !ferry);
                animal.gameObject.SetActive(fish);
                trap.gameObject.SetActive(fish && !weather && !feeding && b.first==1);
                mooring.gameObject.SetActive(boat && !ferry);
                marker.gameObject.SetActive(front==1 || front==2);
                for(int j=0;j<6;j++)pressure[j].gameObject.SetActive(front==2);
                bool service=boat && ferry && b.FerryOpen(s);
                if(service)RunFerry(s,b,t);
                else if(wharves!=null)wharves.gameObject.SetActive(false);
                if(boat && !service)
                {
                    float phase=t*.167f;
                    var point=ferry?s.Gap(0)+s.Sightline*(Mathf.Sin(phase)*19)+s.Beam*(Mathf.Cos(phase)*2.18f):
                        b.Job(s,1,b.leg)+s.Beam*1.42f;
                    var forward=ferry?s.Sightline*(19*Mathf.Cos(phase))-s.Beam*(2.18f*Mathf.Sin(phase)):s.Sightline;
                    point.y=WaterHeightSampler.Sample(point).height;
                    var q=Quaternion.LookRotation(forward);
                    packet.SetPositionAndRotation(point,q*Quaternion.Euler(Mathf.Sin(t)*2,0,3*Mathf.Sin(2*t)));
                    for(int j=0;j<2;j++)wheels[j].localRotation=Quaternion.Euler(t*(ferry?178:32),0,0);
                    if(!ferry)
                    {
                        var aft=point-q*Vector3.forward*5.182f;
                        aft.y=WaterHeightSampler.Sample(aft).height;
                        tender.SetPositionAndRotation(aft,q);
                        mooring.position=b.Job(s,1,b.leg)-Vector3.up*.51f;
                    }
                }
                if(fish)
                {
                    float beat=t*.74f;
                    float size=weather || !feeding?.38f:2.79f;
                    var center=weather?SampleSpot(s,3,b):b.Job(s,2,feeding?2:b.leg);
                    var point=center+s.Beam*(Mathf.Sin(beat)*size)+s.Sightline*(Mathf.Cos(beat)*size)+Vector3.up*(.19f*Mathf.Sin(t));
                    var heading=s.Beam*Mathf.Cos(beat)-s.Sightline*Mathf.Sin(beat);
                    animal.SetPositionAndRotation(point,Quaternion.LookRotation(heading)*Quaternion.Euler(4,0,7*Mathf.Sin(t)));
                    trap.position=center-Vector3.up*.469f;
                    for(int j=0;j<4;j++)wings[j].localRotation=Quaternion.Euler(0,0,(j==2?-1:1)*(j%2==0?17:23)*Mathf.Sin(3*t-1.1f*(j%2)));
                }
                if(front==1 || front==2)
                {
                    var eye=SampleSpot(s,front,b);
                    marker.position=eye-Vector3.up*.511f;
                    if(front==2)for(int j=0;j<6;j++)
                    {
                        var spun=Quaternion.Euler(0,j*60+26*t,0);
                        pressure[j].SetPositionAndRotation(eye+spun*Vector3.forward*4.31f-Vector3.up*.482f,
                            Quaternion.Euler(0,t*31,0));
                    }
                }
            }
        }
    }
}
