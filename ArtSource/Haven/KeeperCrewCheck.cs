#if UNITY_EDITOR
using UnityEngine;
using BelowTheSurface.Multiplayer;

// Use only in a disposable test copy alongside HousingCheck and TideVaultCheck.
public partial class HousingCheck
{
    void VerifyKeeperCrew()
    {
        VerifyCareAndRescue();
        PackRun Copy(PackRun r)=>JsonUtility.FromJson<PackRun>(JsonUtility.ToJson(r));
        int sites=0,sets=0,patterns=0,pipes=0,balances=0;
        for(int design=0;design<6;design++)
        {
            bool trial=design==0;
            var r=new PackRun{game=5,model=design*4,seed=446+design*28,version=1,trial=trial};
            int stops=trial?3:12;
            for(int turn=0;turn<stops;turn++)
            {
                string id=design+" / "+turn;
                if(r.done)Check(r.Act(0,true) && r.visited==63,"next passage keeps crew and records "+id);
                int post=r.ReefPost;
                sites|=1<<post;
                Check(r.Sane && r.phase==0 && r.Status().Contains(r.ReefTitle) &&
                    r.HasKeeper(post)==(turn>=3) && r.HasLog(post)==(turn>=6),"return to a staffed tower "+id);
                Check(r.Act(1,false) && (!r.HasKeeper(0) || r.first==r.Dial) && r.Act(2,false),"clean with earned lens key "+id);
                for(int n=0;n<2 && r.first!=r.Dial;n++)r.Act(0,false);
                Check(r.Act(4,false) && r.phase==1,"night watch opens "+id);
                patterns|=1<<r.CallCode;
                Check(r.Act(r.FalseAlarm?r.Mismatch:3,false),"lookout decodes signal "+id);
                if(r.phase==3)
                {
                    Check(!r.HasKeeper(2) || r.first==r.EchoLane,"returned diver sets lane "+id);
                    for(int n=0;n<2 && r.first!=r.EchoLane;n++)r.Act(r.first<r.EchoLane?1:0,false);
                    for(int n=0;n<2 && r.second!=r.EchoDepth;n++)r.Act(r.second<r.EchoDepth?2:3,false);
                    r.Act(4,false);
                }
                else
                {
                    for(int i=0;i<3;i++)
                    {
                        int set=r.ReefSet(i),gap=r.ReefGap(i);
                        sets|=1<<(set+1);
                        Check(gap>=0 && gap<=2 && r.phase==2 && r.Act(4,false) &&
                            r.Guide().Contains(PackRun.Water[gap-set]) && r.Act(gap-set,false) && r.Act(3,false),"crosscurrent helm "+id);
                    }
                }
                int gear=(post+1)%3;
                Check(r.phase==4 && r.Sane && !r.Act(4,false) && r.Act(gear,true) &&
                    r.Act(4,true) && r.phase==5 && r.third==gear,"owner dispatches the dive crew "+id);
                int before=r.score;
                var call=r.TapCode.Split(' ');
                string expected=post==0?call[2]+" "+call[1]+" "+call[0]:
                    post==1?call[2]+" "+call[0]+" "+call[1]:call[1]+" "+call[0]+" "+call[2];
                int answer=-1,matches=0;
                for(int pipe=0;pipe<3;pipe++)
                {
                    bool good=r.PipeCode(pipe)==expected;
                    if(good){answer=pipe;matches++;}
                    Check(r.Act(pipe,false) && r.Status().Contains(r.PipeCode(pipe)) &&
                        (good || r.Act(3,false) && r.phase==5 && r.score==before),"audible and printed reply agree "+id);
                }
                Check(matches==1 && answer==r.AnswerPipe && r.Act(answer,false),"one unambiguous answer "+id);
                if(answer<0)return;
                pipes|=1<<answer;
                var stage=Copy(r);
                Check(stage.Sane && stage.Status()==r.Status() && stage.Act(3,false) && stage.phase==6 &&
                    stage.Act(4,false) && stage.phase==4 && stage.first==gear && !stage.Traced &&
                    stage.score==before && stage.Act(4,true) && stage.AnswerPipe==answer,"surface and return to same challenge "+id);
                Check(r.Act(3,false) && r.phase==6 && !r.LiftLevel && r.Act(3,false) &&
                    r.phase==6 && r.score==before,"no unbalanced lift "+id);
                r=Copy(r);
                var bad=Copy(r);
                bad.choice=(bad.choice+1)%3;
                Check(!bad.Sane && r.Sane,"reject invented air "+id);
                balances|=1<<(r.first*3+r.second);
                for(int n=0;n<2 && !r.LiftLevel;n++)
                {
                    int valve=r.first==2?0:r.second==2?1:2;
                    Check(r.Act(valve,false) && r.first+r.second+r.choice==3 && r.Sane,"shared tanks conserve air "+id);
                }
                Check(r.LiftLevel && r.Act(3,false) && r.phase==4 && r.first==gear && r.Traced &&
                    r.score==before+5 && r.HasKeeper(post) && r.HasLog(post)==(turn>=3),"diver completes one recovery "+id);
                r=Copy(r);
                Check(r.Sane && !r.Act(4,true) && r.score==before+5 && !r.Act(3,false) && r.Act(3,true) &&
                    r.station==gear+1 && !r.Traced && r.Sane,"no repeated lift after reload "+id);
            }
            Check(r.done && r.visited==(trial?7:63),"keeper campaign complete "+design);
            if(trial)Check(r.Act(0,true) && r.visited==0 && r.signals==0 && r.stations==0,"trial replay clears helpers");
            r.visited=8;
            Check(!r.Sane,"unearned log refused "+design);
        }
        Check(sites==7 && sets==7 && pipes==7 && patterns==15,"all towers, drifts, calls and pipe positions");
        Check(balances==238,"all six initial tank arrangements");
    }

    void VerifyCareAndRescue()
    {
        void Require(bool ok,string why)
        {
            if(!ok)throw new System.Exception(why);
        }
        PackRun Save(PackRun r)
        {
            var snapshot=JsonUtility.ToJson(r);
            var next=JsonUtility.FromJson<PackRun>(snapshot);
            Require(next.Sane && snapshot.Length<=4096 && JsonUtility.ToJson(next)==snapshot &&
                next.Status()==r.Status() && next.Guide()==r.Guide() && next.Details==r.Details,"Care or rescue checkpoint changed");
            return next;
        }
        void Step(PackRun r,int key,bool owner=false)
        {
            if(!r.Sane || !r.Act(key,owner) || !r.Sane)throw new System.Exception("Crew step "+key+" "+JsonUtility.ToJson(r));
        }
        void Block(PackRun r,int key)
        {
            string before=JsonUtility.ToJson(r);
            Require(!r.Act(key,false) && before==JsonUtility.ToJson(r),"Denied action changed campaign");
        }
        void Until(PackRun r,int phase)
        {
            for(int n=0;n<40 && r.phase!=phase;n++)Step(r,NextStep(r));
            Require(r.phase==phase,"Rescue route blocked");
        }
        int pairings=0,services=0,survivors=0;
        for(int design=0;design<9;design++)for(int demo=0;demo<2;demo++)
        {
            var calf=new PackRun{game=4,trial=demo==1,model=design*3,version=1,seed=187+design*43};
            var watch=new PackRun{game=5,trial=demo==1,model=design*2,version=1,seed=149+design*61};
            for(int stop=0;stop<calf.Span;stop++)
            {
                Until(calf,2);
                int exit=calf.ExitLane,page=calf.Diagnosis,gear=(design+stop)%3;
                int marks=calf.journal;
                Block(calf,4);
                Step(calf,4,true);
                Step(calf,gear,true);
                calf=Save(calf);
                for(int i=0;i<5;i++)Block(calf,i);
                Step(calf,3,true);
                Require(calf.Type==gear && calf.Diagnosis==page,"Fitting changed the host");
                pairings|=1<<(3*calf.Patient+gear);
                Step(calf,3);
                Step(calf,3);
                Step(calf,4);
                Require(!calf.careHint && calf.careBeat==0 && calf.journal==marks,"Back out without a case");
                Step(calf,3);
                for(int beat=1;beat<=3;beat++)
                {
                    int lane=calf.PulseLane;
                    Step(calf,(lane+1)%3);
                    Require(calf.careBeat==beat && calf.journal==marks && calf.careHint,"Wrong call should be retryable");
                    calf=Save(calf);
                    Require(calf.Guide().Contains(PackRun.Water[lane]),"Hint must appear on visible guide");
                    Step(calf,3);
                    Require(!calf.careHint,"Recover the original reading");
                    Step(calf,lane);
                    Require(beat==3 || calf.PulseLane!=lane,"The listening position should move");
                }
                Require(calf.phase==3 && exit!=calf.ExitLane && !calf.careHint,"Duet opens another passage");
                Step(calf,calf.ExitLane);
                calf=Save(calf);
                Require(calf.phase==5 && calf.journal==marks && (gear==2?calf.second==calf.JetLevel:
                    calf.first==(gear==0?calf.JetLane:calf.CoveLane)),"Receiver tracking and no premature record");
                Until(calf,4);
                Require(calf.HeardPulse(page) && calf.Status().Contains("Duet") && calf.careBeat==0,"Record upon surfacing");
                Block(calf,2);
                Step(calf,2,true);

                int site=watch.ReefPost,aid=1+(site+design)%2;
                Step(watch,2);
                Step(watch,2);
                Step(watch,0);
                Block(watch,3);
                Step(watch,4);
                Require(watch.Interviewed && watch.answers==0 && watch.watchCrew==0,"Keep the first interview on cancellation");
                Step(watch,2);
                if(stop>=3)
                {
                    Require(watch.SavedCrew==aid,"Local aid did not follow the tower");
                    Step(watch,3);
                    watch=Save(watch);
                    Block(watch,2-aid);
                    Step(watch,aid-1);
                }
                else
                {
                    Block(watch,3);
                    foreach(int clue in new[]{2,0,1})
                    {
                        Step(watch,clue);
                        Require(watch.Guide()==watch.Details,"Visible survivor clue");
                    }
                    watch=Save(watch);
                    Step(watch,3);
                    Step(watch,(watch.FirstTurn+1)%3);
                    watch=Save(watch);
                    Require(watch.inquiry==5 && watch.watchCrew==0 && watch.plotHint &&
                        watch.Details.Contains(PackRun.Water[watch.FirstTurn]),"Corrective clue on wrong plot");
                    Step(watch,3);
                    Step(watch,3);
                    Step(watch,watch.FirstTurn);
                    watch=Save(watch);
                    Step(watch,watch.LastTurn);
                    Step(watch,aid-1);
                    Require(watch.SavedCrew==0,"The tower record waits for the captain");
                }
                Require(watch.watchCrew==aid && watch.inquiry==0 && watch.answers==0,"One active aid");
                Until(watch,1);
                Step(watch,NextStep(watch));
                watch=Save(watch);
                services|=1<<((aid-1)*2+(watch.FalseAlarm?1:0));
                survivors|=1<<site;
                if(watch.FalseAlarm)Require(aid==1?watch.first==watch.LastTurn && watch.first==watch.EchoLane:
                    watch.second==watch.EchoDepth,"Prepared dive");
                else if(aid==1)Require(watch.first==watch.LastTurn && watch.Buoy(0)==watch.LastTurn &&
                    watch.Buoy(1)==watch.FirstTurn && watch.Buoy(2)==watch.LaunchLane,"Follow the survivor's track home");
                else for(int i=0;i<3;i++)Require(watch.ReefSet(i)==0,"Sea anchor cancels drift");
                Until(watch,4);
                Block(watch,3);
                Step(watch,4,true);
                Step(watch,4);
                Step(watch,3,true);
                watch=Save(watch);
                Require(watch.watchCrew==0 && ((watch.journal>>(9+2*site))&3)==aid,"Only the captain files the aid");
            }
            Require(calf.done && watch.done && calf.leg==(demo==1?3:6),"Standard stop count");
            Step(calf,0,true);
            Step(watch,0,true);
            Require((calf.journal==0)==calf.trial && (watch.journal==0)==watch.trial,"Keep campaign records only");
            var broken=calf.CopyRun();broken.careBeat=4;Require(!broken.Sane,"No pulse outside the escort");
            broken=calf.CopyRun();broken.journal|=1<<18;Require(!broken.Sane,"No unknown pulse pages");
            broken=watch.CopyRun();broken.answers=1;Require(!broken.Sane,"No orphan statements");
            broken=watch.CopyRun();broken.journal|=1<<15;Require(!broken.Sane,"No unknown tower aids");
            broken=watch.CopyRun();broken.plotHint=true;Require(!broken.Sane,"No misplaced route help");
            broken=watch.CopyRun();broken.careHint=true;Require(!broken.Sane,"No foreign probe state");
        }
        Check(pairings==511 && services==15 && survivors==7,"Every receiver and animal, both aids on both calls at all towers");
    }
}
#endif
