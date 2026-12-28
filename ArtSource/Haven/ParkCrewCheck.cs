#if UNITY_EDITOR
using System;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.UIElements;

// Installed with TideVaultCheck in the isolated play-mode project.
public partial class HousingCheck
{
    void VerifyParkCrew()
    {
        if(Application.companyName!="UnchartedIsolatedQA")throw new Exception("Disposable QA profile required");
        VerifyConservationAndCutting();
        var mock=new DockFixture{account=(ulong)UnityEngine.Random.Range(305000000,390000000)};
        var shelf=new TidalShelf(mock);
        string key=TidalShelf.Root(mock.account,6)+"voyage";
        if(PlayerPrefs.HasKey(key) || PlayerPrefs.HasKey(key+".previous"))throw new Exception("Expected a fresh gallery account");
        bool Service(PackRun r)
        {
            for(int i=0;i<18 && r.phase!=3;i++)if(!r.Act(NextStep(r),true))return false;
            return r.phase==3 && r.Sane;
        }
        bool Design(PackRun r,int bed,int chairs,int path,bool owner)
        {
            if(r.phase!=4)return false;
            for(int i=0;i<3 && bed!=r.ReefProfile(r.first);i++)if(!r.Act(0,owner))return false;
            for(int i=0;i<3 && chairs!=r.Arrangement;i++)if(!r.Act(1,owner))return false;
            for(int i=0;i<3 && path!=r.SwimRoute;i++)if(!r.Act(2,owner))return false;
            return r.Sane && r.ReefProfile(r.first)==bed && r.Arrangement==chairs && r.SwimRoute==path;
        }
        try
        {
            var r=shelf.Begin(6,false,8,out var owner);
            Check(Service(r),"optional rehearsal uses the existing backstage door");
            int version=r.version;
            Check(!r.Act(2,false) && r.version==version,"visitor cannot open a private design session");
            Check(r.Act(3,true) && r.Act(4,true) && r.Act(4,true) && r.parkCrew &&
                r.Act(3,false) && r.Act(2,false) && r.Act(2,false) && r.phase==4,
                "invitation covers backstage design as well as a new habitat");
            int wing=r.first;
            int[] totals=new int[4];
            bool valid=true;
            for(int i=0;i<27;i++)
            {
                valid&=Design(r,i%3,i/3%3,i/9,false);
                totals[r.Interest]++;
                valid&=r.journal==0 && r.visited==0 && r.ReefProfile((wing+1)%3)==0;
            }
            Check(valid && totals[0]==8 && totals[1]==12 && totals[2]==6 && totals[3]==1,
                "27 guest previews change interest without committing a design");
            Check(r.Act(4,false) && r.phase==3 && r.plan==0 && r.Arrangement==0 && r.SwimRoute==0 &&
                r.ReefProfile(wing)==0,"discard restores the original layout and water circuit");
            Check(r.Act(2,false) && Design(r,2,1,2,false) && r.Act(3,false) &&
                r.ReefProfile(wing)==2 && r.Arrangement==1 && r.SwimRoute==2,
                "authorized co-designer fits bed and site options");
            Check(r.Act(2,false) && Design(r,r.PreferredBed,r.PreferredSeats,r.PreferredRoute,false) &&
                r.Interest==3 && shelf.Save(r,owner),"suspend a recommendation rehearsal");
            r=shelf.Restore(6,out owner);
            Check(r is {phase:4,parkCrew:false,Interest:3} && !r.Act(3,false) && !r.Act(4,false) &&
                r.Act(3,true) && r.phase==3 && r.plan==0,"resumed proposal stays editable by its owner only");
            int bed=r.ReefProfile(wing),chairs=r.Arrangement,path=r.SwimRoute;
            for(int i=0;i<15 && r.leg==0;i++)r.Act(NextStep(r),false);
            Check(r.leg==1 && r.TourSeals==1 && r.Recommended(wing) && !r.parkCrew,
                "visiting guide finishes the tour and earns one recommendation");
            Check(r.Act(2,true) && r.Park==0 && r.ReefProfile(wing)==0 && r.Arrangement==0 && r.SwimRoute==0 &&
                !r.Recommended(wing) && r.Act(2,true) && r.Act(2,true) &&
                r.ReefProfile(wing)==bed && r.Arrangement==chairs && r.SwimRoute==path && r.Recommended(wing),
                "shore layouts and recommendation histories stay separate");
            for(int i=0;i<100 && !r.done;i++)r.Act(NextStep(r),true);
            Check(r.done && r.Act(0,true) && r.round==1 && r.Recommended(wing) && r.ReefProfile(wing)==bed &&
                r.Arrangement==chairs && r.SwimRoute==path && shelf.Save(r,owner),
                "a new licensed trip keeps the designed park");
            r=shelf.Restore(6,out owner);
            Check(r.round==1 && r.Recommended(wing) && r.ReefProfile(wing)==bed &&
                r.Arrangement==chairs && r.SwimRoute==path,"layout and review restored from the account campaign");
            var invalid=shelf.Begin(6,true,0,out _);
            invalid.visited=3<<25;
            Check(!invalid.Sane,"fourth reef profile rejected");
            invalid.visited=0;invalid.journal=3<<19;
            Check(!invalid.Sane,"fourth fish path rejected");
            invalid.journal=1<<29;
            Check(!invalid.Sane,"cannot recommend an unvisited wing");

            using var cabin=new ExpansionCabin(new VisualElement(),transform,null,null);
            cabin.Select(6);
            Call(cabin,"Begin",true);
            var play=(PackRun)Get(cabin,"playing");
            var scene=(CoopSession.PackVista)Get(cabin,"scene");
            for(int i=0;i<18 && play.phase!=3;i++)Call(cabin,"Drive",NextStep(play));
            Call(cabin,"Drive",2);
            Check(play.phase==4 && play.Actions()[3]=="Fit","title trial opens the rehearsal controls");
            var visitors=(Transform[])Get(scene,"tourGroup");
            var seats=(Transform[])Get(scene,"parkSeats");
            var fronds=(Transform[])Get(scene,"parkFronds");
            int centre=play.first*9+(play.Gallery(play.first)-1)*3+1;
            bool LooksIn(int id)=>Vector3.Dot(visitors[id].localRotation*Vector3.back,Vector3.forward)>.77f;
            int wrongBed=(play.PreferredBed+1)%3,wrongSeats=(play.PreferredSeats+1)%3,wrongRoute=(play.PreferredRoute+1)%3;
            Check(Design(play,wrongBed,wrongSeats,wrongRoute,true),"mismatched plan preview");
            scene.Draw(play,0);
            float seatX=seats[2*play.first].localPosition.x;
            float height=fronds[centre].localScale.y;
            Check(visitors[0].gameObject.activeInHierarchy && visitors[1].gameObject.activeInHierarchy &&
                !LooksIn(0) && !LooksIn(1),"both guests turn away from an unsuitable plan");
            Design(play,play.PreferredBed,wrongSeats,wrongRoute,true);
            scene.Draw(play,0);
            Check(LooksIn(0) && !LooksIn(1) && Mathf.Abs(height-fronds[centre].localScale.y)>.05f,
                "changing reef height attracts the guide first");
            Design(play,play.PreferredBed,play.PreferredSeats,play.PreferredRoute,true);
            scene.Draw(play,0);
            Check(LooksIn(0) && LooksIn(1) && Mathf.Abs(seatX-seats[2*play.first].localPosition.x)>.35f,
                "moving the seats and changing the fish path attracts both visitors");
            Check(play.Act(3,true) && play.phase==3 && !play.CheckedRoom,"verify the water after a layout change");
            for(int i=0;i<90 && !play.done;i++)play.Act(NextStep(play),true);
            Check(play.done && play.TourSeals>0 && play.Act(0,true) && play.visited==0 && play.journal==0 &&
                play.Park==0 && play.Sane,"trial replay clears designs and recommendations");
            bool safe=true;
            for(int route=0;route<3;route++)for(int profile=0;profile<3;profile++)
                for(int i=0;i<12;i++)for(int n=0;n<80;n++)
                {
                    var point=CoopSession.PackVista.ParkSwim(route,profile,i,n*.131f,out float yaw);
                    safe&=float.IsFinite(yaw) && point.y>.6f && point.y<2 &&
                        point.x*point.x+point.z*point.z<1;
                }
            Check(safe,"8640 fish path samples stay inside the rotunda with finite headings");
        }
        finally
        {
            PlayerPrefs.DeleteKey(key);
            PlayerPrefs.DeleteKey(key+".previous");
            PlayerPrefs.Save();
        }
    }
    void VerifyConservationAndCutting()
    {
        PackRun Restore(PackRun r)=>JsonUtility.FromJson<PackRun>(JsonUtility.ToJson(r));
        bool AdvanceTo(PackRun r,int phase,bool owner)
        {
            for(int i=0;i<22&&!r.done&&r.phase!=phase;i++)
                if(!r.Act(NextStep(r),owner)||!r.Sane)return false;
            return !r.done&&r.phase==phase;
        }
        bool Select(PackRun r,int key,Func<bool> ready,bool owner)
        {
            for(int i=0;i<3&&!ready();i++)if(!r.Act(key,owner)||!r.Sane)return false;
            return ready();
        }
        int sales=0,displays=0;
        for(int model=0;model<27;model++)
        {
            var p=new PackRun{game=6,version=1,seed=912+model*59,model=model,trial=model%2==0};
            Check(p.Sane&&AdvanceTo(p,3,true),"reach the installed wing");
            int path=p.SwimRoute,fit=p.Interest;
            Check(!p.Act(2,false)&&Select(p,0,()=>p.third==p.Flow,false)&&p.Act(4,false)&&
                p.plan==1&&p.CheckedRoom,"guides can observe but cannot redesign");
            Check(p.Act(4,false)&&p.phase==3&&p.plan==0&&p.parkCare==0&&p.Act(4,false),"cancel without a record");
            for(int step=1;step<=2;step++)
            {
                if(p.phase==p.CareHeight)p.Act(1,false);
                Check(p.Act(2,false)&&p.plan==step&&!p.CanTour&&p.parkCare==0,"wrong eye height cannot record a sighting");
                Check(Select(p,0,()=>p.second==p.CareFloor,false)&&p.Act(1,false)&&p.Act(2,false)&&
                    p.plan==step+1&&p.Sane,"trace the nursery through two different lift stops");
            }
            int treatment=1+model%2;
            int current=treatment==1?p.RefugeFlow:p.ReleaseFlow;
            if(p.third==current)p.Act(0,false);
            Check(p.Act(treatment,false)&&p.plan==3&&p.parkCare==0&&p.Sane,"wrong flow leaves the gate closed");
            if(!p.trial)p=p.WorldCheckpoint();
            p=Restore(p);
            Check(p.Sane&&!p.parkCrew&&Select(p,0,()=>p.third==current,false)&&p.Act(treatment,false)&&
                p.CareReady&&p.Interest==Math.Max(2,fit)&&p.parkCare==0,"resume the care decision before an award");
            int badge=1<<(2*p.ParkWing+treatment-1);
            Check(Select(p,0,()=>p.second==p.Channel,false)&&p.CanTour&&p.Act(3,false)&&p.parkCare==badge&&
                p.CareRecords==1&&p.SwimRoute==path&&p.TourSeals==(fit==3?1:0)&&p.Sane,
                "tour files one conservation outcome, preserving layout and recommendation rules");
            for(int i=0;i<120&&!p.done;i++)p.Act(NextStep(p),true);
            Check(p.done&&p.Act(0,true)&&p.Sane&&p.parkCare==(p.trial?0:badge),"care trial resets and career carries forward");
            var fake=p.CopyRun();fake.parkCare=1<<18;
            Check(!fake.Sane,"reject unbounded care records");

            var y=new PackRun{game=7,version=1,seed=457+71*model,model=model,trial=model%2==1};
            bool museum=model>=9&&model<18;
            int hull=model%3,buyer=model/3%3;
            Check(Select(y,1,()=>y.YardHull==hull,true)&&Select(y,0,()=>y.Buyer==buyer,true),"set hull and buyer");
            if(y.WantsGear)y.Act(4,true);
            int original=y.Fee;
            Check(AdvanceTo(y,3,false)&&y.Act(3,false)&&y.plan==1&&y.NextSeam==y.PadBay,"survey the retired ship");
            Check(y.Act(y.FreeBay,false)&&y.plan==1&&y.Strakes==0&&y.Act(y.PadBay,false)&&y.plan==2,
                "pad only the marked fitting");
            Check(y.Act(y.PadBay,false)&&y.Strakes==0&&y.Act(4,false)&&y.plan==0&&y.Act(3,false)&&
                y.Act(y.PadBay,false)&&y.Act(y.FreeBay,false)&&y.plan==3&&y.Sane,"cut away from the wrapped bay");
            y=Restore(y);
            Check(AdvanceTo(y,5,false)&&y.Premium&&y.Fee==original+3&&!y.Act(4,false)&&!y.Act(3,false),
                "crew lift protected cargo without sale or exhibition rights");
            var sculpture=y.CopyRun();
            int mark=1<<y.FittingId;
            Check(y.Act(4,true)&&y.tonnage==original+3&&y.YardSales==1&&y.YardExhibits==0&&y.Sane,
                "delivery pays only yard marks");
            sales|=(y.journal>>9)&511;
            Check(sculpture.Act(3,true)&&Select(sculpture,0,()=>sculpture.second==sculpture.CommissionForm,true)&&
                sculpture.Act(3,true)&&sculpture.tonnage==1&&sculpture.YardSales==0&&
                (sculpture.journal>>18)==mark&&sculpture.Sane,"mount the fitting instead of selling it");
            displays|=sculpture.journal>>18;
            if(museum)y=sculpture;
            for(int i=0;i<120&&!y.done;i++)y.Act(NextStep(y),true);
            Check(y.done&&y.Act(0,true)&&y.Sane&&y.YardSales+y.YardExhibits==(y.trial?0:1),
                "yard trials reset both ledgers while careers retain them");
            fake=y.CopyRun();fake.plan=3;
            Check(!fake.Sane,"cannot claim protected salvage at the selection desk");
        }
        Check(sales==511&&displays==511,"all nine hull and buyer pairs have both outcomes");
        for(int game=6;game<=7;game++)
        for(int layout=0;layout<27;layout++)
        foreach(bool trial in new[]{true,false})
        {
            var r=new PackRun{game=game,model=layout,seed=508+layout*17,version=1,trial=trial};
            bool ok=true;
            for(int step=0;step<120&&!r.done;step++)
            {
                int key=NextStep(r);
                if(!r.Act(key,true)||!r.Sane){ok=false;break;}
            }
            Check(ok&&r.done&&r.leg==(trial?3:6)&&r.parkCare==0&&
                (game==6||r.YardSales+r.YardExhibits==0),"ordinary route stays independent of optional jobs");
        }
    }
}
#endif
