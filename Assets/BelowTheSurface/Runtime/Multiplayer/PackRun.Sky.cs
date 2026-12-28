namespace BelowTheSurface.Multiplayer
{
    internal sealed partial class PackRun
    {
        // Ports are private to the sky voyage. The latest camp modifies the
        // next crossing, while the record keeps every core recovered so far.
        public int outpost,strata,crater;
        // 0 keeps the original design compatible with voyages already underway.
        // A preview is only valid while moored in the outfitter.
        public int flightRig,inspectRig,skyShift,windAtlas;
        internal int Airframe=>flightRig==0?Type:flightRig-1;
        internal int ShownRig=>inspectRig==0?Airframe:inspectRig-1;
        static readonly string[] RigName={"Kestrel fins","Survey lamp","Twin screws"};
        internal bool SkySane=>!LineSane?false:game!=2?outpost==0 && strata==0 && crater==0 && flightRig==0 && inspectRig==0 && skyShift==0 && windAtlas==0:
            flightRig is >=0 and <=3 && inspectRig is >=0 and <=3 && (inspectRig==0 || phase==4 && !done) &&
            outpost is >=0 and <=3 && strata is >=0 and <512 && crater is >=0 and <3 &&
            (skyShift==0 || skyShift is 1 or 2 && leg>0 && !done && outpost!=0) &&
            (uint)windAtlas<512 && (!trial || windAtlas==0) &&
            ((windAtlas&7)==0 || (strata&7)!=0) && ((windAtlas&56)==0 || (strata&56)!=0) &&
            ((windAtlas&448)==0 || (strata&448)!=0) &&
            phase is >=0 and <=4 && (!done || phase==0) && LakeSane;
        static readonly string[] Craters={"Foldwater","Kite Tarn","Needle Lake"};
        static readonly string[] Core={"Sea amber","Green obsidian","Pumice pearl"};
        static readonly string[] SkyShelter={"Flysheet","Wind vane","Hot stove","Dive lamp"};
        static readonly string[] Heights={"Low","Level","High"};
        static readonly string[] Trim={"Left","Neutral","Right"};
        // The chartered approach is open at departure. Later squalls can
        // close it again, so the pilot has a guaranteed first opportunity.
        // Waiting changes only the next map. The forecast reads the same
        // seed and stop as actual flight, including when a save is resumed.
        static readonly string[] Fronts={"Canyon","Fog bank","Long front"};
        static readonly string[] FitsFront={"Fins","Lamp","Screws"};
        int ClosedAt(int stop,int shift)=>(RollAt(4,stop)+Style+stop+shift)%3;
        int FrontAt(int lake,int stop,int shift)=>(RollAt(7,stop)+Style+lake+shift)%3;
        internal int Vortex=>OnCourse && leg==0?(Destination+1+Signal%2)%3:ClosedAt(leg,skyShift);
        internal bool CanWait=>phase==4 && leg+1<Span;
        internal int NextSpout=>ClosedAt(leg+1,choice);
        internal int NextFront(int lake)=>FrontAt(lake,leg+1,choice);
        internal int SkyFront=>FrontAt(Mooring==Vortex?Cycle(Mooring):Mooring,leg,skyShift);
        internal int WindCount=>Inventory.HarborLog.Bits(windAtlas);
        // The crew can chart three sectors before lowering the basket.
        // A squall erases the outward course while they are below. Reversing
        // it on the ridge unlocks a third departure window for this camp.
        public int lineStage,lineCode,lineBook;
        public bool lineHint;
        internal bool SettingLine=>lineStage is >=1 and <=3;
        internal bool ReturningLine=>lineStage is >=5 and <=7;
        internal bool OnLine=>SettingLine || ReturningLine;
        internal int LineMark(int i)=>lineCode/(i==0?1:i==1?3:9)%3;
        internal int LineIndex=>SettingLine?lineStage-1:7-lineStage;
        internal int LostBank(int i)=>(Roll(13+i)+crater+SkyFront+(i==0?Style:LineMark(i-1)))%3;
        int LineBadge=>1<<(3*crater+LineMark(0));
        int LineCount=>Inventory.HarborLog.Bits(lineBook);
        bool LineSane
        {
            get
            {
                if(game!=2)return lineStage==0 && lineCode==0 && lineBook==0 && !lineHint;
                if((uint)lineStage>8 || (uint)lineCode>=27 || (uint)lineBook>=512 ||
                    trial && lineBook!=0 || lineHint && !ReturningLine)return false;
                for(int i=0;i<3;i++)
                    if((lineBook&(7<<(3*i)))!=0 && (strata&(7<<(3*i)))==0)return false;
                if(lineStage==0)return lineCode==0;
                if(done || Mooring!=crater || (SettingLine?phase!=2:lineStage==4?phase is not (2 or 3):phase!=4) ||
                    ReturningLine && (choice!=0 || inspectRig!=0) || lineStage>=5 && (strata&(1<<CoreIndex))==0 ||
                    lineStage==8 && !trial && (lineBook&LineBadge)==0)return false;
                for(int i=0;i<3;i++)
                    if(i<lineStage-1?LineMark(i)==LostBank(i):LineMark(i)!=0)return false;
                return true;
            }
        }
        string LinePath=>Water[LineMark(0)]+" › "+Water[LineMark(1)]+" › "+Water[LineMark(2)];
        string LineStatus=>Craters[crater]+"   ·   "+(SettingLine?"Outward   "+lineStage:"Storm return   "+(lineStage-4))+" / 3";
        string LineGuide=>SettingLine?Water[LostBank(LineIndex)]+" is in cloud. Hang a lamp on either clear side.":
            lineHint?"The lamp flashes at "+Water[LineMark(LineIndex)]+". Follow it through the fog.":
                "Return by your three lamps in reverse order. Signal to reveal the next bearing.";
        string FirstLamp
        {
            get
            {
                if(trial || lineBook==0)return "Recall the three bearings after the dive to sail at dusk.";
                int marks=(lineBook>>(3*crater))&7;
                if(marks==7)return Craters[crater]+" complete. Recover the lamps to sail at dusk.";
                for(int i=0;i<3;i++)
                    if((marks&(1<<i))==0 && i!=LostBank(0))
                        return LineCount+" / 9 routes. Start at "+Water[i]+" for a new chart.";
                return "Both clear bearings are charted. Return in different weather for the third.";
            }
        }
        string LineDetail=>ReturningLine?"The storm erased the route. Your sampler is safe.":
            lineStage==1?FirstLamp:
            "Lamps   ·   "+Water[LineMark(0)]+(lineStage==3?" › "+Water[LineMark(1)]:"");
        string[] LineControls()=>new[]{"Port","Centre","Starboard",SettingLine?"Replot":"Signal","Cut free"};
        bool SignalAction(int key)
        {
            if(key==4)
            {
                lineStage=lineCode=0;lineHint=false;
                Report=phase==2?"Cable released. Lower the basket normally.":"Line cut. The core is safe. Choose a camp.";
                return true;
            }
            if(SettingLine)
            {
                if(key==3){lineStage=1;lineCode=0;Report="All lamps reeled in.";return true;}
                if(key==LostBank(LineIndex))return Retry("Cloud swallowed the signal. Try either clear side.");
                lineCode+=key*(lineStage==1?1:lineStage==2?3:9);
                lineStage++;
                Report=lineStage==4?"Remember "+LinePath+". Return in reverse after the dive.":LineDetail;
                return true;
            }
            if(key==3){lineHint=true;Report="Look for the silver ring. Cut free at any time to take the core back to camp.";return true;}
            if(key!=LineMark(LineIndex))return Retry("The line falls slack. Signal for the lamp or try a different bearing.");
            lineHint=false;
            if(++lineStage<8){Report="Lamp found. Keep following the cable home.";return true;}
            if(!trial)lineBook|=LineBadge;
            score+=18;
            Report=CanWait?"Three lamps recovered. +18   ·   Choose Wait for dawn, then Sail at dusk.":
                "The storm cleared. You brought the crew and all three lamps home. +18";
            return true;
        }
        bool FirstFlight=>leg==0 && round==0 && !OnCourse;
        internal int Crosswind=>outpost==1 || !FirstFlight && SkyFront==2 && Airframe==2?0:FirstFlight || SkyFront==1?Wind:
            (SkyFront==0?1:-1)*((Roll(1)+skyShift)%2==0?1:-1);
        internal int Approach=>outpost==2?1:(Ridge+Layout+(FirstFlight?0:SkyFront))%3;
        internal int Mooring=>third;
        internal int FallLine=>(Roll(1)+crater+Style)%3;
        internal int CoreDepth=>(Roll(5)+crater+Layout)%3;
        internal int CoreLane=>(Channel+crater+2)%3;
        internal int CoreIndex=>3*crater+CoreDepth;
        // The original journal occupies the first nine bits. The upper
        // nine are sketches of wildlife and water movement, never inventory.
        // One recording plate per landing. A crew can abandon a survey for
        // free before exposing it. A direct core run still takes the old path.
        static readonly string[] LakeActivities={"Track fish","Read eddy","Ride plume"};
        static readonly string[] LakeNotes={
            "Foldwater minnows hide behind amber flakes. Their whole school turns as the lamp goes dark.",
            "Two currents wrap around Foldwater’s rim. The crease between them catches a ring of seeds.",
            "A warm spring breaks through the west fold. Fine bubbles climb in two separate columns.",
            "The Kite Tarn school follows the shadow of the airship across the shallows.",
            "Water curls under the hanging roots, then doubles back carrying a braid of leaves.",
            "A rising plume lifts black sand. It settles on the roots like ink on a brush.",
            "Needle Lake fish turn edge-on to the lamp. In the dark their silver flanks reappear.",
            "The basalt spires split a single current. Its two arms meet behind the tallest needle.",
            "Tiny gas vents breathe in sequence. Their bubbles draw a staircase up the cliff."
        };
        internal int LakeCount=>Inventory.HarborLog.Bits(journal>>9);
        internal bool LakeHas(int page)=>page is >=0 and <9 && (journal&(1<<(9+page)))!=0;
        internal bool LakeSane=>(journal&~262143)==0 && plan is >=0 and <=4 &&
            (frames==0 || frames is >=1 and <=9 && phase is 3 or 4 && (frames-1)/3==crater && LakeHas(frames-1)) &&
            (plan==0?choice==0 || choice==1 && (CanWait || phase==0 && !done) || choice==2 && lineStage==8 && CanWait:phase==3 && (plan==4?LakeHas(choice):frames==0 &&
                (plan==1?second==0 && choice<=1:plan==2?second==1 && choice<=1:second>0 && choice==0)));
        internal int LakeBank(int layer)
        {
            int cell=(Roll(9+layer)+crater+Type+layer)%3;
            return layer==CoreDepth && cell==CoreLane?Cycle(cell):cell;
        }
        internal int FishBank
        {
            get
            {
                int dim=(LakeBank(0)+1+(seed+crater)%2)%3;
                return plan==1 && choice==0 && first==dim?Cycle(dim):dim;
            }
        }
        internal int EddyPush=>((Roll(12)+crater+(plan==2?choice:0))%2)*2-1;
        internal int PlumeBank(int layer)=>(LakeBank(2)+(3-layer)*(1+(seed+Style+crater)%2))%3;
        internal bool OnCore=>first==CoreLane && second==CoreDepth;
        internal bool OnLakeMark=>frames==0 && first==LakeBank(second);
        string BasketGuide=>plan switch
        {
            1=>choice==0?"The shoal avoids light. Shade the lamp before your approach.":
                "Move quietly to "+Water[FishBank]+" and record the school.",
            2=>first!=LakeBank(1)?"The line has drifted. Re-anchor to restart the reading.":
                "Current to "+(EddyPush>0?"starboard":"port")+". Pull against both pulses to keep the line still.",
            3=>"Move to "+Water[PlumeBank(second)]+" and rise on the bubbles. The next jet may move.",
            4=>LakeNotes[choice],
            _=>"Core "+Water[CoreLane]+" at "+((CoreDepth+1)*6)+" m. "+(frames==0?
                LakeActivities[second]+" at "+Water[LakeBank(second)]+". One survey per dive.":"Move off the core to read the lake log.")
        };
        string[] BasketControls()=>plan switch
        {
            1=>new[]{"Left","Right",choice==0?"Shade lamp":"Light lamp","Leave","Record"},
            2=>new[]{"Pull left","Hold","Pull right","Leave","Re-anchor"},
            3=>new[]{"Left","Right","Ride up","Leave","Sound"},
            4=>new[]{"Previous","Next","","","Basket"},
            _=>new[]{"Left","Right","Deeper","Rise",OnCore?"Recover":OnLakeMark?LakeActivities[second]:LakeCount>0?"Lake log":"Recover"}
        };
        bool FinishSurvey()
        {
            int page=3*crater+plan-1;
            Report=(LakeHas(page)?"Seen again. ":"New note. ")+LakeNotes[page];
            frames=1+page;
            journal|=1<<(9+page);
            plan=choice=0;
            return true;
        }
        bool ReadLake(int key)
        {
            if(plan==4)
            {
                if(key==4){plan=choice=0;return true;}
                for(int j=0;j<9;j++)
                {
                    choice=(choice+(key==0?8:1))%9;
                    if(LakeHas(choice))break;
                }
                return true;
            }
            if(key==3)
            {
                plan=choice=0;
                Report="The plate is still blank. Choose another depth or collect the core.";
                return true;
            }
            if(plan==2)
            {
                if(key==4){first=LakeBank(1);choice=0;return true;}
                if(first!=LakeBank(1))return Retry("Re-anchor the basket before sampling.");
                int offset=key-1+EddyPush;
                if(offset!=0)
                {
                    first=System.Math.Clamp(first+offset,0,2);
                    choice=0;
                    return Retry(first==LakeBank(1)?"The basket bumped the cliff. Counter the current.":"The cable swung wide. Re-anchor.");
                }
                if(choice==1)return FinishSurvey();
                choice=1;
                Report="First reading steady. The current has reversed.";
                return true;
            }
            if(key<2){first=System.Math.Clamp(first+(key==0?-1:1),0,2);return true;}
            if(plan==1)
            {
                if(key==2){choice=1-choice;return true;}
                if(choice==0 || first!=FishBank)return Retry("The school slips away. Dim the lamp and approach its flank.");
                return FinishSurvey();
            }
            if(key==4){Report="The jet breaks through at "+Water[PlumeBank(second)]+". Align and ride up.";return true;}
            if(first!=PlumeBank(second))return Retry("No lift. Shift across to the rising bubbles.");
            second--;
            if(second==0)return FinishSurvey();
            Report="Halfway up. Follow the second jet.";
            return true;
        }
        internal int TrimKey=>1-Crosswind;
        internal bool InDraft=>Airframe==0 && (FirstFlight?Narrow && Mooring==(Vortex+1)%3:SkyFront==0);
        internal bool LiftSafe=>first==Approach || InDraft && first>Approach;
        internal bool TrimSafe=>second==TrimKey || Airframe==2 && System.Math.Abs(second-TrimKey)==1;
        internal string SkyTrim=>Heights[Approach]+" lift, "+Trim[TrimKey]+" rudder";
        internal bool SkyReady=>LiftSafe && TrimSafe && Mooring!=Vortex;
        internal bool SkyPermit(int n,bool owner)=>game!=2 || phase!=4 || owner;
        string Forecast
        {
            get
            {
                int a=Cycle(NextSpout),b=Cycle(a);
                return Craters[a]+" / "+FitsFront[NextFront(a)]+"   ·   "+Craters[b]+" / "+FitsFront[NextFront(b)];
            }
        }
        string CampGuide
        {
            get
            {
                string boon=first==0?"Vane cancels wind.":first==1?"Stove holds level lift.":"Lamp reveals the opening.";
                if(!CanWait)return boon+" Break camp to finish this passage.";
                return boon+" "+(choice==0?"Now":choice==1?"Dawn":"Dusk")+"   ·   "+Craters[NextSpout]+" closed.\n"+Forecast;
            }
        }
        string SkyStatus()=>OnLine?LineStatus:inspectRig>0?"Refit   ·   "+RigName[ShownRig]+(ShownRig==Airframe?"   ·   Fitted":"   ·   Preview"):phase switch
        {
            0 when choice==1=>ShelfWeather,
            0=>Craters[Mooring]+"   ·   "+Heights[first]+"   ·   Rudder "+Trim[second]+"   ·   Wind "+Trim[Crosswind+1],
            1=>Craters[crater]+"   ·   Moored   ·   Basket stowed",
            2=>Craters[crater]+"   ·   Basket "+Water[first]+"   ·   Opening "+Water[FallLine],
            3=>plan==4?Craters[choice/3]+"   ·   "+((choice%3+1)*6)+" m   ·   "+LakeCount+" of 9 notes":
                (plan==0?"Basket":LakeActivities[plan-1])+"   ·   "+Water[first]+"   ·   "+((second+1)*6)+" m"+
                (plan==2?"   ·   "+choice+"/2":plan==1?choice==0?"   ·   Lit":"   ·   Dark":""),
            _=>Craters[crater]+"   ·   "+Core[CoreDepth]+"   ·   Camp with "+SkyShelter[first+1]
        };
        string SkyGuide()=>OnLine?LineGuide:inspectRig>0?"Try a rig. Fit it now or keep the current hull.":phase switch
        {
            0 when choice==1=>Mooring==Vortex?"The spout blocks this lake. Switch to another bearing.":
                Craters[Mooring]+"   ·   "+Fronts[SkyFront]+"   ·   "+FitsFront[SkyFront]+" favored. "+SkyTrim+".",
            0=>"Set "+Heights[Approach]+" lift and "+Trim[TrimKey]+" rudder. Avoid "+Craters[Vortex]+" in the waterspout.",
            1=>"Sound the lake for a gap in the submerged cliffs.",
            2=>"Shift to "+Water[FallLine]+" and lower the basket."+(lineStage==4?" Remember "+LinePath+".":" Or chart a return route first."),
            3=>BasketGuide,
            _=>CampGuide
        };
        string RigBenefit=>ShownRig==0?"Fins turn fast and catch extra lift in canyons.":
            ShownRig==1?"The lamp finds the shaft and lines up the basket in fog.":
            "Twin screws speed the crossing and cancel gusts on long fronts.";
        string SkyDetail=>OnLine?LineDetail:inspectRig>0?RigBenefit+(CanWait?"\n"+Forecast:""):phase switch
        {
            0=>RigBenefit,
            1 or 2=>SkyShelter[outpost]+"   ·   "+Inventory.HarborLog.Bits(strata)+" of 9 lake cores",
            3=>plan==4?"Lake log. Choose Basket to return to the same position.":LakeCount+" of 9 notes   ·   "+(frames==0?"One recording plate available.":"One survey logged."),
            _=>lineStage==8?(trial?"Storm route recovered.":LineCount+" / 9 lamp routes recorded.")+" Your samples are safe.":
                "A new fitting replaces the last. The samples stay with your expedition."
        };
        string[] SkyControls()=>OnLine?LineControls():inspectRig>0?new[]{"Fins","Lamp","Screws","Fit rig","Cancel"}:phase switch
        {
            0=>new[]{"Lift","Rudder","Change lake","Moor",choice==0?"Weather":"Instruments"},
            1 or 2=>new[]{"Port","Centre","Starboard",phase==1?"Sound":lineStage==4?"Replot":"Storm line","Lower"},
            3=>BasketControls(),
            _=>new[]{CampKey(0,"Wind vane"),CampKey(1,"Stove"),CampKey(2,"Lamp"),"Break camp","Refit"}
        };
        string CampKey(int index,string name)=>CanWait && first==index?choice==0?"Wait for dawn":
            choice==1 && lineStage==8?"Sail at dusk":"Undo wait":name;
        bool SkyAction(int key)
        {
            if(OnLine)return SignalAction(key);
            if(phase==0)
            {
                if(key==0)first=Cycle(first);
                else if(key==1)second=Cycle(second);
                else if(key==2)third=Cycle(third);
                else if(key==4){choice=1-choice;Report=ShelfWeather;}
                else
                {
                    if(Mooring==Vortex)return Retry("The funnel cuts off this lake. Change course.");
                    if(!LiftSafe)return Retry("The ridge is at "+Heights[Approach]+" lift. The mooring line falls short.");
                    if(!TrimSafe)return Retry("Trim into the wind. Try "+Trim[TrimKey]+" rudder.");
                    crater=Mooring;first=1;second=choice=0;
                    phase=outpost==3 || Airframe==1 || assisted && crater==Destination?2:1;
                    if(!FirstFlight && Airframe==1 && SkyFront==1)first=FallLine;
                    Report=phase==2?"The lamp picks out an opening at "+Water[FallLine]+".":"Mooring pins are in. The lake is quiet.";
                }
                return true;
            }
            if(phase is 1 or 2)
            {
                if(key<3)first=key;
                else if(key==3)
                {
                    if(phase==1){phase=2;Report="A clear return at "+Water[FallLine]+".";}
                    else{lineCode=0;lineStage=1;Report=FirstLamp;}
                }
                else
                {
                    if(phase==1)return Retry("Sound for a clear shaft first.");
                    if(first!=FallLine)return Retry("The basket meets rock. Move to the opening.");
                    phase=3;second=0;
                    Report="The cable goes taut. A brass sampler is caught on the cliff.";
                }
                return true;
            }
            if(phase==3)
            {
                if(plan!=0)return ReadLake(key);
                if(key==0)first=System.Math.Max(0,first-1);
                else if(key==1)first=System.Math.Min(2,first+1);
                else if(key==2)second=System.Math.Min(2,second+1);
                else if(key==3)second=System.Math.Max(0,second-1);
                else
                {
                    if(OnLakeMark){plan=second+1;Report=BasketGuide;return true;}
                    if(!OnCore && LakeCount>0)
                    {
                        plan=4;
                        choice=frames==0?0:frames-1;
                        while(!LakeHas(choice))choice++;
                        return true;
                    }
                    if(!OnCore)return Retry("The hook comes back empty. Line up with the sampler.");
                    strata|=1<<CoreIndex;
                    // Match a rig to a front and bring back an actual core.
                    // A mooring, preview or cancelled trip earns no chart.
                    if(!trial && Airframe==SkyFront)windAtlas|=1<<(3*crater+SkyFront);
                    first=0;phase=4;
                    if(lineStage==4)
                    {
                        lineStage=5;
                        Report="A squall erased the way back. Find your last lamp first, or cut free for a normal camp.";
                    }
                    else Report="Sampler secured. Rig a camp before the next front.";
                }
                return true;
            }
            if(inspectRig>0)
            {
                if(key<3){inspectRig=key+1;return true;}
                if(key==3)
                {
                    flightRig=inspectRig;
                    Report=RigName[Airframe]+" fitted for the next crossing.";
                }
                inspectRig=0;
                return true;
            }
            if(key==4){inspectRig=Airframe+1;return true;}
            if(key<3)
            {
                if(CanWait && key==first)choice=lineStage==8?Cycle(choice):1-choice;
                else first=key;
                return true;
            }
            outpost=first+1;
            skyShift=CanWait?choice:0;
            lineStage=lineCode=0;
            if(OnCourse && frames==Brief)MeetRequest();
            frames=0;
            return Complete(SkyShelter[outpost]+" packed. "+Inventory.HarborLog.Bits(strata)+" of 9 cores logged.");
        }
        string ShelfWeather=>Craters[Vortex]+" closed   ·   "+
            (Mooring==Vortex?"Change lake":Craters[Mooring]+" / "+FitsFront[SkyFront])+"   ·   "+
            (trial?Inventory.HarborLog.Bits(strata)+" / 9 cores":WindCount+" / 9 wind charts");
    }
}
