namespace BelowTheSurface.Multiplayer
{
    internal sealed partial class PackRun
    {
        // Each quay houses one regular tenant or one visiting trade. A
        // workshop leaves the town when the captain relets its berth.
        public int passenger,fares,artisans;
        static readonly string[] Trades={"Surveyors","Sailmakers","Potters"};
        static readonly string[] Shops={"Pier opens the far span in open water.","Ice awning shelters open stalls under ice.","Kiln ballast levels an 8° list on a reef."};
        internal int ArtisanAt(int quay)=>artisans>>(quay*2)&3;
        bool Trade(int job)=>ArtisanAt(0)==job || ArtisanAt(1)==job || ArtisanAt(2)==job;
        bool NoDoubleLease(int quay)=>ArtisanAt(quay)==0 || (charters&(3<<(quay*2)))==0;
        bool TownPassengerSane=>game!=0?passenger==0 && fares==0 && artisans==0:
            artisans is >=0 and <64 && NoDoubleLease(0) && NoDoubleLease(1) && NoDoubleLease(2) &&
            (passenger==0?fares==0:passenger==Type+1 && !done && fares is >=0 and <=3 &&
                Inventory.HarborLog.Bits(fares)<=leg+(phase>0?1:0)) &&
            (choice<4 || passenger==0 && leg==0);
        internal bool FittingLegs=>game==0 && choice>=4;
        internal bool HasPassengerOffer=>passenger!=0 && fares==3;
        bool IceAwning=>Narrow && (Trade(2) || passenger==2);
        bool Counterweight=>Type==2 || RainTank || shoreHelp==6 || !Narrow && !Ravine && Trade(3);
        bool FarSpan=>MailLine || shoreHelp==4 || !Narrow && Trade(1);
        int NearSpan=>(Channel+1)%3;
        string TestFoot(int type)=>type switch
        {
            0=>"On a reef or trench, fold canvas and take the second span at 0°.",
            1=>"On ice, keep canvas open and step at 0°.",
            _=>"Step with an 8° list on the marked span."
        };
        string FareGuide
        {
            get
            {
                if(fares==3)return Trades[Type]+" will bid for a berth. Keep walking.";
                bool showcase=(fares&1)==0 && (Type==0?!Narrow:Type==1?Narrow:true);
                if(showcase)return Type switch
                {
                    0=>"Fold canvas. Level to 0° and step on "+Water[NearSpan]+" for the surveyors.",
                    1=>"Open canvas under ice. Level to 0° and step on "+Water[Channel]+" for the sailmakers.",
                    _=>"Furl canvas. Step at 8° or -8° on "+Water[Channel]+" for the potters."
                };
                if((fares&2)==0)return "Level test   ·   Fold canvas. Step at 0° on "+Water[Channel]+".";
                return Type==0?"Wait for open water. This step is free.":"Wait for ice. This step is free.";
            }
        }
        string FerryOffer=>choice==4?"Choose a frame for all six legs. One test ride and one level ride earn a third lease.":
            TestFoot(choice-5)+" Also give a separate level ride.";
        string[] Fittings()=>new[]{"Stilt","Low","Broad",choice>4?"Fit & invite":"","Back"};
        bool FitLegs(int key)
        {
            if(key==4){choice=1;return true;}
            if(key<3){choice=5+key;Report=Shops[key];return true;}
            passenger=choice-4;
            model=model/3*3+passenger-1;
            choice=0;
            Report=Trades[Type]+" aboard. Use separate steps for both tests.";
            return true;
        }
        void Ride()
        {
            if(passenger==0 || HasPassengerOffer)return;
            bool test=Type switch
            {
                0=>!Narrow && second!=0 && List==0 && third==NearSpan,
                1=>Narrow && second==0 && List==0 && third==Channel,
                _=>System.Math.Abs(List)==1 && third==Channel
            };
            if(test)fares|=1;
            else if(second!=0 && List==0 && third==Channel)fares|=2;
        }
        string LetBerth(int dock,int key)
        {
            charters&=~(3<<dock);artisans&=~(3<<dock);
            passenger=fares=0;
            if(key==2)
            {
                artisans|=(Type+1)<<dock;
                // The quay's new workshop rearranges the visible market.
                model+=(Type-Layout)*3;
                return Trades[Type]+" aboard. "+Shops[Type];
            }
            int id=dock+key;
            charters|=1<<id;visited|=1<<id;
            return Tenants[id]+" aboard. "+Lease[id]+".";
        }

        // The launch is separate from the six feet and the lease. A shore
        // crew can lend a hand on the next crossing even when their rival
        // takes the stall. No resident is evicted by the rescue itself.
        public int boatParty,boatReach,boatLane,boatBeat,boatStrokes,shoreHelp;
        static readonly string[] ShoreGifts={"Calm canvas","Nursery water","Second span","Far span","Ice shelter","Trim to 8°"};
        static readonly string[] ShoreHazards={"Drifting nets","Ice pans","Bell cables"};
        internal bool Rowing=>game==0 && boatParty>0 && boatReach<6;
        internal bool AtQuay=>game==0 && boatReach==6;
        internal int FerryRow=>boatReach<3?boatReach:6-boatReach;
        internal int FerryDock=>boatParty==1?0:2;
        internal int FerryNext=>boatReach<3?FerryRow+1:FerryRow-1;
        internal int FerryBlock=>(Roll(10+FerryRow)+boatBeat*(Landing==1?2:1)+
            (boatReach>=3?boatParty:0)+Landing)%3;
        // Ice carries the loaded boat one lane towards the centre.
        internal int FerryPush=>Landing==1 && boatReach is 3 or 4?1-boatLane:0;
        internal int FerryLand=>boatLane+FerryPush;
        internal int FerryGoal=>boatReach switch{2=>FerryDock,5=>1,_=>-1};
        internal bool CanRow=>Rowing && FerryLand!=FerryBlock && (FerryGoal<0 || FerryLand==FerryGoal);
        int Rescued=>Landing*2+boatParty-1;
        bool LaunchSane=>game!=0?boatParty==0 && boatReach==0 && boatLane==0 && boatBeat==0 && boatStrokes==0 && shoreHelp==0:
            (uint)shoreHelp<=6 && (shoreHelp==0 || !trial && (done || round>0)) &&
            (boatParty==0?boatReach==0 && boatLane==0 && boatBeat==0 && boatStrokes==0:
                !done && leg+1==Span && boatParty is 1 or 2 && (uint)boatReach<=6 && (uint)boatLane<3 &&
                (uint)boatBeat<3 && boatStrokes>=boatReach && boatStrokes<=13 &&
                (boatStrokes==13 || boatStrokes%3==boatBeat) &&
                (phase==1 || phase==2 && AtQuay) && (!AtQuay || boatLane==1));
        string LaunchStatus=>Towns[Landing]+"   ·   "+(boatReach<3?"Out":"Back")+"   "+(boatReach%3+1)+
            " / 3   ·   "+Water[boatLane]+"   ·   "+(boatStrokes==1?"1 stroke":boatStrokes<=12?boatStrokes+" strokes":"Safe passage");
        string LaunchGuide=>ShoreHazards[Landing]+" block "+Water[FerryBlock]+". "+
            (FerryGoal<0?"Pick either open lane. ":(boatReach==2?"Collect at ":"Return to ")+Water[FerryGoal]+". ")+
            (FerryPush!=0?"Ice pulls you to Centre. ":"")+(CanRow?"Row now.":"Shift or wait.");
        string LaunchDetail=>Tenants[Rescued]+"   ·   "+ShoreGifts[Rescued]+
            (boatReach>=3?"   ·   Aboard":"   ·   Waiting at "+Water[FerryDock]);
        string[] LaunchControls()=>Rowing?new[]{"Port","Wait","Starboard","Row","Recall"}:
            new[]{AtQuay?"":Tenants[Landing*2],AtQuay?"":Tenants[Landing*2+1],"","","Open gate"};
        void RecallBoat(){boatParty=boatReach=boatLane=boatBeat=boatStrokes=0;}
        bool LaunchAction(int key)
        {
            if(!Rowing)
            {
                if(key==4){phase=2;Report="One vacant lease. Choose who can build here.";return true;}
                boatParty=key+1;boatLane=1;
                Report="Six rows out and back. Every move turns the tide. Return within 12 strokes for a bonus.";
                return true;
            }
            if(key==4){RecallBoat();Report="Launch recalled. No change to the leases.";return true;}
            if(key==3 && !CanRow)return Retry(FerryLand==FerryBlock?
                "The lane is blocked. Wait for the tide or shift across.":"Line up with "+Water[FerryGoal]+" first.");
            if(key==3)
            {
                boatLane=FerryLand;
                boatReach++;
            }
            else if(key!=1)
            {
                int across=boatLane+key-1;
                if((uint)across>2)return Retry("At the edge of the channel. Shift inboard or wait.");
                boatLane=across;
            }
            boatStrokes=System.Math.Min(13,boatStrokes+1);
            boatBeat=Cycle(boatBeat);
            if(AtQuay)
            {
                int bonus=boatStrokes<=12?20:12;
                score+=bonus;
                Report=Tenants[Rescued]+" rescued. +"+bonus+(trial?" points.":"   ·   "+ShoreGifts[Rescued]+" next crossing.");
            }
            else if(boatReach==3 && key==3)Report=Tenants[Rescued]+" aboard. Bring them back to the centre gate.";
            else Report=LaunchDetail;
            return true;
        }
    }
}
