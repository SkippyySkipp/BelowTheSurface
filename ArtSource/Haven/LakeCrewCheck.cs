#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using BelowTheSurface.Multiplayer;

public partial class HousingCheck
{
    // No flight input is synthesized over a live network. All dives start
    // with the production mooring, sounding and basket actions.
    void VerifyLakeCrew()
    {
        var shelf=new TidalShelf(new DockFixture());
        PackRun Copy(PackRun r)=>JsonUtility.FromJson<PackRun>(JsonUtility.ToJson(r));
        bool Lower(PackRun r)
        {
            for(int n=0;n<16 && r.phase<3;n++)if(!r.Act(NextStep(r),false) || !r.Sane)return false;
            return r.phase==3 && r.plan==0;
        }
        bool Shift(PackRun r,int lane)
        {
            for(int n=0;n<2 && r.first!=lane;n++)if(!r.Act(r.first>lane?0:1,false) || !r.Sane)return false;
            return r.first==lane;
        }
        bool AtSurvey(PackRun r,int depth)
        {
            for(int n=0;n<2 && r.second!=depth;n++)if(!r.Act(r.second<depth?2:3,false))return false;
            return Shift(r,r.LakeBank(depth)) && !r.OnCore && r.OnLakeMark &&
                r.Act(4,false) && r.plan==depth+1 && r.Sane;
        }
        bool Survey(PackRun r)
        {
            if(r.plan==1)return r.Act(2,false) && Shift(r,r.FishBank) && r.Act(4,false);
            if(r.plan==2)return r.Act(1-r.EddyPush,false) && r.Act(1-r.EddyPush,false);
            if(r.plan==3)return Shift(r,r.PlumeBank(2)) && r.Act(2,false) &&
                Shift(r,r.PlumeBank(1)) && r.Act(2,false);
            return false;
        }
        bool Camp(PackRun r)
        {
            for(int k=0;k<7 && r.phase==3;k++)
                if(!r.Act(r.second>r.CoreDepth?3:NextStep(r),false) || !r.Sane)return false;
            return r.phase==4 && !r.Act(3,false) && r.Act(3,true) && r.Sane && r.frames==0;
        }
        var trial=shelf.Begin(2,true,7,out _);
        Check(Lower(trial) && AtSurvey(trial,0) && trial.Act(4,false) && trial.misses==1 &&
            trial.frames==0 && trial.LakeCount==0,"a bright lamp scares the lake school without exposing the plate");
        Check(trial.Act(3,false) && trial.plan==0 && trial.frames==0 && AtSurvey(trial,1),
            "leave a shallow dive for an eddy without spending the plate");
        Check(trial.Act(1,false) && trial.misses==2 && trial.frames==0 && trial.Act(4,false) &&
            trial.first==trial.LakeBank(1),"an idle basket slips in the current and can re-anchor");
        int push=trial.EddyPush;
        Check(trial.Act(1-push,false) && trial.choice==1 && trial.EddyPush==-push,"second pulse reverses");
        trial=Copy(trial);
        Check(trial.Sane && trial.Act(1+push,false) && trial.plan==0 && trial.LakeCount==1 &&
            trial.LakeHas(trial.crater*3+1),"guest can resolve a saved countercurrent in the other direction");
        int page=trial.frames-1;
        int row=trial.second;
        int x=trial.first;
        Check(trial.Act(4,false) && trial.plan==4 && trial.choice==page && trial.Act(0,false) &&
            trial.choice==page && trial.Act(4,false) && trial.frames==page+1 && trial.first==x &&
            trial.second==row && trial.LakeCount==1 && trial.strata==0,"one observation, no second exposure or invented core");
        Check(Camp(trial) && Lower(trial) && AtSurvey(trial,2),"next crossing opens another plate");
        Check(trial.Act(2,false) && trial.misses==3 && trial.second==2 && trial.frames==0,"the basket cannot climb outside the plume");
        int vent=trial.PlumeBank(2);
        Check(Shift(trial,vent) && trial.Act(2,false) && trial.second==1 && trial.PlumeBank(1)!=vent,"two separated jets");
        trial=Copy(trial);
        Check(trial.Sane && Shift(trial,trial.PlumeBank(1)) && trial.Act(2,false) && trial.second==0 &&
            trial.LakeCount==2 && trial.frames==3*trial.crater+3,"saved plume resumes and credits the initial depth");
        Check(Camp(trial) && Lower(trial) && AtSurvey(trial,0) && Survey(trial) &&
            trial.LakeCount==3 && Camp(trial) && trial.done && trial.Act(0,true) && trial.Sane &&
            trial.LakeCount==0 && trial.frames==0 && trial.strata==0,"replayed trial starts with empty log and clear gear");
        var bad=Copy(trial);
        bad.plan=2;
        Check(!bad.Sane,"no eddy controls in flight");
        bad=Copy(trial);bad.frames=1;
        Check(!bad.Sane,"no spent plate without a matching note");
        bad=Copy(trial);bad.journal=1<<18;
        Check(!bad.Sane,"reject unknown lake observation bits");

        int routes=0;
        var notes=new HashSet<string>();
        for(int model=0;model<27;model++)
        for(int lake=0;lake<3;lake++)
        for(int layer=0;layer<3;layer++)
        {
            var run=shelf.Begin(2,false,model,out _);
            if(lake==run.Vortex)continue;
            for(int n=0;n<lake;n++)run.Act(2,false);
            if(!Lower(run) || run.crater!=lake || !AtSurvey(run,layer) || !Survey(run) ||
                run.frames!=3*lake+layer+1 || !run.LakeHas(run.frames-1) || run.misses!=0 || run.strata!=0 || !run.Sane)continue;
            if(run.OnCore)run.Act(run.first==0?1:0,false);
            if(!run.Act(4,false) || run.plan!=4 || run.choice!=run.frames-1)continue;
            notes.Add(run.Guide());
            if(!run.Act(4,false) || !Camp(run) || run.strata==0 || run.LakeCount!=1)continue;
            routes++;
        }
        Check(routes==162 && notes.Count==9,"every open lake and depth works on all 27 rigs and all nine notes are distinct");
        var full=shelf.Begin(2,false,5,out _);
        bool complete=true;
        for(int i=0;i<6;i++)complete&=Lower(full) && AtSurvey(full,i%3) && Survey(full) && Camp(full);
        int saved=full.LakeCount;
        Check(complete && full.done && saved>=3 && !full.Act(0,false) && full.Act(0,true) && full.Sane &&
            full.round==1 && full.LakeCount==saved && full.frames==0,"licensed log survives the next six-stop passage");
        bool LandAndRecover(PackRun r)
        {
            if(!Lower(r))return false;
            for(int k=0;k<8 && r.phase==3;k++)if(!r.Act(NextStep(r),false) || !r.Sane)return false;
            return r.phase==4;
        }
        int charts=0,routesChecked=0;
        for(int model=0;model<27;model++)
        {
            var baseCamp=shelf.Begin(2,false,model,out _);
            if(!LandAndRecover(baseCamp) || !baseCamp.CanWait || baseCamp.choice!=0 ||
                baseCamp.Act(0,false) || baseCamp.Act(3,false))continue;
            int immediate=baseCamp.NextSpout;
            for(int dawn=0;dawn<2;dawn++)
            for(int side=1;side<=2;side++)
            {
                var pilot=Copy(baseCamp);
                // A stove holds lift level without masking the wind test.
                if(!pilot.Act(1,true) || dawn==1 && !pilot.Act(pilot.first,true))continue;
                int storm=pilot.NextSpout,lake=(storm+side)%3,favor=pilot.NextFront(lake);
                if((storm==immediate)!=(dawn==0) || favor==pilot.NextFront((storm+3-side)%3) ||
                    !pilot.Act(4,true) || !pilot.Act(favor,true))continue;
                pilot=Copy(pilot);
                if(!pilot.Sane || pilot.NextSpout!=storm || !pilot.Act(3,true) || !pilot.Act(3,true) ||
                    pilot.skyShift!=dawn || pilot.Vortex!=storm || pilot.choice!=0 || !pilot.Sane)continue;
                for(int k=0;k<lake;k++)pilot.Act(2,false);
                if(pilot.Mooring!=lake || pilot.SkyFront!=favor || pilot.Airframe!=favor ||
                    !pilot.Act(4,false) || !pilot.Sane || pilot.choice!=1 || !pilot.Status().Contains("closed"))continue;
                pilot=Copy(pilot);
                if(favor==0 && !pilot.InDraft || favor==2 && pilot.Crosswind!=0)continue;
                for(int k=0;k<8 && pilot.phase==0;k++)pilot.Act(NextStep(pilot),false);
                if(pilot.phase==0 || favor==1 && (pilot.phase!=2 || pilot.first!=pilot.FallLine))continue;
                if(!LandAndRecover(pilot) || pilot.choice!=0 || (pilot.windAtlas&(1<<(lake*3+favor)))==0)continue;
                charts|=pilot.windAtlas;routesChecked++;
            }
        }
        Check(routesChecked==108 && charts==511,
            "all 108 departures match their saved weather forecast and all nine rig charts can be sailed");
        var weekend=shelf.Begin(2,true,16,out _);
        Check(LandAndRecover(weekend) && weekend.Act(0,true) && weekend.choice==1 &&
            weekend.Act(0,true) && weekend.choice==0 && weekend.Act(1,true) && weekend.Act(1,true) &&
            weekend.Act(3,true) && weekend.skyShift==1 && weekend.Approach==1,
            "waiting is reversible and independent of the captain's camp fitting");
        Check(LandAndRecover(weekend) && weekend.Act(2,true) && weekend.Act(2,true) && weekend.Act(3,true) &&
            LandAndRecover(weekend) && !weekend.CanWait && weekend.Act(3,true) && weekend.done &&
            weekend.Sane && weekend.skyShift==0 && weekend.windAtlas==0 &&
            weekend.Act(0,true) && weekend.skyShift==0 && weekend.windAtlas==0 && weekend.choice==0,
            "trial weather clears without adding permanent charts");
        bad=Copy(weekend);bad.skyShift=1;
        Check(!bad.Sane,"an unlaunched ship cannot have a prior overnight camp");
        bad=Copy(full);bad.windAtlas=512;
        Check(!bad.Sane,"reject unknown wind chart bits");
        bad=Copy(full);bad.strata=0;bad.windAtlas=1;
        Check(!bad.Sane,"a chart without a recovered lake core cannot enter a save");
    }
}
#endif
