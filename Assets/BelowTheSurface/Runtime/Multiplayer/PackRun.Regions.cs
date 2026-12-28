namespace BelowTheSurface.Multiplayer
{
    // Owner's chart between six-stop passages. The completed passage stays
    // intact, including the film strip, city shelf and last working design.
    internal sealed partial class PackRun
    {
        // 0 closed, 1 atlas, 2 travelling, 3 paused, 4 arrival, 5 at a decision.
        public int regionView,regionPage,regionCell,regionTurns,regionGear,regionTrail,regionJobs;
        public bool regionReverse;
        // Five bits per district: A first, B first, discovery, return route,
        // last crossing was B first. Fastest crossings are ten bits per map.
        public int regionBook,regionBest,regionBackBest;
        // Only a finished, standalone three-stop trial can choose this
        // practice crossing. There is no saved chart, unlock or crew command.
        [System.NonSerialized] bool practice;
        internal bool OffersPractice=>trial && done && !InRegion && !TidesOpen && !Charting;
        internal bool StartPractice()
        {
            if(!OffersPractice || !Sane || version>=99999999)return false;
            practice=true;
            version++;
            BeginDistrict(false);
            Report="";
            return true;
        }
        internal bool CanExplore=>done && (!trial || practice) && !Charting && !TidesOpen;
        internal bool InRegion=>regionView!=0;
        internal bool InField=>regionView is 2 or 3 or 4 or 5;
        internal DistrictMap RegionMap=>Drifting?DriftChart():Beyond?RegionStory.Map:DistrictMaps[3*game+regionPage];
        internal int RegionRecord(int page)=>((Beyond?outerBook:regionBook)>>(5*page))&31;
        internal int RegionTime(int page,bool reverse)=>((Beyond?(reverse?outerBackBest:outerBest):(reverse?regionBackBest:regionBest))>>(10*page))&1023;
        internal bool RegionOpen(int page)=>page==0 || RegionRecord(page-1)!=0;
        internal int RegionLegacy=>regionPage==0 || Drifting?0:Beyond?LastPact(regionPage-1):(RegionRecord(regionPage-1)&16)!=0?2:1;
        internal int RegionLead=>(regionJobs&3)==0?0:(regionJobs&4)==0?1:2;
        internal int RegionTide=>regionTurns%3;
        internal bool CalmRoute=>regionPact==1 || RegionLegacy==1 || !Beyond && RegionLead==1;
        internal bool GateOpen=>regionPact==2 || RegionLegacy==2 || !Beyond && RegionLead==2;
        internal bool RoughOpen=>CalmRoute || RegionTide==0 || !regionReverse && RegionTide==1;
        internal int RegionGoal(char token)
        {
            if(regionReverse)token=SwapChart(token);
            return RegionMap.Tiles.IndexOf(token);
        }
        static char SwapChart(char what)=>what switch
        {
            '@'=>'E','E'=>'@','A'=>'B','B'=>'A','+'=>'-','-'=>'+',_=>what
        };
        internal char RegionTile(int cell)
        {
            char token=RegionMap.Tiles[cell];
            if(!regionReverse)return token;
            if(token=='.' && (cell+regionPage+game)%4==0)return '~';
            return SwapChart(token);
        }
        internal static int NeighbourCell(int cell,int direction)=>direction switch
        {
            0=>cell%6==0?-1:cell-1,1=>cell<6?-1:cell-6,
            2=>cell>=24?-1:cell+6,3=>cell%6==5?-1:cell+1,_=>-1
        };
        static bool ValidBook(int book,int outward,int returning)
        {
            if((uint)book>=32768 || (uint)outward>=1<<30 || (uint)returning>=1<<30)return false;
            if((book|outward|returning)==0)return true;
            bool gap=false;
            for(int p=0;p<3;p++)
            {
                int mask=(book>>(5*p))&31;
                if(mask!=0 && (gap || (mask&((mask&16)==0?1:2))==0) ||
                    (mask==0)!=(((outward>>(10*p))&1023)==0) ||
                    ((mask&8)==0)!=(((returning>>(10*p))&1023)==0))return false;
                gap=mask==0;
            }
            return true;
        }
        bool RegionSane
        {
            get
            {
                if((uint)regionView>5 || (uint)regionPage>2 || !ReachRecordsValid() ||
                    !ValidBook(regionBook,regionBest,regionBackBest) ||
                    !ValidBook(outerBook,outerBest,outerBackBest) || !RegionOpen(regionPage) ||
                    (trial || !done && round==0) && regionBook!=0)return false;
                if(InRegion && !CanExplore)return false;
                if(trial && (practice!=InRegion || regionPage!=0 || regionView==1 || regionReverse))return false;
                if(!InField)return (InRegion || regionPage==0) && regionCell==0 && regionTurns==0 &&
                    regionTrail==0 && regionJobs==0 && regionGear==0 && !regionReverse;
                if((uint)regionCell>=30 || (uint)regionTurns>1000000 || (uint)regionTrail>=1<<30 ||
                    (uint)regionJobs>15 || (regionJobs&7) is 2 or 4 or 5 || (uint)regionGear>2 ||
                    regionReverse && RegionRecord(regionPage)==0 || RegionTile(regionCell)=='#' ||
                    (regionTrail&(1<<regionCell))==0 || (regionTrail&(1<<RegionGoal('@')))==0 ||
                    ((regionJobs&8)!=0 && (regionTrail&(1<<RegionGoal('?')))==0))return false;
                if(Beyond)
                {
                    if((regionPact!=0)!=((regionJobs&8)!=0) || regionPact!=0 && !CanMeet ||
                       (regionView==5)!=(CanMeet && regionPact==0 && regionCell==RegionGoal('?')) ||
                       regionView==4 && (regionPact==0 || !Drifting && regionPact!=LastPact(regionPage)))return false;
                }
                else if((regionJobs&8)==0 && (regionTrail&(1<<RegionGoal('?')))!=0)return false;
                if(regionGear>(game switch {0 or 3 or 9=>1,4 or 5 or 8=>0,_=>2}))return false;
                if((regionTrail&(1<<RegionGoal('G')))!=0 && !GateOpen)return false;
                if(game!=8 && game!=5 && ((regionJobs&1)!=0 && (regionTrail&(1<<RegionGoal('A')))==0 ||
                    (regionJobs&2)!=0 && (regionTrail&(1<<RegionGoal('B')))==0))return false;
                return regionView!=4 || regionCell==RegionGoal('E') && (regionJobs&3)==3 &&
                    (practice || Drifting || (RegionRecord(regionPage)&RegionLead)!=0 && RegionTime(regionPage,regionReverse)>0);
            }
        }
        void RegionAtlas(int page)
        {
            regionView=1;regionPage=page;regionPact=0;
            regionCell=regionTurns=regionTrail=regionJobs=regionGear=0;regionReverse=false;
        }
        void BeginDistrict(bool reverse)
        {
            RegionAtlas(regionPage);
            regionView=2;regionReverse=reverse;
            regionCell=RegionGoal('@');
            regionTrail=1<<regionCell;
        }
        void FileDistrict()
        {
            if(practice){regionView=4;return;}
            if(Drifting)
            {
                if(Honoured)driftStars++;
                driftTrips++;
                regionView=4;
                return;
            }
            if(Beyond)RecordPact();
            int offset=regionPage*5;
            int page=(RegionRecord(regionPage)&15)|RegionLead|(RegionLead==2?16:0)|
                ((regionJobs&8)!=0?4:0)|(regionReverse?8:0);
            if(Beyond)outerBook=(outerBook&~(31<<offset))|(page<<offset);
            else regionBook=(regionBook&~(31<<offset))|(page<<offset);
            int time=RegionTime(regionPage,regionReverse);
            if(time==0 || regionTurns<time)
            {
                int best=System.Math.Min(regionTurns,1023)<<(regionPage*10);
                int clear=~(1023<<(regionPage*10));
                if(Beyond && regionReverse)outerBackBest=(outerBackBest&clear)|best;
                else if(Beyond)outerBest=(outerBest&clear)|best;
                else if(regionReverse)regionBackBest=(regionBackBest&clear)|best;
                else regionBest=(regionBest&clear)|best;
            }
            regionView=4;
        }
        string[] RegionKeys()=>regionView switch
        {
            1 when Drifting=>new[]{"Explore","Outer atlas","","","Close"},
            1=>new[]{"Explore",regionPage==0?"":"Previous",regionPage<2 && RegionOpen(regionPage+1)?"Next":
                    Beyond && regionPage==2 && DriftUnlocked?"Drift":"",
                RegionRecord(regionPage)!=0?"Return run":"","Close",Beyond?"Inner atlas":OuterUnlocked?"Outer atlas":""},
            2=>new[]{"West","North","South","East",RegionTool,"Log"},
            3=>new[]{"Resume","Wait","Restart","Withdraw",""},
            4 when practice=>new[]{"Replay","","","","Close"},
            4 when Drifting=>new[]{"Next drift","Outer atlas","","","Close"},
            5=>new[]{RegionStory.Left,RegionStory.Right,"","","Withdraw"},
            _=>new[]{regionPage<2?"Next district":"Atlas","Replay",regionReverse?"Outward":"Return run",
                regionPage!=2?"":Beyond?"Drift":"Outer atlas","Close"}
        };
        bool RegionAction(int key)
        {
            if(!CanExplore)return false;
            if(InRegion)
            {
                var keys=RegionKeys();
                if((uint)key>=keys.Length || keys[key].Length==0)return false;
            }
            version++;Report="";
            switch(regionView)
            {
                case 0:
                    RegionAtlas(RegionRecord(1)!=0?2:RegionRecord(0)!=0?1:0);
                    break;
                case 1:
                    if(key==0 || key==3)BeginDistrict(key==3);
                    else if(key==5)ReachDock(Beyond?0:1,Beyond?2:0);
                    else if(key==1 && Drifting)ReachDock(1,2);
                    else if(key==2 && regionPage==2)ReachDock(2,0);
                    else if(key==1 || key==2)RegionAtlas(regionPage+(key==1?-1:1));
                    else {ReachDock(0,0);regionView=0;}
                    break;
                case 2:
                    if(key==5)regionView=3;
                    else ExploreDistrict(key);
                    break;
                case 3:
                    if(practice && key==3){RegionAtlas(0);regionView=0;practice=false;}
                    else if(key==3)RegionAtlas(regionPage);
                    else if(key==2)BeginDistrict(regionReverse);
                    else {regionView=2;if(key==1)ExploreDistrict(6);}
                    break;
                case 4:
                    if(practice && key==4){RegionAtlas(0);regionView=0;practice=false;}
                    else if(practice)BeginDistrict(false);
                    else if(key==4){ReachDock(0,0);regionView=0;}
                    else if(Drifting)ReachDock(key==0?2:1,2);
                    else if(key==3)ReachDock(Beyond?2:1,0);
                    else if(key==0)RegionAtlas(Cycle(regionPage));
                    else BeginDistrict(key==2?!regionReverse:regionReverse);
                    break;
                case 5:
                    if(key==4)RegionAtlas(regionPage);
                    else DecideReach(key);
                    break;
            }
            return true;
        }
    }
}
