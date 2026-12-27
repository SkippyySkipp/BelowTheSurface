#if UNITY_EDITOR
using UnityEngine;
using BelowTheSurface.Multiplayer;

public partial class HousingCheck
{
    void VerifyRailCrew()
    {
        PackRun Snapshot(PackRun r)=>JsonUtility.FromJson<PackRun>(JsonUtility.ToJson(r));
        bool ToStop(PackRun r)
        {
            for(int i=0;i<24 && r.phase!=3;i++)
                if(!r.Act(NextStep(r),true))return false;
            return r.phase==3 && r.Sane;
        }
        bool Search(PackRun r)
        {
            if(!r.Act(3,false) || r.phase!=6 || !r.Act(2,false) || r.phase!=6)return false;
            for(int i=0;i<3;i++)
                if(!r.Act(13+i,false) || r.Act(13+i,false) || r.third!=0 || !r.CheckedSeat(r.CarAt(i)))return false;
            return r.choice==7 && r.Act(2,false) && r.phase==7 && r.Sane;
        }
        int services=0,seals=0,cars=0;
        var r=new PackRun{game=9,version=1,seed=778,repairs=7};
        string firstLead=r.RailLead;
        int firstSeal=r.LockSeal;
        for(int i=0;i<10;i++)
        {
            if(r.done)r.Act(0,true);
            Check(ToStop(r) && Search(r),"night evidence and independent walker "+i);
            if(r.phase!=7)return;
            r=Snapshot(r);
            if(i==9)Check(r.Service==0 && r.ArchiveStage==1 && r.RailLead!=firstLead &&
                r.LockSeal!=firstSeal,"return service changes the story and its lock");
            services|=1<<r.Service;
            seals|=1<<r.LockSeal;
            int car=i%3;
            Check(r.Act((r.LockSeal+1)%3,false) && !r.SealOpen && r.Act(4,false) && r.Act(r.LockSeal,false) &&
                r.SealOpen && r.Act(car,false) && !r.Act(3,false) && r.Act(3,true) && r.Coupled &&
                !r.Act(3,true) && r.Sane,"guest solves, conductor couples once "+i);
            r=Snapshot(r);
            bool recorded=r.Act(r.Missing,false) && !r.Coupled && r.FourthCar==car && r.Sane;
            Check(recorded,"saved carriage remains attached after filing "+i);
            if(!recorded)return;
            if(i<3)
            {
                var next=Snapshot(r);
                if(car==0)next.first=(next.HeadCar+1)%3;
                else for(int k=0;k<4 && !next.InOrder;k++)next.Act(NextStep(next),true);
                bool boarded=next.Act(3,true) && next.phase==1 && next.InOrder;
                if(boarded && (car==0 || car==1 && next.CheckedSeat(1) ||
                    car==2 && ToStopWithPoints(next)))cars|=1<<car;
            }
        }
        bool ToStopWithPoints(PackRun run)
        {
            for(int k=0;k<10 && run.phase==1;k++)run.Act(NextStep(run),true);
            return run.phase==2 && run.second==run.RailPlatform;
        }
        Check(services==511 && seals==7 && cars==7,"all nine services, three seals and three carriage effects");
        r.frames=6;
        Check(!r.Sane,"cannot claim a newly coupled car away from the stop");
    }
}
#endif
