using System;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    internal sealed partial class HarborLog
    {
        public Playbill stageBook;
        internal Playbill Theatre=>stageBook??=new Playbill();
    }

    // Only proved designs and personal bests follow a world. Players and practice tokens never do.
    [Serializable] internal sealed partial class Playbill
    {
        public int clear,best,plans,layout,ship,question,proven,repairs,record,pattern,shipping;
        public string tracing;
        // Zero means an older voyage kept only its winning headings.
        // New votes also save the actual current and load used in the comparison.
        public int planLee,planLoad,planTrips,planLast,planBest;
        internal bool Charted=>plans is >=1 and <=27 && planLee is >=1 and <=27 && planLoad is >=0 and <=2;
        internal int Prediction=>Charted?SignalTable.Forecast(plans-1,planLee-1,planLoad):0;
        internal void Land(int used)
        {
            planTrips=Math.Min(99999,planTrips+1);
            planLast=used;
            if(planBest==0 || used<planBest)planBest=used;
        }
        [Serializable] internal sealed class HatchCard
        {
            public int layout,solo,team;
            public string trail;
            internal bool Valid=>layout is >=0 and <27 && solo is >0 and <=128 && team is >=0 and <=128 &&
                trail!=null && trail.Length<=solo && SignalTable.Proof(layout,trail);
        }
        // A proof belongs to one wiring diagram. Keep legacy records intact,
        // but a three-digit answer from the old board cannot prove a new room.
        public System.Collections.Generic.List<HatchCard> hatchCards;
        internal HatchCard Room(int style)=>hatchCards?.Find(c=>c!=null && c.layout==style && c.Valid);
        bool KeepRoom(SignalTable t)
        {
            if(!t.HatchLit || t.presses is <1 or >128 || t.route==null || t.route.Length+t.samples!=t.presses ||
                !SignalTable.Proof(t.layout,t.route))return false;
            var card=Room(t.layout);
            if(t.copy)
            {
                if(card==null)return false;
                if(card.team==0 || t.presses<card.team)card.team=t.presses;
            }
            else
            {
                if(card==null)
                {
                    hatchCards??=new();
                    hatchCards.RemoveAll(v=>v==null || v.layout==t.layout);
                    if(hatchCards.Count>=27)return false;
                    hatchCards.Add(card=new HatchCard{layout=t.layout});
                }
                if(card.solo==0 || t.presses<card.solo){card.solo=t.presses;card.trail=t.route;}
            }
            t.fittings=card.solo;t.number=card.team;
            return true;
        }
        internal void File(SignalTable t)
        {
            if(!t.won || t.GuestChart || t.mode==7 && !KeepRoom(t))return;
            clear|=1<<t.mode;
            switch(t.mode)
            {
                case 0:ship=t.fittings;layout=t.layout;if(t.copy)tracing=t.route;RememberWreck(t);break;
                case 2:question=t.layout+1;bestIllusions=Math.Max(bestIllusions,t.fooled);break;
                case 3:repairs=Math.Max(repairs,t.score);break;
                case 5:shipping=t.samples;break;
                case 6:
                    if(plans!=t.choice+1 || planLee!=t.Pilot+1 || planLoad!=t.Load)
                        planTrips=planBest=planLast=0;
                    plans=t.choice+1;planLee=t.Pilot+1;planLoad=t.Load;
                    break;
                case 7:
                    pattern=t.layout;proven=1;
                    if(best==0 || t.presses<best)best=t.presses;
                    break;
            }
        }
    }

    [Serializable] internal sealed partial class SignalTable
    {
        internal static readonly string[] Names={"Borrow my wreck","Periscope","Practical hauntings","Deck under pressure","Salvage practice","Pass the expedition","Six plans","Escape hatch"};
        internal static readonly string[] Brief={
            "Carry a parcel through five frames. Everyone presses Space to record. Anyone can cancel before delivery.",
            "Mark a safe lane from above. In the tube, choose a lane using the interior count. Space switches view.",
            "Rig 1 mirror, 2 shutter or 3 bell. Name the tricks, or fool the solo inspector with Space.",
            "Route a hose, trim and patch the listed leaks. Wrong fittings tip the hull.",
            "Use six rehearsal tokens. Bid for each part, then connect what you won to a working drive.",
            "Pass the last sounding to the next seat. The first setup dial selects a solo pilot.",
            "Seal three headings. Elect a route, then sail it in Shipwright under Courses.",
            "Set tide, load and lens with the three dials. Prove the room solo, then invite a crew."
        };
        internal static readonly string[] Lanes={"Port","Mid","Starboard"};
        internal static readonly string[] Apparatus={"Mirror","Shutter","Bell"};
        internal static readonly string[] Symptoms={"The wake runs backward","The beam vanishes","A clapper jumps"};
        internal static readonly string[] Repairs={"Hose","Ballast","Patch"};
        public int mode,version,layout,stage,round,score,presses,seed,crew,turn,tilt,mark=-1;
        public int fittings,secret,guess,step,submitted,selected,samples,choice,starter,number;
        public int[] equipment=new int[6],marks=new int[6],tokens=new int[6],arrivals=new int[6];
        [NonSerialized] readonly int[] bids=new int[6];
        public long start,until;
        public bool won,lost,copy,locked,proven;
        public string route="";
        [NonSerialized] string hatchTrail;
        internal SignalTable ForVisitor()
        {
            if(mode==2 && !End)
            {
                var show=(SignalTable)MemberwiseClone();
                for(int i=step+1;i<3;i++)show.layout=Add(show.layout,i,0);
                return show;
            }
            if(mode==5 && !End)
            {
                var handoff=(SignalTable)MemberwiseClone();
                handoff.samples=0;
                handoff.score=0;
                handoff.route=step==0?"":new string('0',step-1)+route[step-1];
                return handoff;
            }
            if(mode!=7)return this;
            var view=(SignalTable)MemberwiseClone();
            view.route="";
            view.hatchTrail=null;
            return view;
        }
        internal bool End=>won || lost;
        // Leaving the captain's chair locks the existing course record.
        // The crew may still finish comparing and choosing a practice route.
        internal bool GuestChart=>mode==6 && locked;
        internal static int Digit(int code,int i)=>(code/(i==0?1:i==1?3:9))%3;
        internal static int Cycle(int code,int i)=>TackleBook.Cycle(code,i);
        internal static int Add(int code,int i,int value)=>code+(value-Digit(code,i))*(i==0?1:i==1?3:9);
        internal int Safe(int i)=>(seed/7+i*2+Digit(layout,i%3)+i/3)%3;
        internal int Fault(int i)=>(seed/5+i+Digit(layout,i%3))%3;
        internal int Signal(int i)=>(seed/11+i*2)%3;
        internal int Pilot=>Safe(0)+3*Safe(1)+9*Safe(2);
        internal int Load=>seed%3;
        internal int Rate(int plan)=>Forecast(plan,Pilot,Load);
        internal static int Forecast(int plan,int lee,int load)
        {
            // Twelve units per stretch in open water. The weather side
            // needs more throttle, and a heavier cargo slows each change.
            int gas=36,last=1;
            for(int i=0;i<3;i++)
            {
                int x=Digit(plan,i);
                gas+=Math.Abs(x-Digit(lee,i))*7+Math.Abs(last-x)*(1+load);
                last=x;
            }
            return gas;
        }
        internal static string Mate(int layout)=>Digit(layout,0) switch
        {
            0=>"Steady helm repeats your heading",
            1=>"Harbor pilot seeks shelter",
            _=>"Lookout favors the outer lanes"
        };
        int NextLeg(int from)
        {
            int shelter=Safe(step);
            return Digit(layout,0) switch
            {
                0=>from,
                1=>shelter,
                _=>shelter!=1?shelter:from==2?2:0
            };
        }
        internal bool Sitting(int seat)=>seat is >=0 and <6 && (crew&(1<<seat))!=0;
        internal string Visit(int seat)=>Sitting(seat)?FormattableString.Invariant($"{start}/{seat}/{arrivals[seat]}"):null;
        internal bool Sealed(int seat)=>Sitting(seat) && (submitted&(1<<seat))!=0;
        internal int Count=>HarborLog.Bits(crew);
        internal int Next(int seat)
        {
            for(int i=1;i<=6;i++)if(Sitting((seat+i)%6))return (seat+i)%6;
            return starter;
        }
        internal bool Begin(int game,int style,int chair,int world,int serial,long now,Playbill book)
        {
            if(game is <0 or >7 || style is <0 or >=27 || chair is <0 or >5 || now<=0)return false;
            mode=game;layout=style;version=serial;start=now;
            seed=(int)((uint)world%7993)+1;
            if(mode==0)BorrowWreck(book);
            if(mode==7 && book.Room(style) is Playbill.HatchCard card)
            {
                proven=true;hatchTrail=card.trail;fittings=card.solo;number=card.team;
            }
            crew=1<<chair;turn=starter=chair;
            arrivals[chair]=serial;
            if(mode==7)equipment[chair]=serial; // Seat revision for delayed exit requests.
            for(int i=0;i<6;i++)tokens[i]=6;
            return true;
        }
        internal bool Remove(int seat)
        {
            if(!Sitting(seat))return false;
            int mask=1<<seat;
            if(!End && mode==6 && seat==starter)locked=true;
            if(!End && stage==0 && mode is 4 or 6 && Sealed(seat))presses=Math.Max(0,presses-1);
            crew&=~mask;submitted&=~mask;
            arrivals[seat]=0;
            if(mode==2)hauntVotes&=~mask;
            if(mode==0)ReleaseWreckSeat(seat);
            if(mode==1)mark=-1;
            bids[seat]=marks[seat]=equipment[seat]=0;
            if(crew==0 || mode==7 && seat==starter)lost=!won;
            if(turn==seat)turn=Next(seat);
            if(!End && crew!=0 && submitted==crew && stage==0 && mode is 4 or 6)
            {
                if(mode==4)RevealBids();
                else{for(int i=0;i<6;i++)if(Sitting(i))marks[i]=bids[i];stage=1;}
            }
            if(starter==seat && crew!=0)starter=turn;
            if(mode==4 && stage==1 && !End && Builder<0)lost=true;
            version++;
            return true;
        }
        internal bool Expire(long now)
        {
            if(until<=0 || End || now<=until)return false;
            lost=true;version++;
            return true;
        }
        void Record(int lane)
        {
            if(mode!=0 || copy)route+=(char)('1'+lane);
            step++;
        }
        internal int Builder
        {
            get
            {
                for(int i=0;i<6;i++)if(Sitting(i) && equipment[i]!=0)return i;
                return -1;
            }
        }
        internal int TieSeat
        {
            get
            {
                int seat=starter,count=Count;
                if(count<2)return seat;
                for(int skip=(seed+step)%count;skip>0;skip--)seat=Next(seat);
                return seat;
            }
        }
        void RevealBids()
        {
            int highest=0,winner=-1;
            // Rotate first refusal among occupied seats. Delivery order and
            // host seat do not decide a tie on every lot.
            for(int i=TieSeat,left=Count;left>0;left--,i=Next(i))
            {
                tokens[i]-=bids[i];
                if(bids[i]>highest){highest=bids[i];winner=i;}
                bids[i]=0;
            }
            if(Count==1 && highest<1+(seed+step)%2)winner=-1;
            if(winner>=0)equipment[winner]|=1<<step;
            selected=winner;step++;submitted=0;
            if(step==3){stage=1;if(Builder<0)lost=true;}
        }
        // The left tank pushes down on a beam. Rolling the counterweight
        // also turns the lens rack. With a tilted beam it slips two notches
        // at once. On a level beam the fine ratchet engages.
        internal int TideLine=>1+Digit(layout,0);
        internal bool HatchPressure=>secret==TideLine;
        internal int HatchTilt=>secret+guess-(TideLine+1+Digit(layout,1));
        internal int BeamCell=>(choice+guess)&3;
        internal int TargetCell=>(2+Digit(layout,1)+Digit(layout,2))&3;
        internal bool HatchLit=>HatchPressure && HatchTilt==0 && BeamCell==TargetCell;
        internal int HatchState=>secret+4*guess+16*choice;
        void Mechanism(int n)
        {
            stage=n+1;
            if(n==0)secret=(secret+1)&3;
            else if(n==3)
            {
                if(HatchLit){won=true;score=presses+1;proven=true;}
                else tilt++;
            }
            else if(secret==0)stage=5;
            else if(n==1)guess=(guess+1)&3;
            else choice=(choice+(HatchTilt==0?1:2))&3;
            step=(HatchPressure?1:0)+(HatchTilt==0?1:0)+(HatchLit?1:0);
        }
        // Replay a creator's actual switches. Match the last occurrence of a
        // state so a hint does not send players around a failed loop again.
        static bool TraceRoom(int style,string path,int state,out int next)
        {
            next=-1;
            if(style is <0 or >=27 || path==null || path.Length is <1 or >128)return false;
            var room=new SignalTable{mode=7,layout=style};
            foreach(char action in path)
            {
                int n=action-'1';
                if(n is <0 or >3 || room.won)return false;
                if(room.HatchState==state)next=n;
                room.Mechanism(n);
            }
            return room.won;
        }
        internal static bool Proof(int style,string path)=>TraceRoom(style,path,-1,out _);
        bool WorkHatch(int n,long now)
        {
            if(n>4)return false;
            if(until==0)until=now+60000;
            mark=-1;
            if(n==4)
            {
                samples++;
                bool found=TraceRoom(layout,hatchTrail,HatchState,out int recorded) && recorded>=0;
                mark=found?recorded:!HatchPressure?0:HatchTilt!=0?1:!HatchLit?2:3;
                stage=found?6:7;
            }
            else
            {
                route+=(char)('1'+n);
                Mechanism(n);
            }
            return true;
        }
        bool Rehearse(int chair,int n,long now)
        {
            switch(mode)
            {
                case 0:
                    if(!WreckMove(chair,n))return false;
                    if(!Untouched && !copy)wreckVotes=0;
                    return true;
                case 1:
                    if(n>2)return false;
                    if(mark<0)
                    {
                        if(chair!=turn)return false;
                        mark=n;turn=Next(turn);return true;
                    }
                    if(chair!=turn)return false;
                    if(mark==Safe(step) && n==(mark+Signal(step))%3){Record(n);score++;if(step==4)won=true;}
                    else tilt++;
                    mark=-1;
                    return true;
                case 2:
                    return HauntCommand(chair,n,now);
                case 3:
                    if(n>2)return false;
                    if(until==0)until=now+21000+Count*2800;
                    if(n==Fault(step)){Record(n);tilt=Math.Max(0,tilt-1);}
                    else tilt+=2;
                    if(tilt>=6)lost=true;
                    if(step==7){won=true;score=Math.Max(1,19-presses-tilt);}
                    return true;
                case 4:
                    if(n>2)return false;
                    if(stage==1)
                    {
                        if(equipment[chair]==0)return false;
                        int drive=(equipment[chair]+seed)%3;
                        if(n==drive){won=true;score=HarborLog.Bits(equipment[chair])*3+tokens[chair];}
                        else tilt++;
                        return true;
                    }
                    if((submitted&(1<<chair))!=0 || n>tokens[chair])return false;
                    bids[chair]=n;submitted|=1<<chair;
                    if(submitted==crew)RevealBids();
                    return true;
                case 5:
                    if(n>2 || chair!=turn)return false;
                    void Leg(int d)
                    {
                        samples=samples*3+d;
                        if(d==Safe(step))score++;
                        Record(d);
                    }
                    Leg(n);
                    if(Count==1 && step<6)Leg(NextLeg(n));
                    if(step==6)won=true;
                    turn=Next(turn);return true;
                case 6:
                    if(stage==0)
                    {
                        if(n>26 || (submitted&(1<<chair))!=0)return false;
                        bids[chair]=n;
                        submitted|=1<<chair;
                        if(submitted==crew)
                        {
                            for(int i=0;i<6;i++)if(Sitting(i))marks[i]=bids[i];
                            stage=1;
                        }
                        return true;
                    }
                    if(chair!=starter || n>6 || n<6 && !Sitting(n))return false;
                    choice=n==6?Pilot:marks[n];
                    score=Rate(choice);won=true;return true;
                default:return WorkHatch(n,now);
            }
        }
        internal bool Act(int chair,int n,long now)
        {
            if(chair is <0 or >5 || n is <0 or >28 || End || now<start || until>0 && now>until || presses>=128)return false;
            if(n==28)
            {
                if(Sitting(chair) || submitted!=0 || (mode is 4 or 6 && (step!=0 || stage!=0)) || mode==7 && !proven)return false;
                crew|=1<<chair;
                arrivals[chair]=version+1;
                if(mode==0)ReleaseWreckSeat(chair);
                if(mode==1)mark=-1;
                if(mode==7){copy=true;equipment[chair]=version+1;}
                if(mode==2 && step==0)turn=chair;
            }
            else
            {
                if(!Sitting(chair))return false;
                if(n==27)
                {
                    // Before the final envelope arrives only its author can
                    // pull an entry. The last submission still reveals at once.
                    if(mode is not (4 or 6) || stage!=0 || !Sealed(chair))return false;
                    bids[chair]=0;
                    submitted&=~(1<<chair);
                    presses=Math.Max(0,presses-1);
                }
                else if(!Rehearse(chair,n,now))return false;
                // Consent controls are not actions in a puzzle. Withdrawing
                // a seal also removes its provisional action from the budget.
                else if(!(mode==0 && n==3 || mode==2 && n is 4 or 6))presses++;
                if(presses>=128 && !won)lost=true;
            }
            version++;return true;
        }
    }
}
