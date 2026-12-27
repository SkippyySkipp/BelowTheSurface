using BelowTheSurface.Ocean;

namespace BelowTheSurface.Multiplayer
{
    internal sealed partial class PackRun
    {
        public int wakeRoute,shoalWake,wildReef,wildStudies;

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
        internal bool DoubleSkin=>Homeward && Nature==0 && second!=0;
        internal bool UnderSilt=>Homeward && Nature==1 && wakeRoute==0 && choice==0 && third==0;
        internal bool SplitCall=>Nature==2 && !done && choice==0 && third==0 &&
            (FanWake || Homeward && wakeRoute==2);
        // The shared replay path resets frames each passage. Here its low
        // nine bits mark behavioural observations and three more carry the
        // latest feeding, reply and sketch flags. The signed-in personal album
        // remains the nine independent pages witnessed by that observer.
        const int FannedBed=512,WallEcho=1024,Sketched=2048;
        internal bool LastStudy=>game==1 && leg>0 && (frames&Sketched)!=0;
        internal bool FanWake=>(frames&FannedBed)!=0;
        internal bool SideSignal=>choice==1;
        internal int WildStudies=>wildStudies|(frames&511);
        internal int StudyCount=>Inventory.HarborLog.Bits(WildStudies);
        internal bool HasStudy(int page)=>WildPage(page) && (WildStudies&(1<<page))!=0;
        int Swell=>1+(Type+ReefBay+round+seed)%2;
        int EchoAt(int stop,bool side)=>(RollAt(4,stop)+shoalWake+(side?Swell:0))%3;
        internal int LastObservation=>game!=1 || leg<1 ? -1 : ((leg-1)%3) switch
        {
            0=>wakeRoute,
            1=>3+shoalWake,
            _=>6+EchoAt(leg-1,(frames&WallEcho)!=0)
        };
        internal static readonly string[] WildRoutes={"Porthole","Sea garden","Shoal"};
        int Veil=>(Roll(0)+second+ReefTint+(wildReef==0?0:ReefHoles+ReefBay))%3;
        int Bed=>(Channel+wakeRoute)%3;
        internal int WildlifeTarget=>Nature switch
        {
            0=>(Veil+third*Swell)%3,
            1=>(Bed+(choice==1?Swell:third*(3-Swell)))%3,
            _=>SplitCall?(EchoAt(leg,false)+3-Swell)%3:EchoAt(leg,choice==1)
        };
        internal bool ValidWake=>game!=1?
            wakeRoute==0 && shoalWake==0 && wildReef==0 && wildStudies==0:
            wakeRoute is >=0 and <3 && shoalWake is >=0 and <3 && wildReef is >=0 and <=648 &&
            phase<=1 && (journal&~511)==0 && (visited&~511)==0 && (frames&~4095)==0 &&
            (wildStudies&~visited)==0 && (!trial || wildStudies==0) && (frames&511&~visited)==0 &&
            ((frames&Sketched)==0 || LastStudy && HasStudy(LastObservation)) &&
            third<=1 && choice<=1 && (Nature!=0 || phase==0 && choice==0 && (third==0 || DoubleSkin)) &&
            (Nature==0 || second==0) && (choice==0 || phase==1 && third==0) &&
            (third==0 || DoubleSkin || Nature==1 && Homeward && wakeRoute==0 ||
                Nature==2 && (FanWake || Homeward && wakeRoute==2)) && done==(leg==Span);

        internal string Trace=>wakeRoute switch
        {
            0=>Homeward?"Rust hides the shrimp. Test the first pulse or fan the silt aside.":"Silt from the wreck covers the trail. Sweep for prey.",
            1=>"Kelp bent across the bank. Sweep in the shelter of its fronds.",
            _=>"The shoal scattered. Sweep for shrimp beneath the sand."
        };
        string Delay=>Good==0?"1 beat":(Good+1)+" beats";
        string WildStatus()=>Animals[Nature]+"   ·   "+(Nature switch
        {
            0=>(second==0?ReefName:WildRoutes[second])+"   ·   "+Plate[first]+(DoubleSkin?third==0?"  1/2":"  2/2":""),
            1=>Water[first]+"   ·   "+(phase==0?third==1?"Prey moved":"Still sand":(UnderSilt?"Silt ":"Pulse ")+Water[Good]),
            _=>(phase==0?third==1?"Listen for calf":"Listen across the reef":(SplitCall?"School ":"Echo ")+Delay)+"   ·   Reply "+(first+1)
        });
        string WildGuide()=>Nature switch
        {
            0=>"Match "+Plate[Good]+" "+(third==1?"as the light shifts. Slip past again.":DoubleSkin?
                "then follow the changing skin. The porthole cuts straight through.":Homeward?
                "for the shortcut. Silt will blind the ray.":"before slipping past. Each path changes the ray’s meal."),
            1=>phase==0?third==1?"The shrimp bolted. Sweep again to find its landing.":"Sweep for the pressure rings. Watch which bank answers.":
                choice==1?"Dig the exposed bed. The cloud will split the calf’s call.":UnderSilt?
                "Dig to flush the shrimp, or fan away silt and risk a split echo.":"Dig the pulsing bank, or fan the sand for a second meal.",
            _=>phase==0?third==1?"Call again and follow the calf through the gap.":"Call across the reef and count the returning pulses.":
                choice==1?"Reply to the wall echo to lead the calf along the rim.":SplitCall?
                "Answer the school first, or call along the wall to bypass it.":"Match the delay or sound the wall for a different route."
        };
        string WildDetail=>done?StudyCount+" of 9 behaviour sketches in the crew’s field notes.":Nature switch
        {
            0=>second==0?ReefName+"   ·   "+DivePlot.Glass[ReefTint]+" light through the ironwork.":
                second==1?"The garden shelters a feeding ray.":"Scattering baitfish can drown out the calf.",
            1=>Trace,
            _=>FanWake?"Loose sand split the pod. Listen for the calf.":"The ray fed at the "+Water[shoalWake].ToLowerInvariant()+" bank."
        };
        string[] WildControls()=>Nature switch
        {
            0=>new[]{"Spots","Bars","Sand","Slip past","Change path"},
            1=>new[]{"Port","Centre","Starboard",phase==0 || third==1?"Sweep":choice==0?"Fan sand":"Settle", "Dig"},
            _=>new[]{"1 beat","2 beats","3 beats",phase==0 || third==1?"Call":choice==0?"Sound wall":"Open sea","Reply"}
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
                frames&=511;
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
            if(choice==1)frames|=WallEcho;
            return RecordWild(6+Good,choice==1 || third==1,choice==1?
                "The calf followed the rim. Open Field notes to see the return.":"The calf follows your call. Open Field notes to revisit the migration.");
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
        internal string WildText(int index)=>!WildPage(index)?"Unobserved. Follow another route to fill this page.":
            HasStudy(index)?WildSketches[index]:FieldNotes[index];
        internal string WildCaption(int index)=>index<3?WildRoutes[index]:index<6?Water[index-3]+" bank":(index-5)+" beat echo";
    }
}
