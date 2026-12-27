using System;
using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    [Serializable] internal sealed class PetrelCabinet
    {
        internal static readonly string[] Names={"Jaw and skull","Rib cage","Tail fan","Bottle green","Sea opal","Amber"};
        internal static readonly string[] Models={"Jaw","Ribs","Fan","Fern","Milk","Amber"};
        // Base-three colour codes. Keep the original four save IDs in place.
        internal const int Presets=4;
        static readonly int[] orders={21,16,3,20,0,1,2,4,5,6,7,8,9,10,11,12,13,14,15,17,18,19,22,23,24,25,26};
        internal static readonly string[] Patterns={
            "Tide line","Lantern path","Kelp crown","Amber tide","Eelgrass","Frost tip","Gull light",
            "Ice shelf","Late thaw","Cove fire","Inner flame","Sea lanterns","Green reach","Blue sound",
            "Early watch","Rain pool","Sea mist","First sun","Wick","Sundown","Last light","Late sun",
            "Summer pier","Lantern fog","Spring dusk","Moonrise","Honey comb"
        };
        internal string DisplayName=>pattern>0 && pattern<=Patterns.Length?Patterns[pattern-1]:"No inlay";
        internal const int Pieces=6;
        public int seed,pass,taken,bones,installed,pattern,revision;
        public int green,opal,amber,wrack;
        internal int DisplayKey=>installed*32+pattern;
        internal bool Stranded(int color,int stage)=>color is >=0 and <3 && color<=stage &&
            (wrack&(1<<color))==0 && Count(color)<99;
        internal bool Beachcomb(int color,int stage,int expected)
        {
            if(expected!=revision || !Stranded(color,stage))return false;
            wrack|=1<<color;
            if(color==0)green++;
            else if(color==1)opal++;
            else amber++;
            revision++;
            return true;
        }
        internal int Count(int i)=>i switch{0=>green,1=>opal,_=>amber};
        static int Weight(int slot)=>slot==0?1:slot==1?3:9;
        internal static int ColorAt(int style,int slot)=>orders[style-1]/Weight(slot)%3;
        internal static int Recut(int style,int slot)
        {
            if(style<=0 || style>orders.Length || (uint)slot>=3)return style;
            int code=orders[style-1]+Weight(slot)*(ColorAt(style,slot)==2?-2:1);
            return Array.IndexOf(orders,code)+1;
        }
        static int Need(int style,int color)
        {
            if(style<=0 || style>Patterns.Length)return 0;
            int count=0;
            for(int i=0;i<3;i++)if(ColorAt(style,i)==color)count++;
            return count;
        }
        internal int Available(int color)=>Count(color)-Need(pattern,color);
        internal bool CanFit(int style)
        {
            if(style<0 || style>Patterns.Length || pattern==style)return false;
            for(int i=0;i<3;i++)if(Count(i)<Need(style,i))return false;
            return true;
        }
        internal string Materials(int style)
        {
            string text="";
            for(int i=0;i<3;i++)
            {
                int n=Need(style,i);
                if(n>0)text+=(text==""?"":"   ·   ")+Names[i+3]+" "+Count(i)+"/"+n;
            }
            return text;
        }

        internal bool Visible(TideVault v,int i)
        {
            if((uint)i>=Pieces || v?.survey?.marks?.Length!=Pieces)return false;
            if(i<3 && (bones&(1<<i))!=0 || i>=3 && Count(i-3)>=99)return false;
            return seed!=v.seed || pass!=v.survey.pass || (taken&(1<<i))==0;
        }
        internal bool Recover(TideVault v,int i)
        {
            if(!Visible(v,i))return false;
            if(seed!=v.seed || pass!=v.survey.pass)
            {
                taken=0;seed=v.seed;pass=v.survey.pass;
            }
            taken|=1<<i;
            if(i<3)bones|=1<<i;
            else if(i==3)green++;
            else if(i==4)opal++;
            else amber++;
            revision++;
            return true;
        }
        internal bool Mount(int i,int expected)
        {
            if(expected!=revision || (uint)i>=3 || (bones&(1<<i))==0 || (installed&(1<<i))!=0)return false;
            installed|=1<<i;
            revision++;
            return true;
        }
        internal bool Arrange(int style,int expected)
        {
            if(expected!=revision || !CanFit(style))return false;
            pattern=style;
            revision++;
            return true;
        }
        internal static Vector3 Spot(PetrelSurvey area,int i)
        {
            var at=area.marks[i]+new Vector3((i%2==0?.59f:-.59f),0,.39f);
            at.y=Seafloor.Height(at)+(i<3?.162f:.047f);
            return at;
        }
        internal static Vector3 Pivot(int i)=>i switch
        {
            0=>new Vector3(-.398f,.252f,0),
            1=>new Vector3(-.091f,.248f,0),
            2=>new Vector3(.309f,.269f,0),
            _=>Vector3.zero
        };
    }
}
