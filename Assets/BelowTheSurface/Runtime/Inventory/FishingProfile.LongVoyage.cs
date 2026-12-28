using System;
using BelowTheSurface.Ocean;

namespace BelowTheSurface.Inventory
{
    // Each crossing is reconstructed by the host from its checkpoint. Only
    // choices which change later water are retained. No commands, item ids,
    // account pictures or coordinates need to go into a favorite.
    [Serializable] internal sealed class LongVoyage
    {
        public int source,root,opening,law,stage,branches,rig,recipe,terms,landing,score,suggested;
        public int bearings;
        public bool chart,hold,dusk;
        internal static readonly string[] Origins={"Open water","Last oxygen drill","Retired vessel","Reef study",
            "Postcard bay","Bound atlas","Last bottle"};
        internal static readonly string[] Weather={"Ebb","Cross sea","Tidal race"};
        internal static readonly string[] Places={"Broken coast","Needle Sound","The ferry road","Reef shallows"};
        internal static readonly string[] Effects={"Keel cuts drift","Brake speeds turns","Paddle widens gates"};
        internal int Mode=>stage switch{0=>1,1=>2,2=>6,3=>5,_=>-1};
        internal bool Valid=>(uint)source<7 && root is >=1 and <=170003 && (uint)opening<4 && (uint)law<4 &&
            (uint)bearings<=27 && (!dusk || source==4) &&
            (uint)stage<=4 && (uint)branches<81 && (uint)rig<3 && (uint)recipe<27 && (uint)terms<8 &&
            (uint)landing<8 && (uint)score<=12000 && (uint)suggested<=1296 &&
            (stage>0 || rig==0 && !chart && score==0) && (stage>1 || recipe==0) &&
            (stage>2 || terms==0) && (stage==4 || landing==0);
        int Weight=>stage switch{0=>1,1=>3,2=>9,_=>27};
        internal int Branch=>branches/Weight%3;
        internal int Load=>stage switch
        {
            0=>opening,1=>rig+(chart?3:0),2=>recipe,3=>terms,_=>landing
        };
        internal int Front=>(root+Load+stage+Branch)%3;
        internal int Basis=>31+(root*79+stage*1103+Branch*541+Load*1999)%170003;
        internal int Ticket=>stage*200000+Basis;
        internal LongVoyage Snapshot()=>(LongVoyage)MemberwiseClone();
        internal int Bearing(int index)=>bearings==0?0:(bearings-1)/(index==0?1:index==1?3:9)%3-1;
        static string Direction(int side)=>side<0?"Left":side>0?"Right":"Centre";
        internal string Trace=>Direction(Bearing(0))+" › "+Direction(Bearing(1))+" › "+Direction(Bearing(2));
        internal int Loan=>recipe/9;
        internal int Seal=>1+rig+3*((chart?1:0)+2*(recipe+27*terms));
        internal int NextOpening=>1+(rig+Loan+landing+HarborLog.Bits(terms))%3;
        internal int Plan(int at)=>suggested==0?0:stage switch
        {
            0=>(suggested-1)%3,
            1=>(suggested-1)/(at==0?6:at==1?18:54)%3,
            2=>(suggested-1)/162,
            _=>0
        };
        internal void ChangeCourse()=>branches+=((Branch+1)%3-Branch)*Weight;
        internal LongVoyage Replay()=>new LongVoyage
        {
            source=source,root=root,opening=opening,law=law,branches=branches,hold=hold,suggested=Seal,
            bearings=bearings,dusk=dusk
        };
        internal string Ocean=>law==0?"Normal water":SidePass.Laws[law-1];
        internal string Conditions=>Weather[Front]+"   ·   "+(Front==0?"Slower drift":Front==1?"Changing gusts":"Moving gates");
        internal string Aid=>stage switch
        {
            0=>opening==0?"Choose your escape rig":"Start with "+CastawayRun.Parts[2*(opening-1)],
            1=>(rig==0?"Sail speeds turns":rig==1?"Beacon opens earlier":"Rudder cuts drift")+(chart?" + chart":""),
            2=>Effects[Loan],
            3=>terms==0?"Settle the skiff for three shots":
                ((terms&1)!=0?"Less drift  ":"")+((terms&2)!=0?"Wider gates  ":"")+((terms&4)!=0?"Longer shots":""),
            _=>CastawayRun.Shores[NextOpening]+" next"
        };
        internal string Route=>CastawayRun.Rigs[rig]+" / "+SidePass.Loan[recipe%3]+" › "+SidePass.Loan[recipe/3%3]+
            " › "+SidePass.Loan[Loan]+" / "+HarborLog.Bits(terms)+" promises";

        internal void Finish(SidePass run,CastawayRun island)
        {
            if(stage==0){rig=run.kit;chart=island.Chart;}
            if(stage==1)recipe=run.recipe;
            if(stage==2)terms=run.kit;
            if(stage==3)landing=run.turns;
            score+=run.Score;
            stage++;
        }
    }

    internal sealed partial class OffingBook
    {
        public LongVoyage passage,lastPassage,keptPassage;
        public int passages,passageBest,passageStarts;
        // JsonUtility can materialize a null inline object as an all-zero
        // instance on load or replication. Real charts start at root one.
        internal LongVoyage ActivePassage=>passage?.root==0?null:passage;
        internal bool Pinned=>lastPassage is {Valid:true,stage:4} last && keptPassage is {Valid:true,stage:4} pin &&
            pin.source==last.source && pin.root==last.root && pin.branches==last.branches && pin.opening==last.opening && pin.law==last.law &&
            pin.Seal==last.Seal && pin.hold==last.hold && pin.bearings==last.bearings && pin.dusk==last.dusk;

        // Retain the shape of the source in three left/centre/right marks.
        // Each is relative, so replay still works if the original is replaced.
        int TraceBearings(int source,int mark)
        {
            static int Band(float v)=>v<-.2f?0:v>.2f?2:1;
            static int Line(int a,int b,int c)=>1+a+3*b+9*c;
            if(source==1)
            {
                int Lane(int stop)=>Band(track[(track.Length-1)*stop/3].x-track[0].x);
                return Line(Lane(1),Lane(2),Lane(3));
            }
            if(source==2 && LegendRun.Read(flagship.route,out var ship))
                return Line(Band(ship.Gate(0)*.01f),Band(ship.Gate(1)*.01f),Band(ship.Gate(2)*.01f));
            if(source==3)return Line(0,1,2);
            if(source==5)
            {
                int left=mark/10%10,right=mark%10;
                return Line(left%3,(left+right+mark/1000%10)%3,right%3);
            }
            if(source==6)return Line(BottleRoute.Digit(mark,0)%3,BottleRoute.Digit(mark,1)%3,BottleRoute.Digit(mark,2)%3);
            return 0;
        }

        // Only the pilot's own, previously recorded material is eligible.
        // The guest transmits a source selector, never a seed or result.
        internal bool Origin(HarborLog home,int source,out int mark)
        {
            mark=0;
            switch(source)
            {
                case 0:return true;
                case 1:if(near<=0 || track==null || track.Length<2)return false;
                    mark=unchecked(seed+front*379+safeDepth*11);return true;
                case 2:if(!LegendRun.Read(flagship?.route,out var ship))return false;
                    mark=ship.clock+ship.rig*41+ship.original*701;return true;
                case 3:if(ReefBest==0)return false;mark=ReefBest;return true;
                case 4:if(chart is <=0 or >999999)return false;mark=chart;return true;
                case 5:if(home?.atlas is not {bound:>0,cover:>0} atlas)return false;
                    mark=atlas.cover;return true;
                case 6:mark=home?.bottle?.previous??0;return BottleRoute.Printable(mark);
                default:return false;
            }
        }
        internal bool LongOrder(HarborLog home,int place,int action,int ticket,string proof,out string report)
        {
            report=null;
            if(home?.offing!=this || ticket!=revision || action<0 || action>13 ||
                action!=13 && !string.IsNullOrEmpty(proof))return false;
            var route=ActivePassage;
            if(action<=9)
            {
                if(route!=null)return false;
                if(action<7)
                {
                    if(!Origin(home,action,out int mark))return false;
                    int number=NextPass(passageStarts);
                    var prior=lastPassage is {Valid:true,stage:4}?lastPassage:null;
                    int mix=unchecked(place+number*3571+mark*97+action*193+17*(prior?.Seal??0));
                    route=new LongVoyage{source=action,root=1+(int)((uint)mix%170003),
                        opening=prior?.NextOpening??Math.Clamp(escape,0,3),law=ActiveLaw,
                        bearings=TraceBearings(action,mark),dusk=action==4 && mark%10<4};
                    passageStarts=number;
                }
                else
                {
                    var charted=action==9?keptPassage:lastPassage;
                    if(charted is not {Valid:true,stage:4})return false;
                    if(action==8)
                    {
                        if(Pinned)return false;
                        keptPassage=lastPassage.Snapshot();
                        report="Favorite kept. The original law and all four crossings are saved.";
                        revision++;return true;
                    }
                    route=charted.Replay();
                }
                passage=route;
                report=route.Ocean+"   ·   "+route.Conditions+". Choose Sail.";
            }
            else if(action==12)
            {
                if(route==null)return false;
                passage=null;
                report="Voyage set aside. The last complete route and favorite are safe.";
            }
            else
            {
                if(route is not {Valid:true,stage:<4})return false;
                if(action==10)
                {
                    route.ChangeCourse();
                    report=route.Conditions+". Earlier crossings stay on file.";
                }
                else if(action==11)
                {
                    route.hold=!route.hold;
                    report=route.hold?"Hold Space to move. Release it to pause.":"Tap Space to start or pause.";
                }
                else
                {
                    if(!ReplayCrossing(home,route.Mode,place,proof,route,out var run,out var shore))return false;
                    route.Finish(run,shore);
                    if(route.stage<4)report="Landfall. "+route.Aid+"   ·   "+route.Conditions;
                    else
                    {
                        lastPassage=route;
                        passage=null;
                        passages=NextPass(passages);
                        passageBest=Math.Max(passageBest,route.score);
                        report="Four crossings   ·   "+route.score+" points   ·   "+route.Aid;
                    }
                }
            }
            revision++;return true;
        }
    }

    public sealed partial class FishingProfile
    {
        internal bool FileVoyage(int place,int action,int revision,string proof,out string report)
        {
            report=null;
            if(FixedMarket || OnlineCargo!=null || OnlineGearPurchase!=null)return false;
            var h=Harbor;
            var book=h.Offing;
            // Only the active chart changes in place. Finishing and pinning
            // replace references, so keep the original completed charts.
            var before=(book.passage?.Snapshot(),book.lastPassage,book.keptPassage,
                book.revision,book.passages,book.passageBest,book.passageStarts);
            if(!book.LongOrder(h,place,action,revision,proof,out report))return false;
            if(CommitVoyage(()=>(book.passage,book.lastPassage,book.keptPassage,book.revision,
                book.passages,book.passageBest,book.passageStarts)=before))return true;
            report=LogUnwritten;
            return false;
        }
    }
}
