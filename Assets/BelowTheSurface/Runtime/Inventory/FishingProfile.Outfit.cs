using System;
using System.Collections.Generic;
using BelowTheSurface.Boats;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    [Serializable] internal sealed class DeckFit
    {
        public int hull,layout,favorite;
        internal static readonly string[] Kit={"Net rack","Specimen cradle","Tackle bench","Survey winch"};
        internal static readonly string[] Parts={"Rack","Jar","Bench","Winch"};
        internal static readonly string[] Marks={"Port forward","Starboard forward","Port aft","Starboard aft"};
        internal const int Initial=0b_11_10_01_00;
        internal static int Slot(int code,int spot)=>(code>>(2*spot))&3;
        internal static bool Valid(int code)
        {
            if(code is <1 or >255)return false;
            int seen=0;
            for(int k=0;k<4;k++)seen|=1<<Slot(code,k);
            return seen==15;
        }
        internal static int Swap(int code,int a,int b)
        {
            if(!Valid(code) || a is <0 or >3 || b is <0 or >3 || a==b)return 0;
            int mix=Slot(code,a)^Slot(code,b);
            return code^(mix<<(2*a))^(mix<<(2*b));
        }
        internal static Vector3 Rail(BoatPrefab ship,int spot)
        {
            int side=(spot&1)==0?-1:1;
            if(!ship.HasWorkDeck)return new Vector3(side*(ship.HasCrownfin?.91f:.77f),.114f,.433f);
            return new Vector3(side*(ship.HalfBeam-.159f),.072f,spot<2?.819f:-.766f);
        }
    }
    [Serializable] internal sealed class DeckBook
    {
        public List<DeckFit> cards;
        public int revision;
        public CurrentStudy survey;
        internal CurrentStudy Survey=>survey??=new();
        internal DeckFit Read(int hull)=>cards?.Find(x=>x!=null && x.hull==hull);
        internal bool Fit(int hull,int op,int choice)
        {
            if(hull<1 || hull>BoatPrefab.HullCount || choice<0)return false;
            var fit=Read(hull)??new DeckFit{hull=hull};
            if(op==98 && choice==0 && fit.layout==0)fit.layout=DeckFit.Initial;
            else if(op==99 && choice<16 && DeckFit.Valid(fit.layout))
            {
                if(hull<3 && choice/4>=2 && choice%4>=2)return false;
                int code=DeckFit.Swap(fit.layout,choice/4,choice%4);
                if(code==0)return false;
                fit.layout=code;
            }
            else if(op==100 && choice==0 && DeckFit.Valid(fit.layout))fit.favorite=fit.layout;
            else if(op==101 && choice==0 && DeckFit.Valid(fit.favorite))fit.layout=fit.favorite;
            else if(op==102 && choice==0 && fit.layout!=0)fit.layout=0;
            else return false;
            if(Read(hull)==null)(cards??=new()).Add(fit);
            revision++;
            return true;
        }
    }

    [Serializable] internal sealed class CurrentStudy
    {
        public int seed,round,known,casts,cargo,sent,fixes;
        public float bearing,rope,error,best;
        public long released,inTransit;
        public Vector3 origin,mark,destination;
        public bool testing,revealed,intercepted;
        internal static readonly float[] Soundings={2,8,14};
        internal static float Heading(Vector3 p)=>Mathf.Repeat(Mathf.Atan2(p.x,p.z)*Mathf.Rad2Deg,360);
        internal static Vector3 Radial(float degrees)=>Quaternion.Euler(0,degrees,0)*Vector3.forward;
        internal static string Distance(Vector3 p)=>$"{Heading(p):000}°   ·   {new Vector2(p.x,p.z).magnitude:0.0} m";
        internal Vector3 Path(int layer,float seconds)
        {
            var p=origin-Vector3.up*Soundings[layer];
            var tide=Quaternion.Euler(0,(round*47+seed%83)%360,0);
            // Each probe floats at fixed depth for twelve seconds, then surfaces.
            float fraction=Mathf.Clamp(seconds,0,12);
            for(int j=0;j<12 && j<fraction;j++)
            {
                var rate=Thermocline.Sample(p,origin.y);
                rate.y=0;
                p+=tide*(rate+new Vector3(.17f,0,.368f))*Mathf.Min(1,fraction-j);
            }
            p.y=Mathf.Lerp(p.y,origin.y,Mathf.InverseLerp(12,18,seconds));
            return p;
        }
        internal Vector3 Drift(long ms)
        {
            float t=Mathf.Clamp((ms-released)*.001f,0,52);
            var point=Path(1,12);
            var lead=Vector3.ProjectOnPlane(point-origin,Vector3.up).normalized;
            return origin+lead*(8.34f+.362f*t)+Vector3.Cross(lead,Vector3.up)*Mathf.Sin(t*.18f)*1.67f;
        }
        internal Vector3 Sample(long ms)=>Path(cargo,(ms-inTransit)/1000f);
        internal bool Act(int op,int n,int world,Vector3 at,long ms)
        {
            if(ms<=0 || !float.IsFinite(at.sqrMagnitude) || n<0 || n>2)return false;
            if(op==103)
            {
                if(n!=0 || testing && world==seed)return false;
                seed=world;round=(round+1)%100000;
                var rand=new System.Random(world^round*113);
                origin=at;bearing=rand.Next(24)*15;rope=rand.Next(9,19);
                destination=at+Radial(bearing)*rope-Vector3.up*4.26f;
                testing=true;revealed=intercepted=false;known=0;inTransit=0;released=ms;
                return true;
            }
            if(seed!=world || !testing || ms<released)return false;
            if(op==104 && n==0 && !revealed && (at-origin).sqrMagnitude<65*65)
            {
                mark=at;revealed=true;
                error=Vector3.ProjectOnPlane(at-destination,Vector3.up).magnitude;
                if(fixes==0 || error<best)best=error;
                fixes=Math.Min(99999,fixes+1);return true;
            }
            if(op==105 && (known&(1<<n))==0 && ms-released>=18000 && (at-Path(n,18)).sqrMagnitude<4.4f*4.4f)
            {
                known|=1<<n;casts++;return true;
            }
            if(op==106 && n==0 && known==7 && !intercepted && (at-Drift(ms)).sqrMagnitude<4.4f*4.4f)
            {
                intercepted=true;return true;
            }
            if(op==107 && intercepted && inTransit==0 && (at-origin).sqrMagnitude<6*6)
            {
                cargo=n;inTransit=ms;return true;
            }
            if(op==108 && n==0 && inTransit>0 && ms-inTransit>=18000 && (at-Sample(ms)).sqrMagnitude<4.4f*4.4f)
            {
                sent=Math.Min(99999,sent+1);testing=false;return true;
            }
            if(op==109 && n==0){testing=false;return true;}
            return false;
        }
    }

    internal sealed partial class HarborLog
    {
        public DeckBook rails;
        internal DeckBook Rails=>rails??=new();
    }
}
