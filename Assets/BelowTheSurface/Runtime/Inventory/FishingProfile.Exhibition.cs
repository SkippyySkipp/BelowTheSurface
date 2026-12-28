using System;

namespace BelowTheSurface.Inventory
{
    internal sealed partial class SaltLoft
    {
        // Nine personal responses, one from each audience for each replica.
        // These are rehearsal records only. The host never awards inventory or money.
        public int tourNotes,tourLayouts,tourArrival,tourRecord;
        internal int TourCount=>HarborLog.Bits(tourNotes&511);
        internal int TourNote(int start)
        {
            for(int i=0;i<9;i++)
            {
                int n=(Math.Max(start,0)%9+i)%9;
                if((tourNotes&1<<n)!=0)return n;
            }
            return -1;
        }
        internal int TourRequest(int group)
        {
            int first=(group+1)%3;
            for(int k=0;k<3;k++)
            {
                int item=(first+k)%3;
                if((tourNotes&1<<(group*3+item))==0)return item;
            }
            return (first+scenes%3)%3;
        }
        internal string HostTour(int key,int arrival)
        {
            if(key is <0 or >=27 || arrival is <0 or >=6)return null;
            var plan=new ExhibitionPlan(this,key,arrival);
            int mask=1<<(plan.Group*3+plan.Favorite);
            bool first=(tourNotes&mask)==0;
            tourNotes|=mask;tourLayouts|=1<<key;tourArrival=arrival;
            visit=key+1;attention=plan.Favorite;scenes=Math.Min(1000000,Math.Max(0,scenes)+1);
            tourRecord=Math.Max(tourRecord,plan.Score);
            return (first?"New entry   ·   ":"Return visit   ·   ")+plan.Comment+"   ·   "+TourCount+"/9";
        }
    }

    internal readonly struct ExhibitionPlan
    {
        internal static readonly string[] Piers={"School wharf","Breaker quay","Reef station"};
        internal static readonly string[] Reveals={"Light the wick","Turn the bird","Trace the branches"};
        static readonly string[] Comments={
            "The class drew a map of lights for the walk home.",
            "The class copied the wing joints in folded paper.",
            "The class counted the forks on a single branch.",
            "The salvage crew spotted a repair in the brass rim.",
            "The salvage crew sketched the counterweight.",
            "The salvage crew recognized growth from a wreck.",
            "The naturalists mapped the reach of the light.",
            "The naturalists traced the angle of the tail.",
            "The naturalists followed the smallest feeding fans."
        };
        internal readonly int Group,First,Clear,Demo,Request;
        internal readonly bool Reverse;
        internal ExhibitionPlan(SaltLoft log,int key,int arrival):this(log.TourRequest(key%3),key,arrival){}
        internal ExhibitionPlan(int request,int key,int arrival)
        {
            Group=key%3;First=key/3%3;Clear=key/9;Demo=arrival%3;Reverse=arrival>=3;
            Request=request;
        }
        internal int Stop(int index)=>Reverse?2-index:index;
        internal int Item(int stop)=>(First+stop)%3;
        internal int Seconds(int stop)
        {
            int item=Item(stop);
            int interest=(item==Request?2:0)+(item==Demo?3:0)+(stop==Stop(0)?2:0);
            int view=stop==Clear?4:Math.Abs(stop-Clear)==1?1:0;
            return 1+interest+view;
        }
        internal int Focus(bool best)
        {
            int found=Stop(0);
            for(int i=1;i<3;i++)
            {
                int stop=Stop(i);
                if(best?Seconds(stop)>Seconds(found):Seconds(stop)<Seconds(found))found=stop;
            }
            return found;
        }
        internal int Favorite=>Item(Focus(true));
        internal int Missed=>Item(Focus(false));
        internal int Score=>Seconds(0)+Seconds(1)+Seconds(2)+Seconds(Focus(false))*5+(Favorite==Request?6:0);
        internal string Comment=>Comments[Group*3+Favorite];
        internal static string Read(int page)=>Comments[page];
    }

    // The touring launch approaches broad water between two slips. Either one is
    // valid. Entering from the opposite end changes which case the visitors see first.
    internal sealed class ExhibitionCrossing
    {
        internal const int Duration=120;
        internal readonly int group;
        internal int step;
        internal float x,speed;
        internal bool Done=>step>=Duration;
        internal bool Landed=>Done && Math.Abs(Math.Abs(x)-3.6f)<=1.32f && Math.Abs(speed)<2.1f;
        internal int Side=>x<0?0:1;
        internal float Current=>(float)Math.Sin(step*.067f+group*2.11f)*.39f;
        internal ExhibitionCrossing(int audience){group=audience;}
        internal void Move(int sign,int pilot)
        {
            if(Done)return;
            float desire=Math.Clamp(sign,-1,1)*2.12f+Current;
            if(pilot>=0)desire=Math.Clamp(((pilot==0?-3.6f:3.6f)-x)*1.92f,-2.05f,2.05f);
            speed+=(desire-speed)*.24f;
            x=Math.Clamp(x+speed*.05f,-5.4f,5.4f);
            step++;
        }
    }
}
