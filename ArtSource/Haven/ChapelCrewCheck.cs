#if UNITY_EDITOR
using System.Collections.Generic;
using BelowTheSurface.Ocean;
using UnityEngine;

public partial class HousingCheck
{
    void VerifyChapelCrew()
    {
        const int seed=734281;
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
}
#endif
