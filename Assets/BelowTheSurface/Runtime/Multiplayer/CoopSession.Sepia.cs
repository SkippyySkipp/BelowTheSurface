using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        int testSide;
        static string TrialName(int k)=>k switch {0=>"Shade west",1=>"Shade east",2=>"Jet west",_=>"Jet east"};
        static string Evidence(int k)=>k switch {0=>"Fresh tooth chips",1=>"The hinge is still open",_=>"The fresh trail led here"};
        static bool QuietWatch(Diver d,DivePlot plot)
        {
            var animal=plot.Hunter;
            var point=animal.Sign(plot,4+animal.stake);
            var eye=d.Motor.View;
            float dist=(eye.position-point).sqrMagnitude;
            return dist>1.61f*1.61f && Aimed(eye,point,4.15f,.917f);
        }
        void CheckSepia(DivePlot site,int id)
        {
            if(site.sepia is not {open:true} hunt || !peers.TryGetValue(id,out var peer))return;
            long ms=FulmarLine.Clock;
            if(!hunt.Waiting && (hunt.began<=0 || hunt.left+hunt.right>0 || hunt.Running(ms)))return;
            var d=peer.Diver;
            int state=hunt.Waiting?hunt.Watch(ms,CanVisit(d) && QuietWatch(d,site)):0;
            bool report=hunt.Measure(ms);
            if(state==0 && !report)return;
            site.revision++;
            d.Profile.SaveHarbor();nextHarbor=0;
            if(report && hunt.observers!=null)
            {
                foreach(int observer in hunt.observers)
                {
                    if(!peers.TryGetValue(observer,out var guest) || observer==id || !guest.Harbor.arrived ||
                        !CanVisit(guest.Diver) || (guest.Diver.Body.position-site.bed).sqrMagnitude>20*20)continue;
                    int pick=hunt.Prediction(observer);
                    Tell(observer,$"West {hunt.left}   ·   East {hunt.right}   ·   "+
                        (pick<=0?"Study witnessed.":pick==(hunt.left>hunt.right?1:2)?"Prediction confirmed.":"The other reef drew more visits."));
                }
            }
            Tell(id,state switch
            {
                1=>"Broadclub cuttlefish. Watch the skin change at the seam.",
                -2=>"Stale shells. Trace the first pair again.",
                -1=>"Keep the stone in sight from two to four metres.",
                _=>$"West {hunt.left}    East {hunt.right}   ·   "+(hunt.repeat==1?"Repeat this condition to publish a tip.":"Observations reproduced.")
            });
        }
        int ShellFocus(Diver d,DivePlot plot)
        {
            if(!CanVisit(d) || plot.kind!=2 || plot.sepia is not {open:true} hunt)return -1;
            var eye=d.Motor.View;
            long ms=FulmarLine.Clock;
            if(hunt.Found)
            {
                var animal=hunt.Animal(plot,ms);
                if(Aimed(eye,animal,5.35f,.962f) && !school.Obstructed(eye,(animal-eye.position)*.71f))return 6;
                return -1;
            }
            for(int j=hunt.marks*2;j<hunt.marks*2+2;j++)
            {
                var mark=hunt.Sign(plot,j);
                float range=hunt.marks==2?4.15f:2.83f;
                if(Aimed(eye,mark,range,.924f) && !school.Obstructed(eye,(mark-eye.position)*.76f))return j;
            }
            return -1;
        }
        void SepiaOrder(int id,Peer peer,DivePlot site,CoopInput input)
        {
            if(site.kind!=2 || !CanVisit(peer.Diver) || !peers.TryGetValue(input.rescueTarget,out var curator) ||
                !curator.Harbor.arrived || curator.Diver.Profile.Harbor.Cove(input.aquarium)!=site)return;
            int op=input.slot,n=input.specimen;
            bool own=id==input.rescueTarget && peer.Diver.Profile.Harbor.Cove(input.aquarium)==site;
            if(!own && op!=77)return;
            var hunt=site.Hunter;
            var d=peer.Diver;
            var eye=d.Motor.View;
            long ms=FulmarLine.Clock;
            string note;
            if(op==70 && n==0)
            {
                if(FieldFocus(d,site)!=0 || site.run?.Current(ms)==true || !hunt.Open(site.seed,ms))return;
                note="Compare two broken shells northwest of the post.";
            }
            else if(!hunt.open)return;
            else if(op==71)
            {
                if(n<0 || n>5 || ShellFocus(d,site)!=n || n>=4 && (eye.position-hunt.Sign(site,n)).sqrMagnitude<2.64f ||
                    !hunt.Follow(n,ms))return;
                note=hunt.Waiting?"Stay still. Watch the stone for three seconds.":hunt.marks==0?"Old chips. Follow the sand.":hunt.marks==1?
                    "Fresh chips. Find a half-open shell farther north.":hunt.Landing==0?"Fresh chips lead west.":"Fresh chips lead east.";
            }
            else if(op==72 && n==0 && !hunt.Running(ms))
            {
                if(FieldFocus(d,site)!=0)return;
                hunt.open=false;hunt.sitting=0;
                note="The reserve is open for migrations.";
            }
            else if(!hunt.Found || (eye.position-SepiaHunt.Bed(site)).sqrMagnitude>5.87f*5.87f)return;
            else if(op is 73 or 74 && n==0 && !hunt.Running(ms))
            {
                if(op==73)hunt.west=(hunt.west+1)%4;else hunt.east=(hunt.east+1)%4;
                note=SepiaHunt.Stone(hunt.west)+"   /   "+SepiaHunt.Stone(hunt.east);
            }
            else if(op==75 && n==hunt.Design)
            {
                if(ShellFocus(d,site)!=6 || !hunt.Snap(ms))return;
                note="Split disguise   ·   "+HarborLog.Bits(hunt.prints)+" of 12";
            }
            else if(op==76 && n is >=0 and <8)
            {
                if(hunt.west!=hunt.east || !hunt.BeginTest(n/2,n%2,ms))return;
                note=TrialName(hunt.factor)+"   ·   Prediction "+BankName(hunt.predict*2-1);
            }
            else if(op==77 && !own && ShellFocus(d,site)==6 && hunt.Witness(id,n,ms))
            {
                note=hunt.Prediction(id) switch{1=>"West predicted.",2=>"East predicted.",_=>"Study witnessed."};
            }
            else return;
            site.revision++;
            curator.Diver.Profile.SaveHarbor();nextHarbor=0;
            Tell(id,note);
        }
        string SepiaHint((int owner,int index) key,DivePlot site,bool press)
        {
            if(site.sepia is not {open:true} hunt || site.kind!=2)return null;
            int slot=ShellFocus(local,site);
            if(slot<0)return null;
            string action="["+local.Interaction.InteractKey+"] ";
            long ms=FulmarLine.Clock;
            if(hunt.Running(ms))
            {
                if(key.owner!=MyBerth)
                {
                    int prediction=hunt.Prediction(MyBerth);
                    if(prediction<0)
                    {
                        // Aim to either side of the mantle. No secondary key
                        // or movement is required while hovering underwater.
                        var eye=local.Motor.View;
                        int vote=!hunt.Predicting(ms)?0:Vector3.Dot(hunt.Animal(site,ms)-eye.position,eye.right)>0?1:2;
                        if(press)PlotCommand(key.index,site,77,vote,key.owner);
                        return action+(vote==0?"Witness two-reef study":
                            "Predict "+(vote==1?"west":"east")+"   ·   Aim left or right");
                    }
                    return TrialName(hunt.factor)+(prediction==1?"   ·   You picked west":
                        prediction==2?"   ·   You picked east":"   ·   Observing");
                }
                return TrialName(hunt.factor)+"   ·   Counting visits";
            }
            if(key.owner!=MyBerth)return null;
            if(slot<6)
            {
                if(hunt.Waiting)return "Hold the stone in sight";
                if(press)PlotCommand(key.index,site,71,slot);
                return action+(slot>=4?"Watch from 2–4 m":slot%2==hunt.Trail(slot/2)?Evidence(slot/2):"Sand in the hinge");
            }
            if(!hunt.Split(ms))return "Broadclub   ·   K → Coves → Shell game";
            if((hunt.prints&(1<<hunt.Design))!=0)return "Disguise recorded   ·   Change a stone";
            if(press)
            {
                var shot=Expose(local.Motor.View.GetComponent<Camera>());
                if(!shot)return "Camera unavailable";
                if(proof)Destroy(proof);
                proof=shot;DiveAudio.Play("Click",.41f);
                PlotCommand(key.index,site,75,hunt.Design);
            }
            return action+"Photograph split skin";
        }
    }
}
