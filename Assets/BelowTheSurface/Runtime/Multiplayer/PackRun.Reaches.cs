using System;

namespace BelowTheSurface.Multiplayer
{
    internal sealed partial class PackRun
    {
        // Zero keeps the original routes and save layout. A second atlas
        // opens beyond district three. Drift crossings borrow story locations
        // but never write to either book of district records.
        public int regionSet,outerBook,outerBest,outerBackBest,outerLog,regionPact,driftTrips,driftStars;
        internal bool Beyond=>regionSet!=0;
        internal bool Drifting=>regionSet==2;
        internal bool OuterUnlocked=>(regionBook>>10)!=0;
        internal bool DriftUnlocked=>(outerBook>>10)!=0;
        internal int DriftIndex=>Drifting && regionView==4?driftTrips-1:driftTrips;
        internal int ChoiceMarks=>Inventory.HarborLog.Bits(outerLog&63);
        internal int OutcomeAt(int page)=>(outerLog>>(2*page))&3;
        internal int LastPact(int page)=>OutcomeAt(page)==0?0:(outerLog&(64<<page))==0?1:2;
        internal int ReadyAfter=>regionPage;
        internal bool CanMeet=>regionPage==0 || (regionJobs&3)==3 || regionPage==1 && (regionJobs&3)!=0;
        internal string RelayRule=>regionPact!=0?"Decision made. Finish both jobs and reach OUT.":
            CanMeet?"Visit ? for a decision before leaving.":ReadyAfter==1?"Complete one job, then visit ?.":"Complete both jobs, then visit ?.";
        internal string Ending=>RegionStory.After(regionPact);
        internal int RequestedLead=>1+(DriftIndex+game+seed)%2;
        internal int RequestedPact=>1+(DriftIndex/2+game+seed/7)%2;
        internal bool Honoured=>RegionLead==RequestedLead && regionPact==RequestedPact;
        internal string DriftBrief=>"Star   ·   "+(RequestedLead==1?"A":"B")+" first   +   "+RegionStory.Choose(RequestedPact);
        internal string ReachStatus=>Drifting?"Drift "+(DriftIndex+1):"Outer "+(regionPage+1)+" / 3";
        internal string ReachSummary=>Drifting?driftStars+" stars   ·   "+driftTrips+" crossings":
            ChoiceMarks+" / 6 endings   ·   "+Inventory.HarborLog.Bits(outerBook&0x3def)+" / 12 marks";
        internal string ReachGuide=>regionView switch
        {
            5=>Drifting?DriftBrief:RegionLegacy==0?"Choose help for this crossing. Either route can get you home.":
                RegionLegacy==1?"The last crew already calmed the tide. The other choice opens gates too.":
                "The last crew opened the gates. Quiet water would let you cross on every beat.",
            4=>Drifting?Honoured?"Star earned. "+ReachSummary:"Crossing filed. "+ReachSummary:
                regionPage==2?"All six districts open. Keep exploring in Drift.":regionPact==1?
                    "The next district starts with quiet water.":"The next district starts with open gates.",
            3=>"Restart or withdraw to change your decision. Earlier endings stay in your log.",
            1 when Drifting=>"Every chart has two jobs, a meeting and an exit. Either choice lets you finish.",
            1 when OutcomeAt(regionPage)!=0=>RegionStory.After(LastPact(regionPage)),
            1=>"Explore to begin. Return runs exchange the docks and change the tides.",
            _=>Report.Length!=0?Report:regionPact==0 && CanMeet?RegionBearings()+"   ·   Find ?":RegionBearings()
        };
        internal string ReachHint=>regionView switch
        {
            5=>Drifting?"Withdrawing keeps this same chart and request.":regionPage==2?"This is the last stop. Both endings can be recorded.":"Only your latest filed choice carries over.",
            4 when Drifting=>"Next drift draws a new route. Past stars stay with this campaign.",
            3=>"Wait one turn for the tide or resume without advancing time.",
            2 when regionPact!=0 && !Drifting=>"WASD or 1–4 moves   ·   Space or 5 uses the tool   ·   6 opens the log",
            4=>"The log keeps both endings. Replay to see the other choice.",
            _ when Drifting=>regionView==1?RelayRule:DriftBrief,
            _=>RelayRule
        };
        internal string ReachNotes
        {
            get
            {
                if(regionView==5)return "1   "+RegionStory.Left+"   ·   Quiet water\n2   "+RegionStory.Right+"   ·   Open gates";
                if(regionPact!=0)return Ending;
                if(regionView==1 && !Drifting && regionPage>0)
                    return "From the last stop   ·   "+Reaches[3*game+regionPage-1].After(LastPact(regionPage-1));
                return RegionStory.Question;
            }
        }
        internal string ReachLedger
        {
            get
            {
                if(Drifting)return DriftBrief+"\n"+ReachSummary;
                int outcomes=OutcomeAt(regionPage);
                if(outcomes==0)return "No endings filed here yet.\n"+ReachSummary;
                return "Endings   ·   "+((outcomes&1)!=0?RegionStory.Left:"—")+"   /   "+
                    ((outcomes&2)!=0?RegionStory.Right:"—")+"\n"+ReachSummary;
            }
        }
        void ReachDock(int set,int page)
        {
            regionSet=set;
            RegionAtlas(set==2?driftTrips%3:page);
        }
        void DecideReach(int key)
        {
            regionPact=key+1;
            regionJobs|=8;
            regionView=2;
            Report=Ending;
        }
        void RecordPact()
        {
            int bit=64<<regionPage;
            outerLog=(outerLog&~bit)|(regionPact<<(2*regionPage))|(regionPact==2?bit:0);
        }
        bool ReachRecordsValid()
        {
            if((uint)regionSet>2 || (uint)outerLog>=512 || (uint)regionPact>2 ||
               (uint)driftTrips>100000000 || (uint)driftStars>(uint)driftTrips ||
               !OuterUnlocked && (Beyond || outerBook!=0) ||
               !DriftUnlocked && (Drifting || driftTrips!=0))return false;
            if(!Beyond && (regionPact!=0 || regionView==5))return false;
            if(Beyond && (!InRegion || trial || !InField && regionPact!=0))return false;
            if(Drifting && (regionReverse || DriftIndex<0 || regionPage!=DriftIndex%3))return false;
            for(int p=0;p<3;p++)
            {
                int marks=OutcomeAt(p),file=(outerBook>>(p*5))&31;
                if(file==0)
                {
                    if(marks!=0 || (outerLog&(64<<p))!=0)return false;
                }
                else if((file&4)==0 || (marks&LastPact(p))==0)return false;
            }
            return true;
        }

        // Only the deterministic chart number travels over the network.
        // Shuffle the work sites on a connected base. Keep both docks, the
        // gate and the reefs fixed so the closed gate can never trap a crew.
        // The cached map is immutable and safe to share in a staged command.
        [NonSerialized] DistrictMap driftChart;
        [NonSerialized] int driftSeed,driftNumber,driftGame;
        DistrictMap DriftChart()
        {
            int number=DriftIndex;
            if(driftChart!=null && driftNumber==number && driftSeed==seed && driftGame==game)return driftChart;
            uint state=unchecked((uint)number*2246822519u+(uint)seed*16777619u+(uint)game*131u+17u);
            int Pick(int n)
            {
                state=unchecked(state*1664525u+1013904223u);
                return (int)((state>>8)%(uint)n);
            }
            var layout=Reaches[Pick(Reaches.Length)].Map;
            char[] tiles=layout.Tiles.ToCharArray();
            int[] cells=new int[30];
            int available=0;
            for(int i=0;i<tiles.Length;i++)
                if(tiles[i] is not ('@' or 'E' or '#' or 'G')){cells[available++]=i;tiles[i]='.';}
            for(int i=available-1;i>0;i--)
            {
                int j=Pick(i+1);
                (cells[i],cells[j])=(cells[j],cells[i]);
            }
            // Stations that are the only way through a channel can force a
            // train to complete the wrong job first, or change a keeper's
            // school en route. Reach each one without crossing any other.
            // Check the closed gate, before the meeting grants any help.
            int[] queue=new int[30];
            int start=layout.Tiles.IndexOf('@');
            bool FreeApproach()
            {
                int seen=1<<start,count=1;
                queue[0]=start;
                for(int i=0;i<count;i++)
                {
                    int here=queue[i];
                    if(tiles[here] is 'A' or 'B' or '+' or '-')continue;
                    for(int d=0;d<4;d++)
                    {
                        int next=NeighbourCell(here,d);
                        if(next<0 || (seen&(1<<next))!=0 || tiles[next] is '#' or 'G')continue;
                        seen|=1<<next;
                        queue[count++]=next;
                    }
                }
                return count==available+2;
            }
            bool PlaceSites(int first,int depth)
            {
                if(depth==4)return true;
                for(int j=first;j<=available-4+depth;j++)
                {
                    int p=cells[j];
                    tiles[p]="AB+-"[depth];
                    if(FreeApproach() && PlaceSites(j+1,depth+1))return true;
                    tiles[p]='.';
                }
                return false;
            }
            if(!PlaceSites(0,0))throw new InvalidOperationException("No independent approaches on "+layout.Name);
            int cursor=0;
            int Take()
            {
                while(tiles[cells[cursor]]!='.')cursor++;
                return cells[cursor++];
            }
            tiles[Take()]='?';
            int waves=3+Pick(5);
            for(int i=0;i<waves;i++)tiles[Take()]='~';
            var story=RegionStory.Map;
            driftChart=new DistrictMap(story.Name,story.Amber,story.Blue,story.Discovery,new string(tiles),"","","","");
            driftSeed=seed;driftNumber=number;driftGame=game;
            return driftChart;
        }
        internal sealed class Reach
        {
            internal readonly string Question,Left,Right;
            readonly string safe,shortcut;
            internal readonly DistrictMap Map;
            internal Reach(string name,string a,string b,string question,string first,string second,
                string quiet,string open,string line1,string line2,string line3,string line4,string line5)
            {
                Question=question;Left=first;Right=second;safe=quiet;shortcut=open;
                Map=new DistrictMap(name,a,b,question,line1,line2,line3,line4,line5);
            }
            internal string Choose(int n)=>n==1?Left:Right;
            internal string After(int n)=>n==1?safe:shortcut;
        }
        internal Reach RegionStory=>Reaches[3*game+regionPage];
        static readonly Reach[] Reaches={
            // 171
            new Reach("Porcelain Narrows","Crank the gantry","Board the glaziers",
                "A kiln boat is trapped in the sill. Which crew goes first?","Send potters","Send pilots",
                "Bowls of soup steam on the first dry porch.","The pilots mark a channel through the clay.",
                ".@.+..","...#.A","~.~...","~.BG?.","#-##.E"),
            new Reach("The Orchard Lift","Hoist the cistern","Collect the saplings",
                "The well runs low. Who gets the last clean barrel?","The nursery","The crew",
                "An apricot tree takes root in a vacant stall.","Six new hands sign on for the last crossing.",
                "B.~~-?",".#..~~","E#G..#","#A#...","@..+.."),
            new Reach("Bellmaker Reach","Raise the foundry","Shelter the school",
                "Choose a home for the first bell cast aboard.","Schoolhouse","Dry dock",
                "The town marks noon by the children running to lunch.","A bell rings each time a new family boards.",
                "?.#@~~","#..#+.","A.~##~","..~E..","-#..GB"),
            // 172
            new Reach("Saffron Keys","Shadow the eggs","Uncover the nest",
                "The current splits a brood. Where will you guide them?","The eelgrass","The keyhole",
                "Juveniles vanish into the grass, one by one.","The smallest fry settle in a brass lock.",
                "B...E.","#+#~.#",".~.?#.","..G..-","@...A~"),
            new Reach("Moulting Ground","Copy the speckles","Clear the hollow",
                "A soft-shell crab has minutes to find cover.","Hide it","Draw pursuit",
                "Two feelers peek from a discarded conch.","The wrasse follow your flash into open water.",
                "A.#+#E",".~#~#.","@~.B..","....~#","..?G-."),
            new Reach("The Returning Song","Guard the hatchlings","Free the singers",
                "Two pods call from opposite shores. Which call do you carry?","The calves","The elders",
                "The calves answer from their first feeding ground.","The elders sing an old path through the reef.",
                ".+~#@.","#..#~.","#.#?.~","#A....","E~G-~B"),
            // 173
            new Reach("The Chimney Isles","Snare an updraft","Lower the ladder",
                "A weather kite catches on the rocks. Where do you land?","On the rim","By the lake",
                "A strip of canvas tells the next crew where to land.","A bottle of lake water holds a tiny shrimp.",
                "@....-","###.B.",".#.G..","E....?",".+A~~~"),
            new Reach("Tin Roof Tarn","Lift the roof beam","Collect the gauge",
                "The last cable can haul a person or a crate of seeds.","The climber","The seed box",
                "A soaked climber repairs your basket on the way back.","Poppies bloom across a break in the cinders.",
                "..+A#.",".G##~E","@.B.~.","....~~","?#-.#."),
            new Reach("Thunderhead Camp","Lift the relay","Rescue the cook",
                "A ridge camp can shelter one more rig tonight.","Mail boat","Rescue kite",
                "The first letters in a year arrive warm from the stove.","A blue kite stays aloft until everyone is home.",
                "~..##@","A.~G..","..~?..","~E.##+","#.-#B~"),
            // 174
            new Reach("The Clock Market","Wind the arcade","Recover the dial",
                "One shop will outlast the flood. Which door do you brace?","Watchmaker","Print shop",
                "The clock still strikes below the surface.","A shelf of dry newspapers survives the sinking.",
                "~-...?","@....+","....A~","#G..##",".B~E.#"),
            new Reach("Limehouse Basin","Copy the lease","Read the inscription",
                "A tenant meant to leave a clue for her daughter.","Carve a key","Hide a map",
                "A familiar cut appears in a modern key ring.","A folded street plan falls from a coral mailbox.",
                "E....A","#.#..~","?-#.G+","#..~.#",".~B~@."),
            new Reach("The Last Address","Deliver the deed","Open the old vault",
                "A city needs a name for its last surviving street.","For the diver","For the clerk",
                "The diver’s grandchildren guide tours on the old road.","The clerk’s careful lists reunite two branches of a family.",
                ".@~.-.","##...B","#~?~~G","+.~#.E","#A#..."),
            // 175
            new Reach("The Breathing Gate","Soothe the fringe","Trace the pulse",
                "A frightened calf keeps turning back. How do you signal?","Lower lights","Echo softly",
                "The calf follows the pale edge of the probe.","A second pulse returns from the nursery.",
                ".A...#","@#..~#","..GE.+","~.-#..","?~..B."),
            new Reach("Opal Lungs","Wake the cilia","Guide the calf",
                "Two chambers refill at different speeds. Pick a resting place.","Warm fold","Quiet valve",
                "The calf sleeps through a full breath.","A valve opens without disturbing the grazer.",
                "+#.@.?","~~..#-",".B...G","E..~..","~#.##A"),
            new Reach("Heartwater","Free the tendril","Clear the exit",
                "The calf is strong enough to swim. Who sets the pace?","The calf","Its mother",
                "The first independent turn takes everyone by surprise.","Two heartbeats drift into step beyond the gill.",
                "#.B#~.",".#..E~","..+#..","G?#~~A","@.~-#."),
            // 176
            new Reach("Twilight Sound","Warn the seiner","Light the pilot",
                "The keeper has one mirror left. Who gets the signal first?","The lookout","The cutter",
                "A rooftop flash guides the second boat through.","A cutter comes back with two empty bunks filled.",
                "..E.#.","#A#..?",".~.~~-",".#G...","+..B.@"),
            new Reach("Rookery Light","Turn the lens","Recall the skiff",
                "The relief keeper heard two taps under the landing.","Listen below","Answer above",
                "A trapped diver taps a third time against your boot.","A lighthouse across the strait returns the call.",
                "..A##+","E#.#B~","#~-...","@G~...","....?~"),
            new Reach("The Quiet Watch","Lead the tender","Steer the tug",
                "The reef falls silent. Choose the last entry in the book.","Name the lost","List survivors",
                "The names are read at every change of watch.","A survivor takes the midnight shift beside you.",
                "##?+.A","~.#~.#","E~..##",".-B~.G","..~..@"),
            // 177
            new Reach("The Tide Garden","Guide the gobies","Lead the seahorses",
                "There is room for one more viewing bay.","Low window","Quiet alcove",
                "A child finds the first tiny seahorse without help.","A nervous school begins to feed near the glass.",
                "?..B#.","..~+GE","~#.#..","....#-",".~@..A"),
            new Reach("Ribbon Gallery","Guide the rays","Bring the pipefish",
                "Visitors keep missing the feeding route. Who will lead?","The keeper","A pupil",
                "Visitors learn to spot a hungry ray from its turn.","A pupil maps a path that wheelchairs can follow.",
                ".E.?+.","#...#G","A..~.@",".#.#-#","~~.B~."),
            new Reach("Night Aquarium","Lead the lanternfish","Return the eels",
                "Decide how visitors leave the sleeping gallery.","Dim the roof","Open a blind",
                "A ribbon of light appears in the dark tank.","Moonlight draws the eels out of the rockwork.",
                "A..~##","~+...E","...B~#","@.#~#~","#G?.-."),
            // 178
            new Reach("The Grand Ballroom","Tow the organ","Rescue the rosette",
                "The ballroom floor still bears a painted compass.","Save the rose","Lift the floor",
                "A new clock face keeps the old compass points.","Dancers wear a fresh path across the salvaged boards.",
                "..#~~-","B....A","#~#...","..+?..","@G.#E."),
            new Reach("The Engine Choir","Lift the flywheel","Tow the brass pipes",
                "A riveter asks for the final whistle before the cut.","Restore it","Cast a bell",
                "The dock hears the liner’s whistle one last time.","A bell calls the yard to lunch every day.",
                ".@.B.-","#~#...","#+AG.~","...#.~","#~.?.E"),
            new Reach("A Second Launch","Lift the bridge","Tow the lifeboat",
                "The harbor votes on a home for the final section.","The pier","The school",
                "An old bridge becomes the harbor lookout.","A lifeboat becomes the first classroom afloat.",
                ".-.?.#","@~.G##","#..A~.","B#~.#E","~..+~."),
            // 179
            new Reach("The Silver Shoal","Film the sprat","Film the hunter",
                "Two reels fit in one can. Which shot opens the film?","Wide shot","Close-up",
                "A dark band resolves into a thousand fish.","A single scale fills the screen before the cut.",
                "E...-.","...?#@","#.~~~.",".#A.#B","..+.G."),
            new Reach("The Silent Take","Film the ray","Film the diver",
                "A diver turns to the lens. What stays in the cut?","The gesture","The shadow",
                "A small wave draws a laugh at the screening.","The audience spots the ray under the diver.",
                "B...?.",".E.~#@","~..-#~","..G##~",".#.+A."),
            new Reach("Opening Night","Film the breach","Film the bow",
                "One final cut decides who gets the last word.","The whale","The audience",
                "The credits roll under a long trail of bubbles.","A child in the front row signs for another reel.",
                "#B...E","..-###","@~?~~.",".....G","+##~A~"),
            // 180
            new Reach("The Post Train","Meet the sorter","Board the porter",
                "A letter arrives with tomorrow’s postmark. Where does it go?","Mail coach","Guard’s van",
                "A passenger recognizes a hand they have yet to learn.","At dawn the guard finds his own name on the back.",
                ".@..-.","..###~",".....B","A+~.#G",".~.E.?"),
            new Reach("The Sunken Hotel","Collect the cook","Board the pianist",
                "A dinner service is laid for one extra passenger.","Set a chair","Ask the cook",
                "A wet ticket appears on the empty chair.","The cook recalls a station missing from the timetable.",
                ".~BGE.","@..#~.","#-...A",".?#.#+","~#.~.."),
            new Reach("The First Light","Meet the relief","Collect the sleeper",
                "Someone has pulled the cord before the last platform.","Stop early","Roll through",
                "One passenger walks home over a bridge of dry sleepers.","At sunrise the extra carriage is full of flowers.",
                "-AG~.#",".#...@","..~.B~","E#?##~","..#.+~"),
        };
    }
}
