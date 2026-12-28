namespace BelowTheSurface.Multiplayer
{
    internal sealed partial class PackRun
    {
        public int station,stations,signals;
        static readonly string[] Fixtures={"Oil lamp","Red glass","Foghorn","Depth line"};
        static readonly string[] Digits={"Bearing","Timing","Reflection"};
        static readonly string[] KeeperSites={"Black Reef","Toll Arch","Needle Point"};
        static readonly string[] Lookouts={"Ira","Nell","Kit"};
        static readonly string[] Witnesses={
            "The cliffs hid the tower. I kept the light on my left even when I turned.",
            "We counted flashes between waves. The one under the keel always came early.",
            "Two lights crossed the rail. Only the higher one left a path across the water."
        };
        static readonly string[] CrewNotes={
            "Ira came ashore with the lens key. Cleaning now sets the mark.",
            "Nell came ashore with the pilot book. She calls the helm through crosscurrents.",
            "Kit came ashore with a sounding line. Dives now start over the source."
        };
        static readonly string[] KeeperLogs={
            "Ira's log · A hatchling copies the beam long before it can swim.",
            "Nell's log · The arch magnifies the taps. A whole reef answers the first one.",
            "Kit's log · The young lamps follow our keel until they reach the nursery."
        };
        static readonly string[] AnswerRules={"Reverse the taps.","Move the last tap to the front.","Swap the first two taps."};
        // Lantern Keepers owns its visited mask. Bits 0..2 are the rescued staff,
        // 3..5 their logs, and 6 closes the optional descent for this watch only.
        // Old saves have zero here. The existing trial reset clears all seven bits.
        const int TraceClosed=64;
        internal int ReefPost=>((passage!=0 || outing!=0?Destination:Type+round)+(done?Span-1:leg))%3;
        internal string ReefTitle=>KeeperSites[ReefPost];
        internal bool HasKeeper(int site)=>(visited&(1<<site))!=0;
        internal bool HasLog(int site)=>(visited&(8<<site))!=0;
        internal bool Traced=>(visited&TraceClosed)!=0;
        bool TraceSane=>(visited&~127)==0 && ((visited>>3)&7&~visited)==0 &&
            (!Traced || phase==4 && HasKeeper(ReefPost)) &&
            (phase<4 || (signals&(1<<CallCode))!=0) &&
            (phase!=5 || second<=1 && choice==3) &&
            (phase!=6 || choice<=2 && first+second+choice==3);
        internal bool BeaconSane=>game!=5?station==0 && stations==0 && signals==0:
            station is >=0 and <=3 && stations is >=0 and <=7 && signals is >=0 and <=15 && phase is >=0 and <=6 &&
            (station==0 || (stations&(1<<(station-1)))!=0) && choice<=3 &&
            (!done || phase==0) && TraceSane;
        internal bool StationPermit(bool owner)=>game!=5 || phase!=4 || owner;
        internal bool Repaired=>(choice&1)!=0;
        internal bool Interviewed=>(choice&2)!=0;
        internal bool FalseAlarm=>Exact!=2;
        internal int Dial=>(Signal+Layout)%3;
        internal int Buoy(int index)=>(Roll(5+index)+Layout+index)%3;
        internal int EchoDepth=>Roll(6);
        internal int EchoLane=>(Channel+Style)%3;
        internal string StationName=>Fixtures[station];
        internal bool HoldChart=>phase==1 && third==1;
        internal int CallCode=>FalseAlarm?1+Mismatch:0;
        // The heading is the helm setting before the lateral set. The gap is
        // where the ship passes. The reef wall shelters the outside lane.
        internal int ReefSet(int i)
        {
            int set=ReefPost==0?0:ReefPost==1?-1:1;
            return Buoy(i)+set is <0 or >2?0:set;
        }
        internal int ReefGap(int i)=>Buoy(i)+ReefSet(i);
        string HelmGuide()
        {
            int set=ReefSet(second);
            string water=set==0?"Slack water":set<0?"Set one lane to port":"Set one lane to starboard";
            string hint=third!=0 || HasKeeper(1)?"   ·   Steer "+Water[Buoy(second)]:"";
            return water+"   ·   Gap "+Water[ReefGap(second)]+hint+
                (station==2 && second<2?"   ·   Next helm "+Water[Buoy(second+1)]:"");
        }
        string RefitGuide()
        {
            string aid=first==0?"Glass singles out a false mark.":first==1?"Horn calls the next heading.":"Line sets dive depth.";
            return aid+(Traced?" Captain, fit and sail.":" Captain, sail or trace the taps below.");
        }
        string WatchStatus()=>phase switch
        {
            0=>ReefTitle+"   ·   "+Fixtures[station]+"   ·   Lens "+(first+1)+"   ·   "+(Repaired?"Clean":"Salted"),
            1=>ReefTitle+"   ·   Chart "+BearingCode(Bearing)+"   /   Call "+BearingCode(Aspect)+(HoldChart?"   ·   Held":""),
            2=>ReefTitle+"   ·   Buoy "+(second+1)+" of 3   ·   Bow "+Water[first],
            3=>ReefTitle+"   ·   Probe "+Water[first]+"   ·   "+((second+1)*6)+" m",
            5=>"Sent "+TapCode+"   /   "+(second==0?"Listen to a pipe":Water[first]+" replies "+PipeCode(first)),
            6=>"Lift tanks   ·   A "+first+"   /   B "+second+"   /   C "+choice+"   ·   "+TraceTarget,
            _=>(Traced?TraceResult:FalseAlarm?"Colony found":"Crew ashore")+"   ·   Fit "+Fixtures[first+1]
        };
        string WatchGuide()=>phase switch
        {
            0=>!Repaired?"Clean the lens. Turn to mark "+(Dial+1)+" and talk to the survivor.":
                !Interviewed?"Interview the survivor before lighting the tower.":
                first!=Dial?"Turn the lens to mark "+(Dial+1)+".":"Light the tower to begin the night watch.",
            1=>station==1 && FalseAlarm?"Red glass isolates mark "+(Mismatch+1)+". Which reading differs?":
                "Read bearing, timing, reflection. Name the wrong mark or rescue on an exact match.",
            2=>HelmGuide(),
            3=>"Find the second lamp at "+Water[EchoLane]+"   ·   "+((EchoDepth+1)*6)+" m. Read it up close.",
            5=>AnswerRules[ReefPost]+" Listen left to right. Connect to the correct reply.",
            6=>LiftLevel?"Tanks level. Raise the sling.":"Move one air unit per valve. Level all three at 1 before lifting.",
            _=>RefitGuide()
        };
        string WatchDetail=>phase switch
        {
            0=>Interviewed?Witnesses[Mismatch]:"Listen for a second signal after the watch.",
            1=>"Freeze to compare the marks. Replay starts at the first flash.",
            2=>"Allow for drift before advancing. Sound buoy asks the lookout for a heading.",
            3=>"The light organs under the reef answer the tower.",
            5=>TraceTarget+"   ·   The two other pipes carry imitations from the reef.",
            6=>"A feeds B. B feeds C. C feeds A. An empty tank cannot give air.",
            _=>KeeperBook
        };
        string KeeperBook=>Inventory.HarborLog.Bits(visited&7)+" / 3 keepers   ·   "+
            Inventory.HarborLog.Bits((visited>>3)&7)+" / 3 logs   ·   "+Inventory.HarborLog.Bits(signals)+" / 4 patterns";
        string[] WatchControls()=>phase switch
        {
            0=>new[]{"Turn lens","Clean","Interview","Station","Light"},
            1=>new[]{Digits[0],Digits[1],Digits[2],"Rescue",HoldChart?"Replay":"Freeze"},
            2=>new[]{"Port","Centre","Starboard","Advance","Sound buoy"},
            3=>new[]{"Left","Right","Deeper","Rise","Read light"},
            5=>new[]{"Port","Centre","Starboard","Connect","Surface"},
            6=>new[]{"A to B","B to C","C to A","Lift","Surface"},
            _=>new[]{"Red glass","Foghorn","Depth line","Fit & sail",Traced?"":"Trace taps"}
        };

        // An unambiguous challenge always has three different counts. Each
        // pipe uses a different permutation. The local call book stays constant
        // for both visits, even when the colony or correct pipe moves.
        internal int AnswerPipe=>(Roll(12)+Style+ReefPost)%3;
        int Tap(int i)=>1+(Roll(10)+i*(1+(leg+round+Layout)%2))%3;
        internal string TapCode=>Tap(0)+" "+Tap(1)+" "+Tap(2);
        internal int PipeTap(int pipe,int index)
        {
            int rule=(ReefPost+pipe-AnswerPipe+3)%3;
            return Tap(rule==0?2-index:rule==1?(index+2)%3:index==2?2:1-index);
        }
        internal string PipeCode(int pipe)=>PipeTap(pipe,0)+" "+PipeTap(pipe,1)+" "+PipeTap(pipe,2);
        internal bool LiftLevel=>first==1 && second==1 && choice==1;
        string TraceTarget=>!HasKeeper(ReefPost)?Lookouts[ReefPost]+" in the gallery":
            !HasLog(ReefPost)?Lookouts[ReefPost]+"'s log":"Research buoy";
        string TraceResult=>second==2?"Buoy aboard":HasLog(ReefPost)?"Archive aboard":Lookouts[ReefPost]+" safe";
        bool BackOnDeck(string text)
        {
            first=third;phase=4;choice=3;second=third=0;
            Report=text;
            return true;
        }
        bool TraceAction(int key)
        {
            if(key==4)return BackOnDeck("The sling is stowed. You can try the same signal again.");
            if(phase==5)
            {
                if(key<3){first=key;second=1;return true;}
                if(second==0)return Retry("Listen to a pipe before connecting.");
                if(first!=AnswerPipe)return Retry("Only a colony answers here. "+AnswerRules[ReefPost]);
                phase=6;
                first=Roll(11);
                second=(first+1+Style%2)%3;
                choice=3-first-second;
                return true;
            }
            if(key<3)
            {
                int from=key==0?first:key==1?second:choice;
                int to=key==0?second:key==1?choice:first;
                if(from==0 || to==2)return Retry(from==0?"The feed tank is empty.":"The receiving tank is full.");
                if(key==0){first--;second++;}
                else if(key==1){second--;choice++;}
                else {choice--;first++;}
                return true;
            }
            if(!LiftLevel)return Retry("An uneven sling will tip. Balance each tank at 1.");
            string message;
            bool recoveredBuoy=HasLog(ReefPost);
            if(!HasKeeper(ReefPost))
            {
                visited|=1<<ReefPost;
                message=CrewNotes[ReefPost];
            }
            else if(!HasLog(ReefPost))
            {
                visited|=8<<ReefPost;
                message=KeeperLogs[ReefPost];
            }
            else message="Research buoy aboard. The keeper sends the observations to the coast.";
            visited|=TraceClosed;
            score+=5;
            BackOnDeck(message);
            if(recoveredBuoy)second=2;
            return true;
        }
        bool NightComplete()
        {
            signals|=1<<CallCode;
            phase=4;first=second=third=0;
            Report=(FalseAlarm?"The colony echoes the lamp. ":"The crew is ashore. ")+"Three pipes are tapping. "+TraceTarget+".";
            return true;
        }
        bool WatchAction(int key)
        {
            if(phase>=5)return TraceAction(key);
            if(phase==0)
            {
                if(key==0){first=Cycle(first);second=1;}
                else if(key==1){choice|=1;second=1;if(HasKeeper(0))first=Dial;}
                else if(key==2){choice|=2;second=2;Report=Witnesses[Mismatch];}
                else if(key==3){second=0;Report=HasLog(ReefPost)?KeeperLogs[ReefPost]:HasKeeper(ReefPost)?CrewNotes[ReefPost]:KeeperBook;}
                else if(!Repaired || !Interviewed || first!=Dial)return Retry(WatchGuide());
                else {phase=1;first=second=third=0;}
                return true;
            }
            if(phase==1)
            {
                if(key==4){third=third==1?0:1;return true;}
                if(key==3 && !FalseAlarm){phase=2;first=1;second=third=0;return true;}
                if(key==Mismatch && FalseAlarm)
                {
                    phase=3;first=HasKeeper(2)?EchoLane:1;third=0;second=station==3?EchoDepth:0;
                    return true;
                }
                return Retry("Check the three marks. The ship is still holding beyond the reef.");
            }
            if(phase==2)
            {
                if(key<3){first=key;return true;}
                if(key==4){third=1;Report="Lookout   ·   Heading "+Water[Buoy(second)]+" before the current.";return true;}
                if(first!=Buoy(second))return Retry("Breakers ahead. Sound the buoy for a heading.");
                if(second==2)return NightComplete();
                second++;third=0;return true;
            }
            if(phase==3)
            {
                if(key<2)first=System.Math.Clamp(first+(key==0?-1:1),0,2);
                else if(key<4)second=System.Math.Clamp(second+(key==2?1:-1),0,2);
                else if(first==EchoLane && second==EchoDepth)return NightComplete();
                else return Retry("Too much scatter. Line up with the ring and match its depth.");
                return true;
            }
            if(key<3){first=key;return true;}
            if(key==4)
            {
                phase=5;third=first;first=1;second=0;choice=3;
                return true;
            }
            station=first+1;stations|=1<<first;
            if(OnCourse && Traced && ReefPost==Destination && first==Request)MeetRequest();
            visited&=~TraceClosed;
            return Complete(StationName+" fitted. "+KeeperBook);
        }
    }
}
