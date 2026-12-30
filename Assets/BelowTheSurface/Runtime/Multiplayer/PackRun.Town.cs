using System;

namespace BelowTheSurface.Multiplayer
{
    internal sealed partial class PackRun
    {
        // Three quays, with one berth per quay. A new charter replaces
        // the old occupant of that berth. The visitor book retains both.
        public int charters;
        static readonly string[] Towns={"Whistle Shoal","Grey Gardens","Bell Reach"};
        static readonly string[] Tenants={"Sail loft","Fruit stalls","Bridge crew","Pearl divers","Glassworks","Bell choir"};
        static readonly string[] Frames={"Stilt","Low","Broad"};
        static readonly string[] Rows={"Straight","Angled","Arcade"};
        static readonly string[] Trims={"Marigold","Cobalt","Rose"};
        static readonly string[] Lease={
            "Ignore gusts", "+4 for open canvas",
            "Use a second span", "+5 over a trench",
            "Pass under ice", "+4 for level footing"
        };
        internal int Landing=>passage!=0 || outing!=0?Destination:(round+model/9+seed%3)%3;
        internal bool Rents(int i)=>(charters & (1<<i))!=0;
        // The first nine journal bits belong to the existing crossing log.
        // Keep the cargo, fitted workshop and six delivery stamps in the
        // town journal so trial replay and a licensed refit keep their rules.
        const int ParcelMask=3<<9,WorkMask=3<<11,LoadedMask=1<<13,WorkshopMask=3<<14;
        internal int Parcel=>(journal>>9)&3;
        internal int SafeSteps=>(journal>>11)&3;
        internal bool Loaded=>(journal&LoadedMask)!=0;
        internal int Workshop=>(journal>>14)&3;
        internal int Deliveries=>Inventory.HarborLog.Bits(journal>>16);
        internal bool Council=>game==0 && choice!=0;
        internal int RelayLane=>(Channel+2)%3;
        internal bool RainTank=>Workshop==1 || Parcel==1 && (Loaded || shoreHelp==2);
        internal bool MailLine=>Workshop==2 || Parcel==2 && Loaded;
        bool HasStamp(int job)=>((journal>>16)&(job==1?21:42))!=0;
        internal bool TownPermit(int key,bool owner)=>game!=0 || owner ||
            phase!=2 && !(Council && key==3) && !(Rowing && key==4);
        bool CivicSane=>journal is >=0 and <4194304 && Parcel<3 && Workshop<3 && SafeSteps<=2 &&
            (Workshop==0?Deliveries==0:HasStamp(Workshop)) &&
            (Parcel!=0 || !Loaded && SafeSteps==0) && (!Loaded || phase==0 && !done && SafeSteps<2 && (Parcel!=1 || second==1)) &&
            choice<=7 && (!Council || !done && phase==0 && Parcel==0 && (!trial || leg+1<Span));
        bool TownSane=>!TownPassengerSane || !LaunchSane?false:game!=0 ? charters==0 :
            charters is >=0 and <64 && (charters&(charters>>1)&21)==0 &&
            (visited & ~63)==0 && (visited & charters)==charters && phase<=2 && CivicSane &&
            (done?leg==Span && phase==0:leg<Span && (phase==0 || leg+1==Span));
        internal bool Sheltered=>game==0 && (Type==2 || Rents(0) || shoreHelp==1 || IceAwning);
        internal bool LowPass=>Type==1 || Rents(4) || shoreHelp==5 || IceAwning;
        internal bool Ravine=>!Narrow && (leg+round+seed)%3!=1;
        internal bool SafeSpan(int lane)=>lane==Channel || ((Ravine || !Narrow && passenger==1) && Type==0 || Rents(2) || shoreHelp==3 || assisted) && lane==NearSpan ||
            FarSpan && lane==RelayLane;
        internal bool Steady=>List==0 || Counterweight && Math.Abs(List)==1;
        string WorkshopName=>Workshop==1?"Rain tank":Workshop==2?"Mail line":"Vacant";
        string ParcelName=>Parcel==1?"Nursery":"Mail run";
        string ProjectGuide=>choice==1?"One stall is free. Propose a delivery for the captain to confirm.":
            choice==2?"Nursery   ·   Water before two steps. The rain tank steadies an 8° list.":
            choice==3?"Mail run   ·   Signal before two steps. The relay opens another span.":
            SafeSteps==2?ParcelName+" ready. Deliver when the captain signs a lease.":
            Loaded?ParcelName+" ready. "+(Parcel==1?"Keep canvas closed. ":"")+"Take a safe step.":
            Parcel==1?shoreHelp==2?"The fruit stalls lend water. Fold canvas and trim to 8° or less.":"Fold canvas and level to 0°, then Water at the stalls before a step.":
            "Set span to "+Water[RelayLane]+" and Signal at the stalls. The relay makes that lane safe.";
        string ProjectDetail=>Council?"A new delivery replaces the "+(Workshop==0?"empty workshop.":WorkshopName+"."):
            Parcel!=0?ParcelName+"   "+SafeSteps+" / 2   ·   "+ProjectGuide:
            WorkshopName+"   ·   "+Deliveries+" / 6 deliveries";
        internal string Guests
        {
            get
            {
                string names="";
                for(int i=0;i<Tenants.Length;i++)
                    if(Rents(i))names+=(names.Length==0?"":"  /  ")+Tenants[i];
                for(int i=0;i<3;i++)
                    if(ArtisanAt(i)>0)names+=(names.Length==0?"":"  /  ")+Trades[ArtisanAt(i)-1];
                return names;
            }
        }
        string TownStatus()
        {
            if(done)return (trial?"Trial complete":"Town moored")+"   ·   "+score+" points   ·   "+Guests;
            if(phase==2)return Towns[Landing]+(HasPassengerOffer?"   ·   Three bids for one berth":"   ·   Two crews need the same berth");
            if(Rowing)return LaunchStatus;
            if(AtQuay)return Tenants[Rescued]+" rescued   ·   Ring the bell at the bow";
            if(phase==1)return Towns[Landing]+"   ·   Ring the bell to open the gates";
            if(FittingLegs)return choice==4?"Leg crew   ·   Fit before the first step":Frames[choice-5]+"   ·   "+Trades[choice-5];
            if(Council)return "Fourth stall   ·   "+(choice==1?"Choose a project":choice==2?"Nursery":"Mail run")+"   ·   "+Deliveries+" / 6";
            bool other=SafeSpan((Channel+1)%3);
            string spans=other && FarSpan?"Any span":Water[Channel]+
                (other?" or "+Water[NearSpan]:FarSpan?" or "+Water[RelayLane]:"");
            return (leg+1)+" / "+Span+"   ·   "+(Narrow?"Ice shelf":Ravine?"Trench":"Reef")+"   ·   "+
                spans+"   ·   "+(second==0?"Canvas open":"Furled")+"   ·   List "+List*8+"°"+
                (passenger!=0?"   ·   "+Inventory.HarborLog.Bits(fares)+"/2":Parcel==0?"":"   ·   Set "+Water[third]);
        }
        string TownDetails=>done?Frames[Type]+"   ·   "+Rows[Layout]+"   ·   "+Trims[Style]+"   ·   Guests met "+Inventory.HarborLog.Bits(visited)+"   ·   "+WorkshopName:
            Rowing || AtQuay?LaunchDetail:
            phase==2?"The captain signs one lease. Other crews stay ashore.":
            phase==1?"Port   ·   "+ShoreGifts[Landing*2]+"   /   Starboard   ·   "+ShoreGifts[Landing*2+1]:
            FittingLegs?FerryOffer:
            Council || Parcel!=0?ProjectDetail:
            passenger!=0?"Set "+Water[third]+"   ·   "+FareGuide:
            "Ballast "+Water[first]+"   ·   Span "+Water[third]+"   ·   "+(shoreHelp==0?Frames[Type]+" legs":ShoreGifts[shoreHelp-1]);
        string TownGuide()
        {
            if(done)return trial?"This trial ends here. Replay starts with an empty market.":"Refit while stopped, then take your residents to another reef.";
            if(phase==2)
            {
                if(HasPassengerOffer)return Trades[Type]+"   ·   "+Shops[Type]+" Replaces the lease at this quay.";
                int i=Landing*2;
                return Tenants[i]+" — "+Lease[i]+"   /   "+Tenants[i+1]+" — "+Lease[i+1];
            }
            if(Rowing)return LaunchGuide;
            if(phase==1)return AtQuay?"Open the gate. The rescue stands whichever lease you sign.":
                trial?"Ferry one crew home for extra points or open the gate.":"Rescue one crew for help next crossing, or open the gate.";
            if(FittingLegs)return FerryOffer;
            if(Council)return ProjectGuide;
            if(Parcel!=0 && SafeSteps<2 && !Loaded)return ProjectGuide;
            if(passenger!=0 && fares!=3)return FareGuide;
            if(leg==0 && Parcel==0)return (Narrow && !LowPass?"Fold canvas. ":"")+"Level to 0° and step, or choose Council to fit legs and carry a visitor.";
            return (Narrow && !LowPass?"Fold the awnings. ":"")+
                (Counterweight?"Trim to 8° or less. ":"Level to 0°. ")+"Set the telegraph to a safe span and step.";
        }
        string[] TownActions()
        {
            if(done)return trial?new[]{"Replay","","","",""}:new[]{"Next reef","Legs","Stalls","Trim",""};
            if(phase==2)return new[]{Tenants[Landing*2],Tenants[Landing*2+1],HasPassengerOffer?Trades[Type]:"","",""};
            if(phase==1)return LaunchControls();
            if(FittingLegs)return Fittings();
            if(Council)return new[]{"Nursery","Mail run",leg==0 && passenger==0?"Leg crew":"",choice>1?"Confirm":"","Leave"};
            string task=Parcel==0?(trial && leg+1>=Span?"":"Council"):SafeSteps==2?"":Loaded?"Unpack":Parcel==1?"Water":"Signal";
            return new[]{"Ballast","Canvas","Set span","Step",task};
        }
        bool AttendStall(int key)
        {
            if(Council)
            {
                if(FittingLegs)return FitLegs(key);
                if(key==2){choice=4;return true;}
                if(key==4){choice=0;Report="The project is still undecided.";return true;}
                if(key<2){choice=2+key;Report=ProjectGuide+(Workshop==0?" Captain confirms.":" Replaces "+WorkshopName+" on delivery.");return true;}
                journal|=(choice-1)<<9;
                choice=0;Report=ProjectDetail;return true;
            }
            if(Parcel==0){choice=1;return true;}
            if(Loaded){journal&=~LoadedMask;Report="Unpacked. Earlier deliveries are safe.";return true;}
            if(Parcel==1 && (Math.Abs(List)>(shoreHelp==2?1:0) || second==0) || Parcel==2 && third!=RelayLane)return Retry(ProjectGuide);
            journal|=LoadedMask;
            Report=ProjectDetail;
            return true;
        }
        bool Refit(int key)
        {
            int digit=key==1?1:key==2?3:9;
            int old=model/digit%3;
            model+=(Cycle(old)-old)*digit;
            Report=TownDetails;
            return true;
        }
        bool TownAction(int key)
        {
            if(phase==1)return LaunchAction(key);
            if(phase==2)
            {
                int dock=Landing*2;
                shoreHelp=AtQuay && !trial?Rescued+1:0;
                RecallBoat();
                string message=LetBerth(dock,key);
                if(SafeSteps==2)
                {
                    if(OnCourse && Request==2)MeetRequest();
                    int job=Parcel;
                    journal=(journal&~(ParcelMask|WorkMask|WorkshopMask))|(job<<14)|(1<<(16+dock+job-1));
                    message+=" "+WorkshopName+" fitted. "+Deliveries+" / 6 deliveries.";
                }
                else if(Parcel!=0)message+=" "+ParcelName+" stays aboard.";
                return Complete(message);
            }
            if(Council || key==4)return AttendStall(key);
            if(key==0)first=Cycle(first);
            else if(key==1)
            {
                second^=1;
                if(Parcel==1 && Loaded){journal&=~LoadedMask;Report="The trays dried. Fold the canopy and water again.";}
            }
            else if(key==2)third=Cycle(third);
            else
            {
                if(Narrow && !LowPass && second==0)return Retry("The stalls need clearance. Fold the awnings.");
                if(!Steady)return Retry("Shift ballast before taking the load.");
                if(!SafeSpan(third))return Retry("The shelf fractured. Try the marked span.");
                Ride();
                int bonus=(Rents(1) && second==0?4:0)+(Rents(3) && Ravine?5:0)+(Rents(5) && List==0?4:0);
                score+=bonus;
                bool carried=Loaded;
                if(carried)journal=(journal&~(LoadedMask|WorkMask))|((SafeSteps+1)<<11);
                if(leg+1==Span){phase=1;Report="Reef reached. Open the gate.";}
                else return Complete(carried?ProjectDetail:bonus>0?"Residents earned "+bonus+" extra points.":"Footing holds.");
            }
            return true;
        }
    }
}
