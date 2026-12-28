using System;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    internal sealed partial class HarborLog
    {
        public SaltLoft loft;
        internal SaltLoft Loft=>loft??=new SaltLoft();
    }
    [Serializable] internal sealed partial class SaltLoft
    {
        internal static readonly string[] Titles={"Saltglass Gazette","Chandlery","Glassblowing","A supper at sea","Tabletop harbor","Exhibition launch","Lantern regatta","Crew quarters","Mechanical swallow"};
        internal static readonly string[] Tasks={
            "Choose a reported event, a verified figure and one of your four local photo spaces.",
            "Choose one of your saved flies. Try the captain’s conditions before lending the display.",
            "Gather sea glass. Heat, turn and blow, then pinch a rim. Check the scale through it.",
            "Match a course, a recovered piece and a log entry to the guest at the head.",
            "Move the wall, trim the wind and steer for three lanterns. Save a course or borrow your host’s.",
            "Pick an audience, rotate the exhibit order and slide the screens to clear the sightlines.",
            "Test fins, stagger and flow. Bring all three back to launch the show beside the pier.",
            "Mount a replica, choose lighting and set a welcome combination. Guest work needs an invitation.",
            "Trace the brass cam. Save a working bird to mount it on the pier."
        };
        internal static readonly string[] Leads={"The sealed rooms","Naturalist at the flukes","New sea glass"};
        internal static readonly string[] Captains={"Tangles in kelp","A lure that sinks","Steady in fast water"};
        internal static readonly string[] Dishes={"Chowder","Smoked fillet","Pepper crab"};
        internal static readonly string[] Guests={"Keeper","Pilot","Diver"};
        internal static readonly string[] Keepsakes={"Hatch key","Fluke casting","Old bottle"};
        internal static readonly string[] Logs={"Seal log","Calf log","Glass log"};
        internal static readonly string[] Stories={
            "Keeper   ·   The calf circles back. Wait at the flukes after a quiet dive.",
            "Pilot   ·   The glass is older than the wreck. Try a lens on the loft scale.",
            "Diver   ·   A fluke mark hides a seam. Study the wheel in the sealed rooms.",
            "Keeper and pilot   ·   Same bottle, two tides. Try the glass scale in the loft.",
            "Pilot and diver   ·   They split the watch. Bring a second lamp to the vault hatch.",
            "Diver and keeper   ·   Both saw the calf. Return to the flukes in the reserve."
        };
        public int guestBook,lastSeat;
        internal static readonly string[] Audience={"School","Salvagers","Naturalists"};
        internal static readonly string[] Models={"Lantern","Swallow","Sea fan"};
        internal static readonly string[] Lamps={"Gold","Blue","Coral"};
        internal static readonly string[] Response={"A rigger recognizes a double rivet from the lost slipway.","A naturalist left a fluke rubbing. Look for its calf.","A lens maker traced the bottle to the west pier."};
        public int revision,edition,lead,stat,figure,plate,issueDay,delivery,gig,fiber,kit,loaned;
        public int glass,distortion,meal,links,wharf,run,scenes,visit,attention,regatta,gleam,cam,repair;
        public int[] berths=new int[6];
        // Persist only on the keeper's save. Connection seats are temporary and may be reused.
        [SerializeField] string[] nookOwners;
        internal const string Keeper="keeper";
        public int archive,history;
        public int wharfHull;
        internal static int Fact(HarborLog h,int i)
        {
            if(i==0)return h.openings;
            if(i==2)return h.Cabinet.amber+h.Cabinet.opal+h.Cabinet.green;
            int visits=0;
            if(h.coves!=null)foreach(var site in h.coves)visits+=site?.giants?.visits??0;
            return visits;
        }
        internal static bool Fits(int job,int fly)=>job switch
        {
            0=>TackleBook.Tail(fly)==1 && TackleBook.Knot(fly)<2,
            1=>TackleBook.Sink(fly)>.21f,
            _=>TackleBook.Roll(fly,2)<.46f
        };
        internal static int Blur(int heat,int turn,int breath)=>Math.Abs(heat-1)*2+Math.Abs(turn-breath);
        internal static int Seating(int dish,int find,int log,int guest)
        {
            int host=guest%3,other=guest>=3?2:1;
            return (dish==host?1:0)+(find==(host+3-other)%3?1:0)+(log==(host+other)%3?1:0);
        }
        internal static string DinnerClue(int dish,int find,int log,int seat)
        {
            int host=seat%3,other=seat>=3?2:1;
            if(dish!=host)return "I came for "+Dishes[host].ToLowerInvariant()+".";
            if(find!=(host+3-other)%3)return "Show me the "+Keepsakes[(host+3-other)%3].ToLowerInvariant()+".";
            if(log!=(host+other)%3)return "Read the "+Logs[(host+other)%3].ToLowerInvariant()+".";
            return "I know that story.";
        }
        internal static int Dwell(int group,int order,int screens,int stop)
            =>(stop+order)%3==(group+1)%3?6-2*Math.Abs(stop-screens):1+Math.Abs(stop-screens);
        internal static int Interest(int group,int order,int screens)
        {
            int winner=0;
            for(int i=1;i<3;i++)if(Dwell(group,order,screens,i)>Dwell(group,order,screens,winner))winner=i;
            return (order+winner)%3;
        }
        internal static bool Pass(int wind,int tide,int wall)
        {
            var launch=new BasinRun(wind+tide*3+wall*9,0);
            while(!launch.Done)launch.Step(0,0);
            return launch.Home;
        }
        internal static Vector3 Glow(float t,int fins,int delay,int flow,int i)
        {
            float u=Mathf.Clamp01((t-.09f*i*delay)/(1-.18f*delay));
            return new Vector3((u-.5f)*1.68f,.127f,(i-1)*.338f+.159f*Mathf.Sin(u*Mathf.PI*(fins+1)+flow*.91f));
        }
        internal static bool Mesh(int gear,int cam,int linkage)=>((gear*2+cam+linkage)%3==1);
        internal static int Part(int recipe,int digit)=>digit==0?recipe%3:digit==1?recipe/3%3:recipe/9%3;
        internal int Nook(int slot)=>berths!=null && slot>=0 && slot<berths.Length?berths[slot]:0;
        internal SaltLoft Project(bool own)
        {
            if(!own)return new SaltLoft{revision=revision,berths=berths,wharf=wharf,wharfHull=wharfHull,cam=cam,repair=repair,regatta=regatta};
            var copy=(SaltLoft)MemberwiseClone();
            copy.nookOwners=null;
            return copy;
        }
        bool Belongs(int slot,string owner)=>nookOwners!=null && slot<nookOwners.Length && nookOwners[slot]==owner;
        internal int FindNook(string owner,int preferred,int reserved)
        {
            if(string.IsNullOrEmpty(owner) || preferred is <0 or >=6)return -1;
            for(int i=0;i<6;i++)
                if(Nook(i)!=0 && Belongs(i,owner))return (reserved&1<<i)==0?i:-1;
            // Legacy work has no known owner. Never hand it to whoever joins that seat next.
            for(int i=0;i<6;i++)
            {
                int slot=(preferred+i)%6;
                if(Nook(slot)==0 && (reserved&1<<slot)==0)return slot;
            }
            return -1;
        }
        internal bool Furnish(int slot,int key,bool remove,string owner=Keeper)
        {
            if(slot is <0 or >=6 || key is <0 or >=27 || string.IsNullOrEmpty(owner))return false;
            if(remove && Nook(slot)==0)return false;
            if(Nook(slot)!=0 && !Belongs(slot,owner) && !(remove && owner==Keeper))return false;
            if(!remove && FindNook(owner,slot,0)!=slot)return false;
            if(berths==null || berths.Length!=6)Array.Resize(ref berths,6);
            if(nookOwners==null || nookOwners.Length!=6)Array.Resize(ref nookOwners,6);
            if(remove)
            {
                archive=berths[slot];history|=1<<(archive-1);
            }
            nookOwners[slot]=remove?null:owner;
            berths[slot]=remove?0:key+1;revision++;return true;
        }
        internal string Dispatch(HarborLog h,int voyage,int type,int key,int aux)
        {
            if(type is <0 or >8 || key<0 || key>=(type==1?TackleBook.Patterns:27) || aux is <0 or >5)return null;
            int a=key%3,b=key/3%3,c=key/9;
            string note;
            switch(type)
            {
                case 0:
                    if(aux>3 || Fact(h,a)<1 || Fact(h,b)<1 || edition>delivery)return null;
                    lead=a;stat=b;figure=Fact(h,b);plate=aux;edition++;issueDay=voyage;
                    note="Issue "+edition+"   ·   Look for a response next voyage.";break;
                case 1:
                    if(aux!=0 || (h.Tackle.saved&(1<<key))==0 || loaned>0 ||
                        key>=TackleBook.Basic && (fiber&(1<<(key-TackleBook.Basic)))==0)return null;
                    kit=key;loaned=voyage+1;note="Prototype sent. Return after another voyage.";break;
                case 2:
                    if(Fact(h,2)==0)return null;
                    glass=key+1;distortion=Blur(a,b,c);
                    note=distortion==0?"A clear survey lens.":"A rippled habitat dome.";break;
                case 3:
                    if(Fact(h,b)==0 || Fact(h,c)==0)return null;
                    meal=key+1;lastSeat=aux;links=Seating(a,b,c,aux);
                    if(links==3)guestBook|=1<<aux;
                    note=links==3?Stories[aux]:DinnerClue(a,b,c,aux);break;
                case 4:
                    if(aux>3)return null;
                    // Save the design only. A visitor can borrow it without editing the owner's log.
                    wharf=key+1;wharfHull=aux;run++;
                    note=aux>0?BasinRun.Hulls[aux-1]+" challenge saved. Visitors can borrow it at the basin.":
                        Pass(a,b,c)?"Model docked. Course saved.":"Shoal contact. Challenge saved for another attempt.";break;
                case 5:
                    note=HostTour(key,aux);
                    if(note==null)return null;
                    break;
                case 6:
                    regatta=key+1;gleam|=1<<key;note="Pattern saved. Watch the regatta from the pier.";break;
                case 7:
                    return Furnish(aux,key,false)?"Welcome puzzle mounted.":null;
                default:
                    if(!Mesh(a,b,c))return null;
                    cam=key+1;repair=c==0?1:2;
                    note=repair==1?"Wind pointer mounted on the pier.":"Wave knocker mounted on the pier.";break;
            }
            revision++;
            return note;
        }
        internal bool Mail(int voyage)
        {
            bool waiting=loaned>0 && voyage>=loaned;
            bool post=edition>delivery && voyage>issueDay;
            bool restore=!post && pressIssue==0 && delivery>0 && edition==delivery;
            if(!waiting && !post && !restore)return false;
            if(waiting)
            {
                if(Fits(gig,kit)){fiber|=1<<gig;gig=(gig+1)%3;}
                loaned=0;
            }
            if(post)delivery=edition;
            if(!DeliverIssue() && !waiting && !post)return false;
            revision++;return true;
        }
    }

    // The hull's line is sampled at 20 Hz in millimetres on the model. The wind, tide and
    // breakwater travel with the challenge. The best crossing stays on the local tabletop.
    internal sealed class BasinRun
    {
        internal static readonly string[] Hulls={"Clipper","Corsair","Survey"};
        internal const int Start=-1080,Dock=886,MaxSteps=360;
        internal readonly int wind,tide,wall,hull;
        internal readonly Vector3[] line=new Vector3[MaxSteps+1];
        internal readonly int[] picked=new int[3];
        internal int x=Start,z,drive,helm,ticks,lights,finish;
        internal bool Done=>finish!=0;
        internal bool Home=>finish==1;
        internal int Count=>(lights&1)+(lights>>1&1)+(lights>>2&1);
        internal int Score=>Home?1000-ticks+Count*400-Math.Abs(z)/4:0;
        internal int WallZ=>(wall-1)*279;
        internal static int Bank(int x)=>492-Math.Max(0,Math.Abs(x)-724)/3;
        internal static int BeaconX(int i)=>i==0?-582:i==1?0:453;
        internal int BeaconZ(int i)=>i switch
        {
            0=>-188-tide*51,
            1=>wall==1?(wind==0?-308:308):wall==0?192:-192,
            _=>182+wind*52
        };
        internal static Vector3 Point(int across,int offset)=>new(across*.001f,.141f,offset*.001f);
        internal int Drift
        {
            get
            {
                int pulse=Math.Abs((ticks+17*wall)%80-40)-20;
                int breeze=(wind-1)*(hull==1?5:3);
                int sweep=pulse*(2+tide*2)/20;
                // Slack water immediately behind the stones. The heavy launch carries less leeway.
                if(x>0 && x<260 && Math.Abs(z-WallZ)<286)return (sweep+breeze)/3;
                return hull==2?(sweep+breeze)/2:sweep+breeze;
            }
        }
        internal string Result=>finish switch
        {
            1=>"Docked",2=>"Bank contact",3=>"Reef contact",4=>"Hit the wall",
            5=>"Missed the dock",6=>"Too fast at dock",_=>"Under way"
        };
        internal BasinRun(int key,int boat)
        {
            wind=key%3;tide=key/3%3;wall=key/9;hull=boat;
            drive=hull==1?15:hull==2?10:12;
            line[0]=Point(x,z);
        }
        internal bool Step(int steer,int throttle)
        {
            if(Done || steer is <-1 or >1 || throttle is <-1 or >1)return false;
            int cruise=hull==1?15:hull==2?10:12;
            int target=throttle<0?6:throttle>0?cruise+7:cruise;
            drive+=Math.Clamp(target-drive,-2,2);
            int response=hull==2?4:hull==1?8:6;
            helm+=Math.Clamp(steer*(hull==2?19:24)-helm,-response,response);
            z+=helm+Drift;
            x=Math.Min(Dock,x+drive);
            line[++ticks]=Point(x,z);
            int beam=hull==2?49:36;
            if(Math.Abs(z)>Bank(x)-beam)finish=2;
            else if(Math.Abs(x-BeaconX(0))<117 && z>63-beam ||
                Math.Abs(x-BeaconX(2))<108 && z<beam-66)finish=3;
            else if(Math.Abs(x)<99 && Math.Abs(z-WallZ)<144+beam)finish=4;
            else if(x>=Dock)finish=Math.Abs(z)>112?5:drive>13?6:1;
            for(int i=0;i<3;i++)
                if(picked[i]==0 && Math.Abs(x-BeaconX(i))<=52 && Math.Abs(z-BeaconZ(i))<=88)
                {lights|=1<<i;picked[i]=ticks;}
            return true;
        }
    }
}
