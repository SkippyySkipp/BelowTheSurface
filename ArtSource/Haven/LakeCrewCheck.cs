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
    }
}
#endif
