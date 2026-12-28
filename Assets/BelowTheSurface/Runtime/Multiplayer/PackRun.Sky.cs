namespace BelowTheSurface.Multiplayer
{
    internal sealed partial class PackRun
    {
        // Ports are private to the sky voyage. The latest camp modifies the
        // next crossing, while the record keeps every core recovered so far.
        public int outpost,strata,crater;
        // 0 keeps the original design compatible with voyages already underway.
        // A preview is only valid while moored in the outfitter.
        public int flightRig,inspectRig;
        internal int Airframe=>flightRig==0?Type:flightRig-1;
        internal int ShownRig=>inspectRig==0?Airframe:inspectRig-1;
        static readonly string[] RigName={"Kestrel fins","Survey lamp","Twin screws"};
        internal bool SkySane=>game!=2?outpost==0 && strata==0 && crater==0 && flightRig==0 && inspectRig==0:
            flightRig is >=0 and <=3 && inspectRig is >=0 and <=3 && (inspectRig==0 || phase==4 && !done) &&
            outpost is >=0 and <=3 && strata is >=0 and <512 && crater is >=0 and <3 &&
            phase is >=0 and <=4 && (!done || phase==0) && LakeSane;
        static readonly string[] Craters={"Foldwater","Kite Tarn","Needle Lake"};
        static readonly string[] Core={"Sea amber","Green obsidian","Pumice pearl"};
        static readonly string[] Shelter={"Flysheet","Wind vane","Hot stove","Dive lamp"};
        static readonly string[] Heights={"Low","Level","High"};
        static readonly string[] Trim={"Left","Neutral","Right"};
        // The chartered approach is open at departure. Later squalls can
        // close it again, so the pilot has a guaranteed first opportunity.
        internal int Vortex=>OnCourse && leg==0?(Destination+1+Signal%2)%3:(Signal+Style+leg)%3;
        internal int Crosswind=>outpost==1?0:Wind;
        internal int Approach=>outpost==2?1:(Ridge+Layout)%3;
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
            (plan==0?choice==0:phase==3 && (plan==4?LakeHas(choice):frames==0 &&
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
        internal bool InDraft=>Airframe==0 && Narrow && Mooring==(Vortex+1)%3;
        internal bool LiftSafe=>first==Approach || InDraft && first>Approach;
        internal bool TrimSafe=>second==TrimKey || Airframe==2 && System.Math.Abs(second-TrimKey)==1;
        internal string SkyTrim=>Heights[Approach]+" lift, "+Trim[TrimKey]+" rudder";
        internal bool SkyReady=>LiftSafe && TrimSafe && Mooring!=Vortex;
        internal bool SkyPermit(int n,bool owner)=>game!=2 || phase!=4 || owner;
        string SkyStatus()=>inspectRig>0?"Refit   ·   "+RigName[ShownRig]+(ShownRig==Airframe?"   ·   Fitted":"   ·   Preview"):phase switch
        {
            0=>Craters[Mooring]+"   ·   "+Heights[first]+"   ·   Rudder "+Trim[second]+"   ·   Wind "+Trim[Crosswind+1],
            1=>Craters[crater]+"   ·   Moored   ·   Basket stowed",
            2=>Craters[crater]+"   ·   Basket "+Water[first]+"   ·   Opening "+Water[FallLine],
            3=>plan==4?Craters[choice/3]+"   ·   "+((choice%3+1)*6)+" m   ·   "+LakeCount+" of 9 notes":
                (plan==0?"Basket":LakeActivities[plan-1])+"   ·   "+Water[first]+"   ·   "+((second+1)*6)+" m"+
                (plan==2?"   ·   "+choice+"/2":plan==1?choice==0?"   ·   Lit":"   ·   Dark":""),
            _=>Craters[crater]+"   ·   "+Core[CoreDepth]+"   ·   Camp with "+Shelter[first+1]
        };
        string SkyGuide()=>inspectRig>0?"Try a rig. Fit it now or keep the current hull.":phase switch
        {
            0=>"Set "+Heights[Approach]+" lift and "+Trim[TrimKey]+" rudder. Avoid "+Craters[Vortex]+" in the waterspout.",
            1=>"Sound the lake for a gap in the submerged cliffs.",
            2=>"Shift the basket to "+Water[FallLine]+", then lower it through the gap.",
            3=>BasketGuide,
            _=>first==0?"The vane cancels the next crosswind. The captain breaks camp.":
               first==1?"The stove keeps the next approach level. The captain breaks camp.":
               "The lamp shows the next safe opening at anchor. The captain breaks camp."
        };
        string RigBenefit=>ShownRig==0?"Short hull   ·   Fast turns and extra lift in sheltered canyons":
            ShownRig==1?"Survey hull   ·   Reveals the lake opening at every landing":
            "Long hull   ·   Faster crossing and one point of rudder drift allowed";
        string SkyDetail=>inspectRig>0?RigBenefit:phase switch
        {
            0=>RigBenefit,
            1 or 2=>Shelter[outpost]+"   ·   "+Inventory.HarborLog.Bits(strata)+" of 9 lake cores",
            3=>plan==4?"Lake log. Choose Basket to return to the same position.":LakeCount+" of 9 notes   ·   "+(frames==0?"One recording plate available.":"One survey logged."),
            _=>"A new fitting replaces the last. The samples stay with your expedition."
        };
        string[] SkyControls()=>inspectRig>0?new[]{"Fins","Lamp","Screws","Fit rig","Cancel"}:phase switch
        {
            0=>new[]{"Lift","Rudder","Change lake","Moor","Weather"},
            1 or 2=>new[]{"Port","Centre","Starboard","Sound","Lower"},
            3=>BasketControls(),
            _=>new[]{"Wind vane","Stove","Lamp","Break camp","Refit"}
        };
        bool SkyAction(int key)
        {
            if(phase==0)
            {
                if(key==0)first=Cycle(first);
                else if(key==1)second=Cycle(second);
                else if(key==2)third=Cycle(third);
                else if(key==4)Report=ShelfWeather;
                else
                {
                    if(Mooring==Vortex)return Retry("The funnel cuts off this lake. Change course.");
                    if(!LiftSafe)return Retry("The ridge is at "+Heights[Approach]+" lift. The mooring line falls short.");
                    if(!TrimSafe)return Retry("Trim into the wind. Try "+Trim[TrimKey]+" rudder.");
                    crater=Mooring;first=1;second=0;
                    phase=outpost==3 || Airframe==1 || assisted && crater==Destination?2:1;
                    Report=phase==2?"The lamp picks out an opening at "+Water[FallLine]+".":"Mooring pins are in. The lake is quiet.";
                }
                return true;
            }
            if(phase is 1 or 2)
            {
                if(key<3)first=key;
                else if(key==3){phase=2;Report="A clear return at "+Water[FallLine]+".";}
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
                    first=0;phase=4;
                    Report="Sampler secured. Rig a camp before the next front.";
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
            if(key<3){first=key;return true;}
            outpost=first+1;
            if(OnCourse && frames==Brief)MeetRequest();
            frames=0;
            return Complete(Shelter[outpost]+" packed. "+Inventory.HarborLog.Bits(strata)+" of 9 cores logged.");
        }
        string ShelfWeather=>Craters[Vortex]+" closed   ·   "+Shelter[outpost]+"   ·   "+
            Inventory.HarborLog.Bits(strata)+" of 9 cores logged";
    }
}
