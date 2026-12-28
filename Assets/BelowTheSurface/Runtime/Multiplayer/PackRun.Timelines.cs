namespace BelowTheSurface.Multiplayer
{
    internal sealed partial class PackRun
    {
        // Three independent histories. Newest first, five bits per reading:
        // 1..9 original, 10..18 west, 19..27 east. Losing the oldest of six
        // links never removes its resident or story from the wider archive.
        public int tideA,tideB,tideC,currentTide;
        public int browseTide,earlier,forkTo;
        // Three district bits accompany each chapter. A fork keeps exactly
        // the ferrymen who were ashore when that page was written.
        public int quayA,quayB,quayC,lastFerry;
        internal int Ferrymen(int slot)=>slot==0?quayA:slot==1?quayB:quayC;
        int ActivePilots=>Ferrymen(currentTide)&7;
        void BindPilots(int slot,int value)
        {
            if(slot==0)quayA=value;
            else if(slot==1)quayB=value;
            else quayC=value;
        }
        bool PilotsFit(int slot)
        {
            int word=Ferrymen(slot);
            if(word<0)return false;
            for(int book=Thread(slot);book>0;book>>=5)word>>=3;
            return word==0;
        }
        string QuayNames(int mask)=>mask switch
        {
            1=>"Canal",2=>"Tower",3=>"Canal and tower",4=>"Market",
            5=>"Canal and market",6=>"Tower and market",7=>"All three quays",_=>"No quays"
        };
        // Keep the actual moves, not a claimed number of rescues. A positive
        // log is open on the flood night. Negative stages a route for review.
        // At most four sails and three boardings fit before the final bell.
        internal struct BoatLog { public int pier,aboard,safe,bells; }
        internal int FloodShelter(int pier)=>(pier+1+((CityPage+(plan>1?plan-1:0)+Layout+leg+pier)%2))%3;
        internal int CrossingCost(BoatLog ride,int pier)
        {
            if(pier==ride.pier)return 0;
            int current=(ride.pier+1+(leg+third+ride.bells+Style)%2)%3;
            return pier==current || (ActivePilots&(1<<ride.pier))!=0?1:2;
        }
        bool FerryStep(ref BoatLog ride,int key)
        {
            if(key==3)
            {
                if(ride.aboard!=0 || (ride.safe&(1<<ride.pier))!=0 || ride.bells==0)return false;
                ride.aboard=ride.pier+1;
                return true;
            }
            int cost=CrossingCost(ride,key);
            if(cost==0 || cost>ride.bells)return false;
            ride.pier=key;ride.bells-=cost;
            if(ride.aboard!=0 && FloodShelter(ride.aboard-1)==key)
            {
                ride.safe|=1<<(ride.aboard-1);
                ride.aboard=0;
            }
            return true;
        }
        bool ReadFerry(out BoatLog ride)
        {
            ride=new BoatLog{pier=first,bells=4};
            if(lastFerry==0)return true;
            if(lastFerry is <=-32768 or >=32768)return false;
            int moves=System.Math.Abs(lastFerry),top=0;
            for(int n=moves;n>1;n>>=2)
            {
                if(n<4)return false;
                top+=2;
            }
            for(int shift=top-2;shift>=0;shift-=2)
                if(!FerryStep(ref ride,(moves>>shift)&3))return false;
            return lastFerry>0 || ride.safe!=0;
        }
        internal BoatLog BoatNight{get{ReadFerry(out var ride);return ride;}}
        internal bool FerryOpen=>game==3 && lastFerry>0;
        bool LastFerrySane=>game!=3?quayA==0 && quayB==0 && quayC==0 && lastFerry==0:
            PilotsFit(0) && PilotsFit(1) && PilotsFit(2) &&
            (lastFerry==0 || !done && (phase==2 && !TidesOpen || (phase is 2 or 3) && lastFerry<0) && ReadFerry(out _));
        // Some floods cannot be fully evacuated until an earlier chapter
        // supplies pilots. Quote the reachable total, not an impossible target.
        int FloodCapacity(BoatLog start)
        {
            int best=Inventory.HarborLog.Bits(start.safe);
            if(start.bells<=0 || best==3)return best;
            for(int key=0;key<=3;key++)
            {
                var attempt=start;
                if(FerryStep(ref attempt,key))best=System.Math.Max(best,FloodCapacity(attempt));
                if(best==3)break;
            }
            return best;
        }
        internal int AvailableCrews=>FloodCapacity(new BoatLog{pier=first,bells=4});
        string FerryStatus()
        {
            var b=BoatNight;
            return District[b.pier]+"   ·   "+b.bells+(b.bells==1?" bell left":" bells left")+"   ·   "+
                Inventory.HarborLog.Bits(b.safe)+" / "+AvailableCrews+" possible rescues";
        }
        string FerryGuide()
        {
            var b=BoatNight;
            if(b.safe==7)return "All three crews are ashore. Return to the proposal and keep this future.";
            if(Inventory.HarborLog.Bits(b.safe)==AvailableCrews)return "Every possible crossing made. Review or try a different crew.";
            if(b.bells==0)return "The flood has come. Review the crossings or start this ferry again.";
            if(b.aboard!=0)return Heirs[(b.aboard-1)*3+third]+" aboard. Sail to "+District[FloodShelter(b.aboard-1)]+" to land the crew.";
            if((b.safe&(1<<b.pier))!=0)return "Sail to another crew. The lit rings mark those still waiting.";
            return Heirs[b.pier*3+third]+" needs a ride to "+District[FloodShelter(b.pier)]+". Board here or sail empty.";
        }
        string[] FerryKeys()
        {
            var b=BoatNight;
            string Sail(int i)
            {
                int cost=CrossingCost(b,i);
                return cost>0 && cost<=b.bells?(i==1?"Tower":District[i])+" ("+cost+")":"";
            }
            return new[]{Sail(0),Sail(1),Sail(2),b.aboard==0 && b.bells>0 && (b.safe&(1<<b.pier))==0?"Board":"Restart","Proposal"};
        }
        bool FerryAction(int key)
        {
            var ride=BoatNight;
            if(key==4)
            {
                lastFerry=ride.safe==0?0:-lastFerry;
                Report=ride.safe==0?"No ferry route proposed.":QuayNames(ride.safe)+" will lend pilots in the next chapter.";
            }
            else if(FerryStep(ref ride,key))lastFerry=lastFerry*4+key;
            else if(key==3)lastFerry=1;
            else return false;
            return true;
        }
        static readonly string[] Harbors={"Copper","Salt","Glass"};
        internal bool TidesOpen=>game==3 && browseTide!=0;
        internal int Thread(int slot)=>slot==0?tideA:slot==1?tideB:tideC;
        int LiveTide=>Thread(currentTide);
        internal int OnShelf=>Thread(browseTide-1)>>(5*earlier);
        internal int ChapterRead=>(OnShelf&31)-1;
        void BindTide(int slot,int value)
        {
            if(slot==0)tideA=value;
            else if(slot==1)tideB=value;
            else tideC=value;
        }
        bool ValidThread(int word)
        {
            if(word<0 || word>>(5*Span)!=0)return false;
            for(;word>0;word>>=5)
            {
                int entry=(word&31)-1;
                if(entry<0 || entry>26 || !HasAccount(entry%9,entry/9))return false;
            }
            return true;
        }
        bool TimelineSane=>!LastFerrySane?false:game!=3?tideA==0 && tideB==0 && tideC==0 && currentTide==0 &&
            browseTide==0 && earlier==0 && forkTo==0:
            currentTide is >=0 and <3 && ValidThread(tideA) && ValidThread(tideB) && ValidThread(tideC) &&
            (tideA==0?currentTide==0 && tideB==0 && tideC==0:LiveTide!=0) &&
            (!TidesOpen?earlier==0 && forkTo==0:(phase==2 || done && !trial && !Charting) && browseTide is >=1 and <=3 &&
                earlier>=0 && earlier<Span && OnShelf!=0 && forkTo is >=0 and <=3 && forkTo!=browseTide);

        // A resident passes the keepsake to a different district. West and
        // east accounts choose different recipients and different lanes.
        static int NextLetter(int reading)
        {
            int page=reading%9,side=reading/9;
            int gate=(page/3+1+(side==2?1:0))%3;
            int token=(page%3+1+(side==1?1:0))%3;
            return gate*3+token+9*(1+(page+side)%2);
        }
        internal int Letter=>LiveTide==0?-1:NextLetter((LiveTide&31)-1);
        string LetterGuide
        {
            get
            {
                int address=Letter;
                return Heirs[((LiveTide&31)-1)%9]+" asks   ·   "+District[address%9/3]+", "+Tokens[address%3]+
                    (address<18?", west lane":", east lane")+". Keep that story to restore a bridge.";
            }
        }
        internal int Bridge(int street)
        {
            for(int word=LiveTide;word>31;word>>=5)
            {
                int newer=(word&31)-1,older=(word>>5&31)-1;
                if(newer%9/3==street && newer==NextLetter(older))return newer/9;
            }
            return 0;
        }
        int BridgeCount=>(Bridge(0)>0?1:0)+(Bridge(1)>0?1:0)+(Bridge(2)>0?1:0);
        string ThreadTitle=>Harbors[browseTide-1]+"   ·   "+(earlier==0?"Latest":earlier+" back")+"   ·   "+
            Heirs[ChapterRead%9]+"   ·   "+(ChapterRead<9?"Original":ChapterRead<18?"West":"East");
        string ThreadGuide=>forkTo!=0?(Thread(forkTo-1)!=0?
            "Replace "+Harbors[forkTo-1]+"? Its old route will be lost. The archive stays intact.":
            "Start "+Harbors[forkTo-1]+" here. Later events stay on "+Harbors[browseTide-1]+"."):
            (Ferrymen(browseTide-1)>>(earlier*3)&7)!=0?
            "Ferry pilots   ·   "+QuayNames(Ferrymen(browseTide-1)>>(earlier*3)&7)+"   ·   "+(earlier==0?"Rejoin or fork here.":"Fork here to keep them."):
            District[ChapterRead%9/3]+"   ·   "+Tokens[ChapterRead%3]+"   ·   "+
            (earlier==0?"Rejoin this history or fork it.":"Fork here to change what happens next.");
        string[] ThreadControls()=>forkTo!=0?
            new[]{"Change target","","",Thread(forkTo-1)==0?"Start fork":"Replace","Cancel"}:
            new[]{tideB!=0 || tideC!=0?"Timeline":"",Thread(browseTide-1)>31?"Earlier":"",earlier==0?"Rejoin":"","Fork",done?"Back":"Proposal"};
        void CloseThreads(){browseTide=earlier=forkTo=0;}
        bool Browse(int key)
        {
            if(forkTo!=0)
            {
                if(key==4){forkTo=0;return true;}
                if(key==0)
                {
                    do{forkTo=1+forkTo%3;}while(forkTo==browseTide);
                    return true;
                }
                BindTide(forkTo-1,OnShelf);
                BindPilots(forkTo-1,Ferrymen(browseTide-1)>>(earlier*3));
                currentTide=forkTo-1;
            }
            else if(key==0)
            {
                do{browseTide=1+browseTide%3;}while(Thread(browseTide-1)==0);
                earlier=0;
                return true;
            }
            else if(key==1){earlier=OnShelf>31?earlier+1:0;return true;}
            else if(key==3){forkTo=1+browseTide%3;return true;}
            else if(key==4){CloseThreads();return true;}
            else currentTide=browseTide-1;
            int page=(LiveTide&31)-1;
            CloseThreads();
            lastFerry=0;
            // Return to the dry street with the chosen gate and keepsake.
            // This is a proposal, not another stop or an archive grant.
            first=page%9/3;third=page%3;second=1;phase=plan=choice=0;
            if(done){latest=1+page%9;frames=page/9;}
            Report=Harbors[currentTide]+"   ·   "+BridgeCount+" bridges. "+LetterGuide;
            return true;
        }
        void AppendTide(int reading)
        {
            int saved=lastFerry==0?0:BoatNight.safe;
            lastFerry=0;
            int cap=(1<<(3*Span))-1;
            BindPilots(currentTide,((Ferrymen(currentTide)<<3)|saved)&cap);
            if(trial && leg+1==Span)quayA=quayB=quayC=0;
            int retained=(1<<(5*(Span-1)))-1;
            BindTide(currentTide,((LiveTide&retained)<<5)|(reading+1));
        }
    }
}
