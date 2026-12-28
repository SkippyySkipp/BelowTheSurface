using System;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    internal sealed partial class HarborLog
    {
        public OffingBook offing;
        internal OffingBook Offing=>offing??=new OffingBook();
    }
    [Serializable] internal sealed partial class OffingBook
    {
        public int revision,wins,taken,escape,terms,parts,front,suit,depth,air,hull,near,seed,legacy,log,chart;
        public int safeAir,safeDepth,reserve,burden,bellBest,ventBest;
        public int[] stamps;
        public Vector3 safe;
        public Vector3[] track;
        public int[] best;
        public int shoreWins,shoreRoutes,shoreFinds;
        public int drafts,experiments;
        public int draftRuns,contracts;
        internal int Best(int mode)=>best?.Length==8?best[mode]:0;
        // The skiff tops out at 1,154. Live observations share the old score slot.
        internal int ReefBest=>Best(5)>=ReefSequence.BaseScore?Best(5):0;
        internal bool FileReef(ReefSequence series)
        {
            if(series==null || !series.Develop(out int score))return false;
            Record(5,score);
            return true;
        }
        internal int VoyageSeed(int mode,int place,int plate)
        {
            int basis=mode switch
            {
                0=>seed,1=>unchecked(escape*17+place+shoreWins*10139),
                2=>unchecked(place+draftRuns*7919),4=>legacy,
                6=>unchecked(place+contracts*5189),7=>plate,_=>place
            };
            return (int)((uint)basis%170003)+31;
        }
        internal bool Allows(HarborLog logbook,int mode,int plate)
        {
            if(mode is <0 or >7)return false;
            if(mode==0)return near>0 && track?.Length>1;
            if(mode==4)return logbook.Pilot.visits>0 && legacy>0;
            return mode==7 || plate==0;
        }
        internal void Remember(int tide,int ship,int tools,int oxygen,int water,int world,Vector3[] points,
            int startAir=0,int startDepth=0,int supply=0,int load=0,int[] elapsed=null)
        {
            if(points==null || points.Length<2 || points.Length>24)return;
            foreach(var v in points)if(!float.IsFinite(v.sqrMagnitude))return;
            safe=points[0];track=points;
            safeAir=Mathf.Clamp(startAir,0,100);safeDepth=Mathf.Max(0,startDepth);
            reserve=Mathf.Clamp(supply,0,360);burden=Mathf.Clamp(load,0,2);
            stamps=elapsed?.Length==points.Length?elapsed:null;
            front=tide;suit=tools;air=Mathf.Clamp(oxygen,0,100);depth=water;hull=ship;
            seed=unchecked(world^(int)safe.x*73^(int)safe.z*17^tools*97^tide);
            near++;revision++;
        }
        internal bool Save(HarborLog book,int mode,int place,string tape)
        {
            if(string.IsNullOrEmpty(tape) || tape.Length is <10 or >367 || mode is <0 or >7)return false;
            if(mode==0)
            {
                if(!Allows(book,0,0) || tape[0]!='D' || tape[1] is <'0' or >'2')return false;
                var dive=new OffingDive(this,tape[1]-'0');
                for(int i=2;i<tape.Length;i++)if(!dive.Move(tape[i]) || dive.lost)return false;
                if(!dive.home)return false;
                if(dive.bell)bellBest=Mathf.Max(bellBest,dive.Score);
                else ventBest=Mathf.Max(ventBest,dive.Score);
                Record(0,dive.Score);
                return true;
            }
            if(!ReplayCrossing(book,mode,place,tape,null,out var sea,out var shore))return false;
            int kit=sea.kit;
            if(mode==1)
            {
                if(shore!=null)
                {
                    if(escape is >=1 and <=3)shoreRoutes|=1<<((escape-1)*3+kit);
                    if(shore.Chart)shoreFinds|=1<<kit;
                    if(shoreWins<int.MaxValue)shoreWins++;
                    // Old skiff-only practice earns a score, never the next island's rig.
                    escape=kit+1;
                }
            }
            if(mode==2)
            {
                parts|=sea.tried;
                drafts|=1<<sea.recipe;
                draftRuns=NextPass(draftRuns);
            }
            if(mode==3)experiments|=sea.observed<<(sea.Rule*3);
            if(mode==4)log|=1<<sea.turns;
            if(mode==6){terms|=1<<kit;contracts=NextPass(contracts);}
            if(mode!=3 && sea.HasLaw && sea.observed==7)lawVoyages|=1<<(sea.LawIndex*8+mode);
            // A plain skiff lap has an all-zero plate. Keep the last actual
            // postcard bay available for a long voyage after practice.
            if(mode==7 && int.TryParse(tape.AsSpan(1,6),out int plate) && plate>0)chart=plate;
            Record(mode,sea.Score);
            return true;
        }
        bool ReplayCrossing(HarborLog book,int mode,int place,string tape,LongVoyage route,
            out SidePass sea,out CastawayRun shore)
        {
            sea=null;shore=null;
            if(string.IsNullOrEmpty(tape) || tape.Length is <10 or >367)return false;
            if(mode==1 && tape[0]=='S')
            {
                int end=tape.IndexOf('.');
                if(end<2 || end>CastawayRun.MaxMoves+1 || tape.Length-end<11)return false;
                shore=new CastawayRun(route?.Basis??VoyageSeed(1,place,0),route?.opening??escape);
                for(int i=1;i<end;i++)if(!shore.Act(tape[i]))return false;
                if(!shore.Built)return false;
                tape=tape.Substring(end+1);
            }
            int kit=tape[0]-'0';
            if(kit is <0 or >7 || !int.TryParse(tape.AsSpan(1,6),out int photo) ||
                photo is <0 or >999999 || (route==null?!Allows(book,mode,photo):photo!=route.Ticket))return false;
            for(int i=1;i<7;i++)if(tape[i] is <'0' or >'9')return false;
            if(mode==1 && (kit>2 || shore!=null && shore.kit!=kit))return false;
            if((mode==2 || mode==3) && kit>2)return false;
            if(route!=null && (mode==1 && shore==null || mode==5 && kit!=0))return false;
            sea=new SidePass(mode,route?.Basis??VoyageSeed(mode,place,photo),kit,shore,route?.law??ActiveLaw,route);
            for(int i=7;i<tape.Length;i++)
                if(!sea.Move(tape[i]-'0') || sea.lost)return false;
            return sea.home;
        }
        static int NextPass(int count)=>count is <0 or >=999999?1:count+1;
        void Record(int mode,int score)
        {
            if(best?.Length!=8)best=new int[8];
            best[mode]=Mathf.Max(best[mode],score);
            taken|=1<<mode;
            wins++;revision++;
        }
    }

    // Lodge model of the two escape routes. Distances are centimetres and time is in tenths.
    // The host replays the controls against its own snapshot, never a submitted result.
    internal sealed class OffingDive
    {
        const string Keys="0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        internal const int BellX=-413,VentX=433,Roof=38;
        internal readonly int kit,initial,delay,load,lip,notch,sill,height,tide;
        readonly int pace,direction;
        internal int ticks,x,y,called=-1,dropped=-1;
        internal bool home,lost,bell;
        internal bool Packed=>dropped<0;
        internal int Air=>initial-ticks;
        internal int Wait=>called<0?delay:Mathf.Max(0,delay-(ticks-called));
        internal int Current=>direction*((ticks/23)%2==0?tide:-tide);
        internal bool UnderLip=>x>=lip && x<=lip+93;
        internal int Score=>1100-3*ticks+(Packed?130+load*30:0)+(bell?0:125)+(kit==1?-95:0);
        internal Vector3 Position=>new Vector3(x*.01f,y*.01f,0);

        internal OffingDive(OffingBook log,int setup)
        {
            kit=setup;
            // Older logs captured just the oxygen percentage at the alarm.
            int available=log.reserve>0?log.reserve:Mathf.Clamp(log.air,1,100)*4;
            initial=Mathf.Min(360,available+(kit==1?100:0));
            int depth=Mathf.Clamp(log.safeDepth>0?log.safeDepth:log.depth,2,120);
            int weather=Mathf.Clamp(log.front,0,8);
            uint site=(uint)log.seed;
            direction=(site&1)==0?1:-1;
            tide=1+weather/3;
            delay=39+depth/5+weather*2-2*Mathf.Clamp(log.hull,0,5)-(kit==0?15:0);
            pace=20+Mathf.Clamp(log.suit,0,6);
            load=Mathf.Clamp(log.burden,0,2);
            lip=107+(int)(site%69);
            notch=54+(int)(site/79%55);
            sill=Mathf.Max(lip+90,244+(int)(site/181%60));
            height=Mathf.Min(240,depth*100-25);
            if(kit==2)dropped=0;
        }
        internal static char Control(int horizontal,int vertical,bool call,bool shed)
            =>Keys[horizontal+1+3*(vertical+1)+(call?9:0)+(shed?18:0)];

        int Ceiling(int at)=>at<=-sill?126:at>=sill+20?height:at>=lip && at<=lip+93?-notch:Roof;
        internal bool Move(char key)
        {
            int input=Keys.IndexOf(key);
            if(home || lost || input<0 || ticks>=360)return false;
            if(input>=18 && Packed)dropped=ticks;
            if(input/9%2==1 && called<0)called=ticks;
            int dx=input%3-1,dy=input/3%3-1;
            int speed=pace-(Packed?4+load*2:0);
            if(dx!=0 && dy!=0)speed=speed*71/100;
            // Slide along the roof. The narrow vent is passable only without a pack.
            int next=Mathf.Clamp(x+dx*speed+Current,BellX,VentX);
            if(y<=Ceiling(next) && !(Packed && next>=lip))x=next;
            y=Mathf.Clamp(y+dy*speed,-136,Ceiling(x));
            ticks++;
            bell=x<=BellX+32 && y>=91 && called>=0 && Wait==0;
            home=bell || x>=VentX-32 && y>=height-28;
            lost=!home && Air<=0;
            return true;
        }
    }

    // Depth profile along the original approach. Both drawings use the same checkpoint, scale
    // and clock. Old route-only logs have estimated timing and are marked as such in the study.
    internal sealed class OffingTrace
    {
        internal readonly Vector3[] route;
        internal readonly bool timed;
        readonly int[] stamps;
        internal int End=>stamps[^1];
        internal OffingTrace(OffingBook book)
        {
            var points=book.track;
            route=new Vector3[points.Length];
            timed=book.stamps?.Length==points.Length && book.stamps[0]==0;
            for(int i=1;timed && i<points.Length;i++)
                if(book.stamps[i]<=book.stamps[i-1])timed=false;
            stamps=timed?book.stamps:new int[points.Length];
            Vector3 axis=Vector3.zero;
            for(int i=1;i<points.Length;i++)
            {
                var horizontal=points[i]-book.safe;
                horizontal.y=0;
                if(horizontal.sqrMagnitude>axis.sqrMagnitude)axis=horizontal;
            }
            axis=axis.normalized;
            for(int i=1;i<points.Length;i++)
            {
                var offset=points[i]-book.safe;
                route[i]=new Vector3(Vector3.Dot(offset,axis),offset.y,0);
                if(!timed)stamps[i]=i*5;
            }
        }
        internal Vector3 At(int tick)
        {
            for(int i=1;i<stamps.Length;i++)
                if(tick<=stamps[i])return Vector3.Lerp(route[i-1],route[i],Mathf.InverseLerp(stamps[i-1],stamps[i],tick));
            return route[^1];
        }
    }

    // A salvage turn advances the tide. A sandbar always allows the player already on it
    // to step off. No inventory, currency or fleet state is needed to reach either bank.
    internal sealed class CastawayRun
    {
        internal const int Wreck=3,MaxMoves=120;
        internal static readonly string[] Shores={"Broken Key","Windward Spit","Lightkeeper Cay","Lowwater Bar"};
        internal static readonly string[] Parts={"Mast","Canvas","Lens","Wick","Reel","Vane","Chart"};
        internal static readonly string[] Rigs={"Sail","Beacon","Ebb rudder"};
        internal static readonly string[] Gearing={"Turn left to right","Turn right to left","Turn the centre first"};
        internal readonly int[] stations=new int[7],dials=new int[3];
        internal readonly int opening,seed;
        internal int at=Wreck,held,kit,moves,tide;
        internal bool bench;
        internal int Pair=>3<<(kit*2);
        internal bool Supplied=>(held&Pair)==Pair;
        internal bool Built=>bench && dials[0]+dials[1]+dials[2]==0;
        internal bool Chart=>(held&64)!=0;
        internal int Bonus=>Built?300-moves*2+(Chart?100:0)+(held==127?120:0):0;
        internal int Ford=>1+2*((seed%3+tide*(opening==2?2:1))%3);
        internal int Here=>Array.IndexOf(stations,at);
        internal CastawayRun(int basis,int prior)
        {
            seed=basis;opening=Math.Clamp(prior,0,3);
            if(opening>0)held=1<<((opening-1)*2);
            // One piece from each recipe on each bank. A previous escape leaves a
            // piece at camp, so the new island can be solved in a different order.
            uint random=unchecked((uint)basis*1103515245+12345);
            int Pick(int bound)
            {
                random=unchecked(1664525*random+1013904223);
                return (int)((random>>8)%(uint)bound);
            }
            for(int row=0;row<2;row++)
            {
                var free=new int[14];
                int n=0;
                for(int i=0;i<14;i++)if(i+row*21!=Wreck)free[n++]=i+row*21;
                for(int j=0;j<(row==0?3:4);j++)
                {
                    int slot=Pick(n);
                    stations[j==3?6:j*2+row]=free[slot];
                    free[slot]=free[--n];
                }
            }
            for(int i=0;i<3;i++)dials[i]=1+Pick(3);
        }
        internal bool Act(char command)
        {
            if(moves>=MaxMoves || Built)return false;
            if(command is >= '1' and <= '3')
            {
                int part=command-'1';
                if(!bench)kit=part;
                else
                {
                    // Coupled rigging, counter-rotating mirrors or a central tiller.
                    dials[part]=(dials[part]+1)%4;
                    if(kit==0 && part<2)dials[part+1]=(dials[part+1]+1)%4;
                    if(kit==1 && part>0)dials[part-1]=(dials[part-1]+3)%4;
                    if(kit==2 && part==1){dials[0]=(dials[0]+1)%4;dials[2]=(dials[2]+3)%4;}
                }
            }
            else if(bench)return false;
            else if(command=='F')
            {
                if(at==Wreck && Supplied)bench=true;
                else
                {
                    int index=Here;
                    if(index<0 || (held&1<<index)!=0)return false;
                    held|=1<<index;
                }
            }
            else
            {
                int x=at%7+(command=='A'?-1:command=='D'?1:0);
                int y=at/7+(command=='W'?1:command=='S'?-1:0);
                if(command!='Q')
                {
                    if(x is <0 or >6 || y is <0 or >4 || y==2 && x!=Ford || at==7*y+x)return false;
                    at=7*y+x;
                }
                tide++;
            }
            moves++;
            return true;
        }
    }

    // One continuous sighting per diver. Only a completed field score reaches the save.
    internal sealed class ReefSequence
    {
        internal const int BaseScore=1200;
        internal int Subject{get;private set;}=-1;
        internal int Meal{get;private set;}
        internal int Frames{get;private set;}
        internal int Score{get;private set;}
        internal bool Tracking=>Subject>=0;
        internal float next;
        Vector3 previous;
        float last,quality;
        int samples;
        bool filed;

        internal static float Bite(float t)=>Mathf.InverseLerp(.32f,.45f,t)*Mathf.InverseLerp(.74f,.61f,t);
        internal void Break()
        {
            Subject=-1;Frames=Score=samples=0;quality=0;filed=false;
        }
        internal void Observe(int fish,int meal,float t,float time,Vector3 eye,float aim,float distance,float reach)
        {
            if(fish<0 || meal<=0 || !float.IsFinite(time) || !(t>=0 && t<1 && aim>=.93f && aim<=1.001f &&
                distance>=1 && distance<=6.5f && reach>=0 && reach<=11 && float.IsFinite(eye.sqrMagnitude)))
            {Break();return;}
            float speed=0;
            if(Tracking)
            {
                float dt=time-last;
                if(fish!=Subject || meal!=Meal || !(dt>0 && dt<=1.4f)){Break();return;}
                speed=(eye-previous).magnitude/dt;
                if(speed>1.8f){Break();return;}
            }
            else
            {
                if(Meal==meal || t>=.4f || aim<.972f)return;
                Break();Subject=fish;Meal=meal;Frames=1;
            }
            last=time;previous=eye;
            quality+=Mathf.InverseLerp(.93f,1,aim)*.65f+Mathf.InverseLerp(1.8f,0,speed)*.35f;
            samples++;
            if(Frames==1 && t>=.4f && t<=.67f && reach<=.43f)Frames=2;
            if(Frames==1 && t>.67f){Break();return;}
            if(Frames==2 && t>=.75f && reach>=.51f && reach<=.93f)
            {
                Frames=3;Subject=-1;
                Score=BaseScore+Mathf.RoundToInt(300*quality/samples);
            }
        }
        internal bool Develop(out int score)
        {
            score=Score;
            if(Frames!=3 || filed)return false;
            filed=true;
            return true;
        }
    }

    // One step is a tenth of a second. Water and equipment come from the scenario, never the live inventory.
    internal sealed class SidePass
    {
        internal static readonly string[] Names={"Another exit","Shipwreck start","Captain’s draft","Strange waters","Ship’s legend","Reef in miniature","Charter promises","Photograph bay"};
        internal static readonly string[] Brief={
            "Call the bell or slip under the reef. Compare both dives from your last air checkpoint.",
            "Scavenge both shores, tune a sail, signal or rudder and sail home. Your rig shapes the next island.",
            "Borrow a tool each leg. Use it, then keep it or draw a replacement.",
            "Try floating metal, sheltering shadows or reversing tides. Tap the bell to change the flow.",
            "Pilot your recorded boat through three crossings. Keep a second outcome.",
            "Practise on the skiff. At Sunlit Reef, scatter fish food and keep one fish centred from 1–6 m through its bite and turn.",
            "Choose any combination of quiet, live return and final glide. Only true promises count.",
            "Sail an empty bay or borrow conditions from an account print. Only the scenery follows."
        };
        internal static readonly string[] Exits={"Bell early","Spare air","Light kit"};
        internal static readonly string[] Salvage={"Sail","Beacon","Ebb rudder"};
        internal static readonly string[] Loan={"Keel","Brake","Paddle"};
        internal static readonly string[] Laws={"Iron floats","Shade shelters","Bell reverses"};
        internal readonly int mode,seed,kit,LawIndex;
        internal readonly LongVoyage route;
        internal bool HasLaw=>LawIndex>=0;
        internal readonly int shoreBonus;
        internal readonly bool charted;
        internal int ticks,leg,shots,fail,used,turns,toolbox,precision;
        internal int recipe,tried,previous=-1,observed;
        internal bool choosing,trim;
        internal float Eddy=>Mathf.Cos(ticks*.041f+seed%23)*.147f;
        internal float HavenRadius=>trim?.63f:.41f;
        internal bool Sheltered=>LawIndex==1 && Mathf.Abs(x-Gate(leg))<HavenRadius;
        internal float Drift=>LawIndex switch
        {
            -1=>0,
            0=>trim?.14f:-.14f,
            1=>Sheltered?0:Mathf.Sign(x-Gate(leg))*.23f,
            _=>(reversed?-1:1)*Eddy*1.41f
        };
        internal float FishHeight=>LawIndex==0?(trim?.19f:.092f):Sheltered?.14f:.067f;
        internal bool CloseEnough=>Mathf.Abs(x-Gate(leg)-Drift)<.242f;
        internal static readonly string[] Effects={"cuts drift","stops fast","long reach"};
        internal static readonly string[] Questions={"Q  Lift iron bait","Q  Trim shade","Q  Ring bell"};
        internal string Setup(int which)=>Loan[which]+"  "+Effects[which]+(previous<0?"":previous==which?
            "   ·   Familiar grip":previous==0?"   ·   Less drift":previous==1?"   ·   Fast stop":"   ·   Extra reach");
        internal float x,speed,travel;
        internal bool lost,home,reversed,fired;
        internal int Score=>Mathf.Max(1,900+shoreBonus+precision+(mode==6?HarborLog.Bits(kit)*150:0)+shots*75-ticks-fail*23);
        internal int Rule=>kit%3;
        internal float Gate(int index)
        {
            float angle=(seed%421)*.315f+index*2.21f;
            if(mode==6)angle+=((kit&1)!=0?.61f:0)+((kit&2)!=0?-.43f:0)+(index==2 && (kit&4)!=0?1.17f:0);
            float sweep=route?.Front==2?.073f*Mathf.Sin(ticks*.077f+index*2.1f):0;
            if(route is {stage:0,bearings:>0})return route.Bearing(index)*.61f+Mathf.Sin(angle)*.107f+sweep;
            return Mathf.Sin(angle)*(mode==5?.456f:.734f)+sweep;
        }
        internal float Width=>(mode switch
        {
            1=>(Rule==1?.61f:.54f)+(charted?.086f:0),
            2=>(toolbox==2?.72f:.47f)+(previous==2 && toolbox!=2?.103f:0),
            3=>Rule==0?(trim?.73f:.662f):Rule==1 && trim?.63f:.498f,
            5=>.274f,6=>.513f+.042f*HarborLog.Bits(kit),_=>.505f
        })+(route==null?0:mode==2 && route.chart?.076f:mode==6 && route.Loan==2?.103f:
            mode==5 && (route.terms&2)!=0?.061f:0);
        internal float Flow
        {
            get
            {
                float wave=Eddy;
                if(Sheltered)return 0;
                if(LawIndex==0 && trim)wave*=1.29f;
                if(route!=null)
                {
                    if(route.Front==0)wave*=.72f;
                    else if(route.Front==1)wave+=.064f*Mathf.Sin(ticks*.105f+leg*2.8f);
                    if(mode==2 && route.rig==2 || mode==6 && route.Loan==0 ||
                        mode==5 && (route.terms&1)!=0)wave*=.55f;
                }
                if(mode==1 && Rule==2 || mode==2 && toolbox==0)wave*=.34f;
                else if(mode==2 && previous==0)wave*=.63f;
                return reversed?-wave:wave;
            }
        }
        internal float Limit=>leg+1;
        internal bool NoMotor=>mode==6 && leg==2 && (kit&4)!=0;
        internal float Advance=>mode==1 && Rule==0?.0164f:NoMotor?.0114f:.0133f;
        internal float ApproachTime=>route!=null && (mode==2 && route.rig==1 || mode==5 && (route.terms&4)!=0)?.255f:.175f;
        internal bool Window=>Limit-travel<ApproachTime && Limit-travel>=-.051f && Mathf.Abs(x-Gate(leg))<Width;
        internal bool Ready=>!home && !lost && !fired && Window && (mode!=3 || CloseEnough) &&
            (mode!=5 || Mathf.Abs(speed)<.226f);
        internal string DriftReadout=>Sheltered?"Sheltered":Mathf.Abs(Flow)<.018f?"Calm":Flow>0?"Flow →":"Flow ←";
        internal string ApproachCue
        {
            get
            {
                if(home || lost)return "";
                if(fired)return "Logged";
                if(Ready)return "Press F";
                if(mode==5 && Window)return "Slow";
                // Keep the instruction distinct from current direction. Count
                // simulation steps so a pause or a glide cannot mistime it.
                float offset=Gate(leg)+(mode==3?Drift:0)-x;
                string correction=Mathf.Abs(offset)<.113f?"Steady":offset<0?"Left":"Right";
                float wait=Limit-travel-ApproachTime;
                return wait<0?correction:correction+" "+((1+Mathf.FloorToInt(wait/Advance))*.1f).ToString("0.0")+"s";
            }
        }
        internal SidePass(int game,int basis,int load,CastawayRun shore=null,int law=0,LongVoyage trip=null)
        {
            route=trip;
            mode=game;seed=basis;kit=load;toolbox=Rule;
            LawIndex=game==3?Rule:game!=0 && law is >=1 and <=3?law-1:-1;
            if(game==1 && shore is {Built:true} && shore.kit==load)
            {shoreBonus=shore.Bonus;charted=shore.Chart;}
        }
        internal bool Move(int input)
        {
            if(input<0 || input>(mode==2 && choosing || mode==6?17:11) || lost || home || ticks>=360)return false;
            int paddle=input%3-1;
            bool action=(input/3&1)!=0,motor=mode==6 && input>=12,change=input>=6 && !motor;
            if(motor && NoMotor){lost=startedMotor=true;return true;}
            if(mode==6 && (kit&1)!=0 && (motor || change && LawIndex is -1 or 2)){lost=noisy=true;return true;}
            bool draw=mode==2 && choosing;
            if(mode==2)
            {
                // Store the draw in the first steering sample of the leg. A
                // replay cannot switch to the paddle just before a hard gate.
                if(change && !choosing && !HasLaw)return false;
                if(choosing)toolbox=(toolbox+input/6)%3;
                choosing=false;
            }
            if(change && HasLaw && !draw)
            {
                if(LawIndex==2)reversed=!reversed;
                else trim=!trim;
            }
            float drive=(motor?.628f:NoMotor?.247f:mode==1 && Rule==0?.47f:.381f)*paddle;
            bool quick=route!=null && (mode==2 && route.rig==0 || mode==6 && route.Loan==1);
            speed=Mathf.Lerp(speed,drive+Flow,mode==2 && toolbox==1?.86f:quick?.76f:mode==2 && previous==1?.65f:.44f);
            x=Mathf.Clamp(x+speed*.123f,-1.248f,1.248f);
            if(action && !fired)
            {
                if(Window && (mode!=5 || Mathf.Abs(speed)<.226f))
                {
                    if(mode==3 && !CloseEnough)
                    {
                        // A missed observation can still be lined up before
                        // leaving the gate. It does not strand a new sailor.
                        fail++;
                    }
                    else
                    {
                        fired=true;shots++;used|=1<<leg;
                        // Skiff practice must stay below the live Sunlit Reef score band.
                        if(HasLaw && CloseEnough){observed|=1<<leg;precision+=mode==3?45:mode==5?0:22;}
                        if(mode==2)
                        {
                            tried|=1<<toolbox;
                            recipe+=toolbox*(leg==0?1:leg==1?3:9);
                            if(previous==toolbox)precision+=16;
                        }
                        precision+=Mathf.RoundToInt(85*(1-Mathf.Abs(x-Gate(leg))/Width));
                    }
                }
                else fail++;
            }
            ticks++;
            travel+=Advance;
            if(travel>=Limit)
            {
                bool must=mode is 2 or 5 || mode==6 && (kit&2)!=0;
                if(Mathf.Abs(x-Gate(leg))>Width || must && !fired){lost=true;missedLive=mode==6 && must && !fired;return true;}
                if(x>Gate(leg))turns|=1<<leg;
                if(++leg==3)home=true;
                if(mode==2 && !home){previous=toolbox;choosing=true;}
                fired=false;
            }
            if(ticks==360 && !home)lost=true;
            return true;
        }
        internal bool noisy,missedLive,startedMotor;
        internal string Description()=>mode switch
        {
            0=>Exits[Rule],1=>Salvage[Rule],2=>Loan[toolbox],3=>Laws[Rule],4=>"Replica",
            5=>"Watch the sand",6=>((kit&1)!=0?"Quiet ":"")+((kit&2)!=0?"Live ":"")+((kit&4)!=0?"Glide ":"")+(kit==0?"Free run":""),
            _=>"Bay "+seed
        };
    }
}
