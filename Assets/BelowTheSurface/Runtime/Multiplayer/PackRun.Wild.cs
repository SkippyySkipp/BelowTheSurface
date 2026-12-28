using BelowTheSurface.Ocean;

namespace BelowTheSurface.Multiplayer
{
    internal sealed partial class PackRun
    {
        public int wakeRoute,shoalWake,wildReef,wildStudies,wildTrails;

        // Snapshot a settled Plover once. Send only the site number, open
        // bays, trim, first flooded bay and lens colour. No world coordinates,
        // permits or inventory are copied into the migration.
        internal void UseReef(Inventory.HarborLog log)
        {
            if(game!=1 || version!=1 || leg!=0 || phase!=0 || wildReef!=0 || log==null)return;
            for(int i=0;i<3;i++)
            {
                int index=((log.coveIndex is >=0 and <3?log.coveIndex:0)+i)%3;
                var site=log.Cove(index);
                if(site is not {Station:true,Landed:true} || site.holes is <0 or >7 ||
                    site.first is <0 or >2 || site.trim is <-1 or >1 || site.tint is <0 or >2)continue;
                wildReef=1+site.holes+8*(site.first+3*(site.trim+1+3*(site.tint+3*index)));
                return;
            }
        }
        internal int ReefHoles=>wildReef==0?1<<Layout:(wildReef-1)%8;
        int ReefBay=>wildReef==0?Type:(wildReef-1)/8%3;
        int ReefTrim=>wildReef==0?0:(wildReef-1)/24%3-1;
        internal int ReefTint=>wildReef==0?Style:(wildReef-1)/72%3;
        internal int ReefRoll=>ReefTrim==0?(ReefBay-1)*7:ReefTrim*(78+5*ReefBay);
        internal string ReefName=>wildReef==0?"Porthole":DivePlot.Names[(wildReef-1)/216];

        // First crossing teaches each sense. On the return, a quick route
        // for one animal makes its neighbour work harder. The host advances
        // on a deliberate action, never a local animation or timer.
        internal bool Homeward=>leg>=3 && !done;
        // A wall reply on the outward trip parts the very same school
        // for a quick return. Taking that cut strands prey under the silt.
        internal bool RimCut=>Homeward && (frames&OutWall)!=0 && OutPath!=0 &&
            (Nature==0?second:wakeRoute)==OutPath;
        internal bool DoubleSkin=>Homeward && Nature==0 && second!=0 && !RimCut;
        bool BlindBank=>Homeward && (wakeRoute==0 || RimCut);
        internal bool UnderSilt=>Nature==1 && BlindBank && choice==0 && third==0;
        internal bool SplitCall=>Nature==2 && calfLeg==0 && !done && choice==0 && third==0 &&
            (FanWake || Homeward && wakeRoute==2);
        // Search two ledges, then bring the calf back by shelter or by
        // the outer wall. Only a final successful reply inks the new link.
        public int calfLeg,calfPass,calfBook;
        internal bool TrackingCalf=>game==1 && calfLeg is >=1 and <=5;
        internal bool CalfOffer=>game==1 && !done && Nature==2 && calfLeg==0 && phase==0 && third==0;
        internal bool CalfLocated=>calfLeg>=3;
        internal int CalfLinks=>Inventory.HarborLog.Bits(calfBook);
        int CalfShelf(int depth)=>(Roll(11+depth)+wakeRoute+ReefBay+depth*(1+shoalWake)+ReefHoles)%3;
        internal int CalfTarget=>calfLeg switch
        {
            1=>CalfShelf(0),2=>CalfShelf(1),
            4 or 5=>calfPass==1?CalfShelf(5-calfLeg):2-CalfShelf(5-calfLeg),
            _=>1
        };
        bool CalfSane=>game!=1?calfLeg==0 && calfPass==0 && calfBook==0:
            (uint)calfBook<64 && (!trial || calfBook==0) &&
            (calfBook==0 || (visited&448)!=0 && ((calfBook&3)==0 || WildPage(0)) &&
                ((calfBook&12)==0 || WildPage(1)) && ((calfBook&48)==0 || WildPage(2))) &&
            (calfLeg==0?calfPass==0:!done && Nature==2 && third==0 && calfLeg is >=1 and <=6 &&
                (calfLeg<=3?calfPass==0:calfPass is 1 or 2) && (calfLeg!=3 || phase==0) &&
                (calfLeg==6?phase==1 && choice==calfPass-1:choice==0));
        string CalfStatus=>calfLeg==3?"Calf found   ·   Lead it home":
            (calfLeg<3?"Search":"Escort")+"   ·   "+(calfLeg<3?calfLeg:calfLeg-3)+
            " / 2   ·   "+Water[first]+"   ·   "+(phase==0?"Listen":CalfTarget==0?"1 pulse":(CalfTarget+1)+" pulses");
        string CalfGuide=>calfLeg==3?"Kelp quiets the shoal. The wall mirrors both turns and returns a rim echo.":
            phase==0?"Call and count the echoes. The first pulse means port, two centre and three starboard.":
            "Steer to "+Water[CalfTarget]+" and "+(calfLeg<3?"follow the returning pulse.":"lead the calf clear.");
        string CalfRecord=>trial?"Choose either shelter or leave to call the pod normally.":
            WildRoutes[wakeRoute]+"   ·   "+(((calfBook>>(wakeRoute*2))&3) switch
            {
                1=>"Kelp recorded. Try the wall.",
                2=>"Wall recorded. Try the kelp.",
                3=>"Both escorts recorded.",
                _=>"Both escorts are new."
            });
        string[] CalfKeys()=>calfLeg==3?new[]{"Kelp","","Wall","Leave",""}:
            new[]{"Port","Centre","Starboard",phase==0?"Listen":"Leave",phase==1?calfLeg<3?"Follow":"Lead":""};
        bool CalfAction(int key)
        {
            if(calfLeg==3 && key!=3)
            {
                calfPass=key==0?1:2;calfLeg=4;
                Report=calfPass==1?"Retrace the two ledges under kelp. The school will stay quiet.":
                    "The wall mirrors port and starboard. Guide the calf back along the outer rim.";
                return true;
            }
            if(key<3){first=key;return true;}
            if(key==3)
            {
                if(phase==0 && calfLeg!=3){phase=1;Report=WildDetail;return true;}
                calfLeg=calfPass=phase=0;
                Report="The calf sheltered under the ledge. Call to cross normally or look for it again.";
                return true;
            }
            if(first!=CalfTarget)return Retry("The reply fades. Try "+Water[CalfTarget]+" instead.");
            calfLeg++;
            phase=0;
            if(calfLeg==6)
            {
                phase=1;choice=calfPass-1;
                Report=choice==0?"The calf hushed the scattered school. Reply to the clear echo.":
                    "The calf calls along the wall. Reply on the rim to show the pod the cut.";
            }
            else Report=WildDetail;
            return true;
        }
        // The shared replay path resets frames each passage. Here its low
        // nine bits mark behavioural observations and three more carry the
        // latest feeding, reply and sketch flags. The signed-in personal album
        // remains the nine independent pages witnessed by that observer.
        const int FannedBed=512,WallEcho=1024,Sketched=2048;
        // The low twelve flags remain compatible with the original album.
        // A triplet and two decisions travel only to the end of this run.
        // Careers retain a bit for each linked path / feeding bank / echo.
        const int OutWall=1<<17,OutFan=1<<18;
        internal int OutTrail=>((frames>>12)&31)-1;
        int OutPath=>OutTrail%3;
        int OutBank=>OutTrail/3%3;
        int OutBeat=>OutTrail/9;
        int Trails=>trial && OutTrail>=0?1<<OutTrail:wildTrails;
        internal int TrailCount=>Inventory.HarborLog.Bits(Trails);
        static int TrailPages(int trail)=>(1<<(trail%3))|(8<<(trail/3%3))|(64<<(trail/9));
        bool TrailSane()
        {
            if((frames&~524287)!=0 || (uint)wildTrails>=(1<<27) || trial && wildTrails!=0)return false;
            if(OutTrail<0)
            {
                if((frames&(OutWall|OutFan))!=0)return false;
            }
            else if(OutTrail>=27 || leg<3 || (Trails&(1<<OutTrail))==0 ||
                leg==3 && (wakeRoute!=OutPath || shoalWake!=OutBank || LastObservation!=6+OutBeat ||
                    ((frames&OutWall)!=0)!=((frames&WallEcho)!=0) || ((frames&OutFan)!=0)!=FanWake))return false;
            for(int links=Trails,i=0;links>0;i++,links>>=1)
                if((links&1)!=0 && (TrailPages(i)&~visited)!=0)return false;
            return true;
        }
        internal bool LastStudy=>game==1 && leg>0 && (frames&Sketched)!=0;
        internal bool FanWake=>(frames&FannedBed)!=0;
        internal bool SideSignal=>choice==1;
        internal int WildStudies=>wildStudies|(frames&511);
        internal int StudyCount=>Inventory.HarborLog.Bits(WildStudies);
        internal bool HasStudy(int page)=>WildPage(page) && (WildStudies&(1<<page))!=0;
        int Swell=>1+(Type+ReefBay+round+seed)%2;
        int EchoAt(int stop,bool side)=>(RollAt(4,stop)+shoalWake+(side?Swell:0)+
            (stop>=3 && OutTrail>=0 && shoalWake==OutBank?1+OutBeat%2:0))%3;
        internal int LastObservation=>game!=1 || leg<1 ? -1 : ((leg-1)%3) switch
        {
            0=>wakeRoute,
            1=>3+shoalWake,
            _=>6+EchoAt(leg-1,(frames&WallEcho)!=0)
        };
        internal static readonly string[] WildRoutes={"Porthole","Sea garden","Shoal"};
        int Veil=>(Roll(0)+second+ReefTint+(wildReef==0?0:ReefHoles+ReefBay)+
            (Homeward && OutTrail>=0?OutBeat+1:0))%3;
        int Bed=>(Channel+wakeRoute+(Homeward && (frames&OutFan)!=0?OutBank+1:0))%3;
        internal int WildlifeTarget=>TrackingCalf?CalfTarget:Nature switch
        {
            0=>(Veil+third*Swell)%3,
            1=>(Bed+(choice==1?Swell:third*(3-Swell)))%3,
            _=>SplitCall?(EchoAt(leg,false)+3-Swell)%3:EchoAt(leg,choice==1)
        };
        internal bool ValidWake=>!CalfSane?false:game!=1?
            wakeRoute==0 && shoalWake==0 && wildReef==0 && wildStudies==0 && wildTrails==0:
            wakeRoute is >=0 and <3 && shoalWake is >=0 and <3 && wildReef is >=0 and <=648 &&
            phase<=1 && (journal&~511)==0 && (visited&~511)==0 && TrailSane() &&
            (wildStudies&~visited)==0 && (!trial || wildStudies==0) && (frames&511&~visited)==0 &&
            ((frames&Sketched)==0 || LastStudy && HasStudy(LastObservation)) &&
            third<=1 && choice<=1 && (Nature!=0 || phase==0 && choice==0 && (third==0 || DoubleSkin)) &&
            (Nature==0 || second==0) && (choice==0 || phase==1 && third==0) &&
            (third==0 || DoubleSkin || Nature==1 && BlindBank ||
                Nature==2 && (FanWake || Homeward && wakeRoute==2)) && done==(leg==Span);

        internal string Trace=>RimCut?"The calf’s shortcut buried the shrimp. Sweep twice or fan the bed.":wakeRoute switch
        {
            0=>Homeward?"Rust hides the shrimp. Test the first pulse or fan the silt aside.":"Silt from the wreck covers the trail. Sweep for prey.",
            1=>"Kelp bent across the bank. Sweep in the shelter of its fronds.",
            _=>"The shoal scattered. Sweep for shrimp beneath the sand."
        };
        string Delay=>Good==0?"1 beat":(Good+1)+" beats";
        string WildStatus()=>TrackingCalf?CalfStatus:Animals[Nature]+"   ·   "+(Nature switch
        {
            0=>(second==0?ReefName:WildRoutes[second])+"   ·   "+Plate[first]+(DoubleSkin?third==0?"  1/2":"  2/2":""),
            1=>Water[first]+"   ·   "+(phase==0?third==1?"Prey moved":"Still sand":(UnderSilt?"Silt ":"Pulse ")+Water[Good]),
            _=>(phase==0?third==1?"Listen for calf":"Listen across the reef":(SplitCall?"School ":"Echo ")+Delay)+"   ·   Reply "+(first+1)
        });
        string WildGuide()=>TrackingCalf?CalfGuide:CalfOffer?
            "Call across the reef to proceed, or find the lost calf and choose how to bring it home.":
            calfLeg==6?"The calf is beside you. Match "+Delay+" and reply to finish the escort.":Nature switch
        {
            0=>"Match "+Plate[Good]+" "+(RimCut?"to take the calf’s gap in one flash. The ray will face silt.":third==1?"as the light shifts. Slip past again.":DoubleSkin?
                "then follow the changing skin. The porthole cuts straight through.":Homeward?
                "for the shortcut. Silt will blind the ray.":second==0?
                "at the porthole. Rust will cover the ray’s trail.":trial?
                "to cross. Follow the ray and whale to link all three pages.":"then sound the whale’s wall to open this path on the return."),
            1=>phase==0?third==1?"The shrimp bolted. Sweep again to find its landing.":"Sweep for the pressure rings. Watch which bank answers.":
                choice==1?"Dig the exposed bed. The cloud will split the calf’s call.":UnderSilt?
                "Dig to flush the shrimp, or fan away silt and risk a split echo.":"Dig the pulsing bank, or fan the sand for a second meal.",
            _=>phase==0?third==1?"Call again and follow the calf through the gap.":"Call across the reef and count the returning pulses.":
                choice==1?"Reply to the wall echo to lead the calf along the rim.":SplitCall?
                "Answer the school first, or call along the wall to bypass it.":
                !trial && !Homeward && wakeRoute!=0?"Sound the wall to open a shortcut for the returning cuttlefish.":
                "Match the delay or sound the wall for a different route."
        };
        string WildDetail=>TrackingCalf?(calfLeg==3?CalfRecord:
            calfPass==2?"Outer wall   ·   The ledges are mirrored.":calfPass==1?"Under kelp   ·   Retrace the two ledges.":"Follow both ledges to find the calf."):
            done?StudyCount+" of 9 sketches"+(trial?"":"   ·   "+CalfLinks+" of 6 calf routes"):Nature switch
        {
            0=>second==0?ReefName+"   ·   "+DivePlot.Glass[ReefTint]+" light through the ironwork.":
                second==1?"The garden shelters a feeding ray.":"Scattering baitfish can drown out the calf.",
            1=>Trace,
            _=>FanWake?"Loose sand split the pod. Listen for the calf.":"The ray fed at the "+Water[shoalWake].ToLowerInvariant()+" bank."
        };
        string[] WildControls()=>TrackingCalf?CalfKeys():Nature switch
        {
            0=>new[]{"Spots","Bars","Sand","Slip past","Change path"},
            1=>new[]{"Port","Centre","Starboard",phase==0 || third==1?"Sweep":choice==0?"Fan sand":"Settle", "Dig"},
            _=>new[]{"1 beat","2 beats","3 beats",calfLeg==6?"Listen":phase==0 || third==1?"Call":choice==0?"Sound wall":"Open sea",CalfOffer?"Find calf":"Reply"}
        };

        bool RecordWild(int page,bool study,string message)
        {
            int bit=1<<page;
            bool fresh=study && (WildStudies&bit)==0;
            visited|=bit;
            frames&=~Sketched;
            if(study)
            {
                frames|=bit|Sketched;
                if(!trial)wildStudies|=bit;
            }
            if(fresh)message+=" New sketch on page "+(page+1)+".";
            return Complete(message);
        }
        bool WildAction(int key)
        {
            if(TrackingCalf)return CalfAction(key);
            if(CalfOffer && key==4)
            {
                calfLeg=1;
                Report="A thin call comes from behind the shoal. Sound the two ledges.";
                return true;
            }
            if(calfLeg==6 && key==3){Report="The reply is "+Delay+".";return true;}
            if(key<3){first=key;return true;}
            if(Nature==0)
            {
                if(key==4){second=Cycle(second);third=0;return true;}
                if(first!=Good)return Retry("A shadow passes overhead. Match the moving school.");
                if(DoubleSkin && third==0)
                {
                    third=1;
                    Report="The shoal turns. Match "+Plate[Good]+" and slip past again.";
                    return true;
                }
                wakeRoute=second;
                frames&=~(FannedBed|WallEcho|Sketched);
                return RecordWild(wakeRoute,Homeward,Trace);
            }
            if(key==3)
            {
                if(phase==1 && third==0)choice=1-choice;
                phase=1;
                Report=Nature==1?choice==1?"The ray fanned a second bed at "+Water[Good]+". Dig here or let the sand settle.":
                    "Pressure lifts sand to "+Water[Good]+".":choice==1?"A wall throws back "+Delay+". Reply along the rim or return to open sea.":
                    "The echo returns after "+Delay+".";
                return true;
            }
            if(phase!=1)return Retry(Nature==1?"Sweep before digging.":"Send a call first.");
            if(first!=Good)return Retry(Nature==1?"Only shells here. Follow the ripples.":"No answering call. Count the pulses.");
            if(UnderSilt || SplitCall)
            {
                phase=0;
                third=1;
                Report=Nature==1?"The shrimp escaped the silt. Sweep once more.":"The school parted. Call again to find the calf.";
                return true;
            }
            if(Nature==1)
            {
                shoalWake=first;
                if(choice==1)frames|=FannedBed;
                return RecordWild(3+shoalWake,choice==1 || third==1,WildDetailAfterFeed());
            }
            int echo=Good,trail=wakeRoute+3*shoalWake+9*echo;
            if(choice==1)frames|=WallEcho;
            if(!Homeward)frames|=((trail+1)<<12)|(choice==1?OutWall:0)|(FanWake?OutFan:0);
            if(!trial)wildTrails|=1<<trail;
            string result=!trial && !Homeward && choice==1 && wakeRoute!=0?
                "The calf opened "+WildRoutes[wakeRoute]+". Use it for one flash, or avoid silting the ray’s bed.":
                "The calf followed your call. Field notes now link "+TrailCount+" of 27 migration routes.";
            bool escorted=calfLeg==6;
            if(escorted)
            {
                if(!trial)calfBook|=1<<(wakeRoute*2+calfPass-1);
                result=(calfPass==1?"Kelp sheltered the calf. ":"The calf led the pod along the wall. ")+
                    (trial?"Escorted home.":CalfLinks+" / 6 calf routes.")+"   +15";
                score+=15;
            }
            // Complete records Good for the journal and accuracy bonus.
            // Keep the clear call active until that receipt has been made.
            bool recorded=RecordWild(6+echo,escorted || choice==1 || third==1,result);
            calfLeg=calfPass=0;
            return recorded;
        }
        string WildDetailAfterFeed()=>FanWake?"A cloud divided the pod. Call twice or sound the wall.":
            Homeward && wakeRoute==2?"The scattered shoal masks the calf. Call twice or sound the wall.":"The ray uncovered a shrimp bed. Call across the reef.";
        internal int WildCount=>Inventory.HarborLog.Bits(visited);
        internal bool WildPage(int i)=>i is >=0 and <9 && (visited&(1<<i))!=0;
        static readonly string[] FieldNotes={
            "A cuttlefish slipped inside the wreck. Its jet lifted rust and sand.",
            "A fin brushed the kelp. Its tips now point across the channel.",
            "A school broke around the mantle. The shrimp buried themselves.",
            "The ray caught the pulse of a shrimp under the port bank.",
            "The ray nosed into a central hollow. Sand rolled off both wings.",
            "The ray disturbed the starboard bed, leaving a bright wake.",
            "The nearer wall sent one beat back to the calf.",
            "Two beats crossed the gap between the mother and her calf.",
            "The third beat came back from the far side of the reef."
        };
        static readonly string[] WildSketches={
            "The return jet stripped rust from the hatch. The ray lost the scent.",
            "Two quick colour changes carried the cuttlefish through the garden.",
            "A second flash split the shoal. The calf could barely hear its mother.",
            "Sand rolled off the port lip. A shrimp sprang clear of the cloud.",
            "The ray banked into the hollow and caught a pulse under the silt.",
            "A second bed shimmered under the ray’s starboard wing.",
            "One short echo guided the calf out of the scattered school.",
            "A double echo carried under the shoal and back along the rim.",
            "The calf climbed over the far ledge on the third beat."
        };
        internal string WildTitle(int index)=>Animals[index/3]+"   ·   "+(index+1)+" / 9   ·   "+WildCount+" seen"+(HasStudy(index)?"   ·   Sketch":"");
        internal string WildText(int index)
        {
            if(!WildPage(index))return "Unobserved. Follow another route to fill this page.";
            string text=HasStudy(index)?WildSketches[index]:FieldNotes[index];
            int count=0,example=-1;
            for(int links=Trails,i=0;links>0;i++,links>>=1)
            {
                if((links&1)==0 || (TrailPages(i)&(1<<index))==0)continue;
                count++;
                if(example<0 || i==OutTrail)example=i;
            }
            if(index<3 && (calfBook>>(index*2)&3)!=0)
                text+=(calfBook>>(index*2)&3) switch{1=>" Calf under kelp.",2=>" Calf along the wall.",_=>" Both calf routes."};
            if(example<0)return text;
            int beats=1+example/9;
            return text+"\n"+WildRoutes[example%3]+" › "+Water[example/3%3]+" › "+beats+
                (beats==1?" beat":" beats")+"   ·   "+count+" / 9 links";
        }
        internal string WildCaption(int index)=>index<3?WildRoutes[index]:index<6?Water[index-3]+" bank":(index-5)+" beat echo";
    }
}
