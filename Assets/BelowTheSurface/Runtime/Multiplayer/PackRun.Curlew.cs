using BelowTheSurface.Inventory;

namespace BelowTheSurface.Multiplayer
{
    internal sealed partial class PackRun
    {
        // Each buyer has a wall of three berths, one per recovered section.
        // This ledger is exclusive to the shipyard. It never grants cash or inventory.
        public int wall,commission,line,tonnage,lastPlinth;
        public bool split;
        // Slot need only record the foreman's departure from the offered
        // rotation. Existing careers have a zero shift and retain their orders.
        public int hullShift;
        static readonly string[] ShipNames={"Iris liner","Northlight tender","Millrace packet"};
        internal int YardHull=>(leg+round+Layout+hullShift)%3;
        internal string ShipName=>ShipNames[YardHull];
        internal int Bypass=>(Keel+Signal+1)%3;
        internal int Ratchet=>(Roll(11)+Keel)%3;
        internal bool PawlReady=>third==Ratchet;
        internal string Interlock=>YardHull==1?"Ice belt   ·   Isolator "+(Bypass+1)+" supplies the flooded line":
            "Paddle brake   ·   Tooth "+(third+1)+" / 3   ·   "+(PawlReady?"Aligned":"Catch "+(Ratchet+1));
        static readonly string[] Buyers={"Museum","Clockmaker","Dock guild"};
        static readonly string[] Rooms={"Ballroom","Chart room","Dance hall"};
        static readonly string[] SalvageFittings={
            "Mirror arch","Builder's plate","Carved gallery",
            "Clock train","Brass governor","Paddle cam",
            "Rivet press","Ice knuckle","Stern chain"
        };
        static readonly string[] Installations={
            "The museum relights the mirror arch.","The plate goes on the launch register.","The gallery reopens above the river.",
            "The hall clock keeps time again.","The ice pilot gets a working governor.","The restored cam turns a model paddle.",
            "The press makes new repair plates.","The knuckle joins the winter tug.","The chain secures a floating workshop."
        };
        static readonly string[] Shapes={"Arch","Beacon","Wheelhouse"};
        static readonly string[] Motions={"Raise","Slew","Lower"};
        internal int Strakes=>HarborLog.Bits(choice);
        internal int Orders=>line==0?0:line<=3?1:line<=15?2:3;
        internal bool YardSane=>game!=7?hullShift==0 && wall==0 && commission==0 && line==0 && tonnage==0 && lastPlinth==0 && !split:
            hullShift is >=0 and <=2 && (phase<=6 || phase==7 && YardHull!=0 && !done && first==Keel &&
            line==0 && choice==0) && choice<=7 && commission is >=0 and <=2 && line is >=0 and <=63 && (line==0 ||
            (line&3)!=0 && (line<=3 || (line>>2&3)!=0)) && tonnage is >=0 and <=99999999 &&
            wall is >=0 and <=262143 && lastPlinth is >=0 and <9 && SalvageValid && SlingValid;
        internal bool YardPermit(int k,bool owner)=>owner || game!=7 || phase is >0 and <5 || phase==7 || phase==0 && k==3 ||
            phase==5 && (Balancing || k==2);
        internal int Buyer=>(commission+Layout+leg)%3;
        internal bool WantsGear=>Buyer==1 || Buyer==2 && Narrow;
        internal int Fee=>2+(split==WantsGear?3:0)+(Buyer==Signal?2:0)+(Premium?3:0);
        // Low nine journal bits are the original voyage history. The next
        // two banks record protected sales and mounted fittings by hull/buyer.
        internal int FittingId=>3*Buyer+YardHull;
        internal string Fitting=>SalvageFittings[FittingId];
        internal int YardSales=>HarborLog.Bits((journal>>9)&511);
        internal int YardExhibits=>HarborLog.Bits((journal>>18)&511);
        internal int PadBay=>(Keel+1+(Roll(12)+Buyer+YardHull)%2)%3;
        internal int FreeBay=>3-Keel-PadBay;
        internal bool Premium=>plan==3 && split==WantsGear;
        internal int CommissionForm=>(YardHull+Buyer+Layout)%3;
        // Optional fine lift after the main crane run. One pull changes
        // speed by one notch, then the load travels at that speed. Store
        // the complete suspended state so a guest can hand it back mid-pull.
        // 11 positions x 5 speeds x 9 remaining move counts, plus secured.
        const int SlingCatch=496;
        static readonly string[] SalvageCases={
            "Orchestra score","Ice log","Paddle plans",
            "Pendulum","Brass hairspring","Seconds hand",
            "Maker's die","Hatch template","Mooring pin"
        };
        internal bool Balancing=>phase==5 && frames is >0 and <SlingCatch;
        internal bool SecuredCase=>frames==SlingCatch;
        internal int SlingOffset=>(frames-1)%11-5;
        internal int SlingSpeed=>(frames-1)/11%5-2;
        internal int SlingTurns=>(frames-1)/55;
        internal int SalvageCasesFound=>HarborLog.Bits(visited&511);
        string CaseName=>SalvageCases[FittingId];
        bool SlingValid=>visited is >=0 and <512 && (frames==0 ||
            !done && line==0 && first==Keel && !Severed(Keel) && Strakes==(split?2:1) &&
            (Balancing || SecuredCase && phase is 5 or 6));
        static int SlingState(int offset,int speed,int turns)=>1+offset+5+11*(speed+2)+55*turns;
        static string Deflection(int value)=>value==0?"0":value<0?"L "+(-value):"R "+value;
        string SlingGuide=>SlingOffset==0 && SlingSpeed==0?"Steady over the cradle. Clamp the case.":
            SlingTurns==0?"Out of moves. Lower the load and try again.":
            "Pull changes speed by one, then the load moves. Stop at 0 before clamping. Limit 5 each side.";
        bool TrimSling(int n)
        {
            if(n==4){frames=0;Report="Case set down. The main load is safe.";return true;}
            if(n==3)
            {
                if(SlingOffset!=0 || SlingSpeed!=0)return Retry("The cradle only locks with a stationary load at zero.");
                frames=SlingCatch;
                Report=CaseName+" secured. Deliver the load or mount it to file the recovery.";
                return true;
            }
            int speed=System.Math.Clamp(SlingSpeed+n-1,-2,2);
            int offset=SlingOffset+speed;
            if(System.Math.Abs(offset)>5)
            {
                frames=0;
                return Retry("Safety stop. Re-rig the case or deliver the main load.");
            }
            frames=SlingState(offset,speed,SlingTurns-1);
            return true;
        }
        bool SalvageValid
        {
            get
            {
                if(journal is <0 or >=134217728)return false;
                if(plan==0)return true;
                if(done || first!=Keel || phase is <3 or >6)return false;
                if(plan is 1 or 2)return phase==3 && choice==0 && line==0;
                if(plan!=3 || !Severed(FreeBay) || Severed(Keel))return false;
                return phase==3?split && Strakes==1 && line==0:Strakes==(split?2:1);
            }
        }
        internal int BerthId=>3*Buyer+leg%3;
        internal int Plinth(int berth)=>(wall>>(berth*2))&3;
        internal int TowerStyle=>done?System.Math.Max(0,Plinth(lastPlinth)-1):second;
        internal bool Severed(int n)=>(choice&(1<<n))!=0;
        internal int NextSeam=>plan==1?PadBay:plan==2?FreeBay:!Severed((Keel+1)%3)?(Keel+1)%3:(Keel+2)%3;
        string RigList()
        {
            string text="";
            for(int i=Orders-1;i>=0;i--)text+=(i==Orders-1?"":" / ")+Motions[(line>>(2*i)&3)-1];
            return text.Length==0?"Crane idle":text;
        }
        string YardStatus()
        {
            string item=split?"Escapement":Rooms[YardHull];
            return phase switch
            {
                0=>ShipName+" · "+Buyers[Buyer]+" · "+item+" · "+Fee+" yard marks",
                7=>Interlock,
                1=>ShipName+"   ·   Beam "+(Keel+1)+" carries the load",
                2=>"Pump room   ·   Bay "+(Signal+1)+" flooded",
                3 when plan==1=>"Pad bay "+(PadBay+1)+"   ·   "+Fitting,
                3 when plan==2=>"Cut bay "+(FreeBay+1)+"   ·   "+Fitting+" padded",
                3 when plan==3=>"Cut bay "+(PadBay+1)+"   ·   Lift the mechanism",
                3=>item+"   ·   Brace "+(Keel+1)+"   ·   "+Strakes+" / "+(split?2:1)+" seams",
                4=>RigList(),
                5 when Balancing=>CaseName+"   ·   Offset "+Deflection(SlingOffset)+"   ·   Speed "+Deflection(SlingSpeed)+"   ·   "+SlingTurns+" moves",
                5 when SecuredCase=>CaseName+" secured   ·   "+(Fee+2)+" marks if sold",
                5=>Buyers[Buyer]+"   ·   "+(plan==3?Fitting:item)+"   ·   "+Fee+" yard marks",
                _=>Shapes[second]+"   ·   "+Buyers[Buyer]+"   ·   Berth "+(BerthId+1)
            };
        }
        string YardGuide()=>phase switch
        {
            0=>Buyers[Buyer]+" wants "+(WantsGear?"parts":"the room")+". Trace "+Fitting+" for +3. "+
                YardSales+"/9 sales   ·   "+YardExhibits+"/9 exhibits.",
            7=>YardHull==1?"Close the ice belt crossover before running the pump.":
                PawlReady?"Set the brake to lock both wheels.":"Jog a tooth either way to line up the catch.",
            1=>"Brace beam "+(Keel+1)+" before draining the deck.",
            2=>"Isolate bay "+(Signal+1)+" and pump it dry.",
            3 when plan==1=>"Pad the "+Fitting+" in bay "+(PadBay+1)+". Leave brace "+(Keel+1)+" alone.",
            3 when plan==2=>"Free bay "+(FreeBay+1)+" first. A cut at the padding would break the fitting.",
            3 when plan==3=>"Remove the padded panel last. Lift the mechanism underneath.",
            3 when Strakes==0=>(split?"Strip both outer seams.":"Cut one outer seam.")+" Optional trace in overview protects "+Fitting+".",
            3=>"Remove the other panel. Keep the brace intact.",
            4=>"Queue Raise, Slew, Lower. Run the crane or clear the queue.",
            5 when Balancing=>SlingGuide,
            5 when SecuredCase=>"Case adds 2 marks on delivery or exhibit. "+(trial?"":SalvageCasesFound+"/9 cases already filed."),
            5 when plan==3=>(Premium?"Sale includes +3.":"Wrong load for a bonus.")+" Or mount the fitting. Form   ·   "+Shapes[CommissionForm],
            5=>"Sell, sculpt or recover the "+CaseName+" with a fine lift for +2 marks.",
            6 when plan==3=>"Choose "+Shapes[CommissionForm]+" to mount "+Fitting+". Other forms use only the hull.",
            _=>Plinth(BerthId)>0?"Exhibit replaces the previous piece at this berth.":"Choose a form and mount it on the quay."
        };
        string YardDetail=>tonnage+" yard marks   ·   "+(phase==0?YardSales+"/9 contracts   ·   "+YardExhibits+"/9 fittings":
            phase==6?Shapes[second]:ShipName);
        string[] YardControls()=>phase switch
        {
            7=>YardHull==1?new[]{"Close 1","Close 2","Close 3","",""}:
                new[]{"Reverse","Jog","Brake","",""},
            0=>new[]{"Buyer","Ship","","Board",split?"Keep whole":"Strip parts"},
            1=>new[]{"Brace 1","Brace 2","Brace 3","",""},
            2=>new[]{"Pump 1","Pump 2","Pump 3","",""},
            3 when plan==1=>new[]{"Pad 1","Pad 2","Pad 3","","Cancel"},
            3=>new[]{Severed(0)?"":"Cut 1",Severed(1)?"":"Cut 2",Severed(2)?"":"Cut 3",
                plan==0 && Strakes==0?"Trace":"",plan==2?"Unpad":""},
            4=>new[]{"Raise","Slew","Lower","Run crane","Clear"},
            5 when Balancing=>new[]{SlingTurns>0?"Pull left":"",SlingTurns>0?"Coast":"",SlingTurns>0?"Pull right":"","Clamp","Lower"},
            5=>new[]{"","",SecuredCase?"":"Fine lift","Sculpt","Sell"},
            _=>new[]{"Form","","","Exhibit","Back"}
        };
        bool YardAction(int key)
        {
            switch(phase)
            {
                case 0:
                    if(key==0)commission=Cycle(commission);
                    else if(key==1)hullShift=Cycle(hullShift);
                    else if(key==4)split=!split;
                    else phase=1;
                    break;
                case 1:
                    if(key!=Keel)return Retry("Frame still under tension. Trace the lit load path.");
                    first=key;
                    phase=YardHull==0?2:7;
                    if(YardHull==2)third=(Ratchet+1+leg%2)%3;
                    break;
                case 7:
                    if(YardHull==1)
                    {
                        if(key!=Bypass)return Retry("Backflow in the ice jacket. Follow the paired valve.");
                    }
                    else
                    {
                        if(key<2){third=(third+(key==0?2:1))%3;break;}
                        if(!PawlReady)return Retry("The brake won't seat between teeth. Jog the wheel.");
                    }
                    Report=YardHull==1?"Ice jacket isolated. The other line is safe to drain.":"Both paddles locked. The deck is safe to drain.";
                    third=0;phase=2;
                    break;
                case 2:
                    if(key!=Signal)return Retry("Dry compartment. The flooded bay is still sealed.");
                    phase=3;
                    break;
                case 3:
                    if(key==3){plan=1;Report="Follow the load path to the "+Fitting+".";break;}
                    if(key==4){plan=0;Report="Padding removed. Normal cuts available.";break;}
                    if(plan==1)
                    {
                        if(key!=PadBay)return Retry("Wrong bay. Follow the fitting back to its support.");
                        plan=2;Report=Fitting+" wrapped. Start on the opposite side.";
                        break;
                    }
                    if(key==Keel)return Retry("Leave the brace intact.");
                    if(plan==2 && key!=FreeBay)return Retry("Padding still under tension. Cut the opposite seam first.");
                    if(plan==2)plan=3;
                    choice|=1<<key;third=key;
                    if(!split || Strakes==2)
                    {
                        phase=4;
                        if(assisted && YardHull==Destination)line=1;
                    }
                    else Report="Outer section removed. The clockwork is showing.";
                    break;
                case 4:
                    if(key==4)line=0;
                    else if(key<3)
                    {
                        if(Orders==3)return Retry("Queue full. Run it or clear the orders.");
                        line=(line<<2)|(key+1);
                    }
                    else
                    {
                        if(line!=27){line=0;return Retry("Swing interlock. Raise first and lower last.");}
                        phase=5;line=0;
                    }
                    break;
                case 5:
                    if(Balancing)return TrimSling(key);
                    if(key==2)
                    {
                        int offset=(2+(YardHull+Buyer+leg)%3)*(FreeBay<PadBay?-1:1);
                        frames=SlingState(offset,(Roll(14)+Buyer+(split?1:0))%3-1,8);
                    }
                    else if(key==3)phase=6;
                    else return FinishYard(false);
                    break;
                case 6:
                    if(key==0)second=Cycle(second);
                    else if(key==4)phase=5;
                    else return FinishYard(true);
                    break;
            }
            return true;
        }
        bool FinishYard(bool exhibit)
        {
            int fee=exhibit?1:Fee;
            string result=exhibit?"Sculpture unveiled.":"Load delivered.";
            if(exhibit)
            {
                if(OnCourse && YardHull==Destination && second==Request)MeetRequest();
                lastPlinth=BerthId;
                int shift=2*lastPlinth;
                wall=(wall&~(3<<shift))|((second+1)<<shift);
                if(plan==3 && second==CommissionForm)
                {
                    journal|=1<<(18+FittingId);
                    result=Fitting+" mounted. "+YardExhibits+"/9 fittings exhibited.";
                }
            }
            else if(Premium)
            {
                journal|=1<<(9+FittingId);
                result=Installations[FittingId]+" "+YardSales+"/9 contracts.";
            }
            if(SecuredCase)
            {
                if(!trial)visited|=1<<FittingId;
                fee+=2;
                result+=" "+CaseName+" recovered.";
            }
            frames=0;
            tonnage=System.Math.Min(99999999,tonnage+fee);
            commission=line=hullShift=plan=0;split=false;
            return Complete(result+" "+fee+" yard mark"+(fee==1?"":"s")+" earned.");
        }
    }
}
