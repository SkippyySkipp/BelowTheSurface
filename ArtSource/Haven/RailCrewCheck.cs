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
        for(int service=0;service<9;service++)
        {
            var turn=new PackRun{game=9,version=1,seed=142+17*service,repairs=7,branch=service/3,hour=service%3};
            for(int k=0;k<24 && turn.phase!=2;k++)turn.Act(NextStep(turn),true);
            for(int k=0;k<3 && turn.second!=turn.RailPlatform;k++)turn.Act(0,false);
            Check(turn.Actions().Length==5 && turn.Actions()[3]=="Depart" && turn.Actions()[1]=="Pressure",
                "preserve regular departure and expose optional bypass "+service);
            Check(turn.phase==2 && !turn.Act(1,false) && turn.Act(1,true) && turn.Charging && !turn.Level &&
                !turn.Act(3,true) && !turn.Act(4,false) && turn.Sane,"pressure lock permissions "+service);
            var cancel=Snapshot(turn);
            Check(cancel.Act(4,true) && !cancel.Charging && cancel.pressure==0 && cancel.Act(3,false) &&
                cancel.phase==3 && cancel.Sane,"normal timetable after cancellation "+service);
            var damaged=Snapshot(turn);
            damaged.pressure=125;
            Check(!damaged.Sane && !damaged.Act(3,true),"reject a corrupt pressure manifold "+service);
            int to=turn.BypassLine,hour=(turn.hour+1)%3;
            for(int j=0;j<12 && !turn.Level;j++)
            {
                int a=turn.CarAt(turn.sluice-1),b=turn.CarAt(turn.sluice%3);
                int n=turn.Gauge(a)>2 && turn.Gauge(b)<2?1:turn.Gauge(b)>2 && turn.Gauge(a)<2?2:0;
                if(!turn.Act(n,false) || !turn.Sane)break;
                turn=Snapshot(turn);
            }
            Check(turn.Level && !turn.Act(3,false) && turn.Act(3,true) && turn.phase==3 && turn.Sane &&
                turn.sluice==4 && turn.pressure==0,"guest pumps, conductor latches "+service);
            turn=Snapshot(turn);
            Check(Search(turn) && turn.Act(3,false) && turn.phase==3 && turn.Act(turn.Missing,false) &&
                turn.branch==to && turn.hour==hour && turn.sluice==0 && turn.spurs==(1<<service) &&
                turn.Sane && turn.WorldCheckpoint()?.spurs==(1<<service),"investigate and arrive by bypass "+service);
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
