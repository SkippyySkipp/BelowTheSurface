using System;

namespace BelowTheSurface.Inventory
{
    // Two independent cradles in the shipwright's training bay. No vessel ID
    // or fitted component of the player's live boat is ever changed here.
    [Serializable] internal sealed class DryDock
    {
        // The Solstice loads at the opposite hatch. Each ticket gives the
        // required roll and pitch moments, then the clearances for our tools.
        internal static readonly (string name,int roll,int wideRoll,int pitch,int stern,int reach,int bow)[] Loads=
        {
            ("Mail sacks",1,-1,1,3,10,4),
            ("Winch drum",2,-2,0,5,8,4),
            ("Trawl nets",0,-2,-2,6,8,4),
            ("Glass cases",1,-1,3,4,10,6),
            ("Pump gear",-2,2,-2,6,6,3),
            ("Tow cable",4,-4,0,6,4,4)
        };
        [Serializable] internal sealed class Plan
        {
            public int trim=12,stored,serviced,visits;
            public bool hoisted;
            public long began;
            // A zero ticket is an untouched pre-freight save. Four base-five
            // stops run port aft, port bow, starboard aft, starboard bow.
            public bool loaded;
            public int ticket,rails,effort,lastCost;
            public long layouts,records;
            const int Midships=312; // 2222 in base five
            internal int Job=>ticket>=1 && ticket<=Loads.Length?ticket-1:0;
            internal bool Freight=>loaded && ticket==Job+1;
            internal int Stop(int n)=>Digit(rails,n);
            static int Digit(int plan,int n)=>plan/Place(n)%5;
            static int Place(int n)=>n switch{0=>1,1=>5,2=>25,_=>125};
            // Six ten-bit pockets store 625 possible layouts (plus empty)
            // and best hydraulic work separately for each hull and cargo.
            int Read(long field,int job)=>(int)(field>>(10*job)&1023L);
            long Write(long field,int value)=>(field&~(1023L<<(10*Job)))|((long)value<<(10*Job));
            internal int Best=>Read(records,Job);
            internal int Saved=>Read(layouts,Job);
            internal int Completed
            {
                get
                {
                    int count=0;
                    for(int i=0;i<Loads.Length;i++)if(Read(records,i)>0)count++;
                    return count;
                }
            }
            internal int Stern=>Stop(0)+Stop(2);
            internal int Bow=>Stop(1)+Stop(3);
            internal int Span=>Stern+Bow;
            internal int Access
            {
                get
                {
                    if(!Freight)return 7;
                    var job=Loads[Job];
                    // A wide opening for the intake spanner, a short reach
                    // for the drain hose, a bow jig with an exact pin pitch.
                    return (Stern>=job.stern?1:0)|(Span<=job.reach?2:0)|(Bow==job.bow?4:0);
                }
            }
            internal bool CanLift(int hull)=>Level(hull) && (Access&~serviced)!=0;
            internal int Side=>trim%5-2;
            internal int Fore=>trim/5-2;
            int LoadRoll(int hull)=>hull==0?Loads[Job].roll:Loads[Job].wideRoll;
            internal int Roll(int hull)=>Freight?
                Stop(2)+Stop(3)-Stop(0)-Stop(1)-LoadRoll(hull):
                Side*2+Fore+(hull==0?-1:3);
            internal int Pitch(int hull)=>Freight?Bow-Stern-Loads[Job].pitch:Fore*2-Side+(hull==0?3:-4);
            internal bool Level(int hull)=>Roll(hull)==0 && Pitch(hull)==0;
            internal int Target(int hull,int port)=>(hull*2+port*3+visits+(Freight?ticket:0))%4;
            void Charge(int amount)
            {
                effort=Math.Min(1023,effort+amount);
                lastCost=0;
            }
            void ResetRails()
            {
                rails=Midships;
                effort=0;
            }
            bool Arrange(int hull,int action,int n)
            {
                if(action==5 && n==1 && serviced==0)
                {
                    loaded=!Freight;
                    if(ticket!=Job+1){ticket=1;ResetRails();}
                    return true;
                }
                if(!Freight)return false;
                if(action==5 && n==2 && serviced==0)
                {
                    ticket=ticket%Loads.Length+1;
                    lastCost=0;ResetRails();
                    return true;
                }
                if(action is 0 or 1 && n is >=1 and <=4)
                {
                    int delta=action==0?-1:1;
                    if(Stop(n-1)+delta is <0 or >4)return false;
                    rails+=Place(n-1)*delta;
                    Charge(1);
                    return true;
                }
                if(n!=0)return false;
                if(action==2 && Level(hull))
                {
                    layouts=Write(layouts,rails+1);
                    return true;
                }
                if(action==5 && Saved is >=1 and <=625 && Saved!=rails+1)
                {
                    // A recall moves real hardware. It saves inputs but uses
                    // the same work as shifting every rail individually.
                    int goal=Saved-1;
                    for(int j=0;j<4;j++)Charge(Math.Abs(Digit(goal,j)-Stop(j)));
                    rails=goal;
                    return true;
                }
                return false;
            }
            internal float Height(long now)
            {
                if(began==0)return hoisted?1:0;
                float t=UnityEngine.Mathf.Clamp01((now-began)/2400f);
                float u=t*t*(3-2*t);
                return hoisted?u:1-u;
            }
            internal bool Act(int hull,int action,int n,long now)
            {
                if(hull is <0 or >1 || n<0 || now<began+2400)return false;
                if(action==3 && n==0 && (hoisted || CanLift(hull)))
                {
                    if(Freight && !hoisted)Charge(4);
                    if(hoisted && serviced==7)
                    {
                        if(Freight)
                        {
                            if(Best==0 || effort<Best)records=Write(records,effort);
                            lastCost=effort;ResetRails();
                        }
                        visits=Math.Min(visits+1,10000);
                        serviced=0;
                    }
                    hoisted=!hoisted;began=now;return true;
                }
                if(action==4 && hoisted && n<12 && (Access&~serviced&(1<<(n/4)))!=0 && Target(hull,n/4)==n%4)
                {serviced|=1<<(n/4);return true;}
                if(hoisted)return false;
                if(Freight || n!=0)return Arrange(hull,action,n);
                if(action==0)trim=trim/5*5+(trim+1)%5;
                else if(action==1)trim=(trim+5)%25;
                else if(action==2 && Level(hull))stored=trim+1;
                else if(action==5 && stored is >=1 and <=25)trim=stored-1;
                else return false;
                return true;
            }
        }
        public Plan narrow,wide;
        public int revision;
        internal Plan At(int hull)=>hull==0?(narrow??=new()):(wide??=new());
    }
    internal sealed partial class HarborLog
    {
        public DryDock yard;
        internal DryDock Yard=>yard??=new();
    }
}
