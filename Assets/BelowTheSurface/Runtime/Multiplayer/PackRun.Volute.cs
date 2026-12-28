using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;

namespace BelowTheSurface.Multiplayer
{
    internal sealed partial class PackRun
    {
        // Two bits per gallery. A blank slot has no tank. Display records
        // contain only species and appearance. No fish ID or market data.
        public int parkA,parkB,parkC,parkSlot,printA,printB,printC;
        public bool parkCrew;
        static readonly string[] Shores={"Crescent","Long quay","Stepped cove"};
        static readonly string[] RoomNames={"Empty","Coral","Kelp","Wreck"};
        static readonly string[] Flows={"Calm","Ripple","Current"};
        static readonly string[] Beds={"Low reef","Twin banks","Tall reef"};
        static readonly string[] SeatingNames={"Pairs","Arc","Aisle"};
        static readonly string[] Routes={"Orbit","School","Weave"};
        // Existing trial reset and campaign rollover already own these two
        // park records. Low nine bits retain their original meaning. Above
        // those, visited stores one two-bit reef profile per wing. Journal
        // stores seat layout and swim route per site, then nine tour seals.
        static bool ParkPairs(int word,int count)
        {
            for(int i=0;i<count;i++,word>>=2)if((word&3)==3)return false;
            return word==0;
        }
        static int Replace(int field,int shift,int value)=>(field&~(3<<shift))|(value<<shift);
        internal int ParkWing=>3*parkSlot+first;
        internal int TourSeals=>HarborLog.Bits(journal>>21);
        internal bool Recommended(int wing)=>(journal&(1<<(21+3*parkSlot+wing)))!=0;
        internal int ReefProfile(int wing)=>phase==4 && first==wing?plan%3:(visited>>(9+2*(3*parkSlot+wing)))&3;
        internal int Arrangement=>phase==4?plan/3%3:(journal>>(9+2*parkSlot))&3;
        internal int SwimRoute=>phase==4?plan/9:(journal>>(15+2*parkSlot))&3;
        internal int PreferredBed=>(VisitorRequest-1+parkSlot+leg/3)%3;
        internal int PreferredSeats=>(Signal+round+parkSlot)%3;
        internal int PreferredRoute=>(VisitorRequest+Layout+leg+parkSlot+round)%3;
        internal int Interest=>(ReefProfile(first)==PreferredBed?1:0)+(Arrangement==PreferredSeats?1:0)+(SwimRoute==PreferredRoute?1:0);
        string DesignBrief=>Society[Signal]+" prefer "+Beds[PreferredBed]+", "+SeatingNames[PreferredSeats]+" and "+Routes[PreferredRoute]+".   "+Interest+" / 3";
        string Reaction=>Interest switch
        {
            0=>"Both visitors turn away.",
            1=>"One visitor follows the school.",
            2=>"Both stop to look.",
            _=>"The group recommends this wing."
        };
        static bool PrintOk(int value)=>value==0 || (value>>16)>0 && (value>>16)<=PelagicCatalog.Families.Length*PelagicCatalog.Variants;
        internal bool ParkSane=>game!=6?parkA==0 && parkB==0 && parkC==0 && parkSlot==0 && printA==0 && printB==0 && printC==0 && !parkCrew:
            parkA is >=0 and <=63 && parkB is >=0 and <=63 && parkC is >=0 and <=63 && parkSlot is >=0 and <=2 &&
            phase is >=0 and <=4 && choice<=7 && (phase==4?Gallery(first)!=0:plan==0) &&
            ParkPairs(visited>>9,9) && ParkPairs((journal>>9)&4095,6) && (journal>>21&~(visited&511))==0 &&
            PrintOk(printA) && PrintOk(printB) && PrintOk(printC);
        internal int Park=>parkSlot switch{0=>parkA,1=>parkB,_=>parkC};
        internal int Gallery(int wing)=>(Park>>(2*wing))&3;
        internal int Print(int wing)=>wing==0?printA:wing==1?printB:printC;
        internal int VisitorRequest=>1+(Signal+Layout+leg)%3;
        internal int Flow=>(first+Gallery(first)+Style+SwimRoute)%3;
        internal bool CheckedRoom=>(choice&(1<<first))!=0;
        internal bool CanTour=>first==Signal && Gallery(first)==VisitorRequest && CheckedRoom && second==Channel && phase==2;
        internal bool ParkPermit(int n,bool owner)
        {
            if(game!=6 || owner)return true;
            if(phase==4 || phase==3 && n==2)return parkCrew;
            if(phase!=0)return true;
            if(n==2 || n==4)return false;
            return n!=1 || parkCrew;
        }
        internal void OpenPark()
        {
            if(game!=6)return;
            parkCrew=false;
        }
        internal void Prints(HarborLog harbor,System.Func<string,ItemDefinition> lookup)
        {
            if(game!=6 || harbor?.tank==null || lookup==null)return;
            int slot=0;
            foreach(var item in harbor.tank)
            {
                if(item==null || string.IsNullOrEmpty(item.species))continue;
                var kind=lookup(item.species);
                if(!kind || kind.SpeciesNumber<=0)continue;
                int specimen=(kind.SpeciesNumber<<16)|item.fish.Appearance;
                if(!PrintOk(specimen))continue;
                if(slot==0)printA=specimen;
                else if(slot==1)printB=specimen;
                else {printC=specimen;break;}
                slot++;
            }
        }

        string GalleryStatus()=>phase==4?"Wing "+(first+1)+"   ·   "+Beds[ReefProfile(first)]+"   /   "+SeatingNames[Arrangement]+"   /   "+Routes[SwimRoute]:
            Shores[parkSlot]+"   ·   Wing "+(first+1)+"   ·   "+RoomNames[Gallery(first)]+"   ·   "+
            (phase==0?parkCrew?"Co-design":"Owner builds":phase==3?Flows[third]:"Floor "+(second+1)+(phase==2?"   ·   Child view":"   ·   Guide"));
        internal string GalleryGuide()
        {
            if(phase==4)return DesignBrief;
            if(phase==3)return "Set "+Flows[Flow]+" flow and inspect, or choose Design for a visitor rehearsal.";
            if(first!=Signal || Gallery(first)!=VisitorRequest)
                return Society[Signal]+" want "+RoomNames[VisitorRequest]+" in Wing "+(Signal+1)+". Choose the wing and fit its habitat.";
            if(phase==0)return "Open this wing and go backstage.   "+TourSeals+" / 9 recommendations.";
            if(!CheckedRoom)return "Go backstage to check the flow before the tour.";
            if(second!=Channel)return "Take the glass lift to floor "+(Channel+1)+".";
            return phase==1?"Check the view from a child's height.":Reaction+" Tour now or redesign backstage.";
        }
        string GalleryDetail=>phase==0?"Only invited guests can build.   "+TourSeals+" of 9 wings recommended.":
            phase==3?"Service this wing or rehearse a new layout. Your fish stay home.":
            phase==4?Reaction+" Bed changes one wing. Seats and fish paths affect this site.":
            Reaction+"   "+(Print(first)==0?"Study school":"Exhibit replica")+"   ·   "+Interest+" / 3";
        string[] GalleryControls()=>phase switch
        {
            0=>new[]{"Wing","Habitat","Switch site","Open",parkCrew?"Lock build":"Invite crew"},
            3=>new[]{"Flow","Inspect","Design","Return",""},
            4=>new[]{"Reef bed","Seats","Fish path","Fit","Discard"},
            _=>new[]{"Lift",phase==2?"Guide view":"Child view","Backstage","Tour","Build"}
        };
        bool GalleryAction(int n)
        {
            if(phase==0)
            {
                if(n==0)first=Cycle(first);
                else if(n==1)
                {
                    int bit=2*first;
                    int next=(Park&~(3<<bit))|(((Gallery(first)+1)%4)<<bit);
                    if(parkSlot==0)parkA=next;
                    else if(parkSlot==1)parkB=next;
                    else parkC=next;
                    choice&=~(1<<first);
                }
                else if(n==2){parkSlot=Cycle(parkSlot);choice=second=third=0;parkCrew=false;}
                else if(n==3)
                {
                    if(Gallery(first)==0)return Retry("Choose a habitat before opening this wing.");
                    if(assisted && parkSlot==Destination)second=Channel;
                    phase=1;
                }
                else parkCrew=!parkCrew;
                return true;
            }
            if(phase==3)
            {
                if(n==2)
                {
                    plan=ReefProfile(first)+3*Arrangement+9*SwimRoute;
                    phase=4;
                    return true;
                }
                if(n==0)third=Cycle(third);
                else if(n==1)
                {
                    if(third!=Flow)return Retry("The flow is too strong or too weak. Adjust it and check again.");
                    choice|=1<<first;
                    phase=1;Report="Return pipe clear. The water is ready for visitors.";
                }
                else phase=1;
                return true;
            }
            if(phase==4)
            {
                if(n<3)
                {
                    int weight=n==0?1:n==1?3:9;
                    int digit=plan/weight%3;
                    plan+=(Cycle(digit)-digit)*weight;
                    return true;
                }
                int preview=plan;
                plan=0;phase=3;
                if(n==4){Report="Rehearsal closed. The original design is intact.";return true;}
                if(SwimRoute!=preview/9)choice=0;
                else if(ReefProfile(first)!=preview%3)choice&=~(1<<first);
                visited=Replace(visited,9+2*ParkWing,preview%3);
                journal=Replace(journal,9+2*parkSlot,preview/3%3);
                journal=Replace(journal,15+2*parkSlot,preview/9);
                Report="Layout fitted. "+Reaction;
                return true;
            }
            if(n==0)second=Cycle(second);
            else if(n==1)phase=phase==2?1:2;
            else if(n==2)phase=3;
            else if(n==4)phase=0;
            else
            {
                if(!CanTour)return Retry(GalleryGuide());
                visited|=1<<ParkWing;
                if(Interest==3)journal|=1<<(21+ParkWing);
                parkCrew=false;
                return Complete(Reaction+"   "+HarborLog.Bits(visited&511)+" / 9 visited   ·   "+TourSeals+" recommended.");
            }
            return true;
        }
    }
}
