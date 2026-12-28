using System;
using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Ocean
{
    [Serializable] internal sealed partial class BottleRoute
    {
        internal static readonly string[] Marks={"Crescent","Wheel","Starfish","Breakers","Whorl","Anchor"};
        internal static Vector3 Mark(int i)=>new(i<3?2.118f:-1.625f,(i%3-1)*2.52f,i<3?-6.352f:6.468f);
        internal static Vector3 Face(int i)=>i<3?Vector3.back:Vector3.forward;
        internal static Vector3 Letter(int i)=>Mark(i)+Face(i)*.467f;
        internal static int Digit(int route,int index)=>(route/(index switch{0=>1000,1=>100,2=>10,_=>1}))%10-1;
        internal static bool Correct(int route)
        {
            if(route<1234 || route>6543)return false;
            int used=0;
            for(int i=0;i<4;i++)
            {
                int n=Digit(route,i);
                if(n is <0 or >=6 || (used&(1<<n))!=0)return false;
                used|=1<<n;
            }
            return true;
        }
        // A recipe is a layout and four printable stamp numbers. Never deserialize
        // another player's save, photos or geometry to recreate a course.
        internal static int Code(DivePlot site,int route,bool floating)
        {
            int pose=site.roll is < -10?0:site.roll>10?2:1;
            return (((10+pose)*10+site.holes)*10+(floating?1:0))*10000+route;
        }
        internal static bool Fits(DivePlot site,int code)=>site!=null && Printable(code) &&
            Layout(code)==Code(site,code%10000,IsRising(code));
        internal static bool Printable(int code)=>code/10000000 is (1 or 2 or 3 or 5) && code/1000000%10<=2 &&
            code/100000%10<=7 && code/10000%10<=(code<20000000?1:7) && Correct(code%10000);
        // Keep the destination and type of cargo. Swap the order of the three
        // clues, or send the diver to the two stamps outside the original set.
        internal static int Variant(int code,int page)
        {
            if(!Printable(code) || (uint)page>=7)return 0;
            int a=Digit(code,0)+1,b=Digit(code,1)+1,c=Digit(code,2)+1,d=Digit(code,3)+1;
            int x=0,y=0;
            for(int j=1;j<=6;j++)
                if(j!=a && j!=b && j!=c && j!=d){if(x==0)x=j;else y=j;}
            int order=page switch
            {
                0=>x*100+b*10+y,1=>c*100+b*10+a,2=>b*100+x*10+c,3=>a*100+y*10+b,
                4=>y*100+c*10+x,5=>c*100+a*10+b,_=>b*100+c*10+a
            };
            return code/10000*10000+order*10+d;
        }
        internal static string Preview(int code)
        {
            if(!Printable(code))return "Invalid recipe";
            int turns=0;
            bool bow=Digit(code,0)<3;
            for(int k=1;k<4;k++)
            {
                bool next=Digit(code,k)<3;
                if(next!=bow)turns++;
                bow=next;
            }
            return TaskName(code)+(IsRising(code)?" rising":" fixed")+"   ·   "+
                (turns==1?"1 crossing":turns+" crossings")+"   ·   "+(bow?"Bow":"Stern");
        }
        internal static int Shuffle(int seed)
        {
            int[] points={1,2,3,4,5,6};
            var gen=new System.Random(seed);
            int route=0;
            for(int i=0;i<4;i++)
            {
                int n=gen.Next(i,6);
                (points[i],points[n])=(points[n],points[i]);
                route=route*10+points[i];
            }
            return route;
        }

        public int revision,site,route,count,step,proofs,clears,best,previous,favorite,lastSeed;
        // The newest code stays in the original save field. Never evict
        // another favorite automatically when all six slots are in use.
        public int[] older;
        internal const int Limit=6;
        internal int Star(int index)=>index==0?favorite:index is >0 and <Limit &&
            older!=null && index<=older.Length?older[index-1]:0;
        internal bool Saved(int code)
        {
            if(code==0)return false;
            for(int i=0;i<Limit;i++)if(Star(i)==code)return true;
            return false;
        }
        internal bool Keep()
        {
            if(active || !Printable(previous) || Saved(previous) || Star(Limit-1)!=0)return false;
            var next=new int[Limit-1];
            for(int i=0;i<next.Length;i++)next[i]=Star(i);
            older=next;favorite=previous;revision++;
            return true;
        }
        internal bool Forget(int index,int expected)
        {
            if(active || expected<=0 || Star(index)!=expected)return false;
            var next=new int[Limit];
            for(int i=0;i<Limit-1;i++)next[i]=Star(i<index?i:i+1);
            favorite=next[0];older=new int[Limit-1];Array.Copy(next,1,older,0,older.Length);
            revision++;return true;
        }
        public long began,lifted;
        public Vector3 station;
        public bool active,drafting,floating;
        internal Vector3 Goal(DivePlot plot,long millis)
        {
            if(Handling)return CargoPoint(plot,millis);
            var target=plot.Point(Letter(Digit(route,3)));
            if(floating && step==3)
            {
                // Legacy bottles stamped the start of ascent in whole seconds.
                long start=lifted<100000000000L?lifted*1000:lifted;
                target+=Vector3.up*(.00059f*Mathf.Clamp(millis-start,0,9000));
            }
            return target;
        }
        internal bool Ready=>active && count==3;
        internal bool Returning=>Ready && step==4;
        internal int Target=>step is >=0 and <4?Digit(route,step):-1;
        internal bool Plays(DivePlot plot)=>plot!=null && plot.seed==site && (station==default || plot.bed==station) && active &&
            (assignment==0 || Fits(plot,assignment) && assignment%10000==route);
        internal bool Begin(DivePlot plot,int code,int destination,long now)
        {
            if(active || !plot.Landed || !plot.Station || (code!=0?!Fits(plot,code):destination is <0 or >5))return false;
            site=plot.seed;station=plot.bed;
            drafting=code==0;
            floating=!drafting && IsRising(code);
            assignment=code>=20000000?code:0;
            stop=0;
            route=drafting?destination+1:code%10000;
            step=0;count=drafting?0:3;
            active=true;began=now;revision++;
            return true;
        }
        internal bool Photograph(int n,long now)
        {
            if(!active || !drafting || count>=3 || (uint)n>=6 || n==Digit(route,3))return false;
            for(int i=0;i<count;i++)if(Digit(route,i)==n)return false;
            route+=(n+1)*(count==0?1000:count==1?100:10);
            count++;
            if(Ready)began=now;
            revision++;return true;
        }
        internal bool Visit(int n,long now)
        {
            if(!Ready || Returning || n!=Target || Handling)return false;
            if(assignment!=0 && step==3)
            {
                stop=1;lifted=now;revision++;
                return true;
            }
            step++;if(step==3)lifted=now;
            revision++;return true;
        }
        internal bool Finish(DivePlot plot,long now)
        {
            if(!Returning || !Plays(plot) || !plot.Landed || !plot.Station || !Correct(route) || now<began)return false;
            if(assignment!=0 && stop!=4)return false;
            int recipe=assignment==0?Code(plot,route,floating):assignment;
            if(drafting){proofs++;plot.course=recipe;plot.revision++;}
            else
            {
                clears++;
                int elapsed=(int)Math.Min(int.MaxValue,Math.Max(1,now-began));
                if(best<=0 || elapsed<best)best=elapsed;
            }
            previous=recipe;lastSeed=site;
            active=drafting=false;
            revision++;
            return true;
        }
        internal bool Leave()
        {
            if(!active)return false;
            revision++;active=drafting=false;return true;
        }
    }
}

namespace BelowTheSurface.Inventory
{
    internal sealed partial class HarborLog
    {
        public BottleRoute bottle;
        internal BottleRoute Course=>bottle??=new BottleRoute();
    }
}
