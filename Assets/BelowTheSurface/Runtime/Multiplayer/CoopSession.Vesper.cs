using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        void AdvanceChapel(DivePlot p,int owner)
        {
            var c=p.chapel;
            if(c.page is not (3 or 8) || !peers.TryGetValue(owner,out var peer))return;
            var d=peer.Diver;
            if(!CanVisit(d) || d.Profile.Harbor.coves?.Contains(p)!=true)return;
            var at=d.Motor.View.position-LowChapel.Base(p);
            if(at.sqrMagnitude>81)return;
            if(c.page==8)
            {
                if(!c.recording || c.swim==null)return;
                int count=c.swim.Count;
                c.Record(at);
                if(count==c.swim.Count)return;
            }
            else if(!c.Listen(d.Profile.Optic>0 && d.Profile.OpticOn,FulmarLine.Clock))return;
            p.revision++;nextHarbor=0;
            if(c.page==8 || c.flashes==3)d.Profile.SaveHarbor();
        }
        bool StudyWindow(Transform eye,DivePlot site,int n)
        {
            if(n is <0 or >2 || site.chapel is not {page:>=1 and <=9} c || c.recording)return false;
            Vector3 localSpot=c.Target(site.seed,n);
            if(c.page==5)localSpot=Quaternion.Euler(0,0,c.ListDegrees)*localSpot;
            Vector3 spot=LowChapel.Base(site)+localSpot;
            if(!Aimed(eye,spot,3.16f,.942f))return false;
            Vector3 ray=spot-eye.position;
            return !school.Obstructed(eye,ray*.844f);
        }
        bool ReadRegister(Transform eye,DivePlot site)
        {
            var c=site.chapel;
            if(c?.Passage!=true)return false;
            Vector3 here=eye.position-LowChapel.Base(site)-c.Gangway(site.seed);
            if(Mathf.Abs(here.x)>1.154f || here.z is <2.04f or >4.82f || here.y is <.42f or >2.56f)return false;
            var page=LowChapel.Base(site)+c.Desk(site.seed);
            return Aimed(eye,page,1.95f,.9f) && !school.Obstructed(eye,(page-eye.position)*.85f);
        }
        void ChapelOrder(int id,Peer p,DivePlot site,CoopInput input)
        {
            var d=p.Diver;
            if(id!=input.rescueTarget || d.Profile.Harbor.Cove(input.aquarium)!=site)return;
            int op=input.slot,n=input.specimen;
            if(op!=101 && (!CanVisit(d) || !site.Station || !site.Landed || !site.opened))return;
            var c=site.Chapel;
            var eye=d.Motor.View;
            long ms=FulmarLine.Clock;
            bool desk=FieldFocus(d,site)==0;
            var delta=eye.position-LowChapel.Base(site);
            if(op==100 && !desk || op is 103 or 104 && !desk && delta.sqrMagnitude>100)return;
            if(op==106 && n!=0)
            {
                if(!ReadOutcome(eye,site,n) || !c.RecordOutcome(n))return;
            }
            else if(op==106)
            {
                if(n!=0 || c.Copied(site.seed) || !ReadRegister(eye,site))return;
                c.registers|=1<<c.RegisterKey(site.seed);
            }
            else if(op==102)
            {
                if(!StudyWindow(eye,site,n) ||
                    !c.Observe(n,site.seed,ms,d.Profile.Optic>0 && d.Profile.OpticOn,delta.x))return;
                if(d==local)d.Interaction.PlayDiveAction(false);
            }
            else if(!c.Control(op,n,site.seed,ms))
            {
                if(op==103 && c.page!=0)Tell(id,c.page==6?c.RejectTheory(site.seed,n):LowChapel.Instructions[c.page]);
                return;
            }
            site.revision++;d.Profile.SaveHarbor();nextHarbor=0;
            Tell(id,op switch
            {
                106 when n!=0=>c.Entry,
                106=>c.Mail(site.seed),
                103 when c.page==2=>"Look for the slip north of the arches. Read the new entry by the mast.",
                102 or 103 when c.page==5 && c.Balanced=>c.Alcove==1?
                    "Port alcove   ·   Look behind the left arch.":"Starboard alcove   ·   Look behind the right arch.",
                103 when c.page==6=>c.wreckFiled?c.ModelReport(site.seed):"Cause filed. Turn a port to reconstruct the drift.",
                102 when c.page==6 && c.wreckTurns>0=>c.ModelReport(site.seed),
                103 when c.Passage=>"Cabin open   ·   "+c.PassageHint(site.seed)+"   ·   Follow the lamps",
                101 when n==1=>"Route erased. Recording stopped.",
                101=>"Case closed. Evidence retained.",
                100=>"West shelf   ·   Eight west, four north of the wreck centre.",
                104=>"Backtrack the brass route. Follow the pale lights past the turn.",
                105=>"Reset. Both exits are clear.",
                102 when c.page==9 && c.jets==7=>"Foundation   ·   "+LowChapel.Marks[c.Address(site.seed)]+(c.annex==1?"   ·   Hidden annex":""),
                102 when c.page==5=>c.Weight+" kg lifted. Return the mass in the casebook.",
                102 when c.page is 3 or 8 && c.Complete=>"A second signal. Something is here.",
                102=>c.EvidenceLine(site.seed,n),
                103 when c.page==10=>c.decisions==1?"Survey lamps revealed an older threshold.":c.decisions==2?"The school shelters above the buried doorway.":"Theory withdrawn. A new pair of wrecks.",
                _=>c.Complete?"Evidence filed   ·   "+LowChapel.Files[c.page]:"Ballast returned   ·   "+c.load+" kg"
            });
        }
        string ChapelHint((int owner,int index) key,DivePlot site,bool pressed)
        {
            if(key.owner!=MyBerth || site.chapel is not { } c || !CanVisit(local))return null;
            var eye=local.Motor.View;
            if(c.RecordKey>0 && ReadOutcome(eye,site,c.RecordKey))
            {
                if(c.HasRecord(c.page==5,c.RecordKey))return c.Entry;
                if(pressed)PlotCommand(key.index,site,106,c.RecordKey);
                return "["+local.Interaction.InteractKey+"] Read "+(c.page==5?"the founder’s register":"the slip log");
            }
            if(c.page is <=0 or >=10)return null;
            if((eye.position-LowChapel.Base(site)).sqrMagnitude>169)return null;
            if(c.Passage && ReadRegister(eye,site))
            {
                if(c.Copied(site.seed))return c.Mail(site.seed);
                if(pressed)PlotCommand(key.index,site,106);
                return "["+local.Interaction.InteractKey+"] Copy the last letter";
            }
            if(c.recording)return c.EvidenceLine(site.seed,0)+(c.swim?.Count>=4?"   ·   Turn back in Cases":"   ·   Keep moving");
            // Consecutive markers can line up in the same sight cone. Test
            // the active one first so a previous float cannot steal the input.
            if(c.page==8)
            {
                if(c.copyIndex>=3)return "Stolen course   ·   All three false markers filed.";
                int next=c.copyIndex;
                if(!StudyWindow(eye,site,next))return "Follow the pale lights in order   ·   "+(next+1)+" of 3";
                if(pressed)PlotCommand(key.index,site,102,next);
                return "["+local.Interaction.InteractKey+"] Trace the copy   ·   "+(next+1)+" of 3";
            }
            for(int i=0;i<3;i++)
            {
                if(!StudyWindow(eye,site,i))continue;
                if(c.page==3)
                {
                    long now=FulmarLine.Clock;
                    if(c.selection==1)return "Both locks are lit. Signal filed.";
                    if(!c.heard)return "Flash headlamp   ·   "+c.flashes+" / 3";
                    if(now>=c.echo+3000)return "Signal faded. Reset in Cases.";
                    if(!c.Echoing(now))return c.EvidenceLine(site.seed,0)+"   /   Watch the left light.";
                    if(i!=2)return "Left lock held. Aim at the right lock.";
                    if(!local.Profile.OpticOn || local.Profile.Optic<=0)return "Shine your headlamp on the right lock.";
                }
                if(c.page==7 && (!local.Profile.OpticOn || local.Profile.Optic<=0))return "Use your headlamp";
                if(c.page==6 && c.clues==7)
                {
                    if(c.wreckFiled)return c.ModelReport(site.seed);
                    if(pressed)PlotCommand(key.index,site,102,i);
                    return "["+local.Interaction.InteractKey+"] "+c.ModelHint(site.seed,i);
                }
                if(c.page is 1 or 4 or 6 or 7 && c.Read(i))return c.EvidenceLine(site.seed,i);
                var label=c.page switch
                {
                    1=>"Open port "+(i+1),2=>i==0?"Read reflection":i==1?"Divert current":"Restore flow",
                    3=>"Light both locks",4=>"Lower "+LowChapel.Tests[i],5=>(c.Read(i)?"Return ":"Lift ")+LowChapel.Things[i],
                    6=>i==0?"Read stopped clock":i==1?"Inspect rail":"Trace debris",
                    7=>LowChapel.Patterns[i],_=>"Clear silt"
                };
                if(pressed)PlotCommand(key.index,site,102,i);
                return "["+local.Interaction.InteractKey+"] "+label;
            }
            return null;
        }
    }
}
