namespace BelowTheSurface.Multiplayer
{
    internal sealed partial class PackRun
    {
        static readonly string[] RegionRules={
            "Raise the town for + ravines and A. Lower the deck for − ice and B.",
            "Cuttlefish hide at − and A. Rays dig at + and B. Leave as a whale.",
            "Updrafts + lift the basket. Rain − pulls it down. Reach A high and B low.",
            "Visit + bridges and A before the flood. Dive through − canals to B afterwards.",
            "Enter + on 1 and − on 2. End your turn at A on beat 1 or B on beat 2. Breathe to wait.",
            "Shine along a clear row or column to each boat. Reefs interrupt the beam.",
            "Lead the + school to A and − school to B. Call a nearby school over or swim onto it.",
            "Hitch A and tow it to +. Hitch B and tow it to −. You can drop a load and try again.",
            "Film both moving subjects from their square or one step away. They move after each turn.",
            "Ride until the next stop or bend. Brake for one square. Board both passengers."
        };
        static readonly string[] RegionInstruments={
            "Raised legs","Low deck","", "Cuttlefish","Ray","Whale", "Low","Level","High",
            "Before","After","", "","","", "Beam ready","","",
            "No school","+ school","− school", "Unloaded","Towing A","Towing B",
            "Tracking","","", "Express","Brake on",""
        };
        static readonly string[] RegionTools={
            "Lower","Change form","Lift","Cross time","Breathe","Flash","Call school","Hitch","Shoot","Brake"
        };
        internal string RegionTool=>game switch
        {
            0 when regionGear!=0=>"Raise",2 when regionGear==2=>"Vent",
            7 when regionGear!=0=>"Release",9 when regionGear!=0=>"Express",_=>RegionTools[game]
        };
        internal string RegionDevice=>game==4?"Beat "+(RegionTide+1):RegionInstruments[3*game+regionGear];
        internal string RegionRule=>RegionRules[game];
        internal string RegionItinerary=>Beyond?
            (regionView==5?"Decide at the meeting point. The choice takes effect now and is filed at OUT.":
            Drifting?"A new chart after every crossing. Satisfy the crew’s request to earn a star.":
            Reaches[game*3].Map.Name+"   ·   "+Reaches[game*3+1].Map.Name+"   ·   "+Reaches[game*3+2].Map.Name):practice?"Practice crossing   ·   Visit A and B, then find OUT.": "1   "+DistrictMaps[game*3].Name+"   ·   2   "+DistrictMaps[game*3+1].Name+
            "   ·   3   "+DistrictMaps[game*3+2].Name;
        internal string RegionFootnote=>Beyond?ReachHint:regionView switch
        {
            1=>"First stop sets the district's legacy. Your latest crossing decides which help travels on.",
            3=>"A wait advances the tide one beat. Opening and closing the log costs no turns.",
            4 when practice=>"Try the other order for different help, or close to return to the voyage.",
            4=>"A first, B first, the hidden find and a return crossing each fill one space in the log.",
            _=>"WASD or 1–4 moves   ·   Space or 5 uses the tool   ·   6 opens the log"
        };
        internal string RegionStatus=>RegionMap.Name+"   ·   "+(Beyond?ReachStatus:practice?"Practice":regionReverse?"Return":"District "+(regionPage+1)+" / 3")+
            (InField?"   ·   "+regionTurns+(regionTurns==1?" turn":" turns"):Beyond?"   ·   "+ReachSummary:"   ·   "+RegionProgress+" / 12 logged");
        internal int RegionProgress=>Inventory.HarborLog.Bits(regionBook&0x3def);
        internal string RegionGuide=>Beyond?ReachGuide:regionView switch
        {
            1=>RegionRecord(regionPage)==0?"Complete A and B, then reach OUT to open the next district.":
                "Return run swaps docks, jobs and terrain. Rough water opens for just one beat.",
            3=>"Wait one turn or resume. Restart and Withdraw discard only this attempt.",
            4 when practice=>(regionJobs&8)!=0?"Crossing complete with the hidden find.":"Crossing complete. Try finding the ? along the way.",
            4=>regionPage==2?"All districts open. Try a different lead or sail back from the far side.":
                RegionLead==1?"Filed. Your next district inherits safe tides.":"Filed. Your next district starts with its gate open.",
            _=>Report.Length>0?Report:RegionBearings()
        };
        // Distances are relative to the player, including the moving shot
        // marks. They are bearings, never directions through a reef.
        string RegionBearings()
        {
            string BearingTo(char mark,string name)
            {
                int cell=mark is 'A' or 'B'?RegionSubject(mark):RegionGoal(mark);
                int x=cell%6-regionCell%6,y=cell/6-regionCell/6;
                return name+(x==0 && y==0?" here":x==0?"":" "+System.Math.Abs(x)+(x<0?" west":" east"))+
                    (y==0?"":" "+System.Math.Abs(y)+(y<0?" north":" south"));
            }
            if(game==7 && regionGear!=0)return "Tow to "+(regionGear==1?BearingTo('+',"+"):BearingTo('-', "−"));
            string targets=((regionJobs&1)==0?BearingTo('A',"A")+"   ·   ":"")+
                ((regionJobs&2)==0?BearingTo('B',"B")+"   ·   ":"");
            return targets+(Beyond && regionPact==0 && CanMeet?BearingTo('?',"?"):BearingTo('E',"OUT")+(game==1?" as a whale":""));
        }
        internal string RegionOutcome=>Beyond?
            (CalmRoute && GateOpen?"Quiet water and open gates":CalmRoute?"Quiet water":GateOpen?"Open gates":"No pilot yet"):
            RegionLead==1?"A first   ·   Safe tides":RegionLead==2?"B first   ·   Open gate":
            RegionLegacy==1?"Inherited   ·   Safe tides":RegionLegacy==2?"Inherited   ·   Open gate":"A calms tides   /   B opens gate";
        internal int RegionSubject(char target)
        {
            int home=RegionGoal(target);
            if(game!=8 || !InField)return home;
            // The bird/animal travels out from its mark and returns. Both
            // endpoints remain filmable without chasing it through a wall.
            int shift=(RegionTide+(target=='A'?0:1))%3;
            if(shift==0)return home;
            for(int j=0;j<4;j++)
            {
                int other=NeighbourCell(home,(regionPage+shift+j)%4);
                if(other>=0 && RegionTile(other) is '.' or '+' or '-' or '~')return other;
            }
            return home;
        }
        internal bool DistrictPass(int cell)
        {
            if((uint)cell>=30)return false;
            char tile=RegionTile(cell);
            if(tile=='#')return false;
            if(tile=='G')return GateOpen;
            if(tile=='~')return RoughOpen;
            if(tile!='+' && tile!='-')return true;
            return game switch
            {
                0 or 3=>regionGear==(tile=='+'?0:1),
                1=>regionGear==(tile=='+'?1:0),
                4=>RegionTide==(tile=='+'?0:1),
                _=>true
            };
        }
        void MarkJob(int job)
        {
            if((regionJobs&job)!=0)return;
            if(job==2 && RegionLead==0)regionJobs|=4;
            regionJobs|=job;
            Report=(job==1?RegionMap.Amber:RegionMap.Blue)+"   ·   "+((regionJobs&3)==3?Beyond && regionPact==0?"Both done. Visit ? for a decision.":"Both done. Head to the exit.":RegionOutcome);
        }
        bool Framed(int cell)
        {
            int dx=System.Math.Abs(regionCell%6-cell%6),dy=System.Math.Abs(regionCell/6-cell/6);
            if(game==8)return dx+dy<=1;
            if(dx!=0 && dy!=0)return false;
            int step=(dx==0?6:1)*(cell>regionCell?1:-1);
            for(int n=regionCell;n!=cell;n+=step)if(RegionTile(n)=='#')return false;
            return true;
        }
        internal int RegionShot
        {
            get
            {
                if(game is not (5 or 8))return 0;
                if((regionJobs&2)==0 && regionCell==RegionSubject('B'))return 2;
                if((regionJobs&1)==0 && Framed(RegionSubject('A')))return 1;
                if((regionJobs&2)==0 && Framed(RegionSubject('B')))return 2;
                return 0;
            }
        }
        void DistrictTool()
        {
            switch(game)
            {
                case 0:case 3:case 9:regionGear=1-regionGear;break;
                case 1:case 2:regionGear=Cycle(regionGear);break;
                case 4:break;
                case 5:case 8:
                    if(RegionShot!=0)MarkJob(RegionShot);
                    else Report=game==5?"Find a clear line to an unanswered boat.":"No subject in reach. The camera holds for one turn.";
                    break;
                case 6:
                    for(int i=0;i<4;i++)
                    {
                        int n=NeighbourCell(regionCell,i);
                        if(n<0)continue;
                        int school=RegionTile(n)=='+'?1:RegionTile(n)=='-'?2:0;
                        if(school==0 || (regionJobs&school)!=0)continue;
                        regionGear=school;return;
                    }
                    Report="Call within one square of a + or − school.";break;
                case 7:
                    char cargo=RegionTile(regionCell);
                    if(regionGear!=0){regionGear=0;Report="Load returned to its original berth.";break;}
                    int job=cargo=='A'?1:cargo=='B'?2:0;
                    if(job!=0 && (regionJobs&job)==0)regionGear=job;
                    else Report="Move the crane onto an unlifted section first.";
                    break;
            }
        }
        void DistrictArrival(bool moved)
        {
            char tile=RegionTile(regionCell);
            if(tile=='?' && (regionJobs&8)==0)
            {
                if(Beyond)
                {
                    if(CanMeet){regionView=5;Report="";}
                    else Report=RelayRule;
                    return;
                }
                regionJobs|=8;
                Report="New discovery. Bring it through OUT after both jobs to keep it.";
            }
            int mark=tile=='A'?1:tile=='B'?2:0;
            if(moved && tile is '+' or '-')
            {
                int pad=tile=='+'?1:2;
                if(game==2)regionGear=System.Math.Clamp(regionGear+(pad==1?1:-1),0,2);
                if(game==6 && (regionJobs&pad)==0)regionGear=pad;
                if(game==7 && regionGear==pad){MarkJob(pad);regionGear=0;}
            }
            if(mark!=0 && (regionJobs&mark)==0)
            {
                bool ready=game switch
                {
                    0 or 1 or 3=>regionGear==mark-1,2=>regionGear==(mark==1?2:0),
                    4=>RegionTide==mark-1,6=>regionGear==mark,9=>true,_=>false
                };
                if(ready)
                {
                    MarkJob(mark);
                    if(game==6)regionGear=0;
                }
                else if(Report.Length==0 && game!=8)Report=game==7 && regionGear!=0?"Tow your load to its matching pad.":RegionRule;
            }
        }
        void ExploreDistrict(int key)
        {
            bool moved=key<4;
            if(moved)
            {
                int next=NeighbourCell(regionCell,key);
                if(!DistrictPass(next))
                {
                    char stop=next<0?'#':RegionTile(next);
                    Report=stop=='G'?(Beyond?"A pilot can open this gate. Follow the long route for now.":"A blue-first crossing opens this gate. The long way stays open."):
                        stop=='~'?"Rough water. Wait in the log or take a detour.":stop=='#'?"Reef edge. Choose another heading.":RegionRule;
                    return;
                }
                // The train coasts over empty track. Stations, discoveries,
                // marked turnouts and obstacles always stop it.
                while(DistrictPass(next))
                {
                    regionCell=next;regionTrail|=1<<next;
                    if(game!=9 || regionGear!=0 || RegionTile(next)!='.')break;
                    next=NeighbourCell(next,key);
                }
                if(game==9)regionGear=0;
            }
            else if(key==4)DistrictTool();
            // The tide advances only on a deliberate action. On overflow
            // preserve its period and keep the run outside the record range.
            regionTurns=regionTurns==1000000?999998:regionTurns+1;
            DistrictArrival(moved);
            if(regionCell!=RegionGoal('E'))return;
            if((regionJobs&3)!=3)Report="Both jobs must be complete to leave by this dock.";
            else if(Beyond && regionPact==0)Report="Visit ? for a decision, then return to OUT.";
            else if(game==1 && regionGear!=2)Report="Change into the whale and lead the migration home.";
            else FileDistrict();
        }
    }
}
