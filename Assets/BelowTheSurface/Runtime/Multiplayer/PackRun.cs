using System;

namespace BelowTheSurface.Multiplayer
{
    [Serializable] internal sealed partial class PackRun
    {
        public int game,model,seed,version,round,leg,score,misses,journal,plan,first,second,third,phase,visited,choice,frames;
        public bool trial,done;
        // Each three-shot strip is an integer with three 8-bit shot codes.
        // Only authored poses, lights and lines can cross a peer/save boundary.
        public int stripA,stripB;
        static bool StripOk(int reel)=>reel>=0 && reel<=0xffffff &&
            (reel&255)<=81 && (reel>>8&255)<=81 && (reel>>16)<=81;
        internal int Shot(int index)
        {
            if(index<0 || index>=Span || game!=8)return -1;
            return ((index<3?stripA:stripB)>>(index%3*8)&255)-1;
        }
        void Cut()
        {
            int code=1+first+3*second+9*third+27*(choice%3);
            int shift=8*(leg%3);
            ref int strip=ref (leg<3?ref stripA:ref stripB);
            if((strip>>shift&255)==0)frames++;
            strip=(strip&~(255<<shift)) | code<<shift;
        }
        internal bool HasReel=>game==8 && done && Shot(Span-1)>=0;
        internal string Genre=>FilmKind==0?"Field notes":FilmKind==1?"Mystery":"Comedy";
        static readonly string[] FilmLines={
            "The calf keeps to the shelter of her fin.", "They cross the shelf on a single breath.", "Her tail leaves a mirror on the surface.",
            "There were two shadows under our boat.", "The smaller one knew the way.", "Then the current went still.",
            "Our lead arrived with a plus one.", "We asked them to swim past the camera.", "We forgot to say which side."
        };
        internal string Line(int caption)=>FilmLines[FilmKind*3+caption%3];
        internal int Type=>model%3;
        internal int Layout=>model/3%3;
        internal int Style=>model/9;
        internal int Span=>trial?3:6;
        internal bool Sane=>game is >=0 and <10 && model is >=0 and <27 && version is >0 and <100000000 &&
            seed is >0 and <2000000 && round is >=0 and <100000 && leg>=0 && leg<=Span && done==(leg==Span) &&
            score is >=0 and <=100000000 && phase is >=0 and <8 && misses is >=0 and <100000000 &&
            first is >=0 and <=2 && second is >=0 and <=2 && third is >=0 and <=2 && Report!=null && Report.Length<=140 &&
            CareerSane && RegionSane && TrainSane && FilmSane && YardSane && TownSane && ParkSane && BeaconSane && WhorlSane && TideSane && SkySane && ValidWake && StripOk(stripA) && StripOk(stripB) && choice is >=0 and <27 && frames is >=0 and <100000000 && plan is >=0 and <27;
        internal int Roll(int shift)=>RollAt(shift,leg);
        int RollAt(int shift,int stop)=>((seed/3+19*stop+7*round+13*shift+seed/(17+shift))%37)%3;
        internal int Ridge=>Roll(0);
        internal int Wind=>Roll(1)-1;
        internal int Slope=>Ridge-1;
        internal int List=>Slope+((second==0 && !Sheltered)?Wind:0)+(first-1);
        internal int Channel=>(Roll(2)+Layout+leg)%3;
        internal bool Narrow=>(seed+leg)%2==0;
        internal int Signal=>game==6 && OnCourse && leg==0?Request:Roll(4);
        internal int Nature=>leg%3;
        internal int Sequence=>Roll(5)+3*Roll(6)+9*Roll(7);
        internal int Bearing(int i)=>(Roll(i+3)+1)%3;
        internal int Exact=>Roll(8);
        internal int Mismatch=>(leg+seed)%3;
        internal int Aspect(int i)=>i==Mismatch && Exact!=2?(Bearing(i)+1)%3:Bearing(i);
        internal int Keel=>(seed+leg+Type)%3;
        internal int Good=>game switch
        {
            0=>Channel,
            1=>WildlifeTarget,
            2=>2-Ridge,
            3=>Signal,
            4=>Channel,
            5=>Mismatch,
            6=>Signal,
            7=>Keel,
            8=>(leg+FilmKind)%3,
            _=>HeadCar
        };
        internal string Report="";
        internal string Place=>TidalShelf.Titles[game]+"   ·   "+(round+1)+" / "+(Math.Min(leg+1,Span))+" of "+Span;
        internal static readonly string[] Water={"Port","Centre","Starboard"};
        static readonly string[] Look={"Wide","Tracking","Detail"};
        static readonly string[] Cargo={"Coach","Dining car","Sleeper"};
        static readonly string[] Society={"School","Divers","Families"};
        static readonly string[] District={"Canal","Bell tower","Market"};
        static readonly string[] Animals={"Cuttlefish","Ray","Whale"};
        static readonly string[] Body={"Floater","Mooring","Lifter"};
        internal static readonly string[] Plate={"Spots","Bars","Sand"};
        static readonly string[] Take={"Establish the reef","Follow the pod","Find a fluke"};
        static readonly string[] Location={"Boat deck","Ballroom","Machine hall"};
        static readonly string[] Day={"Dawn","Noon","Dusk"};
        static string BearingCode(Func<int,int> sample)=>""+(sample(0)+1)+" "+(sample(1)+1)+" "+(sample(2)+1);
        internal string Status()
        {
            if(InRegion)return RegionStatus;
            if(Charting)return ChartStatus;
            if(TidesOpen)return ThreadTitle;
            if(game==0)return TownStatus();
            if(done)return (trial?"Trial complete":"Passage complete")+"   ·   "+score+" points   ·   "+misses+" retries";
            return game switch
            {
                1=>WildStatus(),
                2=>SkyStatus(),
                3=>CityStatus(),
                4=>ProbeStatus(),
                5=>WatchStatus(),
                6=>GalleryStatus(),
                7=>YardStatus(),
                8=>FilmStatus(),
                _=>RailStatus()
            };
        }
        internal string[] Actions()
        {
            if(InRegion)return RegionKeys();
            if(Charting)return ChartControls();
            if(TidesOpen)return ThreadControls();
            if(done && trial)return TrialControls();
            if(done && !trial)
            {
                var menu=game==0?TownActions():new[]{"Next","","","",HasReel?"Screen again":""};
                menu[ChartKey]="Route chart";
                if(game==3 && LiveTide!=0)menu[2]="Timelines";
                System.Array.Resize(ref menu,6);
                menu[5]="Expeditions";
                return menu;
            }
            if(game==0)return TownActions();
            return game switch
            {
                1=>WildControls(),
                2=>SkyControls(),
                3=>CityControls(),
                4=>ProbeControls(),
                5=>WatchControls(),
                6=>GalleryControls(),
                7=>YardControls(),
                8=>FilmControls(),
                _=>RailControls()
            };
        }
        internal string Guide()
        {
            if(InRegion)return RegionGuide;
            if(Charting)return ChartTask;
            if(TidesOpen)return ThreadGuide;
            if(done && game==3 && !trial && second==1)return "Next resumes "+Harbors[currentTide]+" at "+District[first]+" with the "+Tokens[third]+".";
            if(done && trial)return (outing==0?"":outingMet?"Challenge met. ":"Challenge still open. ")+
                "Replay freely or pick a three-stop challenge. Nothing is saved.";
            if(done && !trial)return (passage==0?"":fulfilled?"Request sealed. ":"Request left open. ")+
                "Next for free sailing, Route chart for work, Expeditions to explore the district maps.";
            if(game==0)return TownGuide();
            return game switch
            {
                1=>WildGuide(),
                2=>SkyGuide(),
                3=>CityGuide(),
                4=>ProbeGuide(),
                5=>WatchGuide(),
                6=>GalleryGuide(),
                7=>YardGuide(),
                8=>FilmGuide(),
                _=>RailGuide()
            };
        }
        internal string Details=>game switch
        {
            0=>TownDetails,
            1=>WildDetail,
            2=>SkyDetail,
            3=>CityDetail,4=>ProbeDetail,5=>WatchDetail,6=>GalleryDetail,7=>YardDetail,
            8=>FilmDetail,9=>RailDetail,_=>"Findings "+Inventory.HarborLog.Bits(journal)
        };
        bool Retry(string text){misses++;Report=text;return true;}
        bool Complete(string text)
        {
            CloseStop();
            journal|=1<<((leg%3)*3+Good);
            score+=10+(first==Good?3:0);
            leg++;phase=first=second=third=choice=0;
            if(game==8)third=leg%3;
            Report=text;
            if(leg>=Span)
            {
                done=true;
                if(fulfilled)stamps|=1<<(passage-1);
            }
            else PrepareStop();
            return true;
        }
        static int Cycle(int v)=>(v+1)%3;
        internal bool Act(int key,bool owner)
        {
            if(!Sane || version>=99999999 || done && !owner)return false;
            if(InRegion || key==5 && CanExplore)return RegionAction(key);
            if(done && key==0 && !trial && round==99999 && !TidesOpen)return false;
            if(key is >=10 and <=15)return AtCar(key,owner);
            if(key is <0 or >4 || Actions()[key].Length==0)return false;
            if(!YardPermit(key,owner) || !ParkPermit(key,owner) || !FilmPermit(key,owner) || !RailPermit(key,owner))return false;
            if(!TownPermit(key,owner))return false;
            if(!SkyPermit(key,owner) || !TidePermit(key,owner) || !ClinicPermit(key,owner) || !StationPermit(owner))return false;
            version++;Report="";
            if(TidesOpen)return Browse(key);
            if(done && !trial && (Charting?key!=0:key==ChartKey)){EditChart(key);return true;}
            if(game==3 && done && !trial && key==2){browseTide=currentTide+1;return true;}
            if(game==0 && done && !trial && key!=0)return Refit(key);
            if(done && HasReel && key==4){Report="Screening from the beginning.";return true;}
            if(done)
            {
                bool resume=game==3 && !trial && second==1 && LiveTide!=0 && !Charting;
                if(!trial)round++;
                else if(game==0){artisans=charters=0;visited=journal=0;}
                if(game==1)
                {
                    wakeRoute=shoalWake=0;
                    if(trial)visited=journal=0;
                }
                if(game==9)
                {
                    extra=0;
                    if(trial){branch=hour=carPaint=repairs=unanswered=solved=docket=journal=spurs=0;reversed=false;}
                }
                if(game==8)
                {
                    staged=false;premiere=0;pitch=set=doubleAct=swimA=swimB=edit=visited=0;
                }
                if(game==7 && trial)commission=line=tonnage=wall=lastPlinth=journal=0;
                if(game==6)
                {
                    parkCrew=false;
                    if(trial)parkSlot=parkA=parkB=parkC=parkCare=visited=journal=0;
                }
                if(game==5 && trial)station=stations=signals=visited=journal=0;
                if(game==4 && trial)entry=clinic=brookNotes=visited=journal=0;
                if(game==3 && trial)currentTide=tideA=tideB=tideC=latest=futures=visited=journal=0;
                if(game==2){crater=inspectRig=0;if(trial)outpost=strata=flightRig=journal=0;}
                seed=1+(seed*31+7*model+43)%7919;
                done=false;score=misses=leg=phase=first=second=third=choice=0;
                stripA=stripB=frames=0;
                CastOff(key);
                if(resume)
                {
                    int page=(LiveTide&31)-1;
                    first=page%9/3;third=page%3;second=1;
                }
                return true;
            }
            switch(game)
            {
                case 0:return TownAction(key);
                case 1:return WildAction(key);
                case 2:return SkyAction(key);
                case 3:return CityAction(key);
                case 4:return ProbeAction(key);
                case 5:return WatchAction(key);
                case 6:return GalleryAction(key);
                case 7:return YardAction(key);
                case 8:return FilmAction(key);
                case 9:return RailAction(key);
            }
            return true;
        }
    }
}
