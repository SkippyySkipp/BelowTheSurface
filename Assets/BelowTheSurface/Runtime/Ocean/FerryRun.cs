using System;
using UnityEngine;

namespace BelowTheSurface.Ocean
{
    internal sealed partial class PilotSketch
    {
        // 0 regular service, 1 answering a bell, 2 alongside, 3 carrying a
        // consignment, 4 waiting for a signature. Only the host advances the
        // service. A load stays aboard the manifest until the owner signs.
        public int ferryPhase,ferrySide,ferryLoad,ferryWorld,ferryDuration;
        public int ferryReceipts,ferryCount,ferryMistakes,ferryClean;
        public long ferryStart;
        public float ferryFrom,ferryTime;
        internal const int CrossingMs=16000;
        internal static readonly string[] Landings={"Quay side","Outer road"};
        internal static readonly string[] Seals={"Bell","Lens","Wheel"};
        internal static readonly string[] Loads={
            "Fog signal keeper","Lighthouse optician","Paddle engineer",
            "Bronze clappers","Polished prisms","Spare spokes"
        };
        internal static readonly string[] Returns={
            "The keeper can hear both bells from the quay.",
            "The new beam reaches the mouth of the cut.",
            "The starboard paddle runs true again.",
            "The old pilot rings once for the inbound crew.",
            "Three prism edges cast a rainbow on the cabin.",
            "An apprentice carved initials on the last spoke."
        };
        internal bool FerryOpen(FarSound s)=>s!=null && world==s.seed && (sailed&1)!=0 && (safe&1)!=0;
        internal int FerryStage(FarSound s)=>FerryOpen(s) && ferryWorld==s.seed &&
            ferrySide is 0 or 1 && ferryPhase is >=1 and <=4 && ferryLoad is >=0 and <6 &&
            ferryDuration is >0 and <=CrossingMs && ferryStart>0 && ferryFrom is >=0 and <=1 &&
            ferryMistakes is >=0 and <7 && (ferryMistakes&1<<(ferryLoad%3))==0 &&
            float.IsFinite(ferryTime)?ferryPhase:0;
        internal int Offered(int kind)
        {
            int offset=(ferrySide*2+kind)*3;
            int first=(int)(((uint)world+(uint)ferryCount+(uint)offset/3)%3);
            for(int i=0;i<3;i++)
            {
                int pick=(first+i)%3;
                if((ferryReceipts&1<<(offset+pick))==0)return kind*3+pick;
            }
            return kind*3+first;
        }
        internal int Stamps
        {
            get
            {
                int n=0;
                for(int marks=ferryReceipts&4095;marks>0;marks>>=1)n+=marks&1;
                return n;
            }
        }
        internal static Vector3 Landing(FarSound s,int side)=>s.Gap(0)+s.Sightline*(side==0?-12.7f:17.5f);
        internal static Vector3 Wharf(FarSound s,int side)=>Landing(s,side)+s.Beam*3.7f;
        internal static float Shuttle(float time)=>.5f-.5f*Mathf.Cos(time*.167f);
        internal float Fraction(float time)=>Mathf.Clamp01((time-ferryTime)*1000/Mathf.Max(1,ferryDuration));
        internal float Course(FarSound s,float time)
        {
            int stage=FerryStage(s);
            if(stage==0)return Shuttle(time);
            if(stage==2 || stage==4)return ferrySide;
            float t=Fraction(time);
            if(stage==3)t=Mathf.Clamp01((t-.125f)/.75f);
            return Mathf.Lerp(ferryFrom,ferrySide,t*t*(3-2*t));
        }
        // A restored session can have a new simulation epoch but the same
        // cargo. Rebase the animation without treating a clock reset as arrival.
        internal bool ResumeFerry(FarSound s,long now,float time)
        {
            if(FerryStage(s) is not (1 or 3) || now<=0 || !float.IsFinite(time))return false;
            long elapsed=now-ferryStart;
            if(elapsed>=ferryDuration)return false;
            if(elapsed<0)
            {
                // The wall clock moved backwards. Preserve plausible progress
                // on a continuous voyage, otherwise replay the crossing.
                elapsed=(long)Mathf.Clamp((time-ferryTime)*1000,0,ferryDuration);
                if(elapsed==ferryDuration || elapsed>=now)elapsed=0;
                ferryStart=now-elapsed;
            }
            else if(Mathf.Abs(time-ferryTime-elapsed*.001f)<.75f)return false;
            ferryTime=time-elapsed*.001f;
            return true;
        }
        internal bool Arrive(FarSound s,long now,float time)
        {
            int stage=FerryStage(s);
            if(stage!=1 && stage!=3)return false;
            if(now<=0 || !float.IsFinite(time) || now-ferryStart<ferryDuration)return false;
            ferryPhase++;
            return true;
        }
        internal bool FerryAction(FarSound s,int action)
        {
            if(!FerryOpen(s))return false;
            int stage=FerryStage(s);
            if(action is 6 or 7)return stage==0 || stage==2 && ferrySide!=action-6;
            if(action is 8 or 9)return stage==2;
            return action is >=10 and <=12 && stage==4 && (ferryMistakes&1<<(action-10))==0;
        }
        internal string CargoAction(FarSound s,int action,long now,float time)
        {
            if(!FerryAction(s,action) || now<=0 || !float.IsFinite(time))return null;
            if(action<8)
            {
                ferryFrom=Course(s,time);ferrySide=action-6;
                ferryWorld=world;ferryLoad=ferryMistakes=0;
                ferryPhase=1;ferryStart=now;ferryTime=time;
                ferryDuration=1200+(int)(Math.Abs(ferryFrom-ferrySide)*10800);
                return "Oystercatcher inbound. Choose the passenger or case when she stops.";
            }
            if(action<10)
            {
                ferryLoad=Offered(action-8);
                ferryFrom=ferrySide;ferrySide=1-ferrySide;
                ferryPhase=3;ferryDuration=CrossingMs;ferryStart=now;ferryTime=time;
                ferryMistakes=0;
                return Loads[ferryLoad]+"   ·   Follow by boat or swim. Match the seal at "+Landings[ferrySide]+".";
            }
            int seal=action-10;
            if(seal!=ferryLoad%3)
            {
                ferryMistakes|=1<<seal;
                return Seals[seal]+" does not match "+Loads[ferryLoad]+". Try another seal.";
            }
            int index=(1-ferrySide)*6+ferryLoad;
            ferryReceipts|=1<<index;
            if(ferryMistakes==0)ferryClean=Math.Min(1000000,Math.Max(0,ferryClean)+1);
            ferryCount=Math.Min(1000000,Math.Max(0,ferryCount)+1);
            ferryPhase=2;ferryMistakes=0;
            return Returns[ferryLoad]+"   ·   "+Stamps+"/12   ·   Return loads ready";
        }
    }
}
