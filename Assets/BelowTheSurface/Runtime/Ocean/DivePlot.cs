using System;
using System.Collections.Generic;
using BelowTheSurface.Inventory;
using UnityEngine;

namespace BelowTheSurface.Ocean
{
    public sealed partial class OceanRenderer
    {
        // Only populated around active construction. Keep unrelated reef cells
        // intact, including the original seed and every reserved landmark.
        internal readonly List<Vector3> workBeds=new(),studyBeds=new();
        internal bool InsideStudy(Vector3 p,float radius)
        {
            foreach(var centre in studyBeds)
                if(Mathf.Abs(p.x-centre.x)<2.68f+radius && Mathf.Abs(p.z-centre.z)<1.87f+radius)return true;
            return false;
        }
        internal bool InsideWorkshop(Vector3 p,float radius)
        {
            foreach(var site in workBeds)
            {
                float x=p.x-site.x,z=Mathf.Abs(p.z-site.z);
                if(z>13+radius || Mathf.Abs(x)>10+radius)continue;
                if(Mathf.Abs(x)<4.88f+radius && z<8.3f+radius ||
                    Mathf.Abs(x)<1.13f+radius && z<12.3f+radius ||
                    Mathf.Abs(x-7.41f)<2.16f+radius && z<6.67f+radius ||
                    Mathf.Abs(x+7.65f)<2.47f+radius && z<5.86f+radius)return true;
            }
            return false;
        }
    }
    [Serializable] internal sealed class DivePlot
    {
        public Vector3 bed;
        public int seed,revision,kind,holes,trim,flood,first,roll,lenses,tint,day,dusk;
        public int course,planFirst,savedLayout;
        public TideWorks works;
        public LowChapel chapel;
        internal LowChapel Chapel=>chapel??=new();
        public FlukeBook giants;
        internal FlukeBook Giants=>giants??=new();
        public DenPuzzle puzzle;
        internal DenPuzzle Puzzle=>puzzle??=new();
        public SepiaHunt sepia;
        internal SepiaHunt Hunter=>sepia??=new();
        public SilverRun run;
        internal SilverRun Silver=>run??=new();
        internal TideWorks Workshop=>works??=new();
        internal Vector3 Console=>bed+TideWorks.Dial;
        public int cup,observed,place,reports;
        public long left,requested;
        public bool emptyWater,tenant;
        internal const int Settle=60;
        internal static readonly string[] Banks={"West shelf","East shelf","North shelf"};
        static readonly string[] Prefix={"Pepper","Lantern","Wandering","Honey","Eightfold","Lost","Salt","Blue","Dappled","Pocket","Copper","Velvet"};
        static readonly string[] Suffix={"Teacup","Grotto","Guest","Shelter","Lantern","Sailor","Visitor","Gardens","Knot","Lookout","Harbour"};
        internal const int Combinations=132;
        internal static string Label(int entry)=>entry is >=1 and <=Combinations?
            Prefix[(entry-1)%Prefix.Length]+" "+Suffix[(entry-1)/Prefix.Length]:"Uncharted den";
        internal string Caption=>Label(place);
        internal bool HasCup=>cup is >=1 and <=3 && Station && Landed && opened;
        internal bool Named=>HasCup && tenant && place>0;
        internal bool Watch(long now)=>Named && now>=requested;
        internal Vector3 Den
        {
            get
            {
                var q=bed+(cup==3?new Vector3(4.6f,0,8.792f):new Vector3(cup==1?-7.75f:7.75f,0,-5.844f));
                q.y=Seafloor.Height(q)+.009f;
                return q;
            }
        }
        // The host must see the crew leave. Waiting in front of the cup cannot summon a tenant.
        internal bool Colonise(long now,bool quiet)
        {
            if(!HasCup || tenant || !quiet || left<=0 || now<left)return false;
            bool change=!emptyWater;
            emptyWater=true;
            if(now-left>=Settle){tenant=true;return true;}
            return change;
        }
        internal string Request=>(reports%3) switch
        {
            1=>"Record a profile from the east",
            2=>"Count suckers from the west",
            _=>"Survey the eyes from the south"
        };
        internal bool InPosition(Vector3 delta)
        {
            if(delta.sqrMagnitude<1.36f*1.36f || delta.sqrMagnitude>3.35f*3.35f)return false;
            return reports%3==1?delta.x>.83f:reports%3==2?delta.x<-.83f:delta.z<-.83f;
        }
        public long dropped;
        public bool opened;
        internal const int Seconds=16;
        internal Vector3 Post=>bed+new Vector3(0,1.517f,-11.44f);
        internal Vector3 Pivot=>bed+Vector3.up*4.238f;
        internal bool Station=>kind==1;
        internal bool Landed=>flood==7 && dropped==0;
        internal bool Moving=>flood==7 && dropped>0;
        // A system clock reset between sessions can strand the packet in
        // mid-water. Recheck occupancy on the host even after a clock reset.
        internal bool Due(long now)=>Station && Moving && now>0 && (now-dropped>=Seconds || dropped-now>Seconds);
        internal static bool InHullZone(Vector3 q)=>Mathf.Abs(q.x)<7 && Mathf.Abs(q.z)<8.1f && q.y is > -8f and <7f;
        internal static bool InWorkZone(Vector3 d)=>d.y is >=-3f and <=7.5f &&
            (Mathf.Abs(d.x+7.65f)<2.13f && Mathf.Abs(d.z)<3.37f ||
             Mathf.Abs(d.x-7.41f)<2.27f && Mathf.Abs(d.z+.621f)<3.78f);
        internal string Clearance(Vector3 position,long now)
        {
            if(!Station || !Moving)return null;
            var d=position-bed;
            if(InHullZone(position-Pivot) || InWorkZone(d))
            {
                var part=InHullZone(position-Pivot)?Bays[d.z< -2?0:d.z>2?2:1]:d.x<0?"Reef":"Mill";
                return part+"   ·   Swim south past the stern or rise above the keel to clear the landing.";
            }
            return Due(now)?"Landing paused   ·   Clear the hull, coral frames and channel.":null;
        }
        internal Quaternion Angle=>Quaternion.Euler(0,0,roll);
        internal Vector3 Point(Vector3 local)=>Pivot+Angle*local;
        internal static readonly string[] Bays={"Stern","Waist","Bow"};
        internal static readonly string[] Glass={"Honey","Turquoise","Violet"};
        internal static readonly string[] Names={"Plover Sound","Sable Inlet","Limpet Banks"};
        internal static readonly Vector3[] Lights={new(-2.202f,2.52f,-1.363f),new(2.118f,0,1.144f),new(-2.045f,-2.52f,1.251f)};
        internal static readonly Vector3 Panel=new(-1.341f,-2.53f,4.651f);
        internal int Mark(int index)=>(lenses>>(2*index))&3;
        internal int Required(int i)=>1+(int)(((uint)seed>>(3*i))%3);
        internal int Path
        {
            get
            {
                int i=0;
                while(i<3 && Required(i)==Mark(i))i++;
                return i;
            }
        }
        internal int Pigment=>Mathf.Abs(seed%3);
        internal bool Lit=>Path==3 && tint==Pigment;
        internal string Prints=>$"{Required(0)}   ·   {Required(1)}   ·   {Required(2)}   /   {Glass[Pigment]}";
        internal bool Stow(int clock)
        {
            if(clock<0 || clock>1)return false;
            int optics=1+lenses+(tint<<6);
            if(clock==0)day=optics;else dusk=optics;
            return true;
        }
        internal bool Recall(int clock)
        {
            int optics=(clock==0?day:clock==1?dusk:0)-1;
            if(optics<0 || optics>=192)return false;
            lenses=optics&63;tint=optics>>6;
            return true;
        }
        internal bool Wheel(int op,int index,long now)
        {
            if(op==0 && index is 1 or 2 && index!=kind && !Moving)
            {
                kind=index;
                return true;
            }
            if(!Station || Moving)return false;
            if(op==1 && index is >=0 and <3)
            {
                int bit=1<<index;
                if((holes&bit)!=0)return false;
                holes|=bit;return true;
            }
            if(op==2 && !Landed && index is >=-1 and <=1 && index!=trim){trim=index;return true;}
            if(op==3 && index is >=0 and <3 && !Landed && now>0)
            {
                int bit=1<<index;
                if((flood&bit)!=0)return false;
                if(flood==0)first=index;
                flood|=bit;
                if(flood==7)
                {
                    roll=trim==0?(first-1)*7:trim*(78+first*5);
                    dropped=now;
                }
                return true;
            }
            if(!Landed)return false;
            if(op==10 && opened && index is >=1 and <=3 && index!=cup && (cup==0 || observed>0))
            {
                cup=index;left=now;emptyWater=tenant=false;
                observed=0;
                return true;
            }
            if(op==11 && HasCup && tenant && observed==0){observed=1;return true;}
            if(op==12 && HasCup && observed>0 && place==0 && index is >=1 and <=Combinations)
            {
                place=index;return true;
            }
            if(op==13 && Watch(now) && observed>0 && reports<int.MaxValue)
            {
                reports++;requested=now+120;return true;
            }
            if(op==4 && index is >=0 and <3)
            {
                int offset=2*index;
                lenses=(lenses&~(3<<offset))|(((Mark(index)+1)&3)<<offset);
                return true;
            }
            if(op==5){tint=(tint+1)%3;return true;}
            if(op==6)return Stow(index);
            if(op==7)return Recall(index);
            if(op==8 && Lit && !opened){opened=true;return true;}
            return false;
        }
        internal static bool ClearWater(OceanRenderer sea,Vector3 p,out Vector3 floor)
        {
            floor=default;
            if(Mathf.Abs(p.x)<33 || p.z<17 || WinterLead.Overhead(p) || Seafloor.Reserved(sea,p.x,p.z,0,16) ||
                sea.ReefAt(p,13,out _) || Boats.DivingBell.Intersects(p,16))return false;
            float high=float.NegativeInfinity,low=float.PositiveInfinity;
            for(int i=-3;i<=3;i++)for(int j=-4;j<=3;j++)
            {
                var point=p+new Vector3(3*i,0,3*j);
                float h=Seafloor.Height(point);
                if(!float.IsFinite(h) || sea.Settings.waterLevel-h<13 || sea.Settings.waterLevel-h>64)return false;
                low=Mathf.Min(h,low);high=Mathf.Max(h,high);
                if(high-low>4.45f)return false;
                point.y=h+1.4f;
                if(DeepWater.ClearStone(point,1.23f)!=point)return false;
            }
            p.y=high+.12f;
            var sites=new List<Seafloor.Site>();
            Seafloor.Nearby(sea,p,32,sites,32);
            foreach(var site in sites)if((p-site.position).sqrMagnitude<Mathf.Pow(site.Radius+15,2))return false;
            floor=p;
            return true;
        }
    }
}
namespace BelowTheSurface.Inventory
{
    using BelowTheSurface.Ocean;
    internal sealed partial class HarborLog
    {
        public List<DivePlot> coves;
        public int coveIndex;
        public Vector3 fourthStop;
        internal int Permits=>Math.Min(3,Math.Max(0,openings));
        internal DivePlot Cove(int i)=>i>=0 && coves!=null && i<coves.Count?coves[i]:null;
    }
}
