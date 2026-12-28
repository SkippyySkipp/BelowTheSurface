#if UNITY_EDITOR
using System.Collections.Generic;
using BelowTheSurface.Ocean;
using UnityEngine;

public partial class HousingCheck
{
    void VerifyChapelCrew()
    {
        const int seed=734281;
        CheckDelayedSignal(seed);
        CheckBorrowedRoute(seed);
        var file=new LowChapel();
        bool Tap(int i)=>file.Observe(i,seed,2400,false,0);
        bool Record()=>Tap(2) && Tap(0) && Tap(1) && file.clues==7;
        bool Reset()=>file.Control(105,0,seed,2100);
        bool Match()
        {
            // Follow the physical evidence, without reading the answer.
            for(int i=0;i<3;i++)
            {
                for(int j=0;j<2 && !file.WreckMatches(seed,i);j++)if(!Tap(i))return false;
                if(!file.WreckMatches(seed,i))return false;
            }
            return file.ModelReady(seed);
        }
        bool File()=>file.Control(103,file.Address(seed),seed,2500);
        Check(file.Control(100,6,seed,1000) && file.Address(seed)==file.Solution(seed,0) &&
            !Tap(-1) && !Tap(3) && !File() && !file.Observe(0,seed,999,false,0),
            "west shelf requires a current witness and three real readings");
        string clue=file.RejectTheory(seed,0);
        Check(Tap(0) && !Tap(0) && file.wreckTurns==0 && clue!=file.RejectTheory(seed,0) && !File(),
            "a duplicate clock check cannot turn an unopened model or replace the rail");
        Check(Tap(2) && Tap(1) && !file.Decide((file.Address(seed)+1)%3,seed,2500) &&
            !file.Complete && file.clues==7 && File() && file.Complete && !file.wreckFiled &&
            file.wreckCopies==0,"ordinary cause remains available without a chart stamp");
        int initial=file.wreckDials;
        Check(Tap(0) && Tap(0) && Tap(0) && file.wreckDials==initial && !File() &&
            file.wreckCopies==0 && file.wreckTurns==3,"returning to the initial time cannot fake a reconstruction");
        Check(Reset() && file.wreckSheet==0 && file.wreckTurns==0 && file.clues==0 &&
            file.Complete && file.wreckDials==initial && Record(),"reset retries the same sheet without erasing basic evidence");
        Check(Tap(1) && Tap(1) && Tap(1) && Match() && File() && file.wreckFiled && file.wreckClean==0 &&
            file.wreckCopies==1<<file.WreckLog(seed) && !File() && !Tap(0),
            "extra turns cost a perfect stamp and filed charts cannot be resubmitted");
        int copies=file.wreckCopies;
        file=JsonUtility.FromJson<LowChapel>(JsonUtility.ToJson(file));
        Check(file.wreckFiled && file.wreckCopies==copies && file.Complete && file.Control(101,0,seed,2500) &&
            file.Control(100,4,seed,2600) && file.wreckCopies==copies && file.Control(101,0,seed,2700) &&
            file.Control(100,6,seed,2100) && file.wreckSheet==1,"stored chart survives other cases and moves to the next drill");
        int charts=0,causes=0;
        bool solve=true,unique=true,feedback=true;
        var leads=new HashSet<string>();
        for(int sheet=0;sheet<27;sheet++)
        {
            if(sheet!=0)solve&=Reset();
            solve&=Record();
            int answer=file.Address(seed),pin=1<<file.WreckLog(seed);
            unique&=(charts&pin)==0;
            charts|=pin;
            causes|=1<<answer;
            int old=file.wreckCopies;
            for(int guess=0;guess<3;guess++)if(guess!=answer)
            {
                feedback&=!file.Decide(guess,seed,2500) && file.clues==7 && file.wreckCopies==old;
                leads.Add(file.RejectTheory(seed,guess));
            }
            solve&=Match() && file.wreckTurns==file.WreckMinimum(seed) && file.wreckTurns is >=1 and <=6;
            solve&=File() && (file.wreckClean&pin)!=0 && file.Evidence==1;
        }
        Check(feedback && leads.Count>=4,"distinct wrong theories point back to evidence without discarding it");
        Check(unique && charts==(1<<27)-1 && causes==7,"one full notebook covers every configuration and all three causes");
        Check(solve && file.wreckCopies==charts && file.wreckClean==charts &&
            file.ModelReport(seed).Contains("27/27"),"27 shortest chart solutions upgrade earlier stamps and pay no duplicate evidence");
        bool all=true;
        for(int log=0;log<27;log++)
        for(int model=0;model<27;model++)
        {
            file=new LowChapel{wreckSheet=log};
            all&=file.Open(seed,6,1000) && Record();
            file.wreckDials=model;
            file.wreckTurns=1;
            bool lined=file.WreckMatches(seed,0) && file.WreckMatches(seed,1) && file.WreckMatches(seed,2);
            all&=lined==(file.WreckLog(seed)==model) && Match() && file.wreckTurns<=7;
        }
        Check(all,"all 729 model and chart pairings have unambiguous evidence and recover without a reset");
    }

    void CheckDelayedSignal(int seed)
    {
        bool copied=true,repeated=true,quiet=true;
        for(int phrase=0;phrase<8;phrase++)
        {
            var file=new LowChapel();
            long time=5000;
            copied&=file.Open(seed,3,time);
            for(int i=0;i<3;i++)
            {
                time+=(phrase&(4>>i))==0?360:960;
                copied&=file.Listen(true,time) && !file.Listen(true,time+100) && !file.Listen(false,time+100);
                if(i!=2){time+=320;copied&=file.Listen(false,time);}
            }
            file=JsonUtility.FromJson<LowChapel>(JsonUtility.ToJson(file));
            copied&=file.lamps==phrase && file.heard && !file.Complete && !file.ReplyPulse(time);
            for(int i=0;i<3;i++)
            {
                long beat=file.echo-2190+i*700;
                copied&=file.ReplyPulse(beat+110) && file.ReplyPulse(beat+330)==((phrase&(4>>i))!=0) &&
                    !file.ReplyPulse(beat+610) && !file.Echoing(beat+110);
            }
            quiet&=!file.Observe(2,seed,file.echo-1,true,0) && !file.Observe(2,seed,file.echo,false,0) &&
                !file.Observe(0,seed,file.echo,true,0) && file.Observe(2,seed,file.echo+80,true,0) &&
                !file.Observe(2,seed,file.echo+90,true,0) && file.taught==phrase+1;
            file=JsonUtility.FromJson<LowChapel>(JsonUtility.ToJson(file));
            for(int k=0;k<3;k++)
            {
                long now=file.echo+4500;
                repeated&=file.Control(101,0,seed,now) && file.Open(seed,3,now+50) &&
                    file.lamps==(phrase^(4>>k)) && file.taught==phrase+1 &&
                    !file.Observe(2,seed,file.echo+3000,true,0);
            }
        }
        Check(copied,"all eight lamp rhythms replay in three distinct beats after a reload");
        Check(quiet && repeated,"only a lit right lock in the hold window counts once, each repeat alters one beat");
    }

    void CheckBorrowedRoute(int seed)
    {
        var f=new LowChapel();
        f.Open(seed,8,1200);
        f.Record(new Vector3(float.NaN,2,1));
        f.Record(new Vector3(4,2,1));
        f.Record(new Vector3(-2,2,-2));
        f.Record(new Vector3(-2,2,-1.9f));
        f.Record(new Vector3(-2,2,1));
        Check(f.swim.Count==2 && !f.Control(104,0,seed,1400) && f.Control(101,0,seed,1500),
            "only separated local swims are retained and a short trace cannot turn");
        f=JsonUtility.FromJson<LowChapel>(JsonUtility.ToJson(f));
        f.Open(seed,8,1600);
        f.Record(new Vector3(1,2,1));f.Record(new Vector3(2.98f,2,-1));
        Check(f.swim.Count==4 && f.Control(101,0,seed,1700) && f.Open(seed,8,1750) && f.recording &&
            f.Control(104,0,seed,1800) && !f.Observe(2,seed,1900,false,0) &&
            f.Observe(0,seed,2000,false,0),"unfinished route resumes and waits for a deliberate turn");
        var next=f.Target(seed,1);
        f=JsonUtility.FromJson<LowChapel>(JsonUtility.ToJson(f));
        Check(f.copyIndex==1 && next==f.Target(seed,1) && !f.Observe(0,seed,2200,false,0) &&
            f.Observe(1,seed,2300,false,0) && f.Observe(2,seed,2400,false,0) && f.Complete,
            "late reader continues the same ordered markers after the saved turn");
        bool bounded=true;
        for(int i=0;i<81;i++)
        {
            var far=f.Target(seed+i,2);
            bounded&=far.x<=3 && far.x*far.x+far.z*far.z<=36.001f;
        }
        Check(bounded && f.Control(101,1,seed,2500) && f.page==0 && !f.recording && f.swim==null && f.Done(8),
            "continuations stay in the west shelf and withdrawing removes positions but keeps evidence");
        f=JsonUtility.FromJson<LowChapel>(JsonUtility.ToJson(f));
        f.Record(Vector3.up);
        Check((f.swim?.Count??0)==0 && !f.recording && f.Open(seed,8,2600) &&
            f.recording && f.swim.Count==0 && f.copyIndex==0,"no silent recording or restored markers after erasure");
    }
}
#endif
