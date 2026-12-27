using System;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    internal sealed partial class HarborLog
    {
        public OffingBook offing;
        internal OffingBook Offing=>offing??=new OffingBook();
    }
    [Serializable] internal sealed class OffingBook
    {
        public int revision,wins,taken,escape,terms,parts,front,suit,depth,air,hull,near,seed,legacy,log,chart;
        public int safeAir,safeDepth,reserve,burden,bellBest,ventBest;
        public int[] stamps;
        public Vector3 safe;
        public Vector3[] track;
        public int[] best;
        public int shoreWins,shoreRoutes,shoreFinds;
        internal int Best(int mode)=>best?.Length==8?best[mode]:0;
        internal int VoyageSeed(int mode,int place,int plate)
        {
            int basis=mode switch{0=>seed,1=>unchecked(escape*17+place+shoreWins*10139),4=>legacy,7=>plate,_=>place};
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
            CastawayRun shore=null;
            if(mode==1 && tape[0]=='S')
            {
                int end=tape.IndexOf('.');
                if(end<2 || end>CastawayRun.MaxMoves+1 || tape.Length-end<11)return false;
                shore=new CastawayRun(VoyageSeed(1,place,0),escape);
                for(int i=1;i<end;i++)if(!shore.Act(tape[i]))return false;
                if(!shore.Built)return false;
                tape=tape.Substring(end+1);
            }
            int kit=tape[0]-'0';
            if(kit is <0 or >7 || !int.TryParse(tape.AsSpan(1,6),out int photo) ||
                photo is <0 or >999999 || !Allows(book,mode,photo))return false;
            for(int i=1;i<7;i++)if(tape[i] is <'0' or >'9')return false;
            if(mode==1 && (kit>2 || shore!=null && shore.kit!=kit))return false;
            var sea=new SidePass(mode,VoyageSeed(mode,place,photo),kit,shore);
            for(int i=7;i<tape.Length;i++)
            {
                int key=tape[i]-'0';
                if(!sea.Move(key) || sea.lost)return false;
            }
            if(!sea.home)return false;
            if(mode==1)
            {
                if(shore!=null)
                {
                    if(escape is >=1 and <=3)shoreRoutes|=1<<((escape-1)*3+kit);
                    if(shore.Chart)shoreFinds|=1<<kit;
                    shoreWins++;
                }
                escape=kit+1;
            }
            if(mode==2)parts|=1<<sea.toolbox;
            if(mode==4)log|=1<<sea.turns;
            if(mode==6)terms|=1<<kit;
            if(mode==7)chart=photo;
            Record(mode,sea.Score);
            return true;
        }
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
            "Frame three feeding moments. Settle the skiff first. Gear levels have no effect.",
            "Choose any combination of quiet, live return and final glide. Only true promises count.",
            "Sail an empty bay or borrow conditions from an account print. Only the scenery follows."
        };
        internal static readonly string[] Exits={"Bell early","Spare air","Light kit"};
        internal static readonly string[] Salvage={"Sail","Beacon","Ebb rudder"};
        internal static readonly string[] Loan={"Keel","Brake","Paddle"};
        internal static readonly string[] Laws={"Iron floats","Shade shelters","Bell reverses"};
        internal readonly int mode,seed,kit;
        internal readonly int shoreBonus;
        internal readonly bool charted;
        internal int ticks,leg,shots,fail,used,turns,toolbox,precision;
        internal float x,speed,travel;
        internal bool lost,home,reversed,fired;
        internal int Score=>Mathf.Max(1,900+shoreBonus+precision+(mode==6?HarborLog.Bits(kit)*150:0)+shots*75-ticks-fail*23);
        internal int Rule=>kit%3;
        internal float Gate(int index)=>Mathf.Sin((seed%421)*.315f+index*2.21f)*(mode==5?.456f:.734f);
        internal float Width=>mode switch{1=>(Rule==1?.61f:.54f)+(charted?.086f:0),2=>toolbox==2?.72f:.47f,3=>Rule==0?.662f:.498f,5=>.274f,6=>.513f+.042f*HarborLog.Bits(kit),_=>.505f};
        internal float Flow
        {
            get
            {
                float wave=Mathf.Cos(ticks*.041f+seed%23)*.147f;
                if(mode==1 && Rule==2 || mode==2 && toolbox==0)return wave*.34f;
                if(mode==3 && Rule==1 && Mathf.Abs(x-Gate(leg))<.41f)return 0;
                return reversed?-wave:wave;
            }
        }
        internal float Limit=>leg+1;
        internal bool NoMotor=>mode==6 && leg==2 && (kit&4)!=0;
        internal bool Window=>Limit-travel<.175f && Limit-travel>=-.051f && Mathf.Abs(x-Gate(leg))<Width;
        internal SidePass(int game,int basis,int load,CastawayRun shore=null)
        {
            mode=game;seed=basis;kit=load;toolbox=Rule;
            if(game==1 && shore is {Built:true} && shore.kit==load)
            {shoreBonus=shore.Bonus;charted=shore.Chart;}
        }
        internal bool Move(int input)
        {
            if(input is <0 or >11 || lost || home || ticks>=360)return false;
            int paddle=input%3-1;
            bool action=(input/3&1)!=0,change=input>=6;
            if(change && mode==2 && !fired)toolbox=(toolbox+1)%3;
            if(change && mode==3 && Rule==2)reversed=!reversed;
            if(mode==6 && (kit&1)!=0 && change){lost=true;return true;}
            float drive=(NoMotor?.247f:mode==1 && Rule==0?.47f:.381f)*paddle;
            speed=Mathf.Lerp(speed,drive+Flow,mode==2 && toolbox==1?.86f:.44f);
            x=Mathf.Clamp(x+speed*.123f,-1.248f,1.248f);
            if(action && !fired)
            {
                if(Window && (mode!=5 || Mathf.Abs(speed)<.226f))
                {
                    fired=true;shots++;used|=1<<leg;
                    precision+=Mathf.RoundToInt(85*(1-Mathf.Abs(x-Gate(leg))/Width));
                }
                else fail++;
            }
            ticks++;
            travel+=mode==1 && Rule==0?.0164f:NoMotor?.0114f:.0133f;
            if(travel>=Limit)
            {
                bool must=mode is 2 or 5 || mode==6 && (kit&2)!=0;
                if(Mathf.Abs(x-Gate(leg))>Width || must && !fired){lost=true;return true;}
                if(x>Gate(leg))turns|=1<<leg;
                if(++leg==3)home=true;
                if(mode==2 && leg!=3 && change)toolbox=(toolbox+1)%3;
                fired=false;
            }
            if(ticks==360 && !home)lost=true;
            return true;
        }
        internal string Description()=>mode switch
        {
            0=>Exits[Rule],1=>Salvage[Rule],2=>Loan[toolbox],3=>Laws[Rule],4=>"Replica",
            5=>"Watch the sand",6=>((kit&1)!=0?"Quiet ":"")+((kit&2)!=0?"Live ":"")+((kit&4)!=0?"Glide ":"")+(kit==0?"Free run":""),
            _=>"Bay "+seed
        };
    }
}
