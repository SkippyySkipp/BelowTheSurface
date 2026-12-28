using System;
using System.Globalization;

namespace BelowTheSurface.Inventory
{
    // Private pages never appear in a visitor's HarborLog projection. Only the
    // numeric layout of a deliberately lent vessel crosses the berth boundary.
    [Serializable] internal sealed class LegendPages
    {
        public string route,alternate;
        public int voyages,seen,best;
        internal string Summary()
        {
            if(!LegendRun.Read(route,out var original))return "";
            string report="I   "+LegendRun.Line(original.original);
            if(original.Play(alternate) && original.turns!=original.original)
                report+="     II   "+LegendRun.Line(original.turns);
            return report+"   ·   "+HarborLog.Bits(seen)+"/8 routes   ·   Best "+best;
        }
    }

    internal sealed partial class OffingBook
    {
        public string lastMilestone;
        public LegendPages flagship,borrowed;
        internal void Milestone(int hull,int course,int rig,float time,int turns,
            float left,float middle,float right,float width,int second,int third)
        {
            static int Cm(float v)=>(int)Math.Round(v*100f);
            int clock=(int)Math.Round(time*10f);
            string chart=FormattableString.Invariant(
                $"{course}{hull}{second}{third}{rig:D2}{turns}{clock:D4}{Cm(width):D3}{Cm(left)+500:D4}{Cm(middle)+500:D4}{Cm(right)+500:D4}");
            if(LegendRun.Read(chart,out _))lastMilestone=chart;
        }
        internal bool Retire(string expected)
        {
            if(lastMilestone!=expected || flagship?.route==expected || !LegendRun.Read(expected,out _))return false;
            flagship=new LegendPages{route=expected};
            revision++;
            return true;
        }
        internal bool Rehearse(string chart,string tape,bool visitor,int expectedRevision)
        {
            if(revision!=expectedRevision || (!visitor && flagship?.route!=chart) ||
                !LegendRun.Read(chart,out var run) || !run.Play(tape))return false;
            var pages=visitor?borrowed:flagship;
            if(pages==null || pages.route!=chart)pages=new LegendPages{route=chart};
            // Page I is immutable. Page II stores just one alternate proof.
            if(run.turns!=run.original)pages.alternate=tape;
            pages.voyages=Math.Min(99999,Math.Max(0,pages.voyages)+1);
            pages.seen|=1<<run.turns;
            pages.best=Math.Max(pages.best,run.Score);
            if(visitor)borrowed=pages;
            else Record(4,run.Score);
            if(visitor)revision++;
            return true;
        }
    }

    // Three waterline decisions in centimetres, replayed at 10 Hz. The miniature
    // inherits the original channel centres, margins, boat sequence and load.
    internal sealed class LegendRun
    {
        internal const int Length=26,Leg=72,Frames=3*Leg;
        internal readonly string chart;
        internal readonly int course,rig,original,clock,width;
        readonly int[] centres=new int[3];
        internal int ticks,turns,x,speed,tow,symbol,precision;
        internal bool brake;
        internal string fault;
        internal int Current=>Math.Min(2,ticks/Leg);
        internal int Hull(int i)=>chart[1+i]-'0';
        internal int Gate(int i)=>centres[i];
        internal int Half(int i)=>course switch
        {
            2=>width-110,3=>123,5=>i==0?202:233,_=>width
        };
        internal int Left(int i)=>Gate(i)-(course==4 && rig==1?62:Half(i));
        internal int Right(int i)=>Gate(i)+(course==4 && rig==0?62:Half(i));
        internal int Target(int i,bool starboard)=>starboard?(Gate(i)+Right(i))/2:(Gate(i)+Left(i))/2;
        internal int Code(int i)=>(rig/(i==0?1:i==1?3:9)%3+2*i+1)%3;
        internal bool Home=>ticks==Frames && fault==null;
        internal int Score=>400+precision;
        internal static string Line(int bits)=>((bits&1)==0?"L":"R")+((bits&2)==0?"L":"R")+((bits&4)==0?"L":"R");
        internal string Name=>HarborLog.fleetNames[Hull(0)-1]+"  ·  "+PilotBook.Titles[course];
        int Digits(int start,int count)=>int.Parse(chart.Substring(start,count),CultureInfo.InvariantCulture);
        LegendRun(string source)
        {
            chart=source;course=Digits(0,1);rig=Digits(4,2);original=Digits(6,1);
            clock=Digits(7,4);width=Digits(11,3);
            for(int i=0;i<3;i++)centres[i]=Digits(14+4*i,4)-500;
        }
        internal static bool Read(string chart,out LegendRun run)
        {
            run=null;
            if(chart?.Length!=Length)return false;
            foreach(char c in chart)if(c<'0'||c>'9')return false;
            var a=new LegendRun(chart);
            if(a.course is <1 or >5 || a.original>7 || a.clock is <1 or >2240 ||
                a.rig>(a.course==3?26:a.course==1?0:2) || a.course==3 && a.Hull(0)!=5 ||
                a.width!=(a.course switch{1=>421,2=>a.rig==2?353:397,3=>179,4=>291,_=>330}))return false;
            for(int i=0;i<3;i++)
            {
                if(a.Hull(i) is <1 or >5 || Math.Abs(a.Gate(i))>470)return false;
                if(i>0 && (a.course==5)==(a.Hull(i)==a.Hull(0)))return false;
            }
            if(a.course==5 && a.Hull(1)==a.Hull(2))return false;
            run=a;return true;
        }
        internal int CurrentDrift
        {
            get
            {
                int i=Current;
                int side=i==0?(clock%2==0?1:-1):(turns&(1<<(i-1)))==0?1:-1;
                int swell=(ticks+clock)%40;
                return side*(8+Math.Abs(swell-20)+(course==2?rig*9:course==5 && rig==1?12:0));
            }
        }
        internal bool Move(int key)
        {
            if(key<0 || key>=12 || fault!=null || Home || key>=6 && course!=3)return false;
            int i=Current;
            if(key>=6)symbol=(symbol+1)%3;
            brake=key%6>=3;
            int power=(key%3-1)*(brake?73:326-Hull(i)*12);
            speed=(speed*2+power+(brake?0:CurrentDrift))/3;
            x=Math.Clamp(x+speed/10,-910,910);
            tow+=(x-tow)/6;
            if(++ticks%Leg!=0)return true;
            int offset=x-Gate(i);
            if(x<=Left(i) || x>=Right(i))fault="Outside the channel";
            else if(course==1 && brake)fault="Carry speed over the breaker";
            else if(course==2 && Math.Abs(tow-Gate(i))>=Half(i))fault="The tow hit the post";
            else if(course==3 && symbol!=Code(i))fault="Wrong pocket signal";
            else if((course==3 || course==5 || course==4 && rig==2) && (!brake || Math.Abs(speed)>117))
                fault="Slow before the handover";
            if(fault!=null)return true;
            if(offset>=0)turns|=1<<i;
            precision+=Math.Max(0,100-Math.Abs(x-Target(i,offset>=0)));
            symbol=0;
            return true;
        }
        internal bool Play(string tape)
        {
            if(tape?.Length!=Frames)return false;
            foreach(char c in tape)if(!Move(c-'0') || fault!=null)return false;
            return Home;
        }
    }
}
