using UnityEngine;

namespace BelowTheSurface.Ocean
{
    public sealed partial class OceanRenderer
    {
        internal float SquallTime
        {
            get
            {
                float time=-GaleCountdown;
                if(time< -60)time+=calmSeconds+galeSeconds;
                return time;
            }
        }
        internal float SquallDuration=>galeSeconds;
    }
    internal sealed partial class FarSound
    {
        public int galeSerial;
        internal static readonly string[] Fronts={"Adela","Bram","Cirrus","Della","Edwin","Flint","Gilly","Hollis","Isla","Joan","Kerr","Linn"};
        internal string StormName=>Fronts[(int)((uint)(seed+galeSerial)%Fronts.Length)];
        internal Vector3 Mooring=>Gap(0)-Sightline*16+Beam*4;
        internal Vector3 EyeOfStorm(float elapsed,float duration)
        {
            var mid=Gap(0);
            var end=Anchorage(1);
            float t=Mathf.Clamp01(elapsed/duration)*2;
            return t<1?Vector3.Lerp(Mooring,mid,t):Vector3.Lerp(mid,end,t-1);
        }
        internal int StormStage(float time,float duration)=>time<0?1:time<=duration?2:time<=duration+61?3:0;
        internal Vector3 FrontPoint(int stage,float time,float duration,bool tied)
        {
            var p=stage==1?Mooring:stage==2?EyeOfStorm(time,duration):Anchorage(tied?1:0);
            return p+Vector3.up*(stage==3?-1.25f:.658f);
        }
    }
    internal sealed partial class PilotSketch
    {
        public int leg,lastStorm,weather,fronts;
        internal bool Escort=>follow==1;
        internal bool Helping=>follow is 1 or 2;
        internal bool Revisit=>first>0 && first!=follow;
        internal int InStorm(FarSound s)=>s!=null && world==s.seed && lastStorm==s.galeSerial?weather:0;
        internal bool Secured(FarSound s)=>(InStorm(s)&1)!=0;
        internal string Instruction=>follow switch
        {
            1=>Revisit?leg==0?"Locate the stranded launch.":leg==1?"Set a secondary tow.":"Mark the new landing.":
                leg==0?"Answer the pilot.":leg==1?"Light the middle buoy.":"Lead the ferry into shelter.",
            2=>Revisit?leg==0?"Find the broken trap.":leg==1?"Cut the loose mesh.":"Release the skate.":
                leg==0?"Listen for the skate.":leg==1?"Follow its turn underwater.":"Find the feeding ground.",
            _=>safe==3?"Both trails open.":first==0?"Two calls on the shoal.":"Return to the crossing."
        };
        internal Vector3 Job(FarSound s,int choice,int step)
        {
            bool alternate=first!=0 && first!=choice;
            float z=choice==1?.51f:-1.49f;
            if(step==0)return s.Gap(0)+s.Sightline*(alternate?-3.4f:5.73f)+s.Beam*(choice==1?-4.227f:3.61f)+Vector3.up*z;
            if(step==1)return s.teeth+s.Sightline*(alternate?19.6f:11.4f)+s.Beam*(choice==1?-7.19f:2.73f)+Vector3.up*z;
            return s.Anchorage(choice-1)+Vector3.up*z;
        }
        internal bool Available(int pick,long now)=>pick is 1 or 2 && (sailed&1)!=0 && (safe&pick)==0 &&
            (Helping?follow==pick:first==0 || returning!=0 && now>=turn);
        internal bool Answer(FarSound s,int pick,int step,long now)
        {
            if(!Available(pick,now) || world!=s.seed || step!=leg || step is <0 or >2)return false;
            if(first==0)first=pick;
            follow=pick;
            leg++;
            if(leg==3)
            {
                safe|=follow;leg=follow=returning=0;
                turn=now+45;
            }
            return true;
        }
        internal bool Sample(FarSound s,int observed,int serial)
        {
            if(s==null || world!=s.seed || (sailed&1)==0 || observed is <1 or >3 || serial!=s.galeSerial || serial<=0)return false;
            int bit=1<<(observed-1);
            if((InStorm(s)&bit)!=0)return false;
            if(lastStorm!=serial){weather=0;lastStorm=serial;fronts++;}
            weather|=bit;return true;
        }
    }
}
