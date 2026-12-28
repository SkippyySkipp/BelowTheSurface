using System;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    [Serializable] internal sealed class TackleBook
    {
        public int revision,rig,saved,marks,success,fastest;
        public int[] schools;
        public string track;
        public int lead,leadFlow,flow;
        internal static readonly string[] Heads={"Conch","Wing","Pearl"},Tails={"Thread","Weed","Fuse"};
        // Keep the first 27 save bits stable. The three returned fibers are
        // complete weaves, each with a different sink, drift and line response.
        internal static readonly string[] Weaves={"Eelgrass braid","Lead silk","Countertwist"};
        internal static readonly string[] WeaveNotes={"Flexible skirt with a slower drop","Deep cut, slower to lift","Stays steady in crossflow"};
        internal const int Basic=27,Patterns=30;
        internal static bool Legal(int code)=>code is >=0 and <Patterns;
        internal static int Blank(int code)=>code switch{27=>3,28=>19,29=>14,_=>code};
        internal static int Shell(int code)=>Blank(code)%3;
        internal static int Tail(int code)=>Blank(code)/3%3;
        internal static int Knot(int code)=>Blank(code)/9;
        internal static int Cycle(int code,int part)
        {
            code=Blank(code);
            int d=part==0?1:part==1?3:9;
            return code+(code/d%3==2?-2:1)*d;
        }
        internal static string Description(int code)=>code>=Basic && Legal(code)?
            Weaves[code-Basic]+" / "+Heads[Shell(code)]:
            Heads[Shell(code)]+" / "+Tails[Tail(code)]+" / "+(1+Knot(code))+" wraps";
        internal static float Roll(int code,int flow)
        {
            float baseRoll=Mathf.Max(0,(flow+1)*(.27f+.29f*Shell(code)+Tail(code)*.1f)-.71f-.449f*Knot(code));
            return code switch{27=>baseRoll*.59f,28=>baseRoll+.107f,29=>baseRoll*.18f,_=>baseRoll};
        }
        internal static float Sink(int code)=>code switch{27=>.065f,28=>.299f,29=>.152f,
            _=>.079f+.088f*Knot(code)+.011f*Shell(code)};
        internal static float TailBeat(int code)=>code switch{27=>8.37f,28=>3.91f,29=>5.36f,_=>4.7f+Tail(code)*1.831f};
        internal bool Tie(int code,int current,int fibers=0)
        {
            if(!Legal(code) || current is <0 or >2 || code>=Basic && (fibers&(1<<(code-Basic)))==0)return false;
            saved|=1<<code;rig=code;flow=current;revision++;
            return true;
        }
        internal bool File(int code,int weather,string text)
        {
            if(!Legal(code) || (saved&(1<<code))==0 || weather is <0 or >2 || text==null || text.Length is <12 or >320)return false;
            var run=new ThreadCast(code,weather);
            foreach(char command in text)
                if(command<'0' || command>'8' || run.landed || run.snag || !run.Tick(command-'0'))return false;
            if(!run.landed)return false;
            success=Math.Min(99999,success+1);
            marks|=1<<weather;
            if(fastest==0 || text.Length<fastest){lead=code;leadFlow=weather;track=text;fastest=text.Length;}
            revision++;
            return true;
        }
        internal int Landed(int hull)=>schools is {Length:5} && hull is >=1 and <=5?schools[hull-1]:0;
        internal void Wake(int hull)
        {
            if(hull is <1 or >5)return;
            if(schools?.Length!=5)schools=new int[5];
            schools[hull-1]=Math.Min(9999,schools[hull-1]+1);
            revision++;
        }
    }
    internal sealed partial class HarborLog
    {
        public TackleBook tackle;
        internal TackleBook Tackle=>tackle??=new();
    }

    // The bench and host replay the exact same tenth-second steps.
    internal sealed class ThreadCast
    {
        internal readonly int recipe,flow;
        internal float x,z,speed,side,depth;
        internal int ticks,gate;
        internal bool snag,landed;
        internal ThreadCast(int code,int water){recipe=code;flow=water;}
        internal static float Gate(int j)=>j==0?-1.18f:j==1?1.317f:-.616f;
        internal static float Height(int j)=>j*3+2.87f;
        internal float Current=>Mathf.Cos(z*1.11f+.73f)*(.48f+flow*.397f);
        internal bool Tick(int command)
        {
            if(landed || snag || command is <0 or >8 || ticks>=320)return false;
            ticks++;
            float pull=command%3-1,tension=command/3-1;
            float twist=TackleBook.Roll(recipe,flow);
            float drag=1+.15f*TackleBook.Tail(recipe)+.07f*TackleBook.Knot(recipe);
            float push=Current*(1-tension*.52f)+.283f*twist*Mathf.Sin(ticks*.57f);
            side=Mathf.MoveTowards(side,pull*1.92f/drag+push,.487f);
            speed=Mathf.MoveTowards(speed,(.89f+.477f*tension)/drag,.162f);
            depth=Mathf.MoveTowards(depth,TackleBook.Sink(recipe)-.058f*tension,.026f);
            x+=side*.1f;z+=speed*.1f;
            if(Mathf.Abs(x)>2.75f)snag=true;
            if(gate<3 && z>=Height(gate))
            {
                if(Mathf.Abs(x-Gate(gate))>.701f || gate==2 && depth<.116f)snag=true;
                else gate++;
            }
            if(ticks==320 && z<10)snag=true;
            if(!snag && z>=10)landed=true;
            return true;
        }
    }
}
