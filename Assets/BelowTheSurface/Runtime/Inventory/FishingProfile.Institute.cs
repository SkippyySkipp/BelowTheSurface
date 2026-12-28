using System;
using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    [Serializable] internal sealed class FieldService
    {
        public int path,revision,survey,salvage,care,claimed,workedOn,share;
        public bool paid;
        public string entry;
        internal const int Target=12;
        internal static readonly string[] Clubs={"Sounding Office","Breakers’ Union","Kelp Trust"};
        internal static readonly string[] Roles={"Generalist","Hydrographer","Conservator","Naturalist"};
        internal static readonly string[] Perks={"Standard equipment. No penalties.","Detector +2 m. Recovery takes 0.2 s longer.",
            "Buried parts +5 condition, capped at 100. Scan −1 m.","Study +1 RP. Scan −2 m."};
        internal static readonly string[] Tasks={"Survey a fresh site or recover the Petrel plan.",
            "Recover buried metal or a Gannet pump.","Study a live fish or release a rescued giant."};
        internal static readonly string[] Stations={"Tess","Oren","Marine lab"};
        internal static readonly int[] Marks={1,4,9};
        internal static readonly string[] Titles={"Visitor","Hand","Fellow","Warden"};
        internal int Count(int id)=>id==0?survey:id==1?salvage:care;
        internal int Rank(int id)=>Count(id)>=9?3:Count(id)>=4?2:Count(id)>0?1:0;
        internal int Honors=>Rank(0)+Rank(1)*4+Rank(2)*16;
        internal int Pending(int id)
        {
            for(int i=0;i<Rank(id);i++)
                if((claimed&(1<<(3*id+i)))==0)return i;
            return -1;
        }
        internal static int Stipend(int rank)=>rank==0?125:rank==1?375:875;
        internal int Specialty(int duty)=>duty==0 && path is >=1 and <=3?path:0;
        internal float ExtraDig(int duty)=>Specialty(duty)==1?.2f:0;
        internal int Reach(int duty)=>Specialty(duty) switch{1=>2,2=>-1,3=>-2,_=>0};
        internal int Finish(int grade,int duty)=>Mathf.Clamp(grade+(Specialty(duty)==2?5:0),0,100);
        internal void Record(int id,string reason,FarSound crew)
        {
            if(id<0 || id>2)return;
            int was=Rank(id);
            if(Count(id)<999999)
            {
                if(id==0)survey++;
                if(id==1)salvage++;
                if(id==2)care++;
            }
            entry=Clubs[id]+" +1   ·   "+reason+(Rank(id)>was?"   ·   "+Titles[Rank(id)]:"");
            revision++;
            if(crew==null || crew.revision<=0)return;
            if(crew.seed!=workedOn){workedOn=crew.seed;share=0;}
            if(share<Target)share++;
            if(crew.board<Target){crew.board++;crew.revision++;}
        }
    }
    internal sealed partial class HarborLog
    {
        public FieldService service;
        internal FieldService Service=>service??=new FieldService();
    }
    public sealed partial class FishingProfile
    {
        // Select a single field specialty. Crew duties override it temporarily.
        internal string InstituteOrder(FarSound board,int op,int n,int revision)
        {
            var f=Harbor.Service;
            if(OnlineGearPurchase!=null || OnlineCargo!=null || FixedMarket || f.revision!=revision)return null;
            if(op==73)
            {
                if(n<0 || n>3 || n==f.path || n>0 && f.Rank(n-1)==0)return null;
                var before=(f.path,f.revision);
                f.path=n;f.revision++;
                if(!CommitVoyage(()=>(f.path,f.revision)=before))return LogUnwritten;
                return FieldService.Roles[n]+" selected. "+FieldService.Perks[n];
            }
            if(op==74 && n>=0 && n<=2)
            {
                int tier=f.Pending(n);
                if(tier<0)return null;
                int payment=FieldService.Stipend(tier);
                if(Balance>long.MaxValue-payment || data.earned>long.MaxValue-payment)return null;
                var before=(f.claimed,f.revision,data.balance,data.earned);
                f.claimed|=1<<(n*3+tier);
                f.revision++;Credit(payment);
                if(!CommitVoyage(()=>(f.claimed,f.revision,data.balance,data.earned)=before))return LogUnwritten;
                Sold?.Invoke();
                return FieldService.Clubs[n]+"   ·   "+FieldService.Titles[tier+1]+"   +$"+payment;
            }
            if(op!=75 || board is not {revision:>0,board:>=FieldService.Target} || f.paid || f.share<1 ||
                f.workedOn!=board.seed || Balance>long.MaxValue-900 || data.earned>long.MaxValue-900)return null;
            var lab=Harbor.Lab;
            var previous=(f.paid,f.revision,data.balance,data.earned,lab.points,lab.revision);
            f.paid=true;f.revision++;lab.Earn(5);lab.revision++;
            Credit(900);
            if(!CommitVoyage(()=>(f.paid,f.revision,data.balance,data.earned,lab.points,lab.revision)=previous))return LogUnwritten;
            Sold?.Invoke();
            return "Expedition ledger   ·   +$900 and 5 RP for the home lab";
        }
    }
}
