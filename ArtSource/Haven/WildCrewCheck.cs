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
        Check(!trial.Act(0,false) && trial.Act(0,true) && trial.Sane && trial.WildCount==0 &&
            trial.StudyCount==0 && !trial.LastStudy && !trial.FanWake,"only the owner can start a clean trial");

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
        int combinations=0,studied=0;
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
        }
        Check(combinations==324 && studied==511,"all 324 return choices can finish and all nine sketches are attainable");
    }
}
#endif
