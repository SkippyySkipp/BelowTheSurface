#if UNITY_EDITOR
using System;
using BelowTheSurface.Multiplayer;
using UnityEngine;

public partial class HousingCheck
{
    // Exercise the actual action/permission handlers. No DLC flags, Steam
    // calls, profiles, inventory or real saves are involved in these runs.
    void VerifyPelagicCampaigns()
    {
        PackRun Begin(int game,int i)=>new PackRun{game=game,version=1,seed=911+37*i,model=i%27,trial=i>=18};
        void Move(PackRun r,int key,bool owner=true)
        {
            if(!r.Act(key,owner) || !r.Sane)
                throw new InvalidOperationException($"Campaign {r.game} leg {r.leg} phase {r.phase} plan {r.plan} key {key} owner {owner}");
        }
        void Until(PackRun r,Func<bool> reached,int key=-1,bool owner=true)
        {
            for(int n=0;n<225 && !reached();n++)Move(r,key<0?NextStep(r):key,owner);
            if(!reached())throw new InvalidOperationException($"Campaign {r.game} did not reach its next stop.");
        }
        PackRun Continue(PackRun r)
        {
            var saved=r.trial?r:r.WorldCheckpoint();
            var copy=JsonUtility.FromJson<PackRun>(JsonUtility.ToJson(saved));
            if(copy==null || !copy.Sane || copy.version!=r.version)
                throw new InvalidOperationException("Invalid campaign checkpoint "+r.game);
            return copy;
        }
        int wings=0,outcomes=0;
        for(int i=0;i<24;i++)
        {
            var r=Begin(6,i);
            Until(r,()=>r.parkSlot==i%3,2);
            int start=r.Signal,side=i%2,neighbor=(start+1+side)%3;
            int other=i%4<2?r.VisitorRequest:r.VisitorRequest%3+1;
            Until(r,()=>r.first==neighbor,0);Until(r,()=>r.Gallery(neighbor)==other,1);
            Until(r,()=>r.phase==3);
            Until(r,()=>r.third==r.Flow,0,false);Move(r,4,false);
            for(int step=0;step<2;step++)
            {
                Until(r,()=>r.second==r.CareFloor,0,false);
                if(r.phase!=r.CareHeight)Move(r,1,false);
                Move(r,2,false);
            }
            Move(r,3,false);
            Check(!r.Act(1-side,false),"a guided transfer cannot enter the unbuilt wing "+i);
            Move(r,side,false);
            r=Continue(r);
            var cancel=r.CopyRun();Move(cancel,4,false);
            var invalid=r.CopyRun();invalid.first=start;
            Check(cancel.phase==3 && cancel.plan==3 && cancel.first==start && cancel.parkCare==0 &&
                r.InAnnex && r.first==neighbor && !invalid.Sane,"a guide can return from a linked wing without claiming it "+i);
            Until(r,()=>r.second==r.AnnexFloor,0,false);
            if(r.phase!=r.AnnexView)Move(r,1,false);
            bool shelter=r.HasCover;
            Move(r,shelter?3:2,false);
            Check(r.InAnnex && r.parkCare==0,"reject an unsuitable conservation intervention "+i);
            Move(r,shelter?2:3,false);
            r=Continue(r);
            Until(r,()=>r.second==r.Channel,0,false);
            if(r.phase==1)Move(r,1,false);
            Check(r.LinkedTour && r.first==start && r.CanTour,"lead the visitors back to the nursery "+i);
            Move(r,3,false);
            int rooms=(1<<(3*r.parkSlot+start))|(1<<(3*r.parkSlot+neighbor));
            Check((r.visited&511)==rooms && r.CareRecords==2 && r.score==15 && r.leg==1,
                "one tour files two real wings and one fresh link bonus "+i);
            wings|=rooms;outcomes|=shelter?1:2;
            Until(r,()=>r.done);Move(r,0);
            Check(r.CareRecords==(r.trial?0:2),"care records follow the park, trial routes reset "+i);
        }
        Check(wings==511 && outcomes==3,"paired conservation tours cover all nine wings and both interventions");

        int cases=0,loads=0;
        for(int i=0;i<27;i++)
        {
            var r=Begin(7,i);
            Until(r,()=>r.YardHull==i%3,1);
            Until(r,()=>r.Buyer==i/3%3,0);
            if(i%2==1)Move(r,4);
            Move(r,3);Until(r,()=>r.phase==3);
            if(i%3==1)Move(r,3,false);
            Until(r,()=>r.phase==5);
            int fee=r.Fee,caseId=r.FittingId;
            Move(r,2,false);
            var lower=r.CopyRun();Move(lower,4,false);
            var broken=r.CopyRun();broken.frames=497;
            Check(!broken.Sane && lower.frames==0 && lower.tonnage==0 && lower.Strakes==r.Strakes,
                "lower a swinging case without undoing crane work or selling the load "+i);
            Move(r,3,false);
            Check(r.Balancing && !r.SecuredCase && r.tonnage==0,"clamp needs zero offset and speed "+i);
            for(int j=0;j<8 && (r.SlingOffset!=0 || r.SlingSpeed!=0);j++)
            {
                int desired=r.SlingOffset==0?0:-Math.Sign(r.SlingOffset);
                Move(r,1+Math.Sign(desired-r.SlingSpeed),false);
                if(j==0)r=Continue(r);
            }
            Move(r,3,false);
            Check(r.SecuredCase && !r.Act(2,false) && !r.Act(4,false) && r.tonnage==0,
                "the crane operator can clamp once but only the foreman can sell "+i);
            r=Continue(r);
            bool mount=i%2==1;
            if(mount){Move(r,3);Move(r,3);}else Move(r,4);
            Check(r.leg==1 && r.frames==0 && r.tonnage==2+(mount?1:fee) &&
                r.visited==(r.trial?0:1<<caseId),"case follows the actual delivery or installation exactly once "+i);
            cases|=r.visited;loads|=mount?1:2;
        }
        Check(cases==511 && loads==3,"recover nine buyer cases from intact and dismantled ships");

        int silver=0,subjects=0;
        for(int i=0;i<21;i++)
        {
            var r=Begin(8,i);
            Until(r,()=>r.set==i/3%3*3+i%3,0);
            Move(r,3);
            for(int scene=0;scene<r.Span;scene++)
            {
                Until(r,()=>r.first==r.Good,0,false);
                Until(r,()=>r.second==r.Signal,1,false);
                Until(r,()=>r.third==r.ShoalCard(scene),4);
                Until(r,()=>r.phase==1 && r.choice==r.ShoalRig(scene),2,false);
                if(r.Act(3,false))throw new InvalidOperationException("Guest exposed the shot.");
                Move(r,3);
            }
            Check(r.Cutting && r.FestivalCut && !r.Act(3,false),"director owns the silver edit "+i);
            var classic=r.CopyRun();classic.plan=0;
            Check(classic.Sane && !classic.ShoalShot(0),"older films keep the original choreography "+i);
            for(int slot=0;slot<r.Span;slot++)
            {
                Until(r,()=>r.SceneId(r.edit)==r.StoryPosition(slot),0);
                Until(r,()=>r.edit==slot,1);
            }
            r=Continue(r);
            Check(r.SilverCut && r.StoryLinks==r.Span,"each linked cut follows its genre's shot order "+i);
            Move(r,2);
            Check(!r.SilverCut && r.FestivalCut,"a recaption changes continuity without losing rig credit "+i);
            Move(r,2);Move(r,2);
            int before=r.score;
            Move(r,4);r=Continue(r);Move(r,4);
            Check(r.HasReel && r.SilverCut && r.score==before+19 && r.SilverPrints==(r.trial?0:1),
                "the premiere keeps one film and one festival bonus through replay "+i);
            silver|=(r.journal>>9)&511;subjects|=1<<r.set;
            Move(r,0);
            Check(r.Casting && !r.SilverCut && r.SilverPrints==(r.trial?0:1),"a fresh shot list retains only career prints "+i);
        }
        Check(silver==511 && subjects==511,"silver film edits cover all nine pitches and nine sets");
        bool smooth=true;
        for(int subject=0;subject<3;subject++)for(int scene=0;scene<6;scene++)
        for(int fish=0;fish<9;fish++)for(int frame=0;frame<=32;frame++)
        {
            float u=frame/32f;
            var a=CoopSession.PackVista.SilverFish(subject,scene,fish,u);
            var b=CoopSession.PackVista.SilverFish(subject,scene,fish,u+.002f);
            smooth&=a.sqrMagnitude<10 && (b-a).sqrMagnitude>1e-9f;
        }
        Check(smooth,"every silver shoal shot keeps a bounded trajectory and a nonzero swimming direction");

        int tickets=0;
        for(int i=0;i<21;i++)
        {
            var r=Begin(9,i);r.branch=i%9/3;r.hour=i%3;
            Until(r,()=>r.phase==1 && r.choice==7);
            int place=i<9?1:2;
            int service=r.Service,recipient=r.CarAt(place);
            Move(r,2,false);
            var cancel=r.CopyRun();Move(cancel,3,false);
            Check(cancel.choice==7 && cancel.plan==0 && !r.Act(14,false),
                "cancel a night parcel without losing tickets, pickup belongs to the lead car "+i);
            Until(r,()=>r.second==r.ParcelFor(recipient),2,false);
            Move(r,13,false);
            r=Continue(r);
            Check(r.ParcelRun && !r.Act(13,false) && !r.Act(10+6-place,false),
                "parcel stays in hand at the wrong passenger after reconnect "+i);
            Move(r,13+place,false);
            Check(r.DeliveredParcel && !r.Act(13+place,false),"a night parcel cannot be handed over twice "+i);
            Move(r,3,false);
            if(place==1)Check(r.second==r.RailPlatform,"middle passenger sets the points "+i);
            Until(r,()=>r.second==r.RailPlatform,0,false);Move(r,3,false);
            Move(r,3,false);
            Check(r.phase==6 && r.choice==(place==1?0:1<<recipient),"rear passenger contributes only the seal in that car "+i);
            Move(r,3,false);
            var later=r.CopyRun();Move(later,4,true);
            Check(later.visited==0 && later.unanswered==(1<<service) && later.plan==0,"a deferred case earns no favor "+i);
            Move(r,r.Missing,false);
            Check(r.plan==0 && r.leg==1 && r.score==15 && r.visited==(r.trial?0:1<<(service+9*(place-1))),
                "a solved crossing earns one passenger favor "+i);
            tickets|=r.visited;
            Until(r,()=>r.done);Move(r,0);
            Check(r.DeliveryRecords==(r.trial?0:1),"service book survives a new timetable, trial starts clean "+i);
        }
        Check(tickets==262143,"two playable night mail deliveries on every one of the nine services");
    }

    System.Collections.IEnumerator PelagicFrames(UnityEngine.UIElements.VisualElement root,Transform mount)
    {
        using var cabin=new BelowTheSurface.Player.ExpansionCabin(root,mount,null,null);
        PackRun NewTrial(int game)=>new PackRun{game=game,seed=883,version=1,trial=true};
        void Act(PackRun run,int key)
        {
            if(!run.Act(key,true) || !run.Sane)
                throw new InvalidOperationException("Pelagic frame setup failed "+run.game+"/"+run.phase+"/"+key);
        }
        void Seek(PackRun run,Func<bool> ready,int key=-1)
        {
            for(int i=0;i<75 && !ready();i++)Act(run,key<0?NextStep(run):key);
            if(!ready())throw new InvalidOperationException("Pelagic frame did not reach its subject.");
        }
        CoopSession.PackVista Show(PackRun r)
        {
            cabin.Select(r.game);
            Call(cabin,"Show",r,true);
            return (CoopSession.PackVista)Get(cabin,"scene");
        }
        System.Collections.IEnumerator Frame(string name,PackRun r,CoopSession.PackVista scene,int steps,int action)
        {
            Call(cabin,"Refresh",true);
            for(int tick=0;tick<steps;tick++)scene.Draw(r,.1f);
            for(int tick=0;tick<6;tick++)yield return null;
            var keys=(UnityEngine.UIElements.Button[])Get(cabin,"actions");
            var control=keys[action];
            Check(((Camera)Get(cabin,"camera")).enabled && control.enabledSelf && control.worldBound.width>0 &&
                control.worldBound.xMax<=root.worldBound.xMax+1,"visible campaign control "+name);
            EndUI(name);
        }
        var park=NewTrial(6);
        int wing=park.Signal==1?2:1;
        Seek(park,()=>park.first==wing,0);
        Seek(park,()=>park.Gallery(wing)==park.VisitorRequest,1);
        Seek(park,()=>park.phase==3);Seek(park,()=>park.third==park.Flow,0);
        Act(park,4);
        for(int i=0;i<2;i++)
        {
            Seek(park,()=>park.second==park.CareFloor,0);
            if(park.phase!=park.CareHeight)Act(park,1);
            Act(park,2);
        }
        Act(park,3);Act(park,(wing-park.Signal+2)%3);
        Seek(park,()=>park.second==park.AnnexFloor,0);
        if(park.phase!=park.AnnexView)Act(park,1);
        var trail=Show(park);
        trail.VisitPark(park,true);
        if(wing==2)
            for(int i=0;i<(park.phase==2?21:14);i++)trail.PromenadeStep(park,Vector2.right,.1f);
        for(int i=0;i<5;i++)trail.PromenadeStep(park,Vector2.up,.1f);
        Check(trail.ParkReach(park,2) && park.HasCover,"linked wing can be reached on foot");
        yield return Frame("PelagicAnnex",park,trail,12,2);
        var glass=(Camera)Get(cabin,"camera");
        var school=(Transform[])Get(trail,"passengers");
        for(int i=0;i<4;i++)
        {
            var fish=glass.WorldToViewportPoint(school[wing*4+i].position);
            Check(fish.z>0 && fish.x>.05f && fish.x<.95f && fish.y>.05f && fish.y<.95f,
                "linked wing lift frames the school at the requested height "+i);
        }

        var yard=NewTrial(7);
        Seek(yard,()=>yard.phase==5);Act(yard,2);
        var crane=Show(yard);
        yield return Frame("PelagicSling",yard,crane,38,0);

        var film=NewTrial(8);Act(film,3);
        while(!film.Cutting)
        {
            Seek(film,()=>film.first==film.Good,0);
            Seek(film,()=>film.second==film.Signal,1);
            Seek(film,()=>film.third==film.ShoalCard(film.leg),4);
            Seek(film,()=>film.phase==1 && film.choice==film.ShoalRig(film.leg),2);
            Act(film,3);
        }
        Act(film,0);
        var editor=Show(film);
        yield return Frame("PelagicSilver",film,editor,17,3);

        var night=NewTrial(9);
        Seek(night,()=>night.phase==1 && night.choice==7);
        Act(night,2);Act(night,1);Act(night,0);
        var aisle=Show(night);
        aisle.WalkRail(night,true);
        yield return Frame("PelagicMail",night,aisle,12,1);
        int key=aisle.RailKey(night,1);
        Check(key==14 && night.Act(key,false) && night.DeliveredParcel,"physical night mail handoff in car two");
    }
}
#endif
