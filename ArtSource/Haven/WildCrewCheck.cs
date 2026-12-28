#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Ocean;

public partial class HousingCheck
{
    // Exercises only disposable in-memory trips. The existing ExpansionTrial
    // fixture covers the actual launch, swim controls and personal accounts.
    void VerifyWildCrew()
    {
        var shelf=new TidalShelf(new DockFixture());
        PackRun Trip(bool trial,int model)=>shelf.Begin(1,trial,model,out _);
        PackRun Copy(PackRun r)=>JsonUtility.FromJson<PackRun>(JsonUtility.ToJson(r));
        bool Finish(PackRun r,int leg)
        {
            for(int i=0;i<36 && r.leg<leg;i++)
                if(!r.Act(NextStep(r),false) || !r.Sane)return false;
            return r.leg==leg;
        }
        bool Match(PackRun r)=>r.Act(r.Good,false) && r.Act(r.Nature==0?3:4,false) && r.Sane;
        var plot=new DivePlot{kind=1,first=2,trim=-1,flood=7,holes=5,tint=1};
        var home=new HarborLog{coves=new List<DivePlot>{new DivePlot(),plot},coveIndex=1};
        var crew=Trip(false,4);
        crew.UseReef(home);
        int stamp=crew.wildReef;
        string snap=JsonUtility.ToJson(crew);
        Check(stamp>0 && crew.ReefHoles==5 && crew.ReefRoll==-88 && crew.ReefTint==1 &&
            crew.ReefName==DivePlot.Names[1] && !snap.Contains("coves") && !snap.Contains("dropped"),
            "animal view records the settled ship without a copy of the world");
        plot.holes=7;plot.tint=2;
        crew=Copy(crew);
        crew.UseReef(home);
        Check(crew.Sane && crew.wildReef==stamp && crew.ReefTint==1,"a crew reboarding cannot change the migration");
        plot.dropped=50;
        var drift=Trip(true,2);
        drift.UseReef(home);
        Check(drift.Sane && drift.wildReef==0,"falling hull excluded from underwater route");
        drift.wildReef=649;
        Check(!drift.Sane,"reject an unknown reef");
        drift.wildReef=0;drift.frames=2048;
        Check(!drift.Sane,"a sketch cannot arrive before the sighting");

        var trial=Trip(true,8);
        Check(Match(trial) && trial.Act(3,false),"start a guest-led ray sweep");
        int normal=trial.Good;
        Check(trial.Act(3,false) && trial.SideSignal && trial.Good!=normal &&
            trial.Act(3,false) && trial.Good==normal && trial.Act(3,false),"settling the sand restores the first bank");
        trial=Copy(trial);
        int bed=trial.Good;
        Check(trial.Sane && Match(trial) && trial.FanWake && trial.SplitCall &&
            trial.LastStudy && trial.HasStudy(3+bed) && trial.WildCount==2,"fanned meal splits the pod and earns one sketch");
        trial.Act(3,false);
        int front=trial.Good;
        Check(Match(trial) && trial.leg==2 && trial.phase==0 && trial.third==1 &&
            trial.Good!=front && trial.WildCount==2,"first reply parts the school without crediting a calf");
        int calf=trial.Good;
        trial=Copy(trial);
        Check(trial.Act(3,false) && Match(trial) && trial.done && trial.LastObservation==6+calf &&
            trial.HasStudy(6+calf) && trial.StudyCount==2,"a reconnecting guest can finish the divided call");
        Check(trial.TrailCount==1 && trial.wildTrails==0 && trial.WildText(6+calf).Contains("1 / 9 links"),
            "a temporary migration shows the linked feeding bank and echo on the trial page");
        Check(!trial.Act(0,false) && trial.Act(0,true) && trial.Sane && trial.WildCount==0 &&
            trial.StudyCount==0 && !trial.LastStudy && !trial.FanWake && trial.TrailCount==0 &&
            trial.OutTrail<0,"only the owner can start a clean trial");

        Check(Finish(crew,3) && !crew.done && crew.Homeward,"return along the same reef after the first migration");
        var shortCut=Copy(crew);
        Check(Match(shortCut) && shortCut.leg==4 && shortCut.UnderSilt &&
            shortCut.Act(3,false),"the fast porthole hides prey under silt");
        int silt=shortCut.Good;
        Check(Match(shortCut) && shortCut.leg==4 && shortCut.third==1 && shortCut.Good!=silt &&
            Finish(shortCut,6) && shortCut.done,"a second sweep follows displaced prey through the silt");
        var garden=Copy(crew);
        garden.Act(4,false);
        int skin=garden.Good;
        Check(garden.DoubleSkin && Match(garden) && garden.leg==3 && garden.Good!=skin &&
            garden.Act(skin,false) && garden.Act(3,false) && garden.misses==1 && garden.leg==3,
            "kelp crossing changes camouflage and rejects the old pattern");
        garden=Copy(garden);
        Check(Match(garden) && garden.leg==4 && !garden.UnderSilt && garden.HasStudy(1) &&
            Finish(garden,5) && !garden.SplitCall,"two skins earn a sheltered feeding lane");
        var open=Copy(crew);
        open.Act(4,false);open.Act(4,false);
        Check(Finish(open,5) && open.SplitCall && open.Act(3,false),"scattered baitfish interfere with the returning calf");
        int near=open.Good;
        Check(open.Act(3,false) && open.SideSignal && open.Good!=near,"the wall gives a distinct passage");
        int far=open.Good;
        Check(Match(open) && open.done && open.LastStudy && open.LastObservation==6+far &&
            open.HasStudy(6+far),"a guest can lead the calf around the rim");
        int discoveries=open.WildStudies;
        open=Copy(open);
        Check(open.Act(0,true) && open.Sane && open.round==1 && open.wildReef==stamp &&
            open.WildStudies==discoveries && !open.LastStudy && Finish(open,1) && !open.LastStudy,
            "full voyages retain sketches without crediting a repeated ordinary sighting");

        // All designs, return routes and secondary choices must finish even
        // if the player hands the remaining controls to a new guest.
        int combinations=0,studied=0,trails=0;
        for(int design=0;design<27;design++)
        for(int path=0;path<3;path++)
        for(int options=0;options<4;options++)
        {
            var run=Trip(false,design);
            if(!Finish(run,3))continue;
            for(int i=0;i<path;i++)run.Act(4,false);
            if(!Finish(run,4))continue;
            if((options&1)!=0){run.Act(3,false);run.Act(3,false);}
            if(!Finish(run,5))continue;
            if((options&2)!=0){run.Act(3,false);run.Act(3,false);}
            if(!Finish(run,6) || !run.done || run.misses!=0 || run.score!=78 || !run.WildPage(run.LastObservation))continue;
            combinations++;
            studied|=run.WildStudies;
            trails|=run.wildTrails;
        }
        Check(combinations==324 && studied==511,"all 324 return choices can finish and all nine sketches are attainable");
        Check(trails==(1<<27)-1,"all 27 three-animal routes can be linked");
        var rim=Trip(false,6);
        Check(rim.Act(4,false) && Finish(rim,2) && rim.Act(3,false) && rim.Act(3,false) &&
            rim.SideSignal && Match(rim) && rim.Homeward && rim.TrailCount==1 && rim.OutTrail%3==1,
            "the outward garden and wall reply open a return cut");
        var link=rim.OutTrail;
        int bank=link/3%3,echo=link/9;
        rim=Copy(rim);
        Check(rim.Sane && rim.WildText(1).Contains(PackRun.Water[bank]) &&
            rim.WildText(3+bank).Contains(PackRun.WildRoutes[1]) && rim.WildText(6+echo).Contains("1 / 9 links"),
            "each illustrated page reports the actual linked migration");
        var wide=Copy(rim);
        Check(wide.Act(4,false) && wide.RimCut && !wide.DoubleSkin &&
            wide.Act(4,false) && !wide.RimCut && wide.DoubleSkin && Finish(wide,4) && !wide.UnderSilt,
            "the longer route still needs a second flash but avoids the disturbed feeding bed");
        Check(rim.Act(4,false) && rim.RimCut && Match(rim) && rim.leg==4 && rim.UnderSilt &&
            rim.Act(3,false) && Match(rim) && rim.third==1 && rim.leg==4,
            "one flash through the calf's gap costs the ray a second sweep");
        rim=Copy(rim);
        Check(rim.Sane && rim.OutTrail==link && Finish(rim,6) && rim.done && rim.wildTrails!=0,
            "a guest can resume a second sweep on the disturbed garden");
        int linked=rim.wildTrails;
        Check(rim.Act(0,true) && rim.Sane && rim.OutTrail<0 && rim.wildTrails==linked &&
            rim.WildText(1).Contains("links"),"a new trip keeps the log but never carries a shortcut");
        var bad=Copy(rim);
        bad.frames|=1<<17;
        Check(!bad.Sane,"reject a shortcut without a completed outward reply");
        bad=Copy(rim);bad.wildTrails=1<<27;
        Check(!bad.Sane,"reject out-of-range routes");
        var old=Copy(crew);old.frames&=4095;old.wildTrails=0;
        Check(old.Sane && old.OutTrail<0 && Finish(old,6) && old.TrailCount==1,
            "a legacy return resumes without inventing the absent outward link");
    }
}
#endif
