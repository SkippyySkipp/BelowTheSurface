#if UNITY_EDITOR || SCRATCH
using System;
using UnityEngine;
using BelowTheSurface.Multiplayer;
public partial class HousingCheck
{
    // No platform calls. Uses the shared NextStep solver for the mandatory legs.
    static int CareerKey(PackRun r)
    {
        if(!r.OnCourse || r.fulfilled || r.outingMet)return NextStep(r);
        int site=r.trial?r.outing-1:(r.passage-1)/3, task=r.trial?r.game==0?2:r.game==1?1:r.outing-1:(r.passage-1)%3;
        int Aim(int lane,int depth,int key)=>r.first!=lane?r.first<lane?1:0:r.second!=depth?r.second<depth?2:3:key;
        switch(r.game)
        {
            case 0:
                if(r.phase==2)return task==1?1:0;
                if(task==2 && r.phase==0 && r.SafeSteps<2)
                {
                    if(r.Council)return r.choice==1?0:3;
                    if(r.Parcel==0)return 4;
                    if(!r.Loaded)
                    {
                        if(r.second==0)return 1;
                        if(r.List!=0)return 0;
                        return 4;
                    }
                }
                break;
            case 1:
                if(r.Nature==0 && r.second!=site)return 4;
                if(r.Nature==task && task>0 && r.phase==1 && !r.SideSignal)return 3;
                break;
            case 2:
                if(r.phase==3 && r.frames==0)
                {
                    if(r.plan==0)return Aim(r.LakeBank(task),task,4);
                    if(r.plan==1)return r.choice==0?2:Aim(r.FishBank,0,4);
                    if(r.plan==2)return 1-r.EddyPush;
                    if(r.plan==3)return Aim(r.PlumeBank(r.second),r.second,2);
                }
                break;
            case 3:
                if(r.phase==0)return r.first!=site?site:r.second==0 || r.third!=task?4:3;
                if(r.phase==1)return !r.Meeting?4:r.plan==1?0:1;
                break;
            case 4:
                if(r.phase==5 && task!=2 && r.HasAlcove)return Aim(r.CoveLane,r.CoveLevel,4);
                break;
            case 5:
                if(r.phase==4)return !r.Traced?4:r.first!=task?task:3;
                if(r.phase==5)return r.second==0?r.AnswerPipe:3;
                if(r.phase==6)return r.LiftLevel?3:r.first>1?0:r.second>1?1:2;
                break;
            case 6:
                if(r.phase==3 && r.Interest!=3)return 2;
                if(r.phase==4)return r.ReefProfile(r.first)!=r.PreferredBed?0:r.Arrangement!=r.PreferredSeats?1:r.SwimRoute!=r.PreferredRoute?2:3;
                break;
            case 7:
                if(r.phase==6)return r.second==task?3:0;
                break;
            case 8:
                if(r.Casting && r.FilmKind!=task)return 1;
                if(r.phase==1 && r.choice/3!=r.leg%3)return 2;
                break;
            case 9:
                if(r.phase==3)return r.Coupled?r.Missing:3;
                if(r.phase==6)return r.choice==7?2:r.CheckedSeat(r.Cabin)?0:1;
                if(r.phase==7)return r.SealOpen?3:r.LockSeal;
                break;
        }
        return NextStep(r);
    }
    static void CareerMove(PackRun r,int k)
    {
        string before=$"#{171+r.game} model {r.model} request {r.passage} leg {r.leg} phase {r.phase} action {k}";
        if(!r.Sane || !r.Act(k,true) || !r.Sane)throw new Exception("Invalid step "+before+" "+JsonUtility.ToJson(r));
#if SCRATCH
        actions++;
#endif
    }
    static PackRun CrewJourney(PackRun r)
    {
        for(int j=0;j<350 && !r.done;j++)
        {
            int leg=r.leg;
            CareerMove(r,CareerKey(r));
            if(r.leg!=leg || r.model==0 || j%20==0)
            {
                string s=JsonUtility.ToJson(r);
                r=JsonUtility.FromJson<PackRun>(s);
                if(s.Length>4096 || !r.Sane || JsonUtility.ToJson(r)!=s)throw new Exception("Load failed "+s);
            }
        }
        if(!r.done)throw new Exception("No finish "+JsonUtility.ToJson(r));
        return r;
    }
    void VerifyCareerCrew()
    {
#if SCRATCH
        int designs=27;
#else
        int designs=1;
#endif
        for(int g=0;g<10;g++)
        {
            for(int m=0;m<designs;m++)
            {
                var r=CrewJourney(new PackRun{game=g,model=m,version=1,seed=31+g*83+m*7,trial=true});
                int open=g==0?4:1;
                for(int q=1;q<=3;q++)
                {
                    if(r.Act(q,false))throw new Exception("Guest replay");
                    CareerMove(r,q);
                    if(r.Charting || r.passage!=0 || r.stamps!=0 || r.outing!=q || r.leg!=0 || r.assisted || r.fulfilled)
                        throw new Exception("Trial crossed into chart");
                    r=CrewJourney(r);
                    if(r.leg!=3 || !r.outingMet || r.stamps!=0 || r.fulfilled || !r.trial)
                        throw new Exception("Unmet challenge "+JsonUtility.ToJson(r));
                }
                CareerMove(r,0);
                if(r.outing!=0 || r.outingMet)throw new Exception("Replay carried challenge");
                r=CrewJourney(r);
                r.chart=1;
                if(r.Sane)throw new Exception("Trial chart accepted");
                r=CrewJourney(new PackRun{game=g,model=m,version=1,seed=31+g*83+m*7});
                for(int n=1;n<=9;n++)
                {
                    if(r.Act(open,false))throw new Exception("Guest took chart");
                    CareerMove(r,open);
                    for(int j=0;j<3 && (r.chart-1)/3!=(n-1)/3;j++)CareerMove(r,1);
                    if(r.chart!=n || r.invite!=((n-1)%3!=0))throw new Exception("Lost local request "+n);
                    string save=JsonUtility.ToJson(r);
                    r=JsonUtility.FromJson<PackRun>(save);
                    for(int i=0;i<16;i++)
                        if(r.Act(i,false) || save!=JsonUtility.ToJson(r))throw new Exception("Guest changed course");
                    if(!r.Charting || r.ChartTask.Length==0 || r.ChartHelp.Length==0)throw new Exception("Route UI");
                    if(r.invite){CareerMove(r,3);if(r.invite)throw new Exception("Decline help");CareerMove(r,3);}
                    else if(r.Act(3,true))throw new Exception("Unmet help");
                    CareerMove(r,0);
                    if(r.passage!=n || r.fulfilled || r.Charting || r.assisted!=((n-1)%3!=0))
                        throw new Exception("Departure "+JsonUtility.ToJson(r));
                    r=CrewJourney(r);
                    if(!r.fulfilled || r.stamps!=(1<<n)-1)throw new Exception("Missed "+n+" "+JsonUtility.ToJson(r));
                }
                CareerMove(r,open);
                CareerMove(r,2);CareerMove(r,2);
                if(r.chart!=3 || !r.invite)throw new Exception("Repeat request");
                CareerMove(r,0);r=CrewJourney(r);
                if(r.stamps!=511 || !r.fulfilled)throw new Exception("Repetition");
                CareerMove(r,open);CareerMove(r,4);
                if(r.Charting || r.invite)throw new Exception("Back");
                CareerMove(r,0);
                if(r.passage!=0 || r.assisted || r.stamps!=511 || r.fulfilled)throw new Exception("Free sailing");
                r=CrewJourney(r);
                if(r.round!=11 || r.stamps!=511)throw new Exception("Lost passage count");
                r.passage=10;if(r.Sane)throw new Exception("Unknown route");
            }
            Check(true,"Nine chart requests, guest refusal, support, repeat and free passage #"+(171+g));
        }
    }
}
#endif
