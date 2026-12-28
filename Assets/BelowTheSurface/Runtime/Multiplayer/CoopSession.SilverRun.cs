using System;
using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        int releasePermit,releaseChoice;
        static string BankName(int sign)=>sign<0?"West":sign>0?"East":"None";
        static Vector3 ForkTarget(SilverRun run,int kind,long ms,float height)
        {
            if(kind==0)return run.Bowl;
            if(kind==1)return run.Track(run.west==1?0:SilverRun.Count-1,ms);
            return run.Bloom(height,ms);
        }
        void AdvanceReserve(DivePlot plot,int id)
        {
            if(plot.run==null || !peers.TryGetValue(id,out var owner))return;
            var run=plot.run;
            var captain=owner.Diver.Profile;
            long ms=FulmarLine.Clock;
            bool grew=run.Grow(captain.Expedition.voyages);
            float pressure=0;
            if(!run.counted && run.Current(ms))
            {
                foreach(var visitor in peers.Values)
                    if(visitor.Harbor.arrived && !visitor.Diver.Health.IsDead && CanVisit(visitor.Diver))
                        pressure+=run.Force(visitor.Diver.Motor.View.position-plot.bed,ms);
            }
            if(!run.Step(pressure,ms) && !grew)return;
            plot.revision++;
            captain.SaveHarbor();nextHarbor=0;
        }
        int KinFocus(Diver d,DivePlot plot)
        {
            var run=plot.run;
            if(run==null || run.offspring==0 || !CanVisit(d))return -1;
            int best=-1;
            float score=-1;
            var view=d.Motor.View;
            for(int j=0;j<run.offspring && j<3;j++)
            {
                var point=plot.bed+run.Kin(j,d.Profile.SeaLevel-plot.bed.y,TideClock);
                var ray=point-view.position;
                if(!Aimed(view,point,4.72f,.981f) || school.Obstructed(view,ray*.92f))continue;
                // Overlapping siblings should not let an already sketched
                // silhouette mask the one still missing from the journal.
                float quality=Vector3.Dot(view.forward,ray.normalized)+((run.notes&(1<<j))==0?1:0);
                if(quality>score){score=quality;best=j;}
            }
            return best;
        }
        void ReserveOrder(int id,Peer peer,DivePlot plot,CoopInput request)
        {
            var d=peer.Diver;
            var captain=d.Profile;
            if(!CanVisit(d) || plot.sepia?.open==true || plot.kind!=2 || id!=request.rescueTarget || captain.Harbor.Cove(request.aquarium)!=plot)return;
            int op=request.slot,n=request.specimen;
            var run=plot.Silver;
            long ms=FulmarLine.Clock;
            float depth=captain.SeaLevel-plot.bed.y;
            var eye=d.Motor.View;
            var at=eye.position-plot.bed;
            string note;
            if(op==66 && n is >=0 and <=2)
            {
                var target=plot.bed+ForkTarget(run,n,ms,depth);
                if((eye.position-target).sqrMagnitude<2.1f*2.1f || !Aimed(eye,target,10.8f,.962f) ||
                    school.Obstructed(eye,(target-eye.position)*.82f) || !run.Frame(ms,n))return;
                note=n==0?"The whole silver wall":n==1?"One marked fish":"Feeding frenzy";
            }
            else if(op==67 && n==0)
            {
                if((at-run.Bloom(depth,ms)).sqrMagnitude>2.73f*2.73f || !run.Intercept(ms))return;
                note=run.choice==1?"Bloom dispersed.":run.choice==2?"Grazers scattered.":"Bait moved into cover.";
            }
            else if(op==68)
            {
                if(n<0 || n>=run.offspring || (run.notes&(1<<n))!=0 || KinFocus(d,plot)!=n)return;
                run.notes|=1<<n;
                note=FamilySheet.Unlocked(run,3)?"Three generations sketched. Compare them in Families.":
                    "Generation "+(n+1)+" sketched. Open Families for the field drawing.";
            }
            else
            {
                if(FieldFocus(d,plot)!=0)return;
                if(op==65)
                {
                    var kept=captain.Harbor.kept?.Find(x=>x?.fish.exhibitId==n);
                    if(!SilverRun.Fry(kept) || request.identity!=kept.fish.specimenId || !Resolve(kept.species))return;
                    if(!captain.ReleaseFry(plot,n,request.identity,depth,out note))
                    {
                        if(note!=null)Tell(id,note);
                        return;
                    }
                    peer.Harbor.card.tankRevision++;
                    nextHarbor=0;
                    Tell(id,note);
                    return;
                }
                else
                {
                    if(!run.Act(op,n,ms,plot.seed))return;
                    note=op==60?"The school is approaching. Steer toward the "+BankName(run.branch).ToLowerInvariant()+" bowl.":"Migration corridor updated.";
                }
            }
            plot.revision++;
            captain.SaveHarbor();nextHarbor=0;
            Tell(id,note);
        }

        string SilverHint((int owner,int index) key,DivePlot site,bool pressed)
        {
            if(site.kind!=2 || site.sepia?.open==true || key.owner!=MyBerth || site.run==null)return null;
            var run=site.run;
            int kin=KinFocus(local,site);
            var interact="["+local.Interaction.InteractKey+"] ";
            long ms=FulmarLine.Clock;
            var eye=local.Motor.View;
            float height=local.Profile.SeaLevel-site.bed.y;
            if(kin>=0)
            {
                if((run.notes&(1<<kin))!=0)return "Ribbon family   ·   "+FamilySheet.LengthCm(kin)+" cm   ·   See Families for the sketch";
                if(pressed)PlotCommand(key.index,site,68,kin);
                return interact+"Sketch returning family "+(kin+1);
            }
            if(!run.Current(ms))return null;
            int phase=run.Stage(ms);
            for(int i=0;i<3;i++)
            {
                if((run.result&(1<<i))!=0 || i==0 && (!run.Whole || run.Age(ms)<29 || run.Age(ms)>36) ||
                    i==1 && (!run.Marked || run.Age(ms)<27 || run.Age(ms)>36) || i==2 && phase!=4)continue;
                var target=site.bed+ForkTarget(run,i,ms,height);
                if((eye.position-target).sqrMagnitude<2.1f*2.1f || !Aimed(eye,target,10.8f,.962f))continue;
                if(pressed)
                {
                    var image=Expose(eye.GetComponent<Camera>());
                    if(!image)return "Camera unavailable";
                    if(proof)Destroy(proof);
                    proof=image;
                    DiveAudio.Play("Click",.41f);
                    PlotCommand(key.index,site,66,i);
                }
                return interact+"Photograph "+(i==0?"school":i==1?"marked fish":"surface feeding")+"   ·   M to keep";
            }
            if(phase<=3 && run.choice==0 &&
                (eye.position-site.bed-run.Bloom(height,ms)).sqrMagnitude<2.72f*2.72f)
            {
                if(pressed)PlotCommand(key.index,site,67);
                return interact+(phase==1?"Disperse bloom":phase==2?"Scatter grazers":"Divert bait")+"   ·   Leave it to feed";
            }
            return null;
        }
    }
}
