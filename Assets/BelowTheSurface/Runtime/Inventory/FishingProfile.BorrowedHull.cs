using System;
using BelowTheSurface.Ocean;

namespace BelowTheSurface.Inventory
{
    internal sealed partial class Playbill
    {
        // The clearances and mirror positions are enough to reproduce an
        // opened hull. Its world position, treasure and occupants stay home.
        public int galleryGlass,tracedHull,tracedStyle,tracedGlass,tracedActions,tracedEntry;
        internal void FitBorrowed(DivePlot plot)
        {
            ship=(plot.holes&7)+64*Math.Clamp(plot.first,0,2)+1024*(Math.Clamp(plot.roll,-88,88)+1);
            galleryGlass=(plot.lenses&63)+64*Math.Clamp(plot.tint,0,2);
        }
        internal void RememberWreck(SignalTable t)
        {
            if(!t.copy || !SignalTable.ValidTracing(t.route))return;
            tracedHull=t.fittings;
            tracedStyle=t.layout+1;
            tracedGlass=t.wreckGlass;
            tracedActions=t.stage==1?t.wreckStrokes:0;
            tracedEntry=t.stage==1?t.wreckEntry:0;
        }
    }

    internal sealed partial class SignalTable
    {
        // Existing lane controls remain the tabletop option. In the swim
        // challenge the host accepts individual strokes, not client positions.
        // Water rows lie between five clearance frames. Each one needs to be
        // passed just once, even when the crew entered through a side cut.
        public int wreckEntry,wreckRow,wreckLane,wreckGates,wreckStrokes,wreckRule,wreckVotes,wreckGlass;
        public int formerEntry,formerStrokes;
        public bool wreckLow;
        public string formerRoute;
        internal int WreckCuts=>fittings&7;
        internal int WreckRoll=>Math.Clamp((fittings>>10)-1,-88,88);
        internal int WreckFirst=>Math.Min(2,(fittings>>6)&3);
        internal int WreckTint=>Math.Clamp(wreckGlass>>6,0,2);
        internal int WreckLight(int i)=>(wreckGlass>>(2*i))&3;
        internal bool SwimCopy=>mode==0 && stage==1;
        internal bool HasTracing=>ValidTracing(formerRoute);
        internal int WreckGate=>wreckRow%2==1?wreckRow/2:-1;
        internal bool Untouched=>step==0 && wreckStrokes==0;
        internal bool OutsideHull=>wreckLane==3;
        internal bool SealedPass=>wreckRule==1;
        internal bool VotedWreck(int seat)=>seat is >=0 and <6 && (wreckVotes&(1<<seat))!=0;
        internal static readonly string[] WreckPorts={"Stern","Bow","Stern cut","Waist cut","Bow cut"};
        internal static readonly string[] WreckRules={"Open gaps","Patch gaps","Adopt route"};
        internal static bool ValidTracing(string code)
        {
            if(code==null || code.Length!=5)return false;
            foreach(char c in code)if(c<'1' || c>'3')return false;
            return true;
        }
        internal int TracedLane(int i)=>i is >=0 and <5 && HasTracing?formerRoute[i]-'1':-1;
        internal int WreckGuide(int i)=>wreckRule==2 && HasTracing?TracedLane(i):Safe(i);
        internal int WreckGap(int i)=>(Safe(i)+1)%3;
        internal bool WreckPassed(int i)=>(wreckGates&(1<<i))!=0;
        internal int RouteDelta
        {
            get
            {
                if(!copy || !HasTracing || !ValidTracing(route))return -1;
                int diff=0;
                for(int i=0;i<5;i++)if(route[i]!=formerRoute[i])diff++;
                return diff;
            }
        }
        void BorrowWreck(Playbill book)
        {
            fittings=book.ship;
            wreckGlass=Math.Clamp(book.galleryGlass,0,191);
            if(fittings!=0)seed=1+(int)(((uint)fittings+97u*(uint)wreckGlass)%2497u);
            if(book.tracedStyle!=layout+1 || book.tracedHull!=fittings || book.tracedGlass!=wreckGlass ||
                !ValidTracing(book.tracing))return;
            for(int i=0;i<5;i++)
                if(book.tracing[i]-'1'!=Safe(i) && book.tracing[i]-'1'!=WreckGap(i))return;
            formerRoute=book.tracing;
            formerStrokes=Math.Clamp(book.tracedActions,0,128);
            formerEntry=book.tracedEntry is >=0 and <5?book.tracedEntry:0;
        }
        internal void ReleaseWreckSeat(int seat)
        {
            wreckVotes&=~(1<<seat);
            if(End)return;
            // A new crew cannot finish an old crew's recording. Before the
            // first move everyone who stayed keeps their own decision.
            if(!Untouched)wreckVotes=0;
            copy=crew!=0 && (wreckVotes&crew)==crew;
            route="";
        }
        internal string WreckSharing=>copy?"Sharing":Untouched && wreckVotes!=0?
            "Opted in "+HarborLog.Bits(wreckVotes&crew)+"/"+Count:"Private";
        void MoveToPort()
        {
            wreckLane=wreckEntry<=1?1:3;
            wreckRow=wreckEntry switch{0=>0,1=>10,2=>2,3=>4,_=>8};
            wreckLow=false;
        }
        bool HitWreck()
        {
            tilt++;
            if(tilt>=3)lost=true;
            return true;
        }
        bool Stroke(int key)
        {
            if(key<8 || key>12)return false;
            if(OutsideHull)
            {
                if(key!=8)return false;
                wreckStrokes++;
                wreckLane=2;
                return true;
            }
            int row=wreckRow,lane=wreckLane;
            switch(key)
            {
                case 8:lane--;break;
                case 9:lane++;break;
                case 10:row--;break;
                case 11:row++;break;
                case 12:
                    if(WreckGate>=0)return false;
                    wreckLow=!wreckLow;wreckStrokes++;return true;
            }
            if(lane is <0 or >2 || row is <0 or >10)return false;
            wreckStrokes++;
            if((row&1)==1)
            {
                int gate=row/2;
                bool gap=lane==WreckGap(gate) && !SealedPass;
                if(gap?!wreckLow:lane!=Safe(gate) || wreckLow)return HitWreck();
                if(!WreckPassed(gate))
                {
                    wreckGates|=1<<gate;
                    step++;
                    score+=lane==WreckGuide(gate)?2:1;
                    if(copy)
                    {
                        var marks=(route.Length==5?route:"00000").ToCharArray();
                        marks[gate]=(char)('1'+lane);
                        route=new string(marks);
                    }
                    if(step==5)won=true;
                    else turn=Next(turn);
                }
            }
            wreckRow=row;
            wreckLane=lane;
            return true;
        }
        bool WreckMove(int chair,int n)
        {
            if(n==3)
            {
                if(VotedWreck(chair)){ReleaseWreckSeat(chair);return true;}
                if(!Untouched)return false;
                wreckVotes|=1<<chair;
                copy=(wreckVotes&crew)==crew;
                return true;
            }
            if(!SwimCopy)
            {
                if(n==4 && chair==starter && step==0)
                {
                    stage=1;
                    copy=false;wreckVotes=0;
                    MoveToPort();
                    return true;
                }
                if(n>2 || turn!=chair)return false;
                Record(n);
                if(n==Safe(step-1))score+=2;
                else if(n==WreckGap(step-1))score++;
                else lost=true;
                if(step==5 && !lost)won=true;
                turn=Next(turn);
                return true;
            }
            if(chair==starter && Untouched)
            {
                if(n==4)
                {
                    stage=wreckRule=wreckEntry=wreckVotes=wreckLane=wreckRow=0;
                    copy=false;
                    return true;
                }
                if(n==5)
                {
                    do{wreckEntry=(wreckEntry+1)%5;}
                    while(wreckEntry>=2 && (WreckCuts&(1<<(wreckEntry-2)))==0);
                    MoveToPort();
                    return true;
                }
                if(n==6){wreckRule=(wreckRule+1)%(HasTracing?3:2);return true;}
            }
            return chair==turn && Stroke(n);
        }
    }
}
