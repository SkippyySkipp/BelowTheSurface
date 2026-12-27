using System;
using UnityEngine;

namespace BelowTheSurface.Ocean
{
    [Serializable] internal sealed class FlukeBook
    {
        public int watch,mark,first,trip,visits,photographs,spots,last,frames,mats,sownA,sownB,ageA,ageB;
        public bool pending,waiting,feeding;
        public long opened,brushed,rolled,departed;
        internal static readonly string[] Names={"Mallow","Bracken","Lace"};
        internal static readonly string[] Keys={"Two chips on the left","One chip on the right","A chip on each side"};
        internal static readonly string[] Reach={"Needle Bank","Lily Sound","North Drift"};
        internal bool Named=>visits>0;
        internal bool Leader=>visits>=3 && trip-first>=2;
        internal int Channel=>(mark+trip)%3;
        internal string Animal=>Named?Names[mark]:"Unidentified visitor";
        internal int Age(int k)=>k==0?ageA:ageB;
        internal bool Warm(int k)=>((mark+k)&1)==0;
        internal string Garden(int k)=>((mats>>k)&1)==0?"Awaiting a coir mat":Age(k)==0?"Fresh coir":
            Warm(k)?Age(k)==1?"Coral polyps":"Anemones and ribbon shrimp":Age(k)==1?"Glass sponges":"Glass sponges and sea fans";
        internal bool Open(int species,int seed,int voyage,long ms)
        {
            if(watch!=0 || species is <1 or >2 || voyage<0 || ms<=0)return false;
            watch=species;
            mark=seed%3;
            opened=ms;
            ageA=Mathf.Clamp(voyage-sownA,0,2);
            ageB=Mathf.Clamp(voyage-sownB,0,2);
            return true;
        }
        internal bool Identify(int answer,int voyage)
        {
            if(!pending || watch!=1 || answer!=mark || Named && voyage<=trip)return false;
            if(!Named)first=voyage;
            pending=false;
            trip=voyage;
            visits=Math.Min(9999,visits+1);
            return true;
        }
        internal Vector3 Whale=>new(-1.46f,6.32f,1.1f);
        internal Vector3 Flukes=>Whale+Vector3.back*6.53f;
        internal float Roll(long ms)=>rolled==0?0:Mathf.SmoothStep(0,-104,Mathf.Clamp01((ms-rolled)/3510f));
        internal Quaternion Bank(long ms)=>Quaternion.Euler(0,0,Roll(ms)+(waiting?10:0));
        internal static Vector3 Patch(int k)=>k==0?new Vector3(-1.26f,.55f,1.23f):new Vector3(-1.34f,.25f,2.93f);
        internal Vector3 Aim(int n,long ms)=>Whale+Bank(ms)*Patch(n);
        internal Vector3 Passengers(long ms)=>Whale+Bank(ms)*new Vector3(.09f,-1.563f,2.55f);
        internal Vector3 Turtle(int k,long ms)
        {
            float t=Phase(k,ms);
            return new Vector3((k==0?-4.51f:4.51f)-1.04f*Mathf.Cos(t),5.18f+.28f*Mathf.Sin(t*2+k),3.86f*Mathf.Sin(t));
        }
        float Phase(int k,long ms)=>((ms-opened)%34000L)*Mathf.PI/17000+k*Mathf.PI;
        internal Quaternion Heading(int k,long ms)
        {
            float t=Phase(k,ms);
            return Quaternion.LookRotation(new Vector3(1.04f*Mathf.Sin(t),0,3.86f*Mathf.Cos(t)));
        }
        internal Vector3 Bed(int k,long ms)=>Turtle(k,ms)+Heading(k,ms)*new Vector3(.808f,.77f,2.059f);
        internal float Passage(long ms)=>departed==0?0:Mathf.Clamp01((ms-departed)*.000078f);
        internal Vector3 Calf(long ms)
        {
            float t=Passage(ms);
            return Vector3.Lerp(new Vector3(4.84f,6.83f,-1.42f),new Vector3(4.84f,8.46f,7.79f),Mathf.SmoothStep(0,1,t))
                +new Vector3(1.38f*Mathf.Sin(t*Mathf.PI),.29f*Mathf.Sin((ms-opened)%8500*.0007392f),0);
        }
        internal bool Act(int op,int n,int voyage,long ms)
        {
            if(watch==0 || ms<opened || n<0 || n>2)return false;
            if(op==97 && n==0)
            {
                watch=0;pending=false;departed=0;
                return true;
            }
            if(watch==2 && n<=1)
            {
                int bit=1<<n;
                if(op==94)
                {
                    int mask=1<<(n+((mats&bit)!=0?2+2*Age(n):0));
                    if((frames&mask)!=0)return false;
                    frames|=mask;
                    return true;
                }
                if(op!=95 || (frames&bit)==0 || (mats&bit)!=0)return false;
                if(n==0){sownA=voyage;ageA=0;}
                else{sownB=voyage;ageB=0;}
                mats|=bit;
                return true;
            }
            if(watch!=1)return false;
            switch(op)
            {
                case 91 when n==0 && !pending && (!Named || trip<voyage):
                    photographs++;pending=true;return true;
                case 92:return Identify(n,voyage);
                case 93 when Named && n<2 && !waiting && (spots&(1<<n))==0:
                    last=n;spots|=1<<n;brushed=ms;waiting=true;return true;
                case 98 when n==0 && waiting && ms-brushed>2300:
                    waiting=false;
                    if(spots==3)rolled=ms;
                    return true;
                case 99 when n==0 && rolled>0 && ms-rolled>3500 && (spots&4)==0:
                    spots|=4;return true;
                case 96 when n==0 && Leader && !feeding && departed==0:
                    departed=ms;return true;
                case 96 when n==1 && !feeding && Passage(ms)>=1:
                    feeding=true;return true;
                default:return false;
            }
        }
    }
}
