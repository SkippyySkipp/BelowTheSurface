using System;
using UnityEngine;

namespace BelowTheSurface.Ocean
{
    [Serializable] internal sealed class DenPuzzle
    {
        public int props,placed,shown,solution,demonstrations,solves;
        public long moved,copy;
        public bool built;
        internal static readonly string[] Items={"Jade","Spool","Cockle"};
        internal static readonly string[] Habits={"Stacks","Hides","Lines up"};
        internal int Preference(int seed)=>(int)((uint)seed%3);
        internal int Button(int seed,int progress)=>((int)((uint)seed%3)+(progress*(1+((seed>>2)&1)))+solves)%3;
        internal bool Ready=>placed==7;
        internal bool Learnt=>demonstrations>=2;
        internal bool Act(int op,int n,int seed,long ms)
        {
            if(op==80 && n is >=0 and <=2 && (props&(1<<n))==0)
            {
                props|=1<<n;moved=ms;return true;
            }
            if(!Ready || copy>0)return false;
            if(op==81 && n is >=0 and <=2 && !Learnt)
            {
                if(n!=Button(seed,shown)){shown=0;return true;}
                shown++;
                if(shown==3){shown=0;demonstrations++;}
                return true;
            }
            if(op==82 && n==0 && Learnt && !built)
            {built=true;copy=ms;solution=0;return true;}
            if(op==83 && n==0 && built && solution==3)
            {solves=Math.Min(10007,solves+1);built=false;shown=0;solution=0;demonstrations=1;return true;}
            return false;
        }
        internal bool Step(long ms,bool quiet,bool audience)
        {
            if(placed!=props && quiet && ms-moved>=2200)
            {placed=props;return true;}
            if(copy>0 && audience && ms-copy>920)
            {
                solution++;
                copy=solution==3?0:ms;
                return true;
            }
            return false;
        }
        internal Vector3 Arrangement(int seed,int index)
        {
            if((placed&(1<<index))==0)return new Vector3(.181f+.102f*index,.044f,-.286f);
            return Preference(seed) switch
            {
                0=>new Vector3(.234f,.052f+index*.044f,.029f),
                1=>new Vector3((index-1)*.112f,.032f,.233f),
                _=>new Vector3(-.219f,.042f,.18f-.123f*index)
            };
        }
    }
}
