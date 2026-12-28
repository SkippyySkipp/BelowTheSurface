using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    // A field transect is a snapshot. Neither changing law back home nor
    // another player's current can move probes or a capsule already at sea.
    internal sealed partial class CurrentStudy
    {
        public int fieldLaw,trigger,schools;
        internal int Rule=>!shoal && fieldLaw is >=1 and <=3?fieldLaw:0;
        internal string Tool=>Rule switch{1=>"Lift iron",2=>"Open shade",3=>"Ring bell",_=>"Send"};
        internal static int TripTime(int index)=>index==1?2:index==2?9:5;
        // A different, reachable combination for nine successive casts. Any
        // release reaching the school counts, including a different solution.
        internal int Habitat=>(int)(((uint)seed%9+((uint)round%9)*5)%9);
        internal Vector3 Rendezvous=>Passage(Habitat%3,18,Habitat/3);
        internal float Miss=>(Passage(cargo,18,trigger)-Rendezvous).magnitude;
        internal bool MetSchool=>Rule!=0 && inTransit>0 && Miss<=.92f;
        internal string LawResult=>MetSchool?$"School reached   ·   {HarborLog.Bits(schools)}/27 crossings":
            $"Missed the school by {Miss:0.0} m. Another transect is ready.";
        internal Vector3 Passage(int layer,float seconds,int timing)
        {
            var p=origin-Vector3.up*Soundings[layer];
            var tide=Quaternion.Euler(0,(round*47+seed%83)%360,0);
            int law=Rule,trip=TripTime(timing);
            float fraction=Mathf.Clamp(seconds,0,12);
            for(int j=0;j<12 && j<fraction;j++)
            {
                if(law==2 && j>=trip)break;
                var rate=Player.Thermocline.Sample(p,origin.y);
                rate.y=0;
                float dt=Mathf.Min(1,fraction-j);
                float flow=law==3 && j>=trip?-1:1;
                p+=tide*(rate+new Vector3(.17f,0,.368f))*(flow*dt);
                if(law==1 && j>=trip)
                    p.y=origin.y-Soundings[layer]*(1-Mathf.SmoothStep(0,.93f,(j+dt-trip)/3f));
            }
            p.y=Mathf.Lerp(p.y,origin.y,Mathf.InverseLerp(12,18,seconds));
            return p;
        }
    }

    // One side ocean per captain, scoped to this save. The launch, field tools,
    // schools and recovery puzzles read the same rule without mutating a shared site.
    internal sealed partial class OffingBook
    {
        public int oceanLaw,lawVoyages,lawStudies,studySite;
        public Vector3 studyBed;
        public long studyStart;

        internal int ActiveLaw=>oceanLaw is >=1 and <=3?oceanLaw:0;
        internal string SeaName=>ActiveLaw==0?"Normal water":SidePass.Laws[ActiveLaw-1];
        internal static readonly string[] Outlook={
            "Ballast lifts lures and cases. Schools follow the iron up.",
            "Cover stills the current. Look beneath the shade for fish.",
            "Ring the bell to reverse the flow and turn the school."
        };
        internal bool SetLaw(int next)
        {
            if(next is <0 or >3 || next==ActiveLaw)return false;
            oceanLaw=next;
            StopStudy();
            revision++;
            return true;
        }
        void StopStudy(){studySite=0;studyBed=default;studyStart=0;}
        internal bool Studying(DivePlot plot)=>ActiveLaw>0 && studyStart>0 && plot!=null &&
            plot.seed==studySite && plot.bed==studyBed;
        internal float Progress(DivePlot plot,long ms)=>Studying(plot)?
            Mathf.SmoothStep(0,1,Mathf.Clamp01((ms-studyStart)*.0004f)):0;
        internal static Vector3 FieldBase(DivePlot plot)
        {
            var foot=plot.bed+new Vector3((plot.seed&1)==0?6.21f:-6.21f,0,-8.64f);
            foot.y=Seafloor.Height(foot)+.04f;
            return foot;
        }
        internal Vector3 Instrument(Vector3 foot,float phase)=>foot+(ActiveLaw switch
        {
            1=>new Vector3(0,.94f+phase*1.86f,0),
            2=>new Vector3(0,.58f,.01f),
            _=>new Vector3(0,1.23f,0)
        });
        internal Vector3 Shoal(Vector3 foot,float phase)=>foot+(ActiveLaw switch
        {
            1=>new Vector3(.42f,.81f+phase*1.96f,-.66f),
            2=>new Vector3(2.07f-2.07f*phase,.67f,-.53f),
            _=>new Vector3(1.96f-3.92f*phase,1.33f,-.43f)
        });
        internal string StudyHint=>ActiveLaw switch
        {
            1=>"Observe the rising fish from below",
            2=>"Hold still at the edge of the shade",
            _=>"Follow the turn. Watch from the west"
        };
        internal string GearHint=>ActiveLaw switch
        {
            1=>"Release the iron keel",2=>"Unfurl the shade",_=>"Ring the current bell"
        };
        internal bool Steady(Vector3 offset,float speed)
        {
            if(!(speed<=.87f && offset.sqrMagnitude>=.86f*.86f && offset.sqrMagnitude<=2.9f*2.9f))return false;
            return ActiveLaw switch
            {
                1=>offset.y<-.34f,
                2=>Mathf.Abs(offset.y)<.58f,
                3=>offset.x<-.48f,
                _=>false
            };
        }
        internal bool SampleLaw(DivePlot plot,int index,bool observe,Vector3 offset,float speed,long ms)
        {
            if(ActiveLaw==0 || plot==null || (uint)index>=3 || ms<=0 || plot.seed<=0 ||
                observe!=Studying(plot) || !(offset.sqrMagnitude<=2.9f*2.9f))return false;
            if(!observe)
            {
                studyBed=plot.bed;studySite=plot.seed;studyStart=ms;
            }
            else
            {
                if(Progress(plot,ms)<.99f || !Steady(offset,speed))return false;
                lawStudies|=1<<(3*(ActiveLaw-1)+index);
                StopStudy();
            }
            revision++;
            return true;
        }
    }
}
