using System;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    [Serializable] internal sealed class PilotBook
    {
        internal static readonly string[] Titles={"Free sailing","Ride the breaker","The impossible tow","Pocket pilot","Harbor pilot","Fleet relay","Six plans"};
        internal static readonly string[] Freight={"Garden","Tall mast","Side load"};
        internal static readonly string[] Arrivals={"Tall schooner","Deep keel","Nervous crew"};
        internal static readonly string[] Symbols={"Circle","Pair","Triangle"};
        internal static readonly string[] Loads={"Island mail","Glass lamps","Iced catch"};
        internal static readonly string[] Care={"Brace across heavy seas.","Fragile. Lash before sharp turns.","First ice melts at 30 s. Refresh at the deck."};
        public int revision,rig,tunnel,visitor,visits,logbook;
        public int second,third;
        public int cargo,lastManifest,lastCargo,lastIntact,cleanLoads;
        internal int Load=>Mathf.Clamp(cargo,0,2);
        public int[] best;
        public Vector2[] trace;
        internal int Score(int course)=>best?.Length==6 && course is >=1 and <=5?best[course]:0;
        internal bool Alter(HarborLog h,int op,int value)
        {
            if(value is <0 or >5)return false;
            if(op==110 && value<3)rig=value;
            else if(op==110)cargo=value-3;
            else if(op==111 && value<3)tunnel=(tunnel+Mathf.RoundToInt(Mathf.Pow(3,value))*(Digit(value)==2?-2:1))%27;
            else if(op==112 && value<3)visitor=value;
            else if(op is 113 or 114 && value>0 && h.Owns(5+value) && value!=h.vessel)
            {
                if(op==113){second=value;if(third==value)third=0;}
                else if(value!=second)third=value;
                else return false;
            }
            else return false;
            revision++;
            return true;
        }
        internal bool Allows(HarborLog h,int course)
        {
            bool Owned(int v)=>v is >=1 and <=5 && h.Owns(v+5);
            if(course==6)return Owned(h.vessel) && h.stageBook is {Charted:true};
            return course is >=1 and <=5 && Owned(h.vessel) && (course!=3 || h.vessel==5) &&
                (course!=5 || Owned(second) && Owned(third) && second!=third && h.vessel!=second && h.vessel!=third);
        }
        internal int Digit(int i)=>tunnel/(i==0?1:i==1?3:9)%3;
        internal void Finish(int course,float elapsed,Vector2[] line)
        {
            if(best?.Length!=6)best=new int[6];
            int time=Mathf.Max(1,Mathf.RoundToInt(elapsed*10));
            if(best[course]==0 || best[course]>time)best[course]=time;
            if(course==1 && line!=null)trace=line;
            if(course==4)logbook|=1<<visitor;
            visits=Math.Min(99999,visits+1);revision++;
        }
    }
    internal sealed partial class HarborLog
    {
        public PilotBook pilot;
        internal PilotBook Pilot=>pilot??=new();
    }
}
