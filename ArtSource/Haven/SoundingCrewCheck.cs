#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using BelowTheSurface.Multiplayer;

public partial class HousingCheck
{
    static void SoundingMove(PackRun r,int key,bool owner=false)
    {
        int version=r.version;
        if(!r.Sane || !r.Act(key,owner) || r.version!=version+1 || !r.Sane)
            throw new Exception("Invalid campaign step "+key+" in "+r.game+" / "+r.leg+" / "+r.phase);
    }
    static PackRun SoundingSave(PackRun r)
    {
        var saved=r.trial?r:r.WorldCheckpoint();
        var text=JsonUtility.ToJson(saved);
        var copy=JsonUtility.FromJson<PackRun>(text);
        if(copy==null || !copy.Sane || text.Length>4096 || copy.Status()!=r.Status() || copy.Guide()!=r.Guide() ||
            copy.Details!=r.Details || string.Join("|",copy.Actions())!=string.Join("|",r.Actions()))
            throw new Exception("Lost station on reload "+r.game);
        return copy;
    }
    // Search the movement rules themselves. No save is edited to place the
    // probe on a target or to count a gap as reached.
    static string CalfPath(PackRun run)
    {
        var open=new Queue<(PackRun r,string path)>();
        open.Enqueue((run,""));
        var seen=new HashSet<int>();
        while(open.Count>0)
        {
            var here=open.Dequeue();
            var pos=here.r.CalfPosition;
            if(!seen.Add(pos.x+3*(pos.y+3*(pos.strokes%3+3*pos.found))))continue;
            for(int i=0;i<4;i++)
            {
                var next=here.r.CopyRun();
                SoundingMove(next,i);
                if(next.Escort)return here.path+i;
                if(next.misses==here.r.misses)open.Enqueue((next,here.path+i));
            }
        }
        throw new Exception("No tide-safe path through nursery");
    }
    void VerifySoundingCampaigns()
    {
        void Must(bool ok,string reason){if(!ok)throw new Exception(reason);}
        void Deny(PackRun r,int key)
        {
            string before=JsonUtility.ToJson(r);
            Must(!r.Act(key,false) && before==JsonUtility.ToJson(r),"Guest changed a signed choice");
        }
        void Reach(PackRun r,int phase)
        {
            for(int i=0;r.phase!=phase && i<36;i++)SoundingMove(r,NextStep(r));
            Must(r.phase==phase,"Could not reach "+phase+" in "+r.game);
        }
        int routes=0,patients=0,lanePairs=0,convoys=0,patterns=0,aids=0,worst=0;
        for(int design=0;design<9;design++)
        for(int test=0;test<2;test++)
        {
            PackRun Begin(int game)=>new PackRun{game=game,seed=73+design*157+test*47,
                version=1,model=design*3,trial=test!=0};
            var city=Begin(3);var calf=Begin(4);var watch=Begin(5);
            for(int leg=0;leg<city.Span;leg++)
            {
                int quay=(leg+design)%3;
                SoundingMove(city,quay);
                SoundingMove(city,4);SoundingMove(city,3);SoundingMove(city,quay);
                Deny(city,0);
                SoundingMove(city,4);
                Must(city.FerryOpen && city.BoatNight.bells==4 && city.AvailableCrews is >=1 and <=3,"Launch before the final bell");
                var bad=city.CopyRun();bad.lastFerry=3;
                Must(!bad.Sane,"Bad ferry prefix");
                var other=city.CopyRun();SoundingMove(other,3);SoundingMove(other,3);
                Must(other.BoatNight.aboard==0 && other.BoatNight.bells==4 && other.BoatNight.safe==0,"Restart ferry");
                SoundingMove(city,3);
                int port=city.FloodShelter(quay),toll=city.CrossingCost(city.BoatNight,port);
                city=SoundingSave(city);
                Must(city.BoatNight.aboard==quay+1 && !city.Act(quay,false),"Already moored");
                SoundingMove(city,port);
                Must(city.BoatNight.safe==1<<quay && city.BoatNight.bells==4-toll,"Move passenger exactly once");
                SoundingMove(city,4);
                city=SoundingSave(city);
                Must(city.lastFerry<0,"Stage the ferry");
                Deny(city,0);
                SoundingMove(city,4);SoundingMove(city,4);
                if(leg>0)
                {
                    SoundingMove(city,2);SoundingMove(city,2);
                    Must(city.lastFerry<0 && city.BoatNight.safe==1<<quay,"Compare without disturbing the launch");
                }
                SoundingMove(city,0,true);
                if(!city.trial || !city.done)
                {
                    Must((city.Ferrymen(city.currentTide)&7)==1<<quay,"Rescue follows branch");
                    var embark=new PackRun.BoatLog{pier=quay,bells=4};
                    for(int i=0;i<3;i++)if(i!=quay)Must(city.CrossingCost(embark,i)==1,"Crew pilot lost");
                }
                routes++;

                Reach(calf,3);
                int page=calf.Diagnosis;
                SoundingMove(calf,3);
                patients|=1<<calf.Patient;
                bad=calf.CopyRun();bad.eddyRun=-1;
                Must(!bad.Sane,"No unfinished nursery access");
                other=calf.CopyRun();SoundingMove(other,4);
                Must(!other.InNursery && other.phase==3 && other.visited==calf.visited,"No record on withdrawal");
                int records=calf.visited;
                string solution=CalfPath(calf);
                worst=Math.Max(worst,solution.Length);
                foreach(char stroke in solution)
                {
                    SoundingMove(calf,stroke-'0');
                    if(calf.CalfPosition.strokes==2)calf=SoundingSave(calf);
                }
                calf=SoundingSave(calf);
                Must(calf.QuietRoute && calf.visited==records,"No premature nursery record");
                int fold=calf.FoldId;
                while(calf.first!=calf.QuietRing)SoundingMove(calf,calf.first<calf.QuietRing?1:0);
                while(calf.second!=calf.QuietLevel)SoundingMove(calf,calf.second<calf.QuietLevel?2:3);
                Must(calf.ByCalf && !calf.InJet && !calf.InCove,"Distinct third ring");
                SoundingMove(calf,4);
                Must(calf.InJet && calf.SeenFold(fold) && calf.foldIndex==1,"Calf track records one fold, aligns next");
                Reach(calf,4);Deny(calf,2);
                Must(calf.KnowsNursery(page) && calf.eddyRun==0,"Homecoming files the survey");
                SoundingMove(calf,2,true);
                lanePairs++;

                int post=watch.ReefPost,lead=1+(design+leg)%2;
                SoundingMove(watch,2);SoundingMove(watch,3);
                Must(watch.OnConvoy && watch.Interviewed,"Follow survivor into dusk");
                other=watch.CopyRun();SoundingMove(other,4);
                Must(other.Interviewed && other.convoy==0 && other.visited==watch.visited,"No aid on withdrawal");
                for(int stage=0;stage<2;stage++)
                {
                    int signal=-1,trap=-1,open=0;
                    for(int i=0;i<3;i++)
                    {
                        if(watch.Actions()[i]==""){Deny(watch,i);continue;}
                        int sent=watch.SendCount(i),reply=watch.ReplyCount(i);
                        bool trueCall=post==0?reply==sent%3+1:post==1?reply==(sent==1?3:sent-1):sent+reply==4;
                        if(!trueCall)trap=i;
                        else if(watch.ConvoyRole(i)==(stage==0?lead:3-lead))signal=i;
                        open++;
                    }
                    Must(open==3-stage && signal>=0 && trap>=0,"Both boats and the echo readable");
                    SoundingMove(watch,trap);int prior=watch.misses;
                    SoundingMove(watch,3);
                    Must(watch.OnConvoy && watch.misses==prior+1 && watch.LitBoat==trap,"Mistaken beam cannot land a crew");
                    SoundingMove(watch,signal);watch=SoundingSave(watch);
                    SoundingMove(watch,3);
                }
                Must(!watch.OnConvoy && watch.Tender==lead,"First vessel supplies the crew");
                Reach(watch,1);SoundingMove(watch,NextStep(watch));
                patterns|=1<<((lead-1)*2+(watch.FalseAlarm?1:0));
                if(watch.FalseAlarm)Must(lead==1?watch.first==watch.EchoLane:watch.second==watch.EchoDepth,"Prepared dive");
                else if(lead==1)Must(watch.first==watch.Buoy(0),"Pilot meets the convoy");
                Reach(watch,4);Deny(watch,3);
                SoundingMove(watch,3,true);
                watch=SoundingSave(watch);
                Must((watch.visited>>(7+post*2)&3)==lead && watch.convoy==0,"Only the captain files the tender");
                aids|=1<<(2*post+lead-1);
                convoys++;
            }
            if(!city.trial)
            {
                int old=city.quayA;
                SoundingMove(city,2,true);SoundingMove(city,1,true);
                SoundingMove(city,3,true);city=SoundingSave(city);SoundingMove(city,3,true);
                Must(city.currentTide==1 && city.quayB==(old>>3) && city.quayA==old,"Fork carries earlier ferry crews only");
            }
            SoundingMove(city,0,true);SoundingMove(calf,0,true);SoundingMove(watch,0,true);
            Must((city.quayA==0)==city.trial && (calf.visited==0)==calf.trial &&
                (watch.visited==0)==watch.trial,"Replay clears only trial crews");
            var broken=city.CopyRun();broken.quayC=1;
            Must(!broken.Sane,"No crews on an empty timeline");
            broken=watch.CopyRun();broken.convoy=1;
            Must(!broken.Sane,"No dusk watch before the interview");
            broken=calf.CopyRun();broken.eddyRun=int.MinValue;
            Must(!broken.Sane,"Reject foreign movement history");
        }
        Check(routes==81,"Last ferry across 81 proposals, branch inheritance, captain signatures and trial replay");
        Check(lanePairs==81 && patients==7 && worst<=12,"Nursery paths for all three hosts, 81 escorts and safe return, longest "+worst);
        Check(convoys==81 && aids==63 && patterns==15,"Convoy marks, both kinds of help on both calls, 81 watches at three stations");
    }

#if !SCRATCH
    System.Collections.IEnumerator SoundingFrames(UnityEngine.UIElements.VisualElement root,Transform mount)
    {
        using(var cabin=new BelowTheSurface.Player.ExpansionCabin(root,mount,null,null))
        {
            for(int game=3;game<=5;game++)
            {
                cabin.Select(game);Call(cabin,"Begin",true);
                var r=(PackRun)Get(cabin,"playing");
                void Move(int key)=>Call(cabin,"Drive",key);
                if(game==3){Move(1);Move(4);Move(3);Move(1);Move(4);Move(3);}
                if(game==4)
                {
                    for(int i=0;i<16 && r.phase!=3;i++)Move(NextStep(r));
                    Move(3);Move(0);
                }
                if(game==5){Move(2);Move(3);}
                Check(r.Sane && (game==3?r.FerryOpen:game==4?r.InNursery:r.OnConvoy),"Open local station with title controls "+game);
                var scene=(CoopSession.PackVista)Get(cabin,"scene");
                for(int i=0;i<18;i++)scene.Draw(r,.081f);
                for(int i=0;i<6;i++){cabin.Tick();yield return null;}
                EndUI(game==3?"LastFerry":game==4?"CalfNursery":"Convoy");
            }
        }
    }
#endif
}
#endif
