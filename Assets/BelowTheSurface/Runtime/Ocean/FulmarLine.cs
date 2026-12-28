using System;
using UnityEngine;

namespace BelowTheSurface.Ocean
{
    internal sealed partial class FarSound
    {
        public FulmarLine gorge;
    }
    [Serializable] internal sealed class FulmarLine
    {
        public Vector3 at;
        public int revision,marks,links,safe,freed,freight,leg,arrived,loads,mouldings,specimens,tries;
        public int pillars,bay,route,proof;
        public bool open;
        public long departed;
        internal static readonly string[] Ridge={"West head","Saddle","East head"};
        internal static readonly string[] Haul={"Idle","Bronze ribs","Glass panels","Coral specimen"};
        internal static long Clock=>DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        internal Vector3 Anchor(int i)=>at+new Vector3((i-1)*18,4-i*2.29f,-4.82f);
        internal Vector3 Gauge(int i)=>Anchor(i)+new Vector3(0,-1.169f,-.567f);
        internal Vector3 Fairlead(int i)=>Vector3.Lerp(Anchor(i),Anchor(i+1),.5f)+Vector3.back*3.816f;
        internal bool ConstructionBlocked(int op,int n,Vector3 feet,Vector3 eye)
        {
            if(op==38)
            {
                var rel=feet-Aisle;
                return Mathf.Abs(rel.x)<19 && Mathf.Abs(rel.z)<2.17f && rel.y<4 && eye.y>Aisle.y-4;
            }
            // Only a switchback adds a solid fairlead. Its submerged column
            // reaches 58 m down, well below the upper pulley and handle.
            if(op!=29 || n is not (1 or 3))return false;
            var tower=Fairlead(n/2);
            var p=feet-tower;
            return Mathf.Abs(p.x)<2.23f && Mathf.Abs(p.z)<2.23f &&
                p.y<.65f && eye.y>tower.y-58.8f;
        }
        internal Vector3 Office=>Gauge(0);
        internal Vector3 Aisle=>at+new Vector3(0,-2.771f,route==0?5.67f:.871f);
        internal bool Surveyed(int i)=>(marks&(1<<i))!=0;
        internal bool Installed(int i)=>(links&(1<<i))!=0;
        internal bool Gentle(int i)=>(safe&(1<<i))!=0;
        internal bool Busy=>freight!=0;
        internal bool Cleared=>(freed&(1<<leg))!=0;
        internal int Section=>!Installed(0)?0:1;
        internal Vector3 Guide(long now)
        {
            if(Busy)return Snag(now) || Fraction(now)<1?Handle(now):Gauge(leg+1);
            for(int j=0;j<3;j++)if(!Surveyed(j) && (j<2 || (arrived&1)!=0))return Gauge(j);
            return links==3?Office:Gauge(Section);
        }
        internal int Duration=>Gentle(leg)?18700:9200;
        internal float Fraction(long now)=>!Busy?0:Mathf.Min(Cleared?1:.5f,Mathf.Clamp01((now-departed)/(float)Duration));
        internal bool Snag(long now)=>Busy && !Cleared && Fraction(now)>=.5f;
        internal Vector3 Cable(int i,float t)
        {
            float r=Mathf.Clamp01(t);
            var point=Vector3.Lerp(Anchor(i),Anchor(i+1),r);
            if(!Gentle(i))return point+Vector3.down*(.664f*r*(1-r)*4);
            // A mid-channel sheave adds a dogleg. Both hanging spans have
            // independent sag and the grade never exceeds the direct drop.
            float u=r>.5f?2*r-1:2*r;
            return point+Vector3.back*(5.41f*(1-Mathf.Abs(2*r-1)))+Vector3.down*(.56f*u*(1-u));
        }
        // A tower footing extends 1.63 m into the 18 m span. The grip
        // needs a swimmer's radius as well as clearance for the roller.
        // Inset both terminals equally to keep the snag on the fairlead.
        internal const float RunIn=2.18f/18f;
        internal float Position(long now)=>RunIn+(1-2*RunIn)*Fraction(now);
        internal Vector3 Handle(long now)=>Cable(leg,Position(now))+new Vector3(0,-1.396f,-.717f);
        internal static bool Follow(Vector3 feet,Vector3 wish,float dt,out Vector3 step)
        {
            step=default;
            var route=OceanRenderer.Active?OceanRenderer.Active.vault?.sound?.gorge:null;
            if(route==null || !route.Busy || wish.sqrMagnitude<.11f)return false;
            long now=Clock;
            var handle=route.Handle(now);
            var near=feet+Vector3.up*1.086f;
            if((handle-near).sqrMagnitude>1.84f || Vector3.Dot(wish,Vector3.forward)<.61f)return false;
            var target=route.Handle(now+Mathf.RoundToInt(dt*1000))+Vector3.back*.73f;
            step=Vector3.ClampMagnitude(target-near,dt*3.64f);
            return true;
        }
        internal bool Action(int op,int n,int focus,long now)
        {
            if(n<0 || now<=0 || focus<0)return false;
            if(op==28 && focus==n && n<=2 && !Surveyed(n) && (n<2 || (arrived&1)!=0))marks|=1<<n;
            else if(op==29 && !Busy && n<=3)
            {
                int k=n/2;
                if(focus!=k || !Surveyed(k) || !Surveyed(k+1) || k==1 && (arrived&1)==0 ||
                    Installed(k) && Gentle(k)==(n%2==1))return false;
                links|=1<<k;safe=(safe&~(1<<k))|((n%2)<<k);
            }
            else if(op==30 && !Busy && n is >=1 and <=3 && focus<2 && Installed(focus))
            {
                leg=focus;departed=now;freight=n;
            }
            else if(op==31 && n==0 && focus==3 && Snag(now))
            {
                freed|=1<<leg;departed=now-Duration/2;
            }
            else if(op==32 && Busy && focus==leg+1 && Fraction(now)>=1 && n==0)
            {
                if(freight==1)loads=Math.Min(12,loads+3);
                if(freight==2)mouldings=Math.Min(12,mouldings+3);
                if(freight==3 && Gentle(leg))specimens=Math.Min(10000,specimens+1);
                arrived|=1<<leg;freight=0;departed=0;
            }
            else if(op==33 && Busy && focus==leg && n==0){freight=0;departed=0;}
            else if(focus==0 && !open && links==3)
            {
                if(op==34 && n<5){pillars^=1<<n;proof=0;}
                else if(op==35 && n<6 && n!=bay){bay=n;proof=0;}
                else if(op==36 && n<2 && n!=route){route=n;proof=0;}
                else if(op==37 && n==0){proof=Weak==0?1:-Weak;tries=Math.Min(10000,tries+1);}
                else if(op==38 && n==0 && proof==1 && Weak==0 && loads>=Cost && mouldings>=6)
                {loads-=Cost;mouldings-=6;open=true;}
                else return false;
            }
            else return false;
            revision++;return true;
        }
        internal bool Support(int k)=>k==0 || k==6 || (pillars&(1<<(k-1)))!=0;
        internal int Cost=>2+Inventory.HarborLog.Bits(pillars);
        internal int Weak
        {
            get
            {
                int prev=0;
                for(int k=1;k<=6;k++)
                {
                    if(!Support(k))continue;
                    // A panoramic bay consumes an extra span of pressure reserve.
                    int stress=k-prev+(bay>=prev && bay<k?1:0);
                    if(stress>(route==0?2:3))return prev+1;
                    prev=k;
                }
                return 0;
            }
        }
        internal bool Inside(Vector3 point)
        {
            var p=point-Aisle;
            return open && Mathf.Abs(p.x)<17.93f && Mathf.Abs(p.z)<1.316f && p.y is >-.08f and <2.612f;
        }
        internal static bool Walk(Vector3 p)=>OceanRenderer.Active && OceanRenderer.Active.vault?.sound?.gorge?.Inside(p)==true;
        internal bool Overlap(Vector3 p,float padding)
        {
            var d=p-at;
            return Mathf.Abs(d.x)<21+padding && d.z>=-12-padding && d.z<=8+padding;
        }
    }
}
