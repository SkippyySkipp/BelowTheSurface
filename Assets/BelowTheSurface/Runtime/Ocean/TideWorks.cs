using System;
using UnityEngine;

namespace BelowTheSurface.Ocean
{
    // A closed 12-stream flume. Scoops change sign on the return pass.
    // A mesh baffle bleeds half of the nursery feed back to the raceway.
    [Serializable] internal sealed class TideWorks
    {
        internal static readonly Vector3 Offset=new(7.41f,0,-.621f);
        internal static readonly Vector3 Dial=Offset+new Vector3(0,1.171f,-3.121f);
        internal static readonly Vector3 Reef=new(-7.65f,0,0);
        internal static readonly string[] Vane={"Open","Mill scoop","Nursery scoop","Mesh baffle"};
        internal static readonly string[] Input={"Test key","Swimmer","Thornback","Fast wheel"};
        internal static readonly string[] Output={"Shutter","Lantern","Bell","Aerator"};
        internal static readonly string[] Drive={"Free","Lift","Shutter","Both"};
        internal static readonly string[] Beds={"No frames","Arch","Stair","Tunnel"};
        internal static readonly string[] Cut={"Full","Window","Spiral","Canopy"};
        internal static readonly string[] Cover={"Open sun","Dappled","Deep shade"};
        public int sluices,clutch,extra,wires,shape,pattern,shade,trial,inspected;
        public bool ebb;
        public long turned,tracing,testing,planted,preview;
        public float travel,growth;
        internal int Gate(int socket)=>(sluices>>(socket*2))&3;
        internal int Lead(int outlet)=>(wires>>(outlet*2))&3;
        internal static int Flow(int layout,bool reverse,int steps=3)
        {
            int left=6;
            for(int j=0;j<steps;j++)
            {
                int gate=(layout>>(2*(reverse?2-j:j)))&3;
                int delta=gate switch{1=>3,2=>-2,_=>0};
                left=gate==3?left+Math.Min(3,(12-left)/2):Math.Clamp(left+(reverse?-delta:delta),0,12);
            }
            return left;
        }
        internal int Mill=>Flow(sluices,ebb);
        internal bool Calm=>Mill is >=9 and <=11;
        internal int Load=>clutch==0?0:clutch==2?5:(clutch==3?9:6)+2*Math.Abs(extra-1);
        internal bool Running=>clutch>0 && Mill>=Load;
        internal float Speed=>Running && (clutch&1)!=0?(ebb?-1:1)*(.111f+.012f*(Mill-Load)):0;
        internal float Travel(double seconds)=>Mathf.Clamp01(travel+Speed*(float)Math.Clamp(seconds-turned,0,16));
        internal float Growth(double seconds)=>shape==0?0:Mathf.Clamp01(growth+(float)Math.Clamp(seconds-planted,0,600)*
            (Calm?1f:Mill==12?0:.34f)/(shade==1?72f:shade==0?102f:174f));
        internal static float Pass(float time,int seed)=>.281f*time+seed%19;
        internal static Vector3 SkateAt(float phase)=>new(2.62f*Mathf.Sin(phase),3.715f+.291f*Mathf.Sin(2*phase),2.335f*Mathf.Cos(phase));
        internal int Read(bool near,float phase,long now)
        {
            if(testing>now && trial is >=0 and <=3)return 1<<trial;
            bool over=SkateAt(phase).z>1.942f;
            return (near?2:0)|(over?4:0)|(Mill>=9?8:0);
        }
        internal int Signals(int inputs)
        {
            int outputs=0;
            for(int i=0;i<4;i++)if((inputs&(1<<Lead(i)))!=0)outputs|=1<<i;
            if((clutch&2)!=0 && (!Running || ebb))outputs&=~1;
            return outputs;
        }
        // Persist the accumulated position before changing the rate. Expiring
        // visual tests have no effect on plant growth, catches or credits.
        internal bool Adjust(int op,int n,long now)
        {
            if(now<=0 || n<0)return false;
            if(op==41 && n==0)
            {
                tracing=now+19;
                if(Calm)inspected|=ebb?2:1;
                return true;
            }
            if(op==46 && n<=3){testing=now+8;trial=n;return true;}
            if(op==50 && n==0 && shape>0){preview=now+16;return true;}
            float old=Travel(now),age=Growth(now);
            switch(op)
            {
                case 40 when n<=2:
                    sluices^=(Gate(n)^((Gate(n)+1)&3))<<(n*2);inspected=0;break;
                case 42 when n==0:ebb=!ebb;break;
                case 43 when n<=3 && n!=clutch:clutch=n;break;
                case 44 when n<=2 && n!=extra:extra=n;break;
                case 45 when n<=3:wires^=(Lead(n)^((Lead(n)+1)&3))<<(n*2);break;
                case 47 when n<=3 && n!=shape:shape=n;age=0;preview=0;break;
                case 48 when n<=3 && n!=pattern && shape>0:pattern=n;break;
                case 49 when n<=2 && n!=shade && shape>0:shade=n;break;
                default:return false;
            }
            turned=planted=now;
            travel=old;growth=age;
            return true;
        }

        // Private plan numbers contain geometry and wiring only. No save ID,
        // entitlement, claims, prior growth, exceptions, stock or salvage.
        internal int Plan(DivePlot plot)
        {
            int code=(plot.trim+1)*3+plot.first;
            code=(code*8+plot.holes)*3+shade;
            code=((code*4+pattern)*4+shape)*256+wires;
            return 100000000+((code*3+extra)*4+clutch)*64+sluices;
        }
        internal static bool Unpack(int plan,out TideWorks draft,out int holes,out int trim,out int first)
        {
            draft=null;holes=first=trim=0;
            if(plan is <100000000 or >=779477248)return false;
            int code=plan-100000000;
            int Take(int radix){int value=code%radix;code/=radix;return value;}
            draft=new TideWorks{sluices=Take(64),clutch=Take(4),extra=Take(3),wires=Take(256),
                shape=Take(4),pattern=Take(4),shade=Take(3)};
            holes=Take(8);first=Take(3);trim=Take(3)-1;
            return code==0;
        }
        internal static bool TryCode(string text,out int plan)
        {
            plan=0;
            if(text==null || text.Length!=9)return false;
            int value=0;
            foreach(char digit in text)
            {
                if(digit is <'0' or >'9')return false;
                value=value*10+(digit-'0');
            }
            if(!Unpack(value,out _,out _,out _,out _))return false;
            plan=value;
            return true;
        }
        internal static float Drop(DivePlot plot)
        {
            var foot=plot.bed+Reef;
            return Mathf.Max(0,foot.y-Mathf.Min(Seafloor.Height(foot+Vector3.back*2.5f),Seafloor.Height(foot+Vector3.forward*2.5f)));
        }
        internal static bool Fits(DivePlot plot,TideWorks draft)=>draft.shape!=2 || Drop(plot)<=2.65f;
        internal static bool Apply(int code,DivePlot plot,long now)
        {
            if(plot==null || !plot.Station || plot.Moving || now<=0 || !Unpack(code,out var draft,out int holes,out int trim,out int first) ||
                !Fits(plot,draft))return false;
            if(!plot.Landed)
            {
                if(plot.flood!=0 || (plot.holes&~holes)!=0)return false;
                plot.holes=holes;plot.trim=trim;
                // The captain still has to flood each compartment by hand.
                plot.planFirst=first+1;
            }
            draft.turned=draft.planted=now;
            plot.works=draft;
            return true;
        }
    }
}
