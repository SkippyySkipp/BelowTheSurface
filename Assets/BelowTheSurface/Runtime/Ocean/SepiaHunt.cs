using System;
using UnityEngine;

namespace BelowTheSurface.Ocean
{
    [Serializable] internal sealed class SepiaHunt
    {
        public int visits,marks,west,east,prints,track,stake,trips,sightings;
        public long sitting,emerged;
        public bool open;
        public int factor,predict,left,right,papers,repeat,correct,witness,replications;
        public long began;
        // Session numbers only, scoped to one comparison. Five guests fit
        // alongside the owner. Each gets one observation and optional vote.
        public int[] observers;
        public int predictions;
        internal bool Found=>open && emerged>0;
        internal bool Waiting=>open && !Found && sitting>0;
        internal int Trail(int row)=>(track>>row)&1;
        internal int Landing=>Trail(2);
        internal bool Running(long ms)=>began>0 && ms>=began && ms-began<12500;
        internal bool Predicting(long ms)=>Running(ms) && ms-began<4800;
        internal int Prediction(int id)
        {
            if(id<=0)return -1;
            int i=observers==null?-1:Array.IndexOf(observers,id);
            if(i<0 || i>=5)return id==witness?0:-1;
            return predictions>>(2*i)&3;
        }
        internal bool Witness(int id,int vote,long ms)
        {
            if(!Found || !Running(ms) || id<=0 || vote is <0 or >2 || Prediction(id)>=0)return false;
            // A late message still confirms the visit without awarding an
            // after-the-fact prediction. Retain the old single witness too.
            if(!Predicting(ms))vote=0;
            if((observers?.Length??0)==0 && witness>0)observers=new[]{witness};
            int n=observers?.Length??0;
            if(n>=5)return false;
            Array.Resize(ref observers,n+1);
            observers[n]=witness=id;
            predictions|=vote<<(2*n);
            if(replications<int.MaxValue)replications++;
            return true;
        }
        internal static string Stone(int tile)=>tile switch {0=>"Pebble",1=>"Leopard",2=>"Reeds",_=>"Shell"};
        internal static Vector3 Bed(DivePlot site)
        {
            var p=site.bed+new Vector3(-5.71f,0,-1.936f);
            float h=Seafloor.Height(p);
            for(int i=-1;i<=1;i++)h=Mathf.Max(h,Seafloor.Height(p+Vector3.right*i*2.16f));
            return new Vector3(p.x,h+.347f,p.z);
        }
        internal Vector3 Sign(DivePlot site,int slot)
        {
            int row=slot/2;
            if(row==2)return Bed(site)+new Vector3((slot%2==0?-1:1)*1.21f,.11f,0);
            var p=site.bed+new Vector3((slot%2==0?-1:1)*1.562f-2.67f-row*1.62f,0,-8.81f+row*2.87f);
            return new Vector3(p.x,Seafloor.Height(p)+.059f,p.z);
        }
        internal float Phase(long ms)=>Mathf.Max(0,(ms-emerged)*.001f);
        internal float X(long ms)
        {
            float f=Phase(ms);
            if(Running(ms))
            {
                float mark=Mathf.Clamp((ms-began)*.00112f,0,13);
                int i=(int)mark;
                float sign=Mathf.SmoothStep(Choice(i),Choice(i+1),mark-i);
                return (2*sign-1)*1.193f+.093f*Mathf.Sin(7*f);
            }
            return (Landing==0?-1:1)*(1.37f+.076f*(west+east))*Mathf.Cos(f*(.737f+.064f*Mathf.Abs(west-east)));
        }
        internal Vector3 Animal(DivePlot site,long ms)
        {
            float f=Phase(ms);
            float lift=Mathf.SmoothStep(0,1,Mathf.Clamp01(f*.834f));
            return Bed(site)+new Vector3(X(ms),Mathf.Lerp(-.343f,.397f,lift)+.041f*Mathf.Sin(f*3),.147f*Mathf.Sin(f*2));
        }
        internal int Design=>west*4+east;
        internal bool Split(long ms)=>Found && west!=east && Phase(ms)>1.32f && !Running(ms) && Mathf.Abs(X(ms))<=.193f;
        internal bool Open(int seed,long ms)
        {
            if(open || Running(ms))return false;
            visits=visits%10000+1;
            track=new System.Random(unchecked(seed^visits*17437)).Next(8);
            marks=0;stake=0;emerged=sitting=0;open=true;
            witness=predictions=0;observers=null;began=0;
            if(west==east)east=(west+1)%4;
            return true;
        }
        internal bool Follow(int slot,long ms)
        {
            if(!open || Found || Waiting || slot is <0 or >5 || slot/2!=marks)return false;
            if(marks==2){stake=slot%2;sitting=ms;return true;}
            if(slot%2!=Trail(marks)){trips++;marks=0;}
            else marks++;
            return true;
        }
        internal int Watch(long ms,bool quiet)
        {
            if(!Waiting)return 0;
            if(!quiet || ms<sitting || ms-sitting>13200){sitting=0;return -1;}
            if(ms-sitting<2800)return 0;
            sitting=0;
            if(stake!=Landing){marks=0;trips++;return -2;}
            emerged=ms;
            sightings++;
            return 1;
        }
        internal bool Snap(long ms)
        {
            if(!Split(ms) || (prints&(1<<Design))!=0)return false;
            prints|=1<<Design;
            return true;
        }
        internal bool BeginTest(int variable,int side,long ms)
        {
            if(!Found || west!=east || ms<=0 || Running(ms) || variable is <0 or >3 || side is <0 or >1)return false;
            // A delayed final update cannot let the next command erase the
            // fourteen visits which have just finished.
            if(began>0 && ms>=began && left+right==0)Measure(ms);
            if(factor!=variable)repeat=0;
            factor=variable;predict=side;began=ms;
            witness=predictions=0;observers=null;
            left=right=0;
            return true;
        }
        internal bool Measure(long ms)
        {
            if(began<=0 || ms-began<12500 || left+right>0)return false;
            // Fourteen timed visits. Shade attracts cuttlefish, a strong jet drives them away.
            for(int i=0;i<14;i++)if(Choice(i)==0)left++;else right++;
            if(predict==(left>right?0:1))correct++;
            repeat=Math.Min(999,repeat+1);
            if(repeat>=2)papers|=1<<factor;
            return true;
        }
        internal int Choice(int i)
        {
            int test=factor%2;
            int preferred=factor<2?test:1-test;
            return (i*7+visits+repeat)%11<8?preferred:1-preferred;
        }
    }
}
