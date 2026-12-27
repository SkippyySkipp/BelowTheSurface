using System;
using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    internal sealed partial class HarborLog
    {
        // Only the five elapsed hundredths from a personal best. No movement
        // samples or identities. Legacy swimBest still belongs to route zero.
        public int[] sprintSplits;
        internal int SprintTime(int route,int gate=4)
        {
            if((uint)route>=SpratCourse.Variants || (uint)gate>=SpratCourse.Gates.Length)return 0;
            if(route==0 && gate==4)return swimBest;
            int at=route*SpratCourse.Gates.Length+gate;
            return sprintSplits!=null && at<sprintSplits.Length?sprintSplits[at]:0;
        }
        internal bool RecordSprint(int route,int[] times)
        {
            int count=SpratCourse.Gates.Length;
            if((uint)route>=SpratCourse.Variants || times==null || times.Length!=count)return false;
            int prior=0;
            foreach(int t in times)
            {
                if(t<=prior || t>6000)return false;
                prior=t;
            }
            int old=SprintTime(route);
            if(old>0 && prior>=old)return false;
            if(sprintSplits==null || sprintSplits.Length!=SpratCourse.Variants*count)
                Array.Resize(ref sprintSplits,SpratCourse.Variants*count);
            Array.Copy(times,0,sprintSplits,route*count,count);
            if(route==0)swimBest=prior;
            return true;
        }
        // The practice fish swims straight between the centres, reaching
        // each at the recorded split. This is a pace guide, not a replay.
        internal bool PaceAt(SpratCourse round,float seconds,out Vector3 at,out Vector3 facing)
        {
            at=facing=default;
            float clock=seconds*100;
            if(round==null || round.game!=SpratCourse.Relay || clock<0 ||
                SprintTime(round.Course,0)<=0 || clock>SprintTime(round.Course))return false;
            int start=0;
            for(int i=0;i<SpratCourse.Gates.Length;i++)
            {
                int end=SprintTime(round.Course,i);
                if(end<=start)return false;
                if(clock<=end)
                {
                    at=Vector3.Lerp(round.Prior(i),round.Gate(i),(clock-start)/(end-start));
                    facing=round.Travel(i);
                    return true;
                }
                start=end;
            }
            return false;
        }
    }
}
