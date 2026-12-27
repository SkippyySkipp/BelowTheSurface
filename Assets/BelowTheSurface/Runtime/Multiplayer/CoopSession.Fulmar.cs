using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        FulmarView funicular;
        float gorgeCheck;
        int lineStop,braceIndex;
        void DrawGorge(TideVault vault,FarSound site)
        {
            if(!school.Replica && site.gorge is not {revision:>0} && Time.time>=gorgeCheck)
            {
                gorgeCheck=Time.time+43;
                bool Busy(Vector3 point)
                {
                    if(Conflict(point) || site.throat!=default && SeaRange(point,site.throat)<53)return true;
                    foreach(var berth in berths.Values)
                        if(berth.book?.coves!=null)foreach(var c in berth.book.coves)
                            if(c!=null && SeaRange(point,c.bed)<43)return true;
                    return false;
                }
                var place=site.Locate(vault,OceanRenderer.Active,Busy,46,22,13,-6.262f,14.5f);
                if(place!=default){site.gorge=new FulmarLine{at=place,revision=1};site.revision++;SaveCut();}
            }
            if(site.gorge is not {revision:>0} canyon)return;
            float distance=Offing(canyon.at);
            if(funicular!=null && (funicular.at!=canyon.at || distance>172*172))
            {funicular.Remove();funicular=null;}
            if(distance>172*172)return;
            funicular??=new FulmarView(transform,canyon,server);
            funicular.Show(canyon,distance,TideClock);
        }
        int Lever(Diver d,FulmarLine line)
        {
            if(line==null || !CanVisit(d))return -1;
            var eye=d.Motor.View;
            bool See(Vector3 q)
            {
                var ray=q-eye.position;
                return Aimed(eye,q,2.685f,.93f) && !school.Obstructed(eye,ray.normalized*Mathf.Max(.03f,ray.magnitude-.412f));
            }
            long now=FulmarLine.Clock;
            if(line.Snag(now) && See(line.Handle(now)))return 3;
            for(int j=0;j<3;j++)if(See(line.Gauge(j)))return j;
            return -1;
        }
        void LineOrder(int id,Peer peer,CoopInput input,FarSound site)
        {
            var d=peer.Diver;
            var h=d.Profile.Harbor;
            if(site.gorge is not {revision:>0} line || line.revision!=input.revision || d.Health.IsDead ||
                h!=peer.Harbor.card.book || Time.unscaledTime<peer.NextDiveAction || site.seed!=input.aquarium)return;
            int op=input.slot,n=input.specimen;
            if(op==27)
            {
                if(n!=0)return;
                h.Pin(h.passagePin==15?0:15);h.quayRevision++;d.Profile.SaveHarbor();nextHarbor=0;
                peer.NextDiveAction=Time.unscaledTime+.25f;
                return;
            }
            int focus=Lever(d,line);
            if(op is 29 or 38)
            {
                foreach(var p in peers.Values)
                {
                    var rel=p.Diver.Body.position-line.Aisle;
                    if(op==38 && Mathf.Abs(rel.x)<19 && Mathf.Abs(rel.z)<2.17f && rel.y is >-4 and <4 ||
                       op==29 && n is >=0 and <4 && (p.Diver.Body.position-line.Anchor(n/2)-new Vector3(9,-1.14f,-3.816f)).sqrMagnitude<7.5f)
                    {Tell(id,"Have the crew clear the building site.");return;}
                }
            }
            bool failed=op==32 && line.freight==3 && !line.Gentle(line.leg);
            if(!line.Action(op,n,focus,FulmarLine.Clock))return;
            peer.NextDiveAction=Time.unscaledTime+.25f;site.revision++;
            SaveCut();
            Tell(id,op switch
            {
                28=>"Anchor surveyed   ·   "+FulmarLine.Ridge[focus],
                29=>"Cable strung   ·   "+(n%2==1?"Switchback":"Direct"),
                30=>"Ride at the south handle. Hold W facing north. Let go to release.",
                31=>"Guide line freed. Meet the carriage at the next tower.",
                32=>failed?"Shock cracked the mount. Use the switchback for coral.":"Unloaded at "+FulmarLine.Ridge[focus]+".",
                33=>"Carriage recalled. No goods delivered.",
                37=>line.Weak==0?"Pressure test passed.":"Span "+line.Weak+" flexed. Move or add a support.",
                38=>"The Glass Mile is open. Swim through either air curtain.",
                _=>"Layout changed. Run another pressure test."
            });
            if(d==local){DiveAudio.Play(op==31?"ReelSteel":op==37?"HullStress":"Click",.32f);d.Interaction.PlayDiveAction(false);}
        }
        string GorgePrompt(FulmarLine line,bool pressed)
        {
            if(line is not {revision:>0} || local==null || (local.Body.position-line.at).sqrMagnitude>32*32)return null;
            if(line.Inside(local.Motor.View.position))return "Glass Mile   ·   Walk east or west through the air curtain";
            int i=Lever(local,line);
            string key=$"[{local.Interaction.InteractKey}] ";
            if(i==3)
            {
                if(pressed)PortCommand(31,0,line.revision,Wreck.sound.seed);
                return key+"Clear fouled cable";
            }
            if(i<0)
            {
                if(line.Busy && (line.Handle(FulmarLine.Clock)-local.Motor.View.position).sqrMagnitude<7)
                    return "South handle   ·   Hold W facing north to ride   /   Release to let go";
                return null;
            }
            if(!line.Surveyed(i))
            {
                if(i==2 && (line.arrived&1)==0)return "Unload at the saddle first";
                if(pressed)PortCommand(28,i,line.revision,Wreck.sound.seed);
                return key+"Survey   ·   "+FulmarLine.Ridge[i];
            }
            if(pressed){lineStop=i;passagePrompt=false;OpenChapter(3);listingGroup=13;FirstListing();}
            return key+FulmarLine.Ridge[i]+"   ·   Cable railway";
        }
    }
}
