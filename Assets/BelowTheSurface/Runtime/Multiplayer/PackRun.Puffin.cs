using BelowTheSurface.Inventory;

namespace BelowTheSurface.Multiplayer
{
    internal sealed partial class PackRun
    {
        // Nine services. The departure board records open and resolved cases
        // separately. Returning to the line never rerolls the solution.
        public int branch,hour,carPaint,repairs,unanswered,solved,docket,extra;
        public bool reversed;
        static readonly string[] Lines={"Ash pier","Glass works","Ferry end"};
        static readonly string[] Hours={"22:40","00:05","01:30"};
        static readonly string[] Seats={"Guide","Cook","Diver"};
        static readonly string[] Fabrics={"Blue","Coral","Pearl"};
        static readonly string[] Faults={"Air seal","Galley tap","Bed lamp"};
        static readonly string[] Statements={
            "The case is damp inside. A chipped mask lies under the scarf.",
            "There’s fresh flour on a ticket punched at a flooded platform.",
            "The empty coat has chalk dust on both map pockets.",
            "A folding chart has a new stop inked in just past the glass works.",
            "I saw a pair of fins walk out across the flooded tracks.",
            "The last cup was still warm when they rolled away the tea cart.",
            "There were four places set for three. One held a knife and a lemon.",
            "Someone marked the new stop with a compass drawn in chalk.",
            "A trail of bubbles leads away from a pair of heavy boots."
        };
        static readonly int[] Departed={2,1,0,0,2,1,1,0,2};
        static readonly string[] Companions={"Mara","Oren","Tess"};
        static readonly string[] Seals={"Chart","Bell","Wheel"};
        static readonly string[] Extras={"Map room","Relief car","Dive ward"};
        static readonly string[] Aid={
            "Archivists put the lead pair in order at boarding.",
            "The relief cook punches the dining ticket at boarding.",
            "The dive team sets the points when the bell rings."
        };
        static readonly string[] RailLetters={
            "A maintenance bell rings below the pier. Tess left to find the crew.",
            "A flooded bakery still has a dry upper floor. Oren took the spare bread.",
            "Mara saw her old school on a chart of the seabed.",
            "The glass works sent a map with one window lit. Mara marked a way in.",
            "Tess found her sister's fin in the furnace intake.",
            "The last glassblower needs a hot meal. Oren left his own supper behind.",
            "A ferry steward booked a fourth supper. Oren followed the empty boat.",
            "Mara recognised a signal flag from her father's ferry.",
            "Tess heard a trapped pilot tapping on the flooded hull."
        };
        static readonly string[] FollowUps={
            "The crew is alive. Three helmets are waiting for new seals.",
            "The bakers are feeding an entire block from the upstairs oven.",
            "The old school bell now marks the entrance to a shelter.",
            "Behind the lit pane, a family keeps an air pump turning by hand.",
            "The matching fin marks a dry room above the kilns.",
            "The glassblower made a new lens for the platform lantern.",
            "A night crew has returned to the ferry. The fourth place is taken.",
            "The missing ferry has been carrying survivors through the fog.",
            "The pilot is safe. The tapping came from a second hull."
        };
        static readonly string[] WitnessCards={
            "Mara drew a shortcut to the dry stairs.","Oren wrapped a meal for the repair crew.","Tess packed a spare pressure gauge.",
            "Mara marked a window in grease pencil.","Oren saved the last flask of tea.","Tess checked the furnace air line.",
            "Mara drew a flag beside the gangway.","Oren counted one more passenger.","Tess knotted a line to the landing."
        };
        static readonly string[] ReturnCards={
            "Mara traced the return path on a ticket.","Oren counted empty tins on the sill.","Tess found a cylinder full of clean air.",
            "Mara copied a name etched into the pane.","Oren left a note on the serving tray.","Tess tested a fresh seal from the kiln.",
            "Mara marked the wake of a second boat.","Oren packed a basket for the pilot.","Tess found a rescue line under the pier."
        };
        // An optional parcel passes between the actual boarding positions.
        // plan 1 chooses a parcel, 2 carries it, 3 or 4 records which
        // passenger helped. Only a solved stop can enter the service book.
        static readonly string[] Parcels={
            "Pier chart","Bread bag","Helmet seal",
            "Kiln map","Tea flask","Air hose",
            "Flag book","Meal tin","Tow line"
        };
        static readonly string[] Thanks={
            "Mara marks the dry stairs.","Oren has bread for the bakers.","Tess can reseal the helmets.",
            "Mara finds the furnace stair.","Oren pours tea for the last shift.","Tess connects the hand pump.",
            "Mara reads the ferry flags.","Oren packs a fourth supper.","Tess reaches the castaway."
        };
        internal bool ParcelRun=>phase==1 && plan is 1 or 2;
        internal bool DeliveredParcel=>plan is 3 or 4;
        internal int DeliveryRecords=>HarborLog.Bits(visited&262143);
        internal int ParcelFor(int car)=>(car+hour)%3;
        string Goods(int bundle)=>Parcels[3*branch+(bundle+3-hour)%3];
        int Fore=>CarAt(0);
        int Rear=>CarAt(2);
        string Address(int car)=>Companions[car]+"   ·   "+Goods(ParcelFor(car));
        string ParcelOutcome=>Thanks[3*branch+CarAt(plan-2)]+(plan==3?" Points preset.":" Rear seal found.");
        internal string ParcelStatus=>plan==1?"Pack "+Goods(second):plan==2?"Carrying "+Goods(second):"Parcel received";
        internal string ParcelGuide(int car)
        {
            if(DeliveredParcel)return ParcelOutcome+" Ring the bell.";
            if(plan==1 && car!=Fore)return "Collect from "+Companions[Fore]+" in the front car.";
            if(plan==2 && car!=Fore)return Address(car)+(car==MeetCar?" sets the points.":" checks a seal.");
            return Address(MeetCar)+" sets points. "+Address(Rear)+" finds a seal.";
        }
        bool ParcelValid=>visited is >=0 and <262144 && (((visited&511)|(visited>>9))&~solved)==0 &&
            (plan==0 || !done && repairs==7 && InOrder && (phase==1 && choice==7 && plan is >=1 and <=4 ||
                DeliveredParcel && phase is 2 or 3 or 6 or 7));
        bool PassParcel(int car)
        {
            if(plan==1)
            {
                if(car!=Fore || second==ParcelFor(Fore))return false;
                plan=2;
                Report=Companions[Fore]+" hands over the "+Goods(second)+".";
                return true;
            }
            if(plan!=2 || car==Fore || second!=ParcelFor(car))return false;
            plan=car==MeetCar?3:4;
            Report=ParcelOutcome;
            return true;
        }
        // The film frame counter is otherwise unused by the train. It clears
        // on a new passage. Values 1..3 are the current carriage and 4..6
        // reserve a newly coupled carriage until this incident is filed.
        internal int FourthCar=>frames==0?-1:(frames-1)%3;
        internal bool Coupled=>frames>=4;
        internal bool Investigating=>phase is 6 or 7;
        internal bool SealOpen=>phase==7 && choice<3;
        internal int ArchiveStage=>(journal&(1<<(18+Service)))!=0?2:(journal&(1<<(9+Service)))!=0?1:0;
        internal int TicketSeal(int car)=>(car+branch+hour+ArchiveStage)%3;
        internal int LockSeal=>TicketSeal(Missing);
        internal string EvidenceNote(int car)
        {
            string line=car==Missing?(ArchiveStage==0?RailLetters:FollowUps)[Service]:
                (ArchiveStage==0?WitnessCards:ReturnCards)[3*branch+car];
            return Seals[TicketSeal(car)]+"   ·   "+line;
        }
        internal string RailLead=>ArchiveStage==0?RailLetters[Service]:FollowUps[Service];
        internal string ClueHint(int car)=>CheckedSeat(car)?EvidenceNote(car):"Inspect "+Companions[car]+"'s place for a seal.";
        internal string FourthHint=>SealOpen?Aid[choice]:
            "Match the absent passenger's seal. "+Companions[third]+" the "+Seats[third]+"   ·   "+Seals[TicketSeal(third)];
        internal string FourthLabel=>SealOpen?Extras[choice]:"Locked carriage";
        // Optional pressure spur. Six units circulate through three cars in
        // their actual boarding order. The standard timetable remains open.
        // 0 is the ordinary route, 1..3 select a valve, 4 is a latched spur.
        public int sluice,pressure,spurs;
        internal bool Charging=>sluice is >=1 and <=3;
        static int Scale(int car)=>car==0?1:car==1?5:25;
        internal int Gauge(int car)=>pressure/Scale(car)%5;
        internal bool Level=>pressure==62; // 2 + 2*5 + 2*25
        internal int BypassLine=>(branch+(hour==2?2:1))%3;
        int From=>CarAt(sluice-1);
        int To=>CarAt(sluice%3);
        string Shortcut=>Timetable(BypassLine*3+Cycle(hour));
        bool ValvesSane=>spurs is >=0 and <512 && (sluice==0?pressure==0:
            !done && repairs==7 && InOrder && second==RailPlatform && (Charging?
                phase==2 && choice==7 && pressure is >0 and <125 && Gauge(0)+Gauge(1)+Gauge(2)==6:
                sluice==4 && pressure==0 && phase is 3 or 6 or 7));
        string PressureStatus=>"Coach "+Gauge(0)+"   ·   Dining "+Gauge(1)+"   ·   Sleeper "+Gauge(2);
        string PressureGuide=>Level?"Balanced. Conductor can route the next train to "+Shortcut+".":
            Cargo[From]+" to "+Cargo[To]+"   ·   Move air until all three read 2.";
        void PrimeLock()
        {
            int high=(branch+HeadCar)%3,low=(high+1+hour%2)%3;
            pressure=62+(1+(Service+leg)%2)*(Scale(high)-Scale(low));
            sluice=1;
        }
        bool Pump(int n)
        {
            if(n==0)sluice=1+sluice%3;
            else if(n==4){sluice=pressure=0;Report="Regular timetable restored.";}
            else if(n==3)
            {
                if(!Level)return Retry("Balance all three cars first.");
                sluice=4;pressure=0;phase=3;
                Report="Pressure door latched. Next train goes to "+Shortcut+".";
            }
            else
            {
                int a=n==1?From:To,b=n==1?To:From;
                if(Gauge(a)==0 || Gauge(b)==4)return Retry("The valve is at its limit.");
                pressure+=Scale(b)-Scale(a);
            }
            return true;
        }
        bool CrossingSane=>ValvesSane && frames is >=0 and <=6 && (!Coupled || phase==3) &&
            (!Investigating || !done && leg<Span && repairs==7 && InOrder &&
                (phase==6 || choice==7 || choice<=2)) &&
            (((journal>>18)&511)&~(journal>>9))==0;
        internal bool TrainSane=>game!=9?branch==0 && hour==0 && carPaint==0 && repairs==0 && unanswered==0 &&
            solved==0 && docket==0 && extra==0 && !reversed && sluice==0 && pressure==0 && spurs==0:
            branch is >=0 and <=2 && hour is >=0 and <=2 && carPaint is >=0 and <=26 && repairs is >=0 and <=7 &&
            unanswered is >=0 and <512 && solved is >=0 and <512 && (unanswered&solved)==0 &&
            docket is >=0 and <9 && extra is >=0 and <=6 && phase<=7 && choice<=7 && CrossingSane && ParcelValid;
        internal bool RailPermit(int n,bool owner)=>game!=9 || owner || phase switch
        {
            0=>n==3 || n==4,
            1=>n!=4,
            2=>Charging?n<3:n!=1,
            3=>n!=4,
            5=>true,
            6=>true,
            7=>!SealOpen || n<3,
            _=>false
        };
        internal int Service=>3*branch+hour;
        internal int Missing=>Departed[phase==5?docket:Service];
        internal int RailPlatform=>(Signal+branch+hour)%3;
        internal int HeadCar=>(Channel+branch)%3;
        internal int MeetCar=>(HeadCar+1+(Service+Layout+leg)%2)%3;
        internal int CarAt(int i)=>(first+i*(reversed?2:1))%3;
        internal bool InOrder=>CarAt(0)==HeadCar && CarAt(1)==MeetCar;
        internal int Fabric(int car)=>carPaint/(car==0?1:car==1?3:9)%3;
        internal bool Fitted(int car)=>(repairs&(1<<car))!=0;
        internal bool CheckedSeat(int car)=>(choice&(1<<car))!=0;
        internal int Cabin=>phase==4?third:CarAt(third);
        string Pair=>Seats[HeadCar]+" then "+Seats[MeetCar];
        static string Timetable(int route)=>Lines[route/3]+"   ·   "+Hours[route%3];
        string RailStatus()=>phase switch
        {
            0=>Timetable(Service)+"   ·   "+Cargo[CarAt(0)]+" / "+Cargo[CarAt(1)]+" / "+Cargo[CarAt(2)]+(frames>0?"   ·   "+Extras[FourthCar]:""),
            1 when plan!=0=>"Car "+(third+1)+"   ·   "+Companions[Cabin]+"   ·   "+ParcelStatus,
            1=>"Car "+(third+1)+"   ·   "+Cargo[Cabin]+"   ·   "+Seats[Cabin]+"   ·   "+HarborLog.Bits(choice)+" / 3 tickets",
            2=>Charging?PressureStatus:Timetable(Service)+"   ·   Platform "+(second+1),
            3=>Lines[branch]+"   ·   "+(Coupled?Extras[FourthCar]+" coupled":"The flooded stop")+
                (sluice==4?"   ·   Next "+Lines[BypassLine]:""),
            4=>Timetable(Service)+"   ·   "+Cargo[Cabin]+"   ·   "+Fabrics[Fabric(Cabin)],
            6=>Cargo[Cabin]+"   ·   "+Companions[Cabin]+"   ·   "+HarborLog.Bits(choice)+" / 3 seals",
            7=>FourthLabel+"   ·   "+(SealOpen?"Conductor chooses the car":"Review the three seals"),
            _=>"Open "+HarborLog.Bits(unanswered)+"   ·   Solved "+HarborLog.Bits(solved)+"   ·   Bypasses "+HarborLog.Bits(spurs)+" / 9"
        };
        string RailGuide()=>phase switch
        {
            0=>repairs!=7?"Visit the works and repair all three cars.":FourthCar==0?Aid[0]:"Arrange the front two cars. "+Pair+".",
            1 when plan!=0=>ParcelGuide(Cabin),
            1=>!CheckedSeat(Cabin)?"Punch the ticket for the "+Seats[Cabin]+".":choice!=7?"Visit the next passenger.":
                "Ring the bell or deliver a parcel before leaving."+(trial?"":"   "+DeliveryRecords+"/18 favors."),
            2=>Charging?PressureGuide:second==RailPlatform?
                "Depart normally or take the pressure bypass. Next stop via bypass · "+Shortcut:
                "The "+Seats[MeetCar]+" found a stamp for platform "+(RailPlatform+1)+". Set the points.",
            3=>Statements[Service]+(plan==4?" Rear seal waiting.":""),
            4=>!Fitted(Cabin)?"Restore the "+Faults[Cabin]+".":"Set the route and departure. Change the trim or visit another car.",
            6=>ClueHint(Cabin),
            7=>FourthHint,
            _=>unanswered==0?"The board is clear. Return to the platform.":Statements[docket]
        };
        string RailDetail=>done?frames>0?"Fourth carriage   ·   "+Extras[FourthCar]:"One more carriage. No one remembers coupling it.":
            phase==5?unanswered==0?"All reports filed.":Timetable(docket)+"   ·   Who stepped off?":
            phase==3?Coupled?Aid[FourthCar]:"Identify the passenger, investigate the fourth car or file for later.":
            phase==6?choice==7?"All three seals recorded. Enter the fourth car.":"Recover all three seals to open the gangway.":
            phase==7?SealOpen?"Pick a carriage to help on the next service. Only the conductor can couple it.":RailLead:
            phase==1?Seats[CarAt(0)]+" meets "+Seats[CarAt(1)]+" before the last stop.":HarborLog.Bits(repairs)+" / 3 cars restored";
        string[] RailControls()=>phase switch
        {
            0=>new[]{"Lead car","Swap rear","Works","Board","Cases"},
            1 when ParcelRun=>new[]{"Next car",plan==1?"Collect":"Deliver",plan==1?"Parcel":"Repack","Cancel",""},
            1=>new[]{"Next car","Punch",choice==7 && plan==0?"Night mail":"","Bell","Return"},
            2=>Charging?new[]{"Valve","Pump","Reverse",Level?"Bypass":"","Cancel"}:
                new[]{"Platform",second==RailPlatform && choice==7 && repairs==7 && InOrder?"Pressure":"","","Depart",""},
            3=>new[]{"Guide","Cook","Diver",Coupled?"":"Investigate","File later"},
            4=>new[]{"Line","Time","Car",Fitted(Cabin)?"Trim":"Repair","Platform"},
            6=>new[]{"Next car","Inspect","Fourth car","Return",""},
            7=>SealOpen?new[]{Extras[0],Extras[1],Extras[2],"Couple","Return"}:
                new[]{Seals[0],Seals[1],Seals[2],"Return","Next clue"},
            _=>unanswered==0?new[]{"","","","Return",""}:new[]{"Guide","Cook","Diver","Return","Next case"}
        };
        void FindCase(int after)
        {
            for(int j=1;j<=9;j++)
            {
                int i=(after+j)%9;
                if((unanswered&(1<<i))!=0){docket=i;return;}
            }
            docket=0;
        }
        // Walkers address the car in the consist directly. The shared
        // inspection camera remains on its current page for the other crew.
        internal string SeatName(int car)=>Seats[car];
        internal string CarName(int car)=>Cargo[car];
        internal string ServiceNote(int car)=>car switch
        {
            0=>branch==0?"Keep the map dry. The ink is still wet.":branch==1?
                "The panes show a siding that’s missing from the map.":"The last ferry leaves with the lights off.",
            1=>hour==0?"Tea for three. Who asked for a fourth cup?":hour==1?
                "I can smell salt in the bread again.":"Someone’s left a wet coat in the pantry.",
            _=>hour==0?"Three taps on the glass. Did you hear them too?":hour==1?
                "My gauge reads deeper every mile.":"Leave the platform lamp on for me."
        };
        bool AtCar(int key,bool owner)
        {
            if(game!=9 || done)return false;
            int car=CarAt((key-10)%3);
            if(key<13)
            {
                if(phase!=1 || CheckedSeat(car) || !Fitted(car) || !RailPermit(1,owner))return false;
                PunchFor(car);
            }
            else if(ParcelRun)
            {
                if(!RailPermit(1,owner) || !PassParcel(car))return false;
            }
            else if(phase==6)
            {
                if(!Fitted(car) || CheckedSeat(car))return false;
                InspectSeat(car);
            }
            else
            {
                if(phase!=4 || !owner || !RailPermit(3,owner))return false;
                WorkOn(car);
            }
            version++;
            return true;
        }
        void PunchFor(int car)
        {
            choice|=1<<car;
            Report=Companions[car]+"   ·   "+Seats[car]+" aboard.";
        }
        void InspectSeat(int car)
        {
            choice|=1<<car;
            Report=EvidenceNote(car);
        }
        void LeaveInquiry()
        {
            phase=3;choice=7;third=0;
        }
        bool InvestigateTrain(int key)
        {
            if(phase==6)
            {
                if(key==0)third=Cycle(third);
                else if(key==1)InspectSeat(Cabin);
                else if(key==2)
                {
                    if(choice!=7)return Retry("Check a seal in every carriage before opening the gangway.");
                    phase=7;third=0;Report=RailLead;
                }
                else LeaveInquiry();
                return true;
            }
            if(!SealOpen)
            {
                if(key==3)LeaveInquiry();
                else if(key==4){third=Cycle(third);Report=EvidenceNote(third);}
                else if(key!=LockSeal)return Retry("The seal does not fit. Match the missing passenger to a place.");
                else {choice=Missing;Report=RailLead;}
                return true;
            }
            if(key<3)choice=key;
            else if(key==4)LeaveInquiry();
            else
            {
                int selected=choice;
                // The normal journey stamps use the bottom nine journal bits.
                // The next two rows record a rescue and a return visit.
                journal|=1<<((ArchiveStage==0?9:18)+Service);
                frames=4+selected;
                LeaveInquiry();
                Report=Extras[selected]+" coupled. "+Aid[selected];
            }
            return true;
        }
        void WorkOn(int car)
        {
            if(!Fitted(car)){repairs|=1<<car;Report=Faults[car]+" restored.";return;}
            carPaint+=(car==0?1:car==1?3:9)*(Fabric(car)==2?-2:1);
            Report=Cargo[car]+"   ·   "+Fabrics[Fabric(car)];
        }
        bool RailAction(int n)
        {
            if(Investigating)return InvestigateTrain(n);
            switch(phase)
            {
                case 0:
                    if(n==0)first=Cycle(first);
                    else if(n==1)reversed=!reversed;
                    else if(n==2){phase=4;third=0;}
                    else if(n==4){FindCase(-1);phase=5;}
                    else
                    {
                        if(repairs!=7)return Retry("Visit the works before admitting passengers.");
                        if(FourthCar==0){first=HeadCar;reversed=(HeadCar+1)%3!=MeetCar;}
                        if(!InOrder)return Retry("The notices disagree. "+Pair+".");
                        third=0;choice=FourthCar==1?2:0;phase=1;
                    }
                    break;
                case 4:
                    if(n==0)branch=Cycle(branch);
                    else if(n==1)hour=Cycle(hour);
                    else if(n==2)third=Cycle(third);
                    else if(n==4)phase=third=0;
                    else WorkOn(Cabin);
                    break;
                case 1:
                    if(ParcelRun)
                    {
                        if(n==0)third=Cycle(third);
                        else if(n==1)
                        {
                            if(!PassParcel(Cabin))return Retry("Check the address and the passenger's request.");
                        }
                        else if(n==2)
                        {
                            if(plan==2){plan=1;third=0;}
                            else second=Cycle(second);
                        }
                        else plan=second=0;
                        break;
                    }
                    if(n==0)third=Cycle(third);
                    else if(n==2){plan=1;third=0;second=ParcelFor(MeetCar);}
                    else if(n==1)
                    {
                        if(CheckedSeat(Cabin))return Retry("That ticket is already punched.");
                        PunchFor(Cabin);
                    }
                    else if(n==4)phase=choice=third=plan=second=0;
                    else
                    {
                        if(choice!=7)return Retry("Check all three tickets before ringing the bell.");
                        second=FourthCar==2 || plan==3?RailPlatform:0;phase=2;
                    }
                    break;
                case 2:
                    if(Charging)return Pump(n);
                    if(n==0)second=Cycle(second);
                    else if(n==1)PrimeLock();
                    else if(second!=RailPlatform)return Retry("The points are set for the wrong platform.");
                    else {phase=3;Report="The door opened underwater. Who stepped off?";}
                    break;
                case 3:
                    if(n==3)
                    {
                        phase=6;third=0;choice=plan==4?1<<Rear:0;
                        Report=plan==4?"A passenger has checked the seal in the rear car.":"A gangway has appeared beyond the last seat.";
                        break;
                    }
                    if(n<3 && n!=Missing)return Retry("The passenger is still here. Check the clue again.");
                    int bit=1<<Service;
                    if(OnCourse && Service==Brief-1 && Coupled && n==Missing)MeetRequest();
                    if(n==4)unanswered|=bit&~solved;
                    else {unanswered&=~bit;solved|=bit;}
                    if(DeliveredParcel && n==Missing)
                    {
                        if(!trial)visited|=1<<(Service+9*(plan-3));
                        score+=2;
                    }
                    plan=0;
                    extra=leg+1;
                    if(Coupled)frames-=3;
                    int nextLine=branch;
                    if(sluice==4)
                    {
                        spurs|=1<<Service;
                        nextLine=BypassLine;
                        sluice=0;
                    }
                    else if(hour==2)nextLine=Cycle(branch);
                    // Score the consist just inspected. The next departure
                    // can require a different lead after midnight or a bypass.
                    bool arrived=Complete(leg+1==Span?(frames>0?Extras[FourthCar]+" aboard. The night crew brought everyone home.":"One more carriage. No one remembers coupling it."):
                        n==4?"Departure logged. Check the board at the platform.":"Passenger identified. Next service ready.");
                    branch=nextLine;hour=Cycle(hour);
                    return arrived;
                case 5:
                    if(n==3){phase=0;break;}
                    if(n==4){FindCase(docket);break;}
                    if(n!=Missing)return Retry("Check the incident report again.");
                    solved|=1<<docket;unanswered&=~(1<<docket);FindCase(docket);
                    Report="Case closed. The board has been updated.";
                    break;
            }
            return true;
        }
    }
}
