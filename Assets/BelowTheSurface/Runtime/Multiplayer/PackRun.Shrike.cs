namespace BelowTheSurface.Multiplayer
{
    internal sealed partial class PackRun
    {
        public int station,stations,signals;
        // The follow-up takes place at the survivor's chair, before lighting
        // the lens. Statements are reconstructed from this watch's seed.
        public int inquiry,answers,watchCrew;
        public bool plotHint;
        // Positive values select an answering lamp and remember the first
        // vessel brought in. Negative values stage the lead crew for tonight.
        // Only fitting the tower writes their berth into its permanent log.
        public int convoy;
        internal bool OnConvoy=>game==5 && convoy>0;
        internal int LeadBoat=>(convoy-1)/3;
        internal int LitBoat=>(convoy-1)%3;
        int DutyShift=>7+2*ReefPost;
        internal int BerthAid=>visited>>DutyShift&3;
        internal int Tender=>convoy<0?-convoy:BerthAid;
        bool ConvoySane=>game!=5?convoy==0:
            convoy is >=-2 and <=9 && (convoy==0 || !done && (phase>0 || Interviewed) &&
                (convoy<0 || phase==0 && inquiry==0 && ConvoyRole(LitBoat)!=LeadBoat)) &&
            ((visited>>7)==0 || stations!=0 && signals!=0 &&
                (visited>>7&3)!=3 && (visited>>9&3)!=3 && (visited>>11&3)!=3);
        static readonly string[] CallSigns={"Lark","Petal","Fin","Piper","Cairn","Wisp","Dusk","Wool","Oar"};
        static readonly string[] HarborRules={"Add one tap, wrapping 3 to 1.","Subtract one tap, wrapping 1 to 3.","Mirror the taps. Both counts total 4."};
        static readonly string[] ConvoyHelp={"","Pilot leads the helm and lines up the dive.","Diver sets depth and rules out one pipe."};
        // The survivor knows the local challenge and reply. Two boats can
        // answer it. The third lamp is the reef. After the first boat docks
        // the two remaining signals cross in the wash.
        internal int ConvoyRole(int lane)=>1+(lane+Roll(26)+leg+ReefPost+(LeadBoat>0?1:0))%3;
        internal int SendCount(int lane)=>1+(Roll(27)+lane+LeadBoat+Style)%3;
        internal int ReplyCount(int lane)
        {
            int send=SendCount(lane);
            int answer=ReefPost==0?1+send%3:ReefPost==1?1+(send+1)%3:4-send;
            return ConvoyRole(lane)==3?1+answer%3:answer;
        }
        string ConvoyName(int lane)=>CallSigns[3*ReefPost+(lane+leg+round+(LeadBoat>0?1:0))%3];
        int PromisedCrew(int lane)=>ConvoyRole(lane)==3?1+Roll(25)%2:ConvoyRole(lane);
        string ConvoyStatus()
        {
            string Pair(int i)=>ConvoyRole(i)==LeadBoat?"Docked":ConvoyName(i)+" "+SendCount(i)+" / "+ReplyCount(i);
            return Pair(0)+"   ·   "+Pair(1)+"   ·   "+Pair(2);
        }
        string ConvoyGuide()=>HarborRules[ReefPost]+" "+(LeadBoat==0?"Guide either true reply first.":"The lamps crossed. Find the second true reply.");
        string[] ConvoyKeys()
        {
            string Look(int lane)=>ConvoyRole(lane)==LeadBoat?"":ConvoyName(lane);
            return new[]{Look(0),Look(1),Look(2),"Guide in","Back"};
        }
        bool ConvoyAction(int key)
        {
            if(key==4){convoy=0;Report="The vessels stand by offshore. The station is ready.";return true;}
            if(key<3){convoy=1+LeadBoat*3+key;return true;}
            int role=ConvoyRole(LitBoat);
            if(role==3)return Retry("That lamp belongs to the reef. Compare both counts before guiding a ship.");
            if(LeadBoat==0)
            {
                convoy=1+role*3;
                if(ConvoyRole(0)==role)convoy++;
                Report="First vessel in. The other two lights change bearings.";
            }
            else
            {
                convoy=-LeadBoat;
                Report="Both vessels safe. "+ConvoyHelp[Tender];
            }
            return true;
        }
        internal int LaunchLane=>Roll(14);
        internal int FirstTurn=>(LaunchLane+1+Roll(15)%2)%3;
        internal int LastTurn=>(FirstTurn+1+Roll(16)%2)%3;
        // The low nine journal bits belong to the original passage record.
        // Both aids can be recorded at a tower, but only one travels per watch.
        int CrewShift=>9+2*ReefPost;
        internal int SavedCrew=>(journal>>CrewShift)&3;
        bool InquirySane=>journal is >=0 and <32768 && watchCrew is >=0 and <=2 &&
            (journal<512 || station!=0 && signals!=0) && (!plotHint || inquiry is 5 or 6) &&
            (watchCrew==0 || !done && (phase>=4 || Interviewed)) &&
            (inquiry==0?answers==0:
                phase==0 && !done && second==2 && Interviewed && answers is >=0 and <8 && (inquiry switch
                {
                    1=>answers==0,
                    2 or 3 or 4=>(answers&(1<<(inquiry-2)))!=0,
                    5 or 6 or 7=>answers==7,
                    8=>answers==0 && SavedCrew!=0,
                    _=>false
                }));
        static string LaneChange(int from,int to)=>System.Math.Abs(to-from)+(to>from?" starboard":" port");
        string WatchAid=>watchCrew==1?"   ·   Line":watchCrew==2?"   ·   Anchor":"";
        string Statement()=>inquiry switch
        {
            1=>SavedCrew==0?"Ask about all three legs, then plot the survivor's escape.":"Ask for the route or recall help you earned here.",
            2=>"We slipped out from "+Water[LaunchLane]+". The lamp was behind us.",
            3=>"The first wave threw us "+LaneChange(LaunchLane,FirstTurn)+". I nearly lost the oar.",
            4=>"At the last turn we pulled "+LaneChange(FirstTurn,LastTurn)+". That's where you found us.",
            5 or 6 when plotHint=>"Off course. From "+Water[inquiry==5?LaunchLane:FirstTurn]+", move "+
                (inquiry==5?LaneChange(LaunchLane,FirstTurn):LaneChange(FirstTurn,LastTurn))+" to "+Water[inquiry==5?FirstTurn:LastTurn]+".",
            5 or 6=>"From "+Water[LaunchLane]+", "+LaneChange(LaunchLane,FirstTurn)+", then "+LaneChange(FirstTurn,LastTurn)+". Mark the "+(inquiry==5?"first":"last")+" turn.",
            _=>"Line retraces our route or finds the dive lane. Anchor stops drift or sets dive depth."
        };
        string[] InterviewKeys()
        {
            if(inquiry<5)return new[]{"Launch","First turn","Last turn",answers==7?"Plot":inquiry==1 && SavedCrew!=0?"Recall":"","Back"};
            if(inquiry<7)return new[]{"Port","Centre","Starboard","Review","Back"};
            return new[]{inquiry==7 || (SavedCrew&1)!=0?"Lifeline":"",inquiry==7 || (SavedCrew&2)!=0?"Sea anchor":"","",inquiry==8?"Ask again":"","Back"};
        }
        bool FollowUp(int key)
        {
            plotHint=false;
            if(key==4){inquiry=answers=0;second=0;return true;}
            if(inquiry<=4)
            {
                if(key<3){inquiry=2+key;answers|=1<<key;}
                else inquiry=answers==7?5:8;
            }
            else if(key==3)inquiry=answers==0?1:2;
            else if(inquiry<=6)
            {
                if(key!=(inquiry==5?FirstTurn:LastTurn))
                {
                    plotHint=true;
                    return Retry("That mark is outside our route. Trace the turn again.");
                }
                inquiry++;
            }
            else
            {
                watchCrew=key+1;
                inquiry=answers=second=0;
                Report=watchCrew==1?"The survivor fastens a lifeline along the route.":"The boat carries a sea anchor.";
            }
            return true;
        }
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
        // 3..5 their logs, 6 closes the optional descent for this watch only,
        // and 7..12 hold one returning tender per post. Trial replay clears all.
        const int TraceClosed=64;
        internal int ReefPost=>((passage!=0 || outing!=0?Destination:Type+round)+(done?Span-1:leg))%3;
        internal string ReefTitle=>KeeperSites[ReefPost];
        internal bool HasKeeper(int site)=>(visited&(1<<site))!=0;
        internal bool HasLog(int site)=>(visited&(8<<site))!=0;
        internal bool Traced=>(visited&TraceClosed)!=0;
        bool TraceSane=>(visited&~8191)==0 && ((visited>>3)&7&~visited)==0 &&
            (!Traced || phase==4 && HasKeeper(ReefPost)) &&
            (phase<4 || (signals&(1<<CallCode))!=0) &&
            (phase!=5 || second<=1 && choice==3) &&
            (phase!=6 || choice<=2 && first+second+choice==3);
        internal bool BeaconSane=>!ConvoySane?false:game!=5?station==0 && stations==0 && signals==0 && watchCrew==0 && answers==0 && inquiry==0 && !plotHint:
            station is >=0 and <=3 && stations is >=0 and <=7 && signals is >=0 and <=15 && phase is >=0 and <=6 &&
            (station==0 || (stations&(1<<(station-1)))!=0) && choice<=3 &&
            (!done || phase==0) && TraceSane && InquirySane;
        internal bool StationPermit(bool owner)=>game!=5 || phase!=4 || owner;
        internal bool Repaired=>(choice&1)!=0;
        internal bool Interviewed=>(choice&2)!=0;
        internal bool FalseAlarm=>Exact!=2;
        internal int Dial=>(Signal+Layout)%3;
        internal int Buoy(int index)=>watchCrew==1?(index==0?LastTurn:index==1?FirstTurn:LaunchLane):(Roll(5+index)+Layout+index)%3;
        internal int EchoDepth=>Roll(6);
        internal int EchoLane=>watchCrew==1?LastTurn:(Channel+Style)%3;
        internal string StationName=>Fixtures[station];
        internal bool HoldChart=>phase==1 && third==1;
        internal int CallCode=>FalseAlarm?1+Mismatch:0;
        // The heading is the helm setting before the lateral set. The gap is
        // where the ship passes. The reef wall shelters the outside lane.
        internal int ReefSet(int i)
        {
            if(watchCrew==2)return 0;
            int set=ReefPost==0?0:ReefPost==1?-1:1;
            return Buoy(i)+set is <0 or >2?0:set;
        }
        internal int ReefGap(int i)=>Buoy(i)+ReefSet(i);
        string HelmGuide()
        {
            int set=ReefSet(second);
            string water=set==0?"Slack water":set<0?"Set one lane to port":"Set one lane to starboard";
            string hint=third!=0 || HasKeeper(1) || watchCrew==1 || Tender==1?"   ·   Steer "+Water[Buoy(second)]:"";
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
            0 when OnConvoy=>ConvoyStatus(),
            0 when inquiry!=0=>ReefTitle+"   ·   "+(inquiry<=4?"Survivor   ·   "+Inventory.HarborLog.Bits(answers)+" / 3 clues":
                inquiry<=6?"Plot the escape   ·   "+(inquiry-4)+" / 2":inquiry==7?"Choose one aid":"Recall a local aid"),
            0=>ReefTitle+"   ·   "+Fixtures[station]+"   ·   Lens "+(first+1)+"   ·   "+(Repaired?"Clean":"Salted")+WatchAid,
            1=>ReefTitle+"   ·   Chart "+BearingCode(Bearing)+"   /   Call "+BearingCode(Aspect)+(HoldChart?"   ·   Held":"")+WatchAid,
            2=>ReefTitle+"   ·   Buoy "+(second+1)+" of 3   ·   Bow "+Water[first]+WatchAid,
            3=>ReefTitle+"   ·   Probe "+Water[first]+"   ·   "+((second+1)*6)+" m"+WatchAid,
            5=>"Sent "+TapCode+"   /   "+(second==0?"Listen to a pipe":Water[first]+" replies "+PipeCode(first)),
            6=>"Lift tanks   ·   A "+first+"   /   B "+second+"   /   C "+choice+"   ·   "+TraceTarget,
            _=>(Traced?TraceResult:FalseAlarm?"Colony found":"Crew ashore")+"   ·   Fit "+Fixtures[first+1]
        };
        string WatchGuide()=>phase switch
        {
            0 when OnConvoy=>ConvoyGuide(),
            0 when inquiry!=0=>Statement(),
            0=>!Repaired?"Clean the lens. Turn to mark "+(Dial+1)+" and talk to the survivor.":
                !Interviewed?"Interview the survivor before lighting the tower.":
                first!=Dial?"Turn the lens to mark "+(Dial+1)+".":"Light the tower to begin the night watch.",
            1=>station==1 && FalseAlarm?"Red glass isolates mark "+(Mismatch+1)+". Which reading differs?":
                "Read bearing, timing, reflection. Name the wrong mark or rescue on an exact match.",
            2=>HelmGuide(),
            3=>"Find the second lamp at "+Water[EchoLane]+"   ·   "+((EchoDepth+1)*6)+" m. Read it up close.",
            5 when Tender==2=>AnswerRules[ReefPost]+" Diver rules out "+Water[(AnswerPipe+1)%3]+". Listen, then connect.",
            5=>AnswerRules[ReefPost]+" Listen left to right. Connect to the correct reply.",
            6=>LiftLevel?"Tanks level. Raise the sling.":"Move one air unit per valve. Level all three at 1 before lifting.",
            _=>RefitGuide()
        };
        string WatchDetail=>phase switch
        {
            0 when OnConvoy=>ConvoyName(LitBoat)+"   ·   "+(PromisedCrew(LitBoat)==1?"Offers a pilot":"Offers a diver")+
                (LeadBoat==0?". First in serves this watch.":". Lead vessel sets the crew."),
            0 when inquiry!=0=>Statement(),
            0 when Tender!=0=>ConvoyHelp[Tender],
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
            0 when OnConvoy=>ConvoyKeys(),
            0 when inquiry!=0=>InterviewKeys(),
            0=>new[]{"Turn lens","Clean",Interviewed?"Follow up":"Interview",Interviewed && convoy==0?"Convoy":"Station","Light"},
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
            if(OnConvoy)return ConvoyAction(key);
            if(phase>=5)return TraceAction(key);
            if(phase==0)
            {
                if(inquiry!=0)return FollowUp(key);
                if(key==0){first=Cycle(first);second=1;}
                else if(key==1){choice|=1;second=1;if(HasKeeper(0))first=Dial;}
                else if(key==2 && Interviewed){inquiry=1;second=2;}
                else if(key==2){choice|=2;second=2;Report=Witnesses[Mismatch];}
                else if(key==3 && Interviewed && convoy==0){second=0;convoy=2;}
                else if(key==3){second=0;Report=HasLog(ReefPost)?KeeperLogs[ReefPost]:HasKeeper(ReefPost)?CrewNotes[ReefPost]:KeeperBook;}
                else if(!Repaired || !Interviewed || first!=Dial)return Retry(WatchGuide());
                else {phase=1;first=second=third=0;}
                return true;
            }
            if(phase==1)
            {
                if(key==4){third=third==1?0:1;return true;}
                if(key==3 && !FalseAlarm){phase=2;first=Tender==1?Buoy(0):watchCrew==1?LastTurn:1;second=third=0;return true;}
                if(key==Mismatch && FalseAlarm)
                {
                    phase=3;first=HasKeeper(2) || watchCrew==1 || Tender==1?EchoLane:1;
                    third=0;second=station==3 || watchCrew==2 || Tender==2?EchoDepth:0;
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
                second++;third=0;
                if(Tender==1)first=Buoy(second);
                return true;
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
            if(watchCrew!=0)journal|=watchCrew<<CrewShift;
            if(convoy<0)visited=(visited&~(3<<DutyShift))|(-convoy<<DutyShift);
            convoy=0;
            watchCrew=0;
            visited&=~TraceClosed;
            return Complete(StationName+" fitted. "+KeeperBook);
        }
    }
}
