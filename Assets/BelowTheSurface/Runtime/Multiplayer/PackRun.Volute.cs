using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;

namespace BelowTheSurface.Multiplayer
{
    internal sealed partial class PackRun
    {
        // Two bits per gallery. A blank slot has no tank. Display records
        // contain only species and appearance. No fish ID or market data.
        public int parkA,parkB,parkC,parkSlot,printA,printB,printC;
        // Two conservation records per wing, one for a refuge and one for
        // a release. The working route shares the existing rehearsal dial.
        public int parkCare;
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
        int InstalledRoute=>(journal>>(15+2*parkSlot))&3;
        internal int SwimRoute=>phase==4?plan/9:CareReady?Sheltering?0:2:InstalledRoute;
        internal int PreferredBed=>(VisitorRequest-1+parkSlot+leg/3)%3;
        internal int PreferredSeats=>(Signal+round+parkSlot)%3;
        internal int PreferredRoute=>(VisitorRequest+Layout+leg+parkSlot+round)%3;
        internal int Interest
        {
            get
            {
                // A live care story draws both visitors, but only a fitted
                // plan may earn the recommendation or a career design stamp.
                int path=phase==4?SwimRoute:InstalledRoute;
                int fit=(ReefProfile(first)==PreferredBed?1:0)+(Arrangement==PreferredSeats?1:0)+(path==PreferredRoute?1:0);
                return CareReady?System.Math.Max(2,fit):fit;
            }
        }
        string DesignBrief=>Society[Signal]+" prefer "+Beds[PreferredBed]+", "+SeatingNames[PreferredSeats]+" and "+Routes[PreferredRoute]+".   "+Interest+" / 3";
        string Reaction=>Interest switch
        {
            0=>"Both visitors turn away.",
            1=>"One visitor follows the school.",
            2=>"Both stop to look.",
            _=>"The group recommends this wing."
        };
        static bool PrintOk(int value)=>value==0 || (value>>16)>0 && (value>>16)<=PelagicCatalog.Families.Length*PelagicCatalog.Variants;
        internal bool ParkSane=>game!=6?parkCare==0 && parkA==0 && parkB==0 && parkC==0 && parkSlot==0 && printA==0 && printB==0 && printC==0 && !parkCrew:
            parkA is >=0 and <=63 && parkB is >=0 and <=63 && parkC is >=0 and <=63 && parkSlot is >=0 and <=2 &&
            phase is >=0 and <=4 && choice<=7 && CareValid &&
            ParkPairs(visited>>9,9) && ParkPairs((journal>>9)&4095,6) && (journal>>21&~(visited&511))==0 &&
            PrintOk(printA) && PrintOk(printB) && PrintOk(printC);
        internal int Park=>parkSlot switch{0=>parkA,1=>parkB,_=>parkC};
        internal int Gallery(int wing)=>(Park>>(2*wing))&3;
        internal int Print(int wing)=>wing==0?printA:wing==1?printB:printC;
        internal int VisitorRequest=>1+(Signal+Layout+leg)%3;
        internal int Flow=>(first+Gallery(first)+Style+(phase==4?SwimRoute:InstalledRoute))%3;
        internal bool CheckedRoom=>(choice&(1<<first))!=0;
        bool OnDisplay=>first==Signal && Gallery(first)==VisitorRequest;
        internal bool CanTour=>OnDisplay && CheckedRoom && second==Channel && phase==2 && (plan==0 || CareReady);
        internal bool CareReady=>phase is 1 or 2 && plan is 4 or 5 or 8 or 9;
        bool Sheltering=>plan is 4 or 8;
        internal int CareRecords=>HarborLog.Bits(parkCare);
        internal int WingCare=>(parkCare>>(2*ParkWing))&3;
        internal int CareFloor=>(ReefProfile(first)+parkSlot+first+(plan==2?1+InstalledRoute%2:0))%3;
        internal int CareHeight=>1+(Arrangement+Gallery(first)+plan)%2;
        internal int RefugeFlow=>(Flow+ReefProfile(first)+parkSlot)%3;
        internal int ReleaseFlow=>(RefugeFlow+1+Arrangement%2)%3;
        static readonly string[] Nursery={"Fry under coral","Pups among fronds","Eggs on the hull"};
        static readonly string[] Passage={"Reef channel","Kelp fringe","Porthole"};
        string CareStory=>(Sheltering,Gallery(first)) switch
        {
            (true,1)=>"Fry circle the coral out of the surge.",
            (true,2)=>"The pups settle behind the kelp.",
            (true,_)=>"A still pocket protects the eggs on the hull.",
            (false,1)=>"The young fish slip into a reef channel.",
            (false,2)=>"The pups follow the kelp fringe out to sea.",
            _=>"Hatchlings leave through the open porthole."
        };
        string CareHistory=>WingCare switch{1=>"   ·   Refuge",2=>"   ·   Release",3=>"   ·   Both filed",_=>""};

        // After surveying a nursery the guides can bring its young through
        // a second installed wing. During the walk first follows the group.
        // On the return tour third remembers the second stop until filing.
        int Neighbor(int side)=>(Signal+1+side)%3;
        bool SecondWing=>Gallery(Neighbor(0))!=0 || Gallery(Neighbor(1))!=0;
        internal bool InAnnex=>phase is 1 or 2 && plan==7;
        internal bool LinkedTour=>phase is 1 or 2 && plan is 8 or 9;
        internal int AnnexFloor=>(Gallery(first)+ReefProfile(first)+InstalledRoute+parkSlot)%3;
        internal int AnnexView=>1+(Arrangement+first+VisitorRequest)%2;
        // Tall rock breaks one band of current. A matching habitat also
        // provides cover. Open channels lead the school back out to sea.
        internal bool HasCover=>Gallery(first)==VisitorRequest || Flow<ReefProfile(first);
        string AnnexGuide=>phase!=AnnexView || second!=AnnexFloor?
            "Wing "+(first+1)+"   ·   Lift "+(AnnexFloor+1)+(AnnexView==2?" at child height.":" at guide height.")+" Watch the school.":
            HasCover?"The young settle behind the rock. Choose shelter in the lee.":
                "They swim past the rock in open water. Guide them to the outlet.";
        bool TransferWing(int key)
        {
            if(key==4)
            {
                first=Signal;phase=3;plan=3;third=Flow;
                return true;
            }
            if(phase==3)
            {
                first=Neighbor(key);phase=1;plan=7;
                return true;
            }
            if(key==0)second=Cycle(second);
            else if(key==1)phase=3-phase;
            else
            {
                if(phase!=AnnexView || second!=AnnexFloor)return Retry("Find the school before directing it.");
                if((key==2)!=HasCover)return Retry("Watch the fish before opening the gate.");
                third=first;first=Signal;plan=key==2?8:9;
                Report="Lead the visitors back to the nursery to finish the paired tour.";
            }
            return true;
        }
        bool CareValid
        {
            get
            {
                if(parkCare is <0 or >=262144)return false;
                for(int i=0;i<9;i++)
                    if(((parkCare>>(2*i))&3)!=0 && (visited&1<<i)==0)return false;
                if(phase==4)return Gallery(first)!=0;
                if(plan==0)return true;
                if(plan is >=6 and <=9)
                {
                    if(done || Gallery(Signal)!=VisitorRequest || (choice&(1<<Signal))==0)return false;
                    if(plan==6)return phase==3 && first==Signal && SecondWing;
                    if(InAnnex)return first!=Signal && Gallery(first)!=0;
                    if(!LinkedTour || first!=Signal || third==Signal || Gallery(third)==0)return false;
                    int flow=(third+Gallery(third)+Style+InstalledRoute)%3;
                    return Sheltering==(Gallery(third)==VisitorRequest || flow<ReefProfile(third));
                }
                if(done || !OnDisplay || !CheckedRoom)return false;
                return phase==3?plan==3:phase is 1 or 2 && plan is 1 or 2 or 4 or 5;
            }
        }
        internal bool ParkPermit(int n,bool owner)
        {
            if(game!=6 || owner)return true;
            if(phase==4 || phase==3 && plan==0 && n==2)return parkCrew;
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
            phase==3 && plan==6?"Wing "+(Signal+1)+"   ·   Nursery transfer":
            InAnnex || LinkedTour?"Wing "+(first+1)+"   ·   "+RoomNames[Gallery(first)]+"   ·   Lift "+(second+1)+(phase==2?"   ·   Child":"   ·   Guide"):
            phase==3 && plan==3?"Intake   ·   "+Flows[third]+"   ·   "+CareRecords+"/18 filed":
            phase!=0 && plan!=0?(CareReady?plan==4?"Refuge":"Release":"Survey "+plan+"/2")+"   ·   Floor "+(second+1)+(phase==2?"   ·   Child":"   ·   Guide"):
            Shores[parkSlot]+" · Wing "+(first+1)+" · "+RoomNames[Gallery(first)]+" · "+
            (phase==0?(parkCrew?"Co-design":"Owner builds")+CareHistory:phase==3?Flows[third]:"Floor "+(second+1)+(phase==2?"   ·   Child view":"   ·   Guide"));
        internal string GalleryGuide()
        {
            if(phase==4)return DesignBrief;
            if(InAnnex)return AnnexGuide;
            if(LinkedTour)return (Sheltering?"Refuge":"Release")+" via Wing "+(third+1)+". Tour Wing "+(Signal+1)+" from child height on floor "+(Channel+1)+".";
            if(phase==3 && plan==6)return "Choose a second habitat. Follow its school and return to file both wings.";
            if(phase==3 && plan==3)return "Refuge needs "+Flows[RefugeFlow]+". Release needs "+Flows[ReleaseFlow]+"."+
                (SecondWing?" Or guide a linked tour.":" Fit a second wing for linked tours.");
            if(phase==3)return "Set "+Flows[Flow]+(OnDisplay?". Inspect for a tour or start a care run.":". Inspect, redesign or return to select the requested wing.");
            if(CareReady)return (plan==4?"Show the shelter":"Follow the release")+" from child height on floor "+(Channel+1)+". Tour to file.";
            if(plan>0)return (plan==1?Nursery:Passage)[Gallery(first)-1]+"   ·   Floor "+(CareFloor+1)+
                (CareHeight==2?" at child height.":" at guide height.")+" Log the sighting.";
            if(first!=Signal || Gallery(first)!=VisitorRequest)
                return Society[Signal]+" want "+RoomNames[VisitorRequest]+" in Wing "+(Signal+1)+". Choose the wing and fit its habitat.";
            if(phase==0)return "Open and go backstage.   "+TourSeals+"/9 recommended   ·   "+CareRecords+"/18 care records.";
            if(!CheckedRoom)return "Go backstage to check the flow before the tour.";
            if(second!=Channel)return "Take the glass lift to floor "+(Channel+1)+".";
            return phase==1?"Check the view from a child's height.":Reaction+" Tour now or redesign backstage.";
        }
        string GalleryDetail=>CareReady?CareStory:phase==0?"Only invited guests can build.   "+TourSeals+" of 9 wings recommended.":
            phase==3?"Service this wing or rehearse a new layout. Your fish stay home.":
            phase==4?Reaction+" Bed changes one wing. Seats and fish paths affect this site.":
            Reaction+"   "+(Print(first)==0?"Study school":"Exhibit replica")+"   ·   "+Interest+" / 3";
        string[] GalleryControls()=>phase switch
        {
            0=>new[]{"Wing","Habitat","Switch site","Open",parkCrew?"Lock build":"Invite crew"},
            3 when plan==3=>new[]{"Flow","Refuge","Release",SecondWing?"Link wings":"","Cancel"},
            3 when plan==6=>new[]{Gallery(Neighbor(0))>0?"Wing "+(Neighbor(0)+1):"",
                Gallery(Neighbor(1))>0?"Wing "+(Neighbor(1)+1):"","","","Cancel"},
            3=>new[]{"Flow","Inspect","Design","Return",OnDisplay?"Care run":""},
            4=>new[]{"Reef bed","Seats","Fish path","Fit","Discard"},
            _ when InAnnex=>new[]{"Lift",phase==2?"Guide view":"Child view","Shelter","Outlet","Back"},
            _ when plan is 1 or 2=>new[]{"Lift",phase==2?"Guide view":"Child view","Log","","Cancel"},
            _ when CareReady=>new[]{"Lift",phase==2?"Guide view":"Child view","Restart","Tour","Build"},
            _=>new[]{"Lift",phase==2?"Guide view":"Child view","Backstage","Tour","Build"}
        };
        bool GalleryAction(int n)
        {
            if(phase==3 && plan==6 || InAnnex)return TransferWing(n);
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
                if(plan==3)
                {
                    if(n==4){plan=0;third=Flow;return true;}
                    if(n==3){plan=6;return true;}
                    if(n==0){third=Cycle(third);return true;}
                    if(third!=(n==1?RefugeFlow:ReleaseFlow))return Retry("Hold the gate. The current is wrong for this intervention.");
                    phase=2;plan=n==1?4:5;third=Flow;Report=CareStory;
                    return true;
                }
                if(n==4)
                {
                    if(third!=Flow)return Retry("Set "+Flows[Flow]+" before opening the observation gallery.");
                    choice|=1<<first;phase=1;plan=1;
                    Report="Find the nursery and its exit through the glass lift.";
                    return true;
                }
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
            if(phase is 1 or 2 && plan is 1 or 2)
            {
                if(n==4){phase=3;plan=0;}
                else if(n==0)second=Cycle(second);
                else if(n==1)phase=phase==2?1:2;
                else if(phase!=CareHeight || second!=CareFloor)return Retry("The sightline is blocked. Check the floor and eye height.");
                else if(++plan==3){phase=3;Report="Both sightings logged. Set a refuge current or open a release channel.";}
                else Report="Nursery mapped. Trace the route to open water.";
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
            else if(n==2){phase=3;plan=0;}
            else if(n==4){phase=0;plan=0;}
            else
            {
                if(!CanTour)return Retry(GalleryGuide());
                visited|=1<<ParkWing;
                if(Interest==3)journal|=1<<(21+ParkWing);
                parkCrew=false;
                if(CareReady)
                {
                    string result=CareStory;
                    int treatment=Sheltering?0:1;
                    if(LinkedTour)
                    {
                        int link=3*parkSlot+third;
                        int record=1<<(2*link+treatment);
                        if((parkCare&record)==0)score+=2;
                        visited|=1<<link;
                        parkCare|=record;
                        result="Wings "+(first+1)+" and "+(third+1)+"   ·   "+result;
                    }
                    parkCare|=1<<(2*ParkWing+treatment);
                    plan=0;
                    return Complete(result+"   "+CareRecords+"/18 filed   ·   "+TourSeals+" recommended.");
                }
                return Complete(Reaction+"   "+HarborLog.Bits(visited&511)+" / 9 visited   ·   "+TourSeals+" recommended.");
            }
            return true;
        }
    }
}
