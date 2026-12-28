#if UNITY_EDITOR || SCRATCH
using System;
using UnityEngine;
using BelowTheSurface.Multiplayer;

// Disposable HousingCheck fixture. No accounts, player preferences or saves.
public partial class HousingCheck
{
    void VerifyTownTidesCrew()
    {
        PackRun Reload(PackRun r)
        {
            string data=JsonUtility.ToJson(r);
            var restored=JsonUtility.FromJson<PackRun>(data);
            if(data.Length>4096 || !restored.Sane || JsonUtility.ToJson(restored)!=data)
                throw new Exception("Checkpoint changed "+data);
            return restored;
        }
        void Act(PackRun r,int n,bool owner=false)
        {
            if(!r.Sane || !r.Act(n,owner) || !r.Sane)
                throw new Exception("Unexpected action "+n+" "+JsonUtility.ToJson(r));
        }
        void Refused(PackRun r,int n)
        {
            string before=JsonUtility.ToJson(r);
            if(r.Act(n,false) || before!=JsonUtility.ToJson(r))throw new Exception("Visitor changed protected action "+n);
        }
        void Require(bool condition,string issue)
        {
            if(!condition)throw new Exception(issue);
        }
        for(int frame=0;frame<3;frame++)
        {
            for(int model=0;model<27;model++)for(int demo=0;demo<2;demo++)
            {
                var r=new PackRun{game=0,model=model,version=1,seed=31+7*model,trial=demo==1};
                Act(r,4);Act(r,2);
                Require(r.FittingLegs,"Missing frame choice");
                Act(r,frame);Refused(r,3);
                Require(r.model==model && r.passenger==0,"Visitor preview changed legs");
                r=Reload(r);Act(r,3,true);
                Require(r.Type==frame && r.passenger==frame+1 && r.Layout==model/3%3,"Wrong legs");
                for(int step=0;step<r.Span;step++)
                {
                    bool demonstrate=(r.fares&1)==0 && (frame==0?!r.Narrow:frame==1?r.Narrow:true);
                    bool open=frame==1 && demonstrate;
                    if(open!=(r.second==0))Act(r,1);
                    int list=frame==2 && demonstrate?1:0;
                    for(int i=0;i<3 && Math.Abs(r.List)!=list;i++)Act(r,0);
                    int lane=demonstrate && frame==0?(r.Channel+1)%3:r.Channel;
                    for(int i=0;i<3 && r.third!=lane;i++)Act(r,2);
                    Require(r.Steady && r.SafeSpan(lane),"Unreachable passenger test");
                    Act(r,3);
                    r=Reload(r);
                }
                Require(r.phase==1 && r.HasPassengerOffer && r.misses==0,"Missing third lease "+r.model);
                Act(r,4);Refused(r,2);
                int dock=r.Landing;
                Act(r,2,true);r=Reload(r);
                Require(r.done && r.Layout==frame && r.ArtisanAt(dock)==frame+1 && r.passenger==0 && r.Guests.Length>0,"Workshop did not land");
                var bad=r.CopyRun();bad.charters=bad.visited=1<<(dock*2);
                Require(!bad.Sane,"Double booking accepted");
                // Change away from the frame that originally hosted the ride.
                // The new structure must help on its own after a reload.
                if(!r.trial){Act(r,1,true);r=Reload(r);}
                Act(r,0,true);
                Require(r.trial?r.artisans==0:r.ArtisanAt(dock)==frame+1,"Wrong settlement reset");
                if(r.trial)continue;
                bool effect=false;
                for(int j=0;j<90 && !r.done;j++)
                {
                    if(frame==0 && !r.Narrow && r.SafeSpan(r.RelayLane))effect=true;
                    if(frame==1 && r.Narrow && r.Sheltered && r.LowPass)effect=true;
                    if(frame==2 && r.Type==0 && !r.Narrow && !r.Ravine && !effect)
                    {
                        if(r.second==0)Act(r,1);
                        for(int i=0;i<3 && Math.Abs(r.List)!=1;i++)Act(r,0);
                        effect=Math.Abs(r.List)==1 && r.Steady;
                    }
                    Act(r,NextStep(r),true);
                }
                Require(r.done && effect,"No workshop effect "+frame);
            }
            Check(true,"Both passenger tests, guest proposals, third lease, reload and replay across 27 designs on leg type "+frame);
        }
        void Propose(PackRun city,int reading)
        {
            int page=reading%9,side=reading/9;
            Act(city,page/3);
            for(int i=0;i<4 && (city.second==0 || city.third!=page%3);i++)Act(city,4);
            Act(city,3);
            if(side==0)Act(city,page/3);
            else {Act(city,4);Act(city,side==1?0:2);Act(city,1);}
            Require(city.phase==2 && city.FutureSeen==page && city.StreetAccount==side,"Wrong story");
            Refused(city,0);
        }
        for(int demo=0;demo<2;demo++)
        {
            var r=new PackRun{game=3,model=7,version=1,seed=329,trial=demo==1};
            Propose(r,0);Act(r,0,true);
            int first=r.tideA,letter=r.Letter;
            Propose(r,letter);Act(r,0,true);
            int gate=letter%9/3;
            Require(r.Bridge(gate)==letter/9,"Resident letter failed to open bridge");
            int kept=r.tideA,seen=r.futures,points=r.score;
            bool west=r.WestFirst(0);
            Propose(r,2);Act(r,3);Act(r,1);
            Require(r.TidesOpen && r.ChapterRead==0 && r.earlier==1,"Wrong chapter");
            Refused(r,2);Refused(r,3);Act(r,3,true);
            r=Reload(r);
            for(int k=0;k<5;k++)Refused(r,k);
            Act(r,3,true);
            Require(r.tideA==kept && r.tideB==first && r.currentTide==1 && r.Bridge(gate)==0 &&
                r.WestFirst(0)!=west && r.leg==2 && r.score==points && r.futures==seen,"Fork leaked history, terrain or rewards");
            Propose(r,8);Act(r,3);Act(r,0);Refused(r,2);Act(r,2,true);
            Require(r.currentTide==0 && r.phase==0 && r.CityPage==letter%9 && r.Bridge(gate)!=0,"Rejoin failed");
            Act(r,3);Act(r,4);
            Require(r.plan==1+letter/9,"Restored bridge did not lead to the clue");
            Act(r,1);Act(r,3);Act(r,3,true);
            Require(r.forkTo==2 && r.Actions()[3]=="Replace","Missing replace warning");
            Act(r,4,true);
            Require(r.tideB==first && r.TidesOpen,"Cancelled replacement changed the branch");
            Act(r,3,true);Act(r,0,true);Act(r,3,true);
            Require(r.currentTide==2 && r.tideC==kept && r.tideB==first,"Wrong recipient branch");
            Propose(r,8);Act(r,0,true);
            if(r.trial)
            {
                Act(r,0,true);
                Require(r.currentTide==0 && (r.tideA|r.tideB|r.tideC|r.futures)==0,"Trial history persisted");
                continue;
            }
            for(int i=0;i<90 && !r.done;i++)Act(r,NextStep(r),true);
            Require(r.done,"Could not finish a fork");
            Refused(r,2);Act(r,2,true);Act(r,1,true);Act(r,3,true);
            int earlier=r.OnShelf;
            Refused(r,3);Act(r,3,true);r=Reload(r);
            Require(r.done && r.tideA==earlier && r.currentTide==0 && r.tideB==first,"Post-voyage fork lost siblings");
            Act(r,0,true);
            Require(r.leg==0 && r.second==1 && r.CityPage==((earlier&31)-1)%9,"Next passage lost its gate");
            for(int i=0;i<90 && !r.done;i++)Act(r,NextStep(r),true);
            Require(r.done && (r.tideA>>25)!=0 && r.tideA<(1<<30),"Six chapter bound failed");
            var corrupted=Reload(r);corrupted.tideA=29;
            Require(!corrupted.Sane,"Unknown resident accepted");
            corrupted=Reload(r);corrupted.forkTo=2;
            Require(!corrupted.Sane,"Unbound fork confirmation accepted");
        }
        Check(true,"City shelf, guest refusal, bridge, bounded forks, replace warning, dry-street return and trial isolation");
    }
}
#endif
