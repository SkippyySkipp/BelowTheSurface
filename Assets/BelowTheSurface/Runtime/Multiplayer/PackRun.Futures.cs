namespace BelowTheSurface.Multiplayer
{
    internal sealed partial class PackRun
    {
        // The original nine pages are unaltered. Two more rows of nine
        // visited bits remember the outcomes of the two alleys. A page is
        // committed by the owner only. No items leave this city.
        public int futures,latest;
        internal bool TideSane=>!TimelineSane?false:game!=3?futures==0 && latest==0:
            futures is >=0 and <=511 && latest is >=0 and <=9 && (latest==0 || HasFuture(latest-1)) &&
            phase is >=0 and <=3 && second<=1 && (phase<2 || second==1) &&
            visited is >=0 and <134217728 && ((((visited>>9)|(visited>>18))&511)&~futures)==0 &&
            plan is >=0 and <=3 && (plan==0 || phase>0 && second==1 && (plan>1 || phase==1)) &&
            (phase==3?HasAccount(choice%9,choice/9):choice<=8) && (!done || phase==0) &&
            (frames==0 || frames<=2 && done && HasAccount(latest-1,frames));
        static readonly string[] Tokens={"map","seed tin","bell key"};
        static readonly string[] Heirs={"Iona","Nell","Tom","Ari","Bea","Ellis","Pip","Ola","June"};
        static readonly string[] Memories={
            "Iona drew the flood line on your map. The last ferry followed her pencil marks out.",
            "Nell planted rushes beside the lock. Their roots still hold the wall together.",
            "Tom rang the fog bell for the boats. They followed the sound to the west gate.",
            "Ari copied the map onto the clock face. Those little brass dots are houses.",
            "Bea emptied the tin into her coat. Her grandchildren still grow the blue flowers.",
            "Ellis wound the bell one last time. Its spring waited for your hand.",
            "Pip wrapped fish in copies of the map. By dusk every family had a way out.",
            "Ola took the seed tin to higher ground. The first harvest fed the whole street.",
            "June hung the key on a cord. Each stallholder added a name before passing it on."
        };
        // First the resident's request, then a pair of actions the player
        // can take in the drowned city and the evidence each leaves behind.
        static readonly string[] Requests={
            "Iona marked two departures on her chart. Which ferry got out?",
            "Nell left a row of pots. Where did the last green shoots take root?",
            "Tom scratched two signals into his key. Who heard the second one?",
            "Ari drew a route across the roof tiles. Where was the meeting place?",
            "Bea marked two hiding places for the seeds. Which survived the surge?",
            "Ellis recorded two times. Which clock stopped as the tide came in?",
            "Pip sent parcels both ways. Where did the family leave a reply?",
            "Ola split the harvest. Who ate the first loaf after the storm?",
            "June signed the last shift log. Who took the key after her?"
        };
        static readonly string[] LeftClue={
            "Read buoys","Trace roots","Tap chain","Read tiles","Open jar","Wind dial","Lift lid","Read sacks","Turn lock"
        };
        static readonly string[] RightClue={
            "Lift rope","Check pots","Ring bell","Read arch","Lift slate","Test chime","Read stall","Open oven","Read list"
        };
        static readonly string[] LeftStory={
            "Iona scratched a notch for every passenger on the red buoy. The little ferry took twelve.",
            "Nell’s rushes bound a split in the lock. You trace the roots to a garden on the roof.",
            "Tom’s pattern travels up the chain. An answering knock comes from the old ferry berth.",
            "Ari’s tiles point to a schoolhouse. A little shoe still hangs from the weather vane.",
            "Bea’s wax seal held. A blue petal lies between two sheets of paper, still dry.",
            "Ellis set the west dial eleven minutes fast. The early warning cleared the stairs.",
            "Pip’s fish box holds a dry letter. His brother made it all the way to the ridge.",
            "Ola stamped a bell on each flour sack. The first loaves went to the tower watch.",
            "June’s key opens the lamp locker. Inside, the night watch carved her name in brass."
        };
        static readonly string[] RightStory={
            "Iona tied a second boat behind the first. A line of tiny handprints runs along its rail.",
            "Nell raised seedlings in the ferry pots. Leaves spread from one landing to the next.",
            "Tom’s bell shakes a nameplate loose. A rescue launch carried the same name as his son.",
            "Ari painted the arch with stars. From here they line up with the high road to the mill.",
            "Bea hid a second tin under the slate. A trail of blue flowers climbs the old stairwell.",
            "Ellis jammed the east bell on purpose. Its long note warned the fish market in time.",
            "Pip pencilled a reply under the awning. The last market boat found his sister.",
            "Ola drew six little hands on the oven door. Children ate here until the boats returned.",
            "June handed the key to the fishmonger. His rough signature fills the final line."
        };
        static readonly string[] ReturnTask={"Mark ferry","Trace roots","Log signal","Trace steps","Save print","Set hands","Read reply","Trace loaf","Log keeper"};
        internal static string StreetName(int index)=>District[index];
        internal int CityPage=>first*3+third;
        internal int FutureSeen=>TidesOpen?ChapterRead%9:phase==3?choice%9:done && latest!=0?latest-1:CityPage;
        internal int StreetAccount=>TidesOpen?ChapterRead/9:phase==3?choice/9:done?frames:phase==2 && plan>1?plan-1:0;
        internal bool HasFuture(int page)=>page is >=0 and <9 && (futures&(1<<page))!=0;
        internal bool HasAccount(int page,int side)=>HasFuture(page) && (side==0 ||
            side is 1 or 2 && (visited&(1<<(page+9*side)))!=0);
        internal int SavedStreets=>Inventory.HarborLog.Bits(futures);
        internal int SavedAccounts=>Inventory.HarborLog.Bits(visited>>9);
        internal bool TidePermit(int key,bool owner)=>game!=3 || owner || phase!=2 || FerryOpen ||
            (TidesOpen?forkTo==0 && key is 0 or 1 or 4:key!=0);
        internal bool Meeting=>phase==1 && plan>0;
        internal string Resident=>Heirs[CityPage];
        internal string TrailTask=>ReturnTask[CityPage];
        // The street plan is the same on both sides of a flood. On a new
        // passage the first side street can be on the opposite side.
        internal bool WestFirst(int street)=>(seed+street+Layout+round+BridgeCount)%2==0;
        internal string FindStreet()=>phase==0?second==0?"Leave a keepsake at the bell tower.":"Open a gate, walk through or cross the tide.":
            second==0?"Return to the tower before the flood.":plan==0?"Inspect "+District[first]+" or swim through to find "+Resident+"’s trail.":
            plan==1?Requests[CityPage]:"Follow the street to the far landing and choose "+ReturnTask[CityPage]+".";
        string CityStatus()
        {
            if(FerryOpen)return FerryStatus();
            if(TidesOpen)return ThreadTitle;
            if(phase>=2)
            {
                int page=FutureSeen;
                return (phase==3?"Archive":"Proposed")+"   ·   "+District[page/3]+"   ·   "+Heirs[page]+
                    (StreetAccount==0?" found the "+Tokens[page%3]:StreetAccount==1?"   ·   West lane":"   ·   East lane");
            }
            if(Meeting)return Resident+"   ·   "+District[first]+"   ·   "+(plan==1?"Two clues":plan==2?"West lane":"East lane");
            return (phase==0 && LiveTide!=0?Harbors[currentTide]+"   ·   "+BridgeCount+" bridges":phase==0?"Before the flood":"Centuries later")+"   ·   "+District[first]+" open   ·   "+
                (second==0?"Empty niche":"Left a "+Tokens[third]);
        }
        internal string CityGuide()=>FerryOpen?FerryGuide():TidesOpen?ThreadGuide:phase==0 && LiveTide!=0?LetterGuide:
            phase==1 && second!=0 && plan==0 && Bridge(first)!=0?
                "Restored bridge   ·   Find "+Resident+" to reach the "+(Bridge(first)==1?"west":"east")+" clue directly.":
            phase<2?FindStreet():StreetAccount==1?LeftStory[FutureSeen]:
            StreetAccount==2?RightStory[FutureSeen]:Memories[FutureSeen];
        internal string CityDetail=>FerryOpen?"Sailing costs bells. Rescued crews pilot either route for one bell next time.":
            TidesOpen?StreetAccount==1?LeftStory[FutureSeen]:StreetAccount==2?RightStory[FutureSeen]:Memories[FutureSeen]:
            phase==3?SavedStreets+" residents   ·   "+SavedAccounts+" of 18 lane stories. Toggle a lane to read the original.":
            phase==2?lastFerry<0?"Pilots   ·   "+QuayNames(BoatNight.safe)+". Only the owner can keep this future.":
                "Try the last ferry or rewind. Only the owner can keep a future.":
            phase==0 && ActivePilots!=0?"One-bell departures   ·   "+QuayNames(ActivePilots):
            Meeting?Requests[CityPage]:"The "+District[Good].ToLowerInvariant()+" needs help today. Any one gate can be preserved.";
        string[] CityControls()=>phase switch
        {
            2 when FerryOpen=>FerryKeys(),
            0=>new[]{"Canal","Bell tower","Market","Cross tide",second==0?"Leave map":"Leave "+Tokens[(third+1)%3]},
            1 when Meeting=>new[]{LeftClue[CityPage],plan>1?ReturnTask[CityPage]:"",RightClue[CityPage],"Rewind","Leave trail"},
            1=>new[]{"Canal","Bell tower","Market","Rewind",second==1?"Find "+Resident:""},
            2=>new[]{"Keep future","Rewind",futures>0?"Compare":"",LiveTide!=0?"Timelines":"",lastFerry<0?"Resume ferry":"Last ferry"},
            _=>new[]{"Previous","Next","Proposal",HasAccount(FutureSeen,1)?StreetAccount==1?"Original":"West lane":"",
                HasAccount(FutureSeen,2)?StreetAccount==2?"Original":"East lane":""}
        };
        void Leaf(int delta)
        {
            for(int i=0;i<9;i++)
            {
                choice=(choice%9+delta+9)%9;
                if(HasFuture(choice))return;
            }
        }
        bool CityAction(int key)
        {
            if(FerryOpen)return FerryAction(key);
            if(phase==0)
            {
                if(key<3)first=key;
                else if(key==3)phase=1;
                else
                {
                    third=second==0?0:Cycle(third);
                    second=1;
                    Report="The "+Tokens[third]+" is behind the bell. Open a gate before leaving.";
                }
                return true;
            }
            if(phase==1)
            {
                if(key==3){phase=plan=choice=0;return true;}
                if(key==4)
                {
                    plan=Meeting?0:1+Bridge(first);
                    Report=FindStreet();
                    return true;
                }
                if(Meeting)
                {
                    if(key!=1)
                    {
                        plan=key==0?2:3;
                        Report=FindStreet();
                        return true;
                    }
                    if(plan<2)return false;
                }
                else if(second==0 || key!=first)return Retry(FindStreet());
                phase=2;
                Report=CityDetail;
                return true;
            }
            if(phase==3)
            {
                if(key==2){phase=2;choice=0;Report=CityDetail;}
                else if(key>=3)choice=FutureSeen+(StreetAccount==key-2?0:(key-2)*9);
                else Leaf(key==0?-1:1);
                return true;
            }
            if(key==4){lastFerry=lastFerry<0?-lastFerry:1;return true;}
            if(key==1){phase=choice=plan=lastFerry=0;return true;}
            if(key==3){browseTide=currentTide+1;return true;}
            if(key==2 && futures!=0)
            {
                phase=3;
                choice=latest==0?8:latest-1;
                if(!HasFuture(choice) || choice==CityPage)Leaf(1);
                return true;
            }
            int side=StreetAccount;
            bool fresh=!HasAccount(CityPage,side);
            latest=CityPage+1;
            futures|=1<<CityPage;
            visited|=1<<(leg%3*3+first);
            if(side!=0)visited|=1<<(CityPage+side*9);
            bool bridge=Letter==CityPage+9*side;
            AppendTide(CityPage+9*side);
            if(OnCourse && side!=0 && latest==Brief)MeetRequest();
            plan=0;
            if(leg+1==Span)frames=side;
            return Complete(Heirs[CityPage]+(bridge?" restored a bridge.":fresh?" added to the archive.":" already has a page.")+
                "   ·   "+SavedStreets+" residents   ·   "+SavedAccounts+" lane stories");
        }
    }
}
