#if UNITY_EDITOR
using UnityEngine;
using BelowTheSurface.Multiplayer;

// Use only in a disposable test copy alongside HousingCheck and TideVaultCheck.
public partial class HousingCheck
{
    void VerifyKeeperCrew()
    {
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
}
#endif
