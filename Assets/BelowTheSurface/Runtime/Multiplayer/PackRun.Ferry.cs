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
        bool FerrySane=>game!=0?passenger==0 && fares==0 && artisans==0:
            artisans is >=0 and <64 && NoDoubleLease(0) && NoDoubleLease(1) && NoDoubleLease(2) &&
            (passenger==0?fares==0:passenger==Type+1 && !done && fares is >=0 and <=3 &&
                Inventory.HarborLog.Bits(fares)<=leg+(phase>0?1:0)) &&
            (choice<4 || passenger==0 && leg==0);
        internal bool FittingLegs=>game==0 && choice>=4;
        internal bool HasPassengerOffer=>passenger!=0 && fares==3;
        bool IceAwning=>Narrow && (Trade(2) || passenger==2);
        bool Counterweight=>Type==2 || RainTank || !Narrow && !Ravine && Trade(3);
        bool FarSpan=>MailLine || !Narrow && Trade(1);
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
    }
}
