using System;
using System.Collections.Generic;
using UnityEngine;

namespace BelowTheSurface.Ocean
{
    [Serializable] internal sealed class LowChapel
    {
        internal static readonly string[] Files={"Field notes","Crossed decks","Tomorrow’s pool","The answering light",
            "Sounding the dark","Chapel weights","Last minutes","Vanishing color","Stolen course","Silt cathedral","Open questions"};
        internal static readonly string[] Things={"Bell","Crown","Spool"};
        internal static readonly string[] Patterns={"One rib","Twin ribs","Three ribs"};
        internal static readonly string[] Tests={"Chalk","Lamp","Plate"};
        internal static readonly string[] Causes={"Cargo shifted","Collision","Scuttling"};
        // Each trace overlaps a competing explanation. Context comes from
        // comparing the clock with the rail and the fate of the cargo.
        static readonly string[,] Witnesses={
            {"Clock ran after list","Rail buckled","Snapped lashings"},
            {"Clock stopped at impact","Rail buckled","Lashings held"},
            {"Clock ran after list","Rail straight","Lashings held"}
        };
        internal static readonly string[] Hulls={"Iris","Shearwater","Limner","Vesta","Juniper","Wick"};
        internal static readonly string[] Marks={"Arch","Chimney","Needle"};
        internal const int All=511;
        public int page,cycle,solved,clues,selection,load,inside,last,history,coasts;
        public int lamps,flashes,mistakes,copyIndex,jets,annex,forecast,decisions,reason,notes;
        // Keep the physical consequences after closing a file. Zero is an
        // untouched site, preserving earlier voyages. A new cycle retains
        // the last landing until the keeper actually replaces its forecast.
        public int landing, landingLog, chamberLog;
        public bool flowRead;
        internal int Landing=>landing is >=1 and <=3?landing:0;
        internal bool ReturnedToPool=>Read(0) && (clues&6)!=0 && flowRead;
        internal int Alcove=>page!=5 || !Balanced?0:(clues&7)==3?1:2;
        internal float ListDegrees=>page==5?Mathf.Clamp((load-Weight)*1.48f,-6.3f,4.45f):0;
        internal bool HasRecord(bool weights,int key)=>key is >=1 and <=3 &&
            ((weights?chamberLog:landingLog)&(1<<(key-1)))!=0;
        internal static Vector3 Jetty=>new(-1.57f,.05f,9.64f);
        internal static Vector3 Register(int key)=>new(key==1?-1.67f:1.67f,1.13f,4.74f);
        internal Vector3 LogSpot=>page==5?Register(Alcove):Jetty+new Vector3(.67f,1.07f,-.65f);
        internal int RecordKey=>page==5?Alcove:page==2 || page==0?Landing:0;
        internal string Entry=>page==5?
            (Alcove==1?"The bell and crown share a casting mark. Two founders signed the mould.":
                "Under the spool, a single name. The last keeper paid both fares."):
            Landing==1?"The spar split at the old splice. A calf shelters under the fallen sail.":
            Landing==2?"An intact mast. The nursery is empty. Two tracks lead to deeper water.":
            "New lashings held. The calf has returned to the slip.";
        internal bool RecordOutcome(int key)
        {
            if(key==0 || key!=RecordKey || HasRecord(page==5,key))return false;
            if(page==5)chamberLog|=1<<(key-1);
            else landingLog|=1<<(key-1);
            return true;
        }
        public long began,lit,silt,echo;
        public bool heard,shining,repeat,recording;
        public bool unfinishedTrace;
        // Zero keeps pre-signal saves valid. The first genuine lock stores
        // a three-beat phrase as 1..8, separate from the live demonstration.
        public int taught;
        public List<Vector3> swim;
        // Optional reconstructions in Last minutes. Two bitsets store the
        // 27 chart settings and those reached without extra turns.
        public int wreckSheet,wreckDials,wreckTurns,wreckCopies,wreckClean;
        public bool wreckFiled;
        public long wreckAt;
        internal static int WreckMinutes(int model)=>model%3+1;
        internal static int WreckLoad(int model)=>model/3%3-1;
        internal static int WreckFlow(int model)=>model/9%3-1;
        internal static int WreckList(int model)=>WreckLoad(model)*WreckMinutes(model);
        internal static int WreckDrift(int model)=>WreckLoad(model)+WreckFlow(model)*WreckMinutes(model);
        internal int WreckLog(int seed)=>(Key(seed)/19%27+10*WreckSheet)%27;
        int WreckSheet=>wreckSheet is >=0 and <27?wreckSheet:0;
        int InitialModel(int seed)
        {
            int model=(Key(seed)/499%27+5*WreckSheet)%27;
            return model==WreckLog(seed)?(model+13)%27:model;
        }
        internal int WreckMinimum(int seed)
        {
            int a=InitialModel(seed),b=WreckLog(seed);
            return (WreckMinutes(b)-WreckMinutes(a)+3)%3+(WreckLoad(b)-WreckLoad(a)+3)%3+
                (WreckFlow(b)-WreckFlow(a)+3)%3;
        }
        internal bool WreckMatches(int seed,int window)
        {
            int goal=WreckLog(seed);
            return window switch
            {
                0=>WreckMinutes(wreckDials)==WreckMinutes(goal),
                1=>WreckList(wreckDials)==WreckList(goal),
                2=>WreckDrift(wreckDials)==WreckDrift(goal),
                _=>false
            };
        }
        internal bool ModelReady(int seed)=>page==6 && clues==7 && wreckTurns>0 && wreckDials==WreckLog(seed);
        bool TurnModel(int n,long ms)
        {
            if(clues!=7 || wreckFiled)return false;
            int place=n==0?1:n==1?3:9;
            wreckDials+=wreckDials/place%3==2?-2*place:place;
            wreckTurns=Math.Min(9999,wreckTurns+1);
            wreckAt=ms;
            return true;
        }
        static string Side(int x)=>x<0?-x+" port":x>0?x+" stbd":"centre";
        static string Measure(int rig,int n)=>n==0?WreckMinutes(rig)+" min":
            n==1?Side(WreckList(rig)):Side(WreckDrift(rig));
        internal string ModelHint(int seed,int n)
        {
            string dial=n==0?"Clock":n==1?"Load "+Side(WreckLoad(wreckDials))+"   ·   List":
                "Current "+Side(WreckFlow(wreckDials))+"   ·   Drift";
            return dial+" "+Measure(wreckDials,n)+
                " / "+Measure(WreckLog(seed),n)+(WreckMatches(seed,n)?"   ·   Match":"");
        }
        internal string ModelReport(int seed)
        {
            if(wreckFiled)
            {
                int total=0,clean=0;
                for(int i=0;i<27;i++)
                {
                    if((wreckCopies&(1<<i))!=0)total++;
                    if((wreckClean&(1<<i))!=0)clean++;
                }
                return (wreckTurns==WreckMinimum(seed)?"Perfect run":"Reconstruction filed")+"   ·   "+total+
                    "/27 charts   ·   "+clean+" perfect   ·   Reset for next";
            }
            if(ModelReady(seed))return "Matched in "+wreckTurns+" turns   ·   Test the cause in Cases";
            if(!WreckMatches(seed,0))return "Clock first. Time changes both list and drift.";
            if(!WreckMatches(seed,1))return "Shift the load until the rail lists like the wreck.";
            return "Turn the current until the cargo reaches the brass pin.";
        }
        internal string RejectTheory(int seed,int answer)
        {
            if(clues!=7)return !Read(0)?"Check the stopped clock.":!Read(1)?"Read the rail.":"Inspect the cargo lashings.";
            int cause=Address(seed);
            if(answer==cause && wreckTurns>0)return ModelReport(seed);
            if(answer is <0 or >2)return Instructions[6];
            if(Witnesses[answer,0]!=Witnesses[cause,0])
                return cause==1?"The clock stopped at the first jolt. What struck the hull?":
                    "The clock kept time as the deck rolled. Look at the lashings.";
            return cause==2?"The rail is straight and the cargo still tied. How did water enter?":
                "The rail bent from inside. What broke free on deck?";
        }
        internal static Vector3 Base(DivePlot p)=>p.bed+new Vector3(-7.77f,.351f,4.477f);
        internal static Vector3 Plinth(int i)=>new((i-1)*2.22f,1.174f,0);
        internal static Vector3 Steps=>new(0,1.61f,3.08f);
        // One stamped register per ordered pair, across case resets. Six hulls
        // each have five possible partners. Old casebooks have no stamps.
        public int registers;
        internal int RegisterKey(int seed)
        {
            int a=Left(seed),b=Right(seed);
            return 5*a+(b<a?b:b-1);
        }
        internal bool Copied(int seed)=>(registers&(1<<RegisterKey(seed)))!=0;
        internal bool Passage=>page==1 && Complete && inside==1;
        internal int PassageSide(int seed)=>Seam(seed,1)==0?-1:1;
        internal Vector3 Gangway(int seed)=>new(PassageSide(seed)*1.54f,0,0);
        internal Vector3 Desk(int seed)=>Gangway(seed)+new Vector3(.89f,1.251f,3.44f);
        internal string PassageHint(int seed)=>PassageSide(seed)<0?"Between ports 1 and 2":"Between ports 2 and 3";
        // Sender first, destination second, with the diagonal omitted.
        // A notebook is private to this cove. A stamp is independent of the
        // selected case, so old entries remain readable after a contradiction.
        internal static readonly string[] LastMail={
            "The bulbs are wrapped in your old passenger list.",
            "Your chart is dry. We lost the ink on our hands.",
            "Please keep a lamp at the rail until dawn.",
            "Your daughter caught her first silverfish today.",
            "Two ships in her drawing, one moon between them.",
            "The first bloom opened in the dark.",
            "I heard your bell. It was underneath us.",
            "The ferry left without a single footprint.",
            "Did your divers leave a ladder on our deck?",
            "At midnight our wake crossed itself.",
            "A pressed blue flower survived the flooding.",
            "That bell is in a crate. I packed it myself.",
            "Fold my map along the line of broken lights.",
            "Keep the brass key. The room belongs to you.",
            "The clock in your sketch is running backwards.",
            "We left a lamp. It washed up burning.",
            "The ferry came back with one passenger.",
            "I folded your map. Both coasts disappeared.",
            "There is a seventh place set in the galley.",
            "Someone is winding the watch under the floor.",
            "Tell her we framed the silver scale in gold.",
            "The ladder was ours. The wet boots were not.",
            "The key opens the same cabin on both ships.",
            "Keep the soup warm. I can see your window.",
            "Enclosed is the button missing from your coat.",
            "She drew the moon before either ship sailed.",
            "We followed your wake back to our own bow.",
            "The second hand stopped when I finished the sketch.",
            "The watch belongs to the missing ferryman.",
            "I sewed it on. The coat fits the other captain."
        };
        internal int NextRegister(int after)
        {
            int start=(uint)after<30?after:29;
            for(int i=1;i<=30;i++)
            {
                int key=(start+i)%30;
                if((registers&(1<<key))!=0)return key;
            }
            return -1;
        }
        internal static string FromTo(int n)
        {
            int left=n/5,right=n%5;
            return Hulls[left]+" to "+Hulls[right<left?right:right+1];
        }
        internal string Mail(int seed)
        {
            int key=RegisterKey(seed);
            return FromTo(key)+"   ·   "+LastMail[key];
        }
        internal int Key(int seed)=>unchecked((int)(((uint)seed*1664525u+(uint)cycle*1013904223u)>>5));
        internal int Left(int seed)=>Key(seed)%6;
        internal int Right(int seed)=>(Left(seed)+1+(Key(seed)/7)%5)%6;
        internal int Solution(int seed,int i)=>(Key(seed)/7+5*(int)page+2*i)%3;
        internal int Seam(int seed,int i)=>((Key(seed)>>(i*3))&1);
        internal int Window(int seed,int i)=>(Key(seed)%3+i+Seam(seed,i))%3;
        internal bool Read(int n)=>(clues&(1<<n))!=0;
        internal bool Done(int n)=>n>0 && (solved&(1<<(n-1)))!=0;
        internal bool Complete=>Done(page);
        internal int Weight=>(Read(0)?1:0)+(Read(1)?2:0)+(Read(2)?3:0);
        internal bool Balanced=>Weight==3 && load==3;
        internal int Evidence
        {
            get
            {
                int count=0;
                for(int i=1;i<=9;i++)if(Done(i))count++;
                return count;
            }
        }
        internal int Address(int seed)
        {
            if(page==1)return Seam(seed,0)+2*Seam(seed,1)+4*Seam(seed,2);
            // The original case is always first. The next 26 practice
            // charts cover other accidents with the same three instruments.
            if(page==6 && WreckSheet>0)return (Solution(seed,0)+WreckSheet+WreckSheet/3+WreckSheet/9)%3;
            return Solution(seed,0);
        }
        internal int Native(int seed)=>Key(seed)%3;
        internal int Lost(int seed)=>(Native(seed)+forecast)%3;
        internal bool Echoing(long ms)=>echo>0 && ms>=echo && ms-echo<3000;
        internal bool ReplyPulse(long ms)
        {
            if(page!=3 || !heard || echo<=0)return false;
            long at=ms-echo+2190;
            if(at<0 || at>=2100)return false;
            int beat=(int)(at/700);
            return at%700<((lamps&(4>>beat))==0?230:510);
        }
        internal string Phrase
        {
            get
            {
                string Beat(int mask)=>(lamps&mask)==0?"short":"long";
                return Beat(4)+" · "+Beat(2)+" · "+Beat(1);
            }
        }
        internal bool Haze(long ms)=>silt>0 && ms>=silt && ms-silt<11300;
        internal bool Open(int seed,int book,long ms)
        {
            if(page!=0 || book is <1 or >10 || ms<=0 || book==10 && Evidence<3)return false;
            page=book;began=ms;flowRead=false;
            clues=load=inside=selection=jets=lamps=flashes=copyIndex=0;
            silt=echo=lit=0;
            heard=shining=recording=false;
            if(book==6)
            {
                // Reset retries the same sheet until a successful physical
                // reconstruction. Filing a chart advances only this exercise.
                if(wreckFiled)wreckSheet=(WreckSheet+1)%27;
                wreckFiled=false;
                wreckTurns=0;
                wreckAt=0;
                wreckDials=InitialModel(seed);
            }
            if(book==3 && repeat)
            {
                heard=true;echo=ms+2730;
                // It begins on its own and misremembers a different beat each visit.
                int remembered=taught is >=1 and <=8?taught-1:0;
                mistakes=Mathf.Clamp(mistakes,0,999999)+1;
                lamps=remembered^(4>>((mistakes-1)%3));
            }
            if(book==8)
            {
                if(swim==null || swim.Count>12 || swim.Exists(p=>!InSurvey(p)))swim=new List<Vector3>();
                recording=unfinishedTrace=unfinishedTrace || swim.Count<4;
            }
            return true;
        }
        static bool InSurvey(Vector3 p)=>float.IsFinite(p.sqrMagnitude) && p.sqrMagnitude<=36 && p.x<=3 && p.y>=.62f;
        internal void Record(Vector3 relative)
        {
            if(page!=8 || !recording || !InSurvey(relative) || swim==null || swim.Count>=12)return;
            if(swim.Count==0 || (swim[^1]-relative).sqrMagnitude>=2.24f*2.24f)swim.Add(relative);
        }
        internal Vector3 Extrapolate(int seed,int which)
        {
            var end=swim[^1];
            Vector3 last=Vector3.ProjectOnPlane(end-swim[^2],Vector3.up).normalized;
            if(last.sqrMagnitude<.4f)last=Vector3.forward;
            var via=Quaternion.Euler(0,37*(Solution(seed,0)-1),0)*last;
            // Bend a continuation back toward the open column, away from the wreck.
            var far=end+via*4.314f;
            if(far.x>3 || far.x*far.x+far.z*far.z>36)via=Vector3.ProjectOnPlane(-end,Vector3.up).normalized;
            if(via.sqrMagnitude<.4f)via=Vector3.forward;
            var point=end+via*(1.79f+which*1.262f);
            point.y=Mathf.Clamp(point.y+.22f,1.3f,6f);
            return point;
        }
        internal Vector3 Target(int seed,int i)
        {
            if(page==1)return new Vector3((i-1)*3.08f,1.174f,0);
            return page==8 && !recording && swim?.Count>=4?Extrapolate(seed,i):Plinth(i);
        }
        internal bool Listen(bool on,long ms)
        {
            if(page!=3 || ms<began || ms-lit<210 || on==shining)return false;
            long pause=ms-(lit==0?began:lit);
            shining=on;lit=ms;
            if(on && flashes<3 && !heard)
            {
                flashes++;
                lamps=((lamps<<1)|(pause>=750?1:0))&7;
                if(flashes==3){heard=true;echo=ms+2430;}
            }
            return true;
        }
        internal bool Observe(int n,int seed,long ms,bool light,float side)
        {
            if(n is <0 or >2 || page<1 || page>9 || ms<began)return false;
            last=n;
            switch(page)
            {
                case 7:
                    if(!light)return false;
                    if(n==Address(seed))heard=true;
                    goto case 1;
                case 6:
                    if(Read(n))return TurnModel(n,ms);
                    clues|=1<<n;
                    if(clues==7)wreckAt=ms;
                    break;
                case 1:case 4:
                    if(Read(n))return false;
                    clues|=1<<n;
                    break;
                case 2:
                    if(n==0){clues|=1;flowRead=true;}
                    else if(Read(0))
                    {
                        forecast=n==1?(forecast+1)%3:0;
                        flowRead=false;
                        clues|=1<<n;
                    }
                    else return false;
                    break;
                case 3:
                    if(!heard || !Echoing(ms) || !light || n!=2 || selection!=0)return false;
                    selection=1;
                    if(!repeat)taught=1+(lamps&7);
                    repeat=true;
                    return Solve();
                case 5:
                    clues^=1<<n;
                    inside=Weight;
                    if(Balanced)return Solve();
                    break;
                case 8:
                    if(recording || swim==null || swim.Count<4 || n!=copyIndex)return false;
                    if(++copyIndex>=3)return Solve();
                    break;
                case 9:
                    if(!Haze(ms))jets=0;
                    jets|=1<<n;silt=ms;
                    if(jets==7)coasts|=side<0?1:2;
                    if(coasts==3)annex=1;
                    break;
                default:return false;
            }
            return true;
        }
        internal bool Decide(int answer,int seed,long ms)
        {
            if(answer<0 || answer>7 || ms<began)return false;
            switch(page)
            {
                case 1:
                    if(clues!=7 || answer!=Address(seed))return false;
                    inside=1;return Solve();
                case 2:
                    if(!ReturnedToPool || answer!=Lost(seed))return false;
                    landing=1+answer;
                    return Solve();
                case 6:
                    if(clues!=7 || answer!=Address(seed) || wreckFiled)return false;
                    if(wreckTurns>0)
                    {
                        if(!ModelReady(seed))return false;
                        wreckFiled=true;
                        wreckAt=ms;
                        int pin=1<<wreckDials;
                        wreckCopies|=pin;
                        if(wreckTurns==WreckMinimum(seed))wreckClean|=pin;
                    }
                    return Solve();
                case 4:
                    if(clues!=7 || answer!=Address(seed))return false;
                    return Solve();
                case 5:
                    if(answer is <1 or >3 || load+answer>3 || Weight<load+answer)return false;
                    load+=answer;
                    if(Balanced)return Solve();
                    return true;
                case 7:
                    if(clues!=7 || !heard || answer!=Address(seed))return false;
                    return Solve();
                case 9:
                    if(jets!=7 || !Haze(ms) || answer!=Address(seed))return false;
                    return Solve();
                case 10:
                    if(answer is 1 or 2 && decisions==0 && Evidence>=3)
                    {
                        decisions=answer;reason=Evidence;notes|=1<<answer;
                        history|=solved;
                        return true;
                    }
                    if(answer==0 && decisions>0 && (Evidence>reason || annex==1 || mistakes>0))
                    {
                        decisions=0;cycle++;solved=coasts=annex=forecast=mistakes=0;
                        swim=null;unfinishedTrace=false;
                        return true;
                    }
                    return false;
                default:return false;
            }
        }
        internal bool Solve()
        {
            if(page<1 || page>9)return false;
            solved|=1<<(page-1);
            return true;
        }
        internal bool Control(int command,int value,int seed,long ms)
        {
            if(command==100)return Open(seed,value,ms);
            if(page==0)return false;
            if(command==101 && value==1 && page==8)
            {
                swim=null;copyIndex=0;recording=unfinishedTrace=false;page=0;
                return true;
            }
            if(command==101 && value==0){page=0;recording=false;return true;}
            if(command==103)return Decide(value,seed,ms);
            if(command==104 && value==0 && page==8 && recording && swim?.Count>=4){recording=unfinishedTrace=false;return true;}
            if(command==105 && value==0)
            {
                int saved=page;page=0;
                if(saved==8){swim=null;unfinishedTrace=false;}
                return Open(seed,saved,ms);
            }
            return false;
        }
        internal static string Code(int bits)=>(bits%2==0?"A":"B")+((bits&2)==0?"A":"B")+((bits&4)==0?"A":"B");
        internal static readonly string[] Instructions={
            "Open a file to bring its instruments to the west shelf.",
            "Read three windows. Compare each view with the A and B landmarks in your notes.",
            "Read the left pool. Divert or restore the flow. Reread the pool, file the result and visit the slip north of the arches.",
            "Flash three times. Wait longer in the dark for a long beat. Use the lit right lock when the left light holds.",
            "Take all three soundings. Identify what lies below.",
            "Lift 3 kg and return 3 kg in Cases. Try a pair or one weight. Check the open alcove behind the ports. Reset frees the floor.",
            "Read all three traces. Try a cause, or use the ports again to match the chart before filing.",
            "Use a lit headlamp on each tile. Count the ribs on the one that swallows light.",
            "Swim within six metres of the windows. Record four separated points, turn back and revisit.",
            "Use three jets in quick succession. Read the buried mark. Repeat from the other side for an annex.",
            "File a theory. Reopen it after new evidence, a second survey or a mistaken reply."
        };
        internal static readonly string[] Futures={"Split mast","No calf","Unbroken spar"};
        internal static readonly string[] Depths={"Shark","Nautilus","Bathysphere"};
        internal string EvidenceLine(int seed,int n)
        {
            string[] set;
            switch(page)
            {
                case 1:return "Port "+(n+1)+"   ·   "+Marks[Window(seed,n)];
                case 2:return flowRead?Futures[Lost(seed)]:"Reread the pool at the left port.";
                case 3:return heard?(repeat?"It changed one beat. ":"It copied you. ")+Phrase:"Flashes   ·   "+flashes+" of 3";
                case 4:
                    set=Address(seed)==0?new[]{"Saw teeth","A great dorsal shadow","Forked tail"}:Address(seed)==1?
                        new[]{"Spiral groove","A silver opening","Coiled shell"}:new[]{"Soot line","An orange eye","An iron hatch"};
                    return Tests[n]+"   ·   "+set[n];
                case 5:return Things[n]+"   ·   "+(n+1)+" kg";
                case 6:
                    string trace=Witnesses[Address(seed),n];
                    if(wreckFiled && n==2)return ModelReport(seed);
                    if(WreckSheet>0 && n==0)trace="Drill "+(WreckSheet+1)+"   ·   "+trace;
                    return trace+"   ·   "+(n==0?"Time":n==1?"List":"Drift")+" "+
                        (wreckTurns>0?Measure(wreckDials,n)+" / ":"")+Measure(WreckLog(seed),n);
                case 7:return Patterns[n]+(n==Address(seed)?"   ·   Absorbed":"   ·   Reflected");
                case 8:return recording?"Positions recorded   ·   "+(swim?.Count??0):"False markers   ·   "+copyIndex+" of 3";
                case 9:return "Jets   ·   "+(jets==7?"Foundation visible":((jets&1)+((jets>>1)&1)+(jets>>2))+" of 3");
                default:return "Field evidence   ·   "+Evidence;
            }
        }
    }
}
