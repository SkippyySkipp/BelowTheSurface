namespace BelowTheSurface.Multiplayer
{
    internal sealed partial class PackRun
    {
        public int clinic,entry;
        public int foldIndex,brookNotes;
        // Zero is the original direct treatment. Beats 1..3 are still
        // cancellable, 4 follows the animal until the calf surfaces.
        public int careBeat,careRig;
        public bool careHint;
        // The calf can show the survey launch two quiet gaps before the
        // escort. Keep the helm strokes so a resumed dive has the same
        // moving current, position and unvisited gap. No clock dependency.
        public int eddyRun;
        internal bool InNursery=>game==4 && eddyRun>0;
        internal bool KnowsNursery(int page)=>Recorded(page) && (visited&(1<<page))!=0;
        internal struct NurseryPosition { public int x,y,strokes,found; }
        const int StrokeLimit=12;
        internal int QuietLane(int found)=>2*((Layout+leg+Patient+found)%2);
        internal int QuietDepth(int found)=>(Remedy+Style+found+Patient)%3;
        static readonly string[] Swells={"Fans lift one level","Exhale drops one level","Spiral rolls clockwise"};
        static readonly string[] Hollows={"Milkweed cove","The long hush","Compass pool"};
        bool PlotNursery(out NurseryPosition pos)
        {
            pos=new NurseryPosition{x=1,y=1};
            if(eddyRun is 0 or <=-33554432 or >=33554432)return false;
            int moves=System.Math.Abs(eddyRun),bits=0;
            for(int n=moves;n>1;n>>=2)
            {
                if(n<4)return false;
                bits+=2;
            }
            for(int shift=bits-2;shift>=0;shift-=2)
            {
                if(pos.found==2)return false;
                int key=(moves>>shift)&3;
                pos.x=System.Math.Clamp(pos.x+(key==0?-1:key==1?1:0),0,2);
                pos.y=System.Math.Clamp(pos.y+(key==3?-1:key==2?1:0),0,2);
                pos.strokes++;
                bool Arrived(int x,int y,int gap)=>x==QuietLane(gap) && y==QuietDepth(gap);
                // A gap protects the launch from the pulse that would
                // otherwise push it onward. A pulse can also carry it in.
                if(!Arrived(pos.x,pos.y,pos.found) && pos.strokes%3==0)
                {
                    if(Patient==2)(pos.x,pos.y)=(pos.y,2-pos.x);
                    else pos.y=System.Math.Clamp(pos.y+(Patient==0?1:-1),0,2);
                }
                if(Arrived(pos.x,pos.y,pos.found))pos.found++;
            }
            return true;
        }
        internal NurseryPosition CalfPosition{get{PlotNursery(out var pos);return pos;}}
        bool NurserySane=>game!=4?eddyRun==0:
            (visited&~clinic)==0 && (eddyRun==0 || !done && PlotNursery(out var pos) &&
                (eddyRun>0?phase==3 && pos.found<2 && pos.strokes<StrokeLimit:phase==5 && pos.found==2));
        string NurseryStatus()
        {
            var pos=CalfPosition;
            return Hollows[Patient]+"   ·   "+Water[pos.x]+" / "+Levels[pos.y]+"   ·   "+(StrokeLimit-pos.strokes)+" strokes left";
        }
        string NurseryGuide()
        {
            var pos=CalfPosition;
            int n=3-pos.strokes%3;
            return "Gap "+(pos.found+1)+" / 2   ·   "+Water[QuietLane(pos.found)]+" "+Levels[QuietDepth(pos.found)]+
                "   ·   "+Swells[Patient]+(n==1?" next":" in "+n);
        }
        bool NurseryAction(int key)
        {
            if(key==4){eddyRun=0;Report="You return to the mouth. The calf is still with you.";return true;}
            eddyRun=eddyRun*4+key;
            var pos=CalfPosition;
            if(pos.found==2)
            {
                eddyRun=-eddyRun;
                BeginEscort();
                Report="The calf reveals a third ring. Record a fold there and line up with the next current.";
            }
            else if(pos.strokes==StrokeLimit)
            {
                eddyRun=1;
                return Retry("The swell washed you back. Try again or return through the mouth.");
            }
            return true;
        }
        void BeginEscort()
        {
            phase=5;foldIndex=0;first=ExitLane;second=1;
            TrackPulse();
            Report="Guide the calf. Ride the current or explore a sheltered fold.";
        }
        static readonly string[] CareGear={"Listening cup","Twin array","Wide reflector"};
        static readonly string[] CareRoles={
            "Cup tracks the current's lane. Set depth or turn for the shelter.",
            "Array tracks the shelter's lane. Set depth or turn for the current.",
            "Reflector tracks current depth. Steer across or dive for the shelter."
        };
        bool CareSane=>careRig is >=0 and <=3 && (careRig==0 || phase==2 && careBeat==0) &&
            (!careHint || careBeat is >=1 and <=3) &&
            (phase!=2 || careRig==0 && careBeat==0 || Attuned) &&
            (careBeat switch {0=>true,1 or 2 or 3=>phase==2,4=>phase is 3 or 5,_=>false}) &&
            ((journal>>9)&~clinic)==0;
        internal bool HeardPulse(int page)=>Recorded(page) && (journal&(1<<(9+page)))!=0;
        internal int PulseLane
        {
            get
            {
                int lane=(Roll(15)+Patient)%3;
                for(int beat=2;beat<=careBeat;beat++)lane=(lane+1+Roll(14+beat)%2)%3;
                return lane;
            }
        }
        string PulseReading()
        {
            int lane=PulseLane;
            if(careHint)return "Listen for the calf at "+Water[lane]+". Answer there, or hide the hint.";
            int near=(lane+1+Roll(20+careBeat)%2)%3;
            int far=3-lane-near;
            if(Patient==0)return "Feeding fans at "+Water[near]+" and "+Water[far]+". Answer in the quiet lane.";
            if(Patient==1)
            {
                int solo=Roll(11+careBeat);
                return "Calls   "+Water[solo==0?lane:near]+" / "+Water[solo==1?lane:near]+" / "+Water[solo==2?lane:near]+". Return the single call.";
            }
            // The spiral rolls a point clockwise around the centre. Depth
            // (floor..roof) becomes lateral position (port..starboard).
            return "Spiral at "+Levels[lane]+". Turn clockwise. Floor goes port, roof starboard.";
        }
        bool PulseAction(int key)
        {
            if(key==4){careBeat=0;careHint=false;Report="The calf waits. You can still treat the symptoms.";return true;}
            if(key==3){careHint=!careHint;return true;}
            if(key!=PulseLane)
            {
                // The station displays Guide, not transient Report. Keep
                // the clue visible across reconnection until answered.
                careHint=true;
                return Retry("The caller waits. Listen to the same beat again.");
            }
            careHint=false;
            if(++careBeat==4)
            {
                phase=3;
                Report=Patient==0?"The baleen opens in time with the calf.":Patient==1?
                    "The echoes stop. The calf answers you alone.":"The diver rolls aside, opening a shortcut to its calf.";
            }
            return true;
        }
        void TrackPulse()
        {
            if(careBeat!=4)return;
            if(Type==2)second=JetLevel;
            else first=Type==1 && HasAlcove?CoveLane:JetLane;
        }
        internal bool Escort=>game==4 && !done && phase==5;
        internal int FoldCount=>3+Patient;
        static readonly string[] Chambers={
            "Strainer garden","Green creek","Sun gate",
            "First fan","Hush pool","Bellows","Nursery",
            "Lower spiral","Black spring","Blue funnel","High spiral","Moon well"
        };
        static readonly string[] Margins={
            "A fish no longer than a nail scrapes the baleen clean. The calf waits its turn.",
            "The green cloud parts around a ribbon of fresh water. A single leaf turns in it.",
            "A shoal swims in place against the outflow. Each exhale brings another meal.",
            "The outer fan trembles while the next stands still. The little one breathes in halves.",
            "Two notes cross the pool. A third comes back from the rocks outside.",
            "The calf taps a fold with a fin. Four little silver fry dart out of the crease.",
            "An empty egg case rocks on a thread. Its occupant has already found the sea.",
            "A lost scale has made six turns. Its bright side points toward the surface every time.",
            "The spring runs warm. Tiny red shrimp sleep in its lee, each curled around the next.",
            "The calf hums. The funnel narrows and raises the note an octave.",
            "Blue sparks run ahead of the calf like the lights of a city seen through rain.",
            "Daylight, after a long climb. A tail crosses the sun and the calf answers."
        };
        internal int FoldId=>(Patient==0?0:Patient==1?3:7)+foldIndex;
        // The two exits never share a lane. The current skips an alcove. The
        // slower route keeps the calf close and adds an observation to the atlas.
        internal int JetLane=>(Roll(12+foldIndex)+Layout+foldIndex+ExitLane)%3;
        internal int JetLevel=>(Roll(19+foldIndex)+Patient+foldIndex)%3;
        internal bool HasAlcove=>foldIndex+1<FoldCount;
        internal int CoveLane=>(JetLane+1+(Patient+leg+foldIndex)%2)%3;
        internal int CoveLevel=>(JetLevel+1+Style%2)%3;
        internal bool InJet=>first==JetLane && second==JetLevel;
        internal bool InCove=>HasAlcove && first==CoveLane && second==CoveLevel;
        internal bool QuietRoute=>Escort && HasAlcove && (eddyRun<0 || KnowsNursery(Diagnosis));
        internal int QuietRing=>3-JetLane-CoveLane;
        internal int QuietLevel=>3-JetLevel-CoveLevel;
        internal bool ByCalf=>QuietRoute && first==QuietRing && second==QuietLevel;
        internal bool SeenFold(int i)=>i is >=0 and <12 && (brookNotes&(1<<i))!=0;
        internal int FoldNotes=>Inventory.HarborLog.Bits(brookNotes);
        internal string FoldStatus=>Chambers[FoldId]+"   ·   "+(foldIndex+1)+" / "+FoldCount+
            "   ·   "+Water[first]+" / "+Levels[second]+(InJet?"   ·   In current":InCove?"   ·   Sheltered":ByCalf?"   ·   Calf track":"");
        internal string RiverGuide=>ByCalf?"Follow the calf to log this fold and meet the next current.":
            InJet?(!HasAlcove?"Follow the calf out to open water.":foldIndex+2<FoldCount?"Ride the single ring to skip the next fold.":"Ride the current into the final fold.") :
            InCove?"Drift into the twin rings to record "+Chambers[FoldId]+".":"WASD   ·   Single ring "+Water[JetLane]+" "+Levels[JetLevel]+
            (HasAlcove?"   ·   Twin rings "+Water[CoveLane]+" "+Levels[CoveLevel]:"   ·   Last fold");
        bool JourneySane=>brookNotes is >=0 and <4096 && (phase switch
        {
            5=>foldIndex>=0 && foldIndex<FoldCount && !done && leg<Span,
            4=>foldIndex==0 || SeenFold(foldIndex-1),
            _=>foldIndex==0
        });
        bool Drift(int key)
        {
            if(key!=4)
            {
                AimProbe(key);
                return true;
            }
            if(!InJet && !InCove && !ByCalf)return Retry("Hold the calf in your wake. Line up with a ring before riding.");
            if(ByCalf)
            {
                brookNotes|=1<<FoldId;
                foldIndex++;
                first=JetLane;second=JetLevel;
                Report="The calf leads you forward. The previous fold is now in the atlas.";
                return true;
            }
            bool side=InCove;
            if(OnCourse && Patient==Destination && (side?foldIndex==Request && Request<2:foldIndex==0 && Request==2))
                MeetRequest();
            int here=FoldId;
            if(side || !HasAlcove)brookNotes|=1<<here;
            // Never bypass the mouth. Even a fast crossing needs the last
            // sighting of the calf reaching open water for the casebook.
            foldIndex+=side || foldIndex+2>=FoldCount?1:2;
            if(foldIndex>=FoldCount)
            {
                entry=choice=Diagnosis;
                if(eddyRun<0)visited|=1<<choice;
                eddyRun=0;
                if(careBeat==4)journal|=1<<(9+choice);
                careBeat=0;
                clinic|=1<<choice;phase=4;foldIndex=0;
                Report="The calf clears the last fold. "+FoldNotes+" / 12 observations.";
                return true;
            }
            if(side)Report=Margins[here];
            else
            {
                // Baleen holds the vessel high. The juvenile's exhale pushes
                // it down. A deep diver rolls it a quarter turn clockwise.
                if(Patient==2)(first,second)=(second,2-first);
                else second=Patient==0?2:0;
                Report=Patient==2?"The spiral rolled you clockwise.":Patient==0?"The sieve lifted you to the roof.":"The exhale pushed you down.";
            }
            TrackPulse();
            return true;
        }
        void AimProbe(int key)
        {
            if(key==0)first=System.Math.Max(0,first-1);
            else if(key==1)first=System.Math.Min(2,first+1);
            else if(key==2)second=System.Math.Min(2,second+1);
            else if(key==3)second=System.Math.Max(0,second-1);
        }
        internal int CaseNote=>done?entry:choice;
        static readonly string[] Hosts={"Reef grazer","Startled juvenile","Deep diver"};
        static readonly string[] Levels={"Floor","Middle","Roof"};
        static readonly string[] Treatment={"Quiet","Dim lamps","Vent air"};
        static readonly string[] Findings={
            "The sieve cups shut at every screw turn. The calf glides between them when you coast.",
            "Light drew the plankton into a knot. The calf followed them out when you covered the lamps.",
            "The calf hid in a fold. A trail of bubbles showed it where the water went.",
            "The little fans echoed every ping. Quiet gave the calf a chance to answer.",
            "The whole wall flinched from the bow light. A dim red glow let the calf find the gap.",
            "A bubble caught under one fan. A second bubble freed it and both went up together.",
            "The spiral went still for a long breath. You heard a second heartbeat through the hull.",
            "A ribbon of light ran the length of the fold. In darkness it led the calf home.",
            "Air slipped round the spiral in three turns. The calf rode the third one clear."
        };
        internal int Patient=>(leg+(passage!=0 || outing!=0?Destination:Style+round))%3;
        internal int ProbeLane=>(Roll(6)+Layout+Patient)%3;
        internal int ProbeHeight=>(Roll(7)+Patient+Style)%3;
        internal int Remedy=>(Roll(3)+Patient+round)%3;
        internal int ExitLane=>(Patient+Signal+Layout+(careBeat==4?2:1))%3;
        internal int Diagnosis=>3*Patient+Remedy;
        internal int Records=>Inventory.HarborLog.Bits(clinic);
        internal bool Attuned=>ProbeLane==first && ProbeHeight==second;
        internal bool Recorded(int i)=>i is >=0 and <9 && (clinic&(1<<i))!=0;
        internal bool WhorlSane=>!NurserySane?false:game!=4?clinic==0 && entry==0 && foldIndex==0 && brookNotes==0 && careBeat==0 && careRig==0 && !careHint:JourneySane && CareSane && clinic is >=0 and <512 && entry is >=0 and <9 && (clinic==0 || Recorded(entry)) && phase is >=0 and <=5 &&
            (!done || phase==0) && (phase!=4 || Recorded(choice) && Recorded(Diagnosis));
        internal bool ClinicPermit(int key,bool owner)=>game!=4 || owner ||
            (phase!=4 || key!=2) && careRig==0 && (phase!=2 || careBeat!=0 || key!=4);
        string ProbeStatus()=>phase switch
        {
            0=>Hosts[Patient]+"   ·   Breath "+(first+1)+" of 3   ·   "+(second==1?"Braced":"Drifting"),
            1=>"Probe   ·   "+Water[first]+"   ·   "+Levels[second]+"   ·   "+(Attuned?"In range":"Searching"),
            2 when careRig!=0=>"Captain's workshop   ·   "+CareGear[careRig-1],
            2 when careBeat!=0=>Hosts[Patient]+"   ·   Beat "+careBeat+" of 3   ·   "+CareGear[Type],
            2=>Hosts[Patient]+"   ·   "+(Remedy==0?"Flinches at the motor":Remedy==1?"Turns from the light":"Lost in a fold"),
            5=>FoldStatus,
            3 when InNursery=>NurseryStatus(),
            4 when foldIndex!=0=>"Field atlas   ·   "+FoldNotes+" of 12   ·   "+Chambers[foldIndex-1],
            3=>Hosts[Patient]+"   ·   Guiding the calf   ·   "+(careBeat==4?CareGear[Type]:Treatment[Remedy]),
            _=>"Case "+(choice+1)+"   ·   "+Hosts[choice/3]+"   ·   "+Treatment[choice%3]+(HeardPulse(choice)?"   ·   Duet":"")+(KnowsNursery(choice)?"   ·   Nursery":"")
        };
        internal string ProbeGuide()=>phase switch
        {
            0=>"Brace on breath "+(Signal+1)+". Take the "+Water[Channel].ToLowerInvariant()+" passage.",
            1=>Attuned?"Listen for the second pulse.":"Move to "+Water[ProbeLane]+", "+Levels[ProbeHeight]+". WASD or arrows also steer.",
            2 when careRig!=0=>"After a duet   ·   "+CareRoles[careRig-1],
            2 when careBeat!=0=>PulseReading(),
            2=>(Remedy==0?"Cut the motor noise":Remedy==1?"Give the calf some shade":"Lay a line of bubbles")+
                " or try a three-call duet with the "+CareGear[Type].ToLowerInvariant()+".",
            3 when InNursery=>NurseryGuide(),
            3 when careBeat==4=>(Patient==0?"Fans open. ":Patient==1?"Echoes fade. ":"Diver rolls. ")+"Take "+Water[ExitLane]+". "+CareRoles[Type],
            3=>"Take "+Water[ExitLane]+" or pilot the nursery to chart a third route.",
            5=>RiverGuide,
            4 when foldIndex!=0=>Margins[foldIndex-1],
            _=>Findings[choice]
        };
        internal string ProbeDetail=>InNursery?"Steer with WASD. Each gap shelters you from a swell. Space returns.":
            QuietRoute?"Calf track   ·   "+Water[QuietRing]+" "+Levels[QuietLevel]+"   ·   Follow to record and align":
            Escort?"Ride with Space   ·   "+FoldNotes+" / 12 observations":phase==4 && foldIndex>0?"Use Previous and Next to read. Return to Cases to continue.":phase==4?Records+" of 9 case notes. The captain continues the expedition.":
            CareGear[Type]+"   ·   Gentle contact only   ·   "+Records+" of 9 case notes";
        string[] ProbeControls()=>phase switch
        {
            0=>new[]{"Wait","Brace","Port","Centre","Starboard"},
            1=>new[]{"Left","Right","Rise","Dive","Listen"},
            2 when careRig!=0=>new[]{"Cup","Twin array","Reflector","Fit","Back"},
            2 when careBeat!=0=>new[]{"Port","Centre","Starboard",careHint?"Hide hint":"Hint","Back"},
            2=>new[]{"Quiet","Dim lamps","Vent air","Duet","Fit probe"},
            3 when InNursery=>new[]{"Left","Right","Rise","Dive","Back"},
            3=>new[]{"Port","Centre","Starboard","Nursery",""},
            5=>new[]{"Left","Right","Rise","Dive",ByCalf?"Follow":InCove?"Drift":InJet && !HasAlcove?"Surface":"Ride"},
            _=>new[]{"Previous","Next",foldIndex==0?"Continue":"",brookNotes==0?"":foldIndex==0?"Atlas":"Cases",""}
        };
        bool ProbeAction(int key)
        {
            if(phase==0)
            {
                if(key==0){first=Cycle(first);second=0;return true;}
                if(key==1){second=1;return true;}
                if(first!=Signal || second!=1)return Retry("Wait for the exhale and brace against it.");
                if(key-2!=Channel)return Retry("The fold is closed. Look for the open passage.");
                phase=1;first=second=1;
                if(assisted && Patient==Destination){first=ProbeLane;second=ProbeHeight;}
                Report="Hold the receiver near the ring before listening.";
                return true;
            }
            if(phase==1)
            {
                if(key!=4)AimProbe(key);
                else if(!Attuned)return Retry("The main pulse is drowning out the calf.");
                else {phase=2;Report="A second pulse. Watch how the animal responds.";}
                return true;
            }
            if(phase==2)
            {
                if(careRig!=0)
                {
                    if(key<3){careRig=key+1;return true;}
                    if(key==3){model=model-Type+careRig-1;Report=CareGear[Type]+" fitted. Try a duet to track the calf.";}
                    careRig=0;
                    return true;
                }
                if(careBeat!=0)return PulseAction(key);
                if(key==4){careRig=Type+1;return true;}
                if(key==3){careBeat=1;Report="Answer three calls to guide the calf by sound.";return true;}
                if(key!=Remedy)return Retry("No change. Pause and observe the calf again.");
                phase=3;
                Report="The folds relax. A passage opens.";
                return true;
            }
            if(phase==3)
            {
                if(InNursery)return NurseryAction(key);
                if(key==3){eddyRun=1;return true;}
                if(key!=ExitLane)return Retry("That current flows inward. Try the lit passage.");
                BeginEscort();
                return true;
            }
            if(phase==5)return Drift(key);
            if(key==3 && foldIndex!=0){foldIndex=0;return true;}
            if(key==3 || foldIndex!=0)
            {
                for(int n=0;n<12;n++)
                {
                    foldIndex=(foldIndex+(key==0?10:0))%12+1;
                    if(SeenFold(foldIndex-1))break;
                }
                return true;
            }
            if(key==2)return Complete("Both heartbeats are steady. "+Records+" of 9 case notes.");
            for(int n=0;n<9;n++)
            {
                choice=(choice+(key==0?8:1))%9;
                if(Recorded(choice))break;
            }
            return true;
        }
    }
}
