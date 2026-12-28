using BelowTheSurface.Ocean;
using BelowTheSurface.Inventory;
using UnityEngine;

namespace BelowTheSurface.Player
{
    // Check each leg to breathable air, including solid terrain that has
    // no loaded collider. Never take a shortcut through an unloaded roof.
    internal static class DiveReturn
    {
        internal static float Transit(float speed,Vector3 flow,Vector3 delta)
        {
            float length=delta.magnitude;
            if(!float.IsFinite(length) || !float.IsFinite(speed) || !float.IsFinite(flow.sqrMagnitude))
                return float.PositiveInfinity;
            if(length<.01f)return 0;
            if(speed<.05f)return float.PositiveInfinity;
            // Reserve enough stroke to hold a line across the sampled current.
            // Never rely on a tail current continuing all the way to the refuge.
            float along=Vector3.Dot(delta/length,flow);
            float lateral=Mathf.Max(0,flow.sqrMagnitude-along*along);
            if(lateral>=speed*speed)return float.PositiveInfinity;
            float progress=Mathf.Sqrt(speed*speed-lateral)+Mathf.Min(along,0);
            return progress>.05f?length/progress:float.PositiveInfinity;
        }
        // A per-diver, per-submersion memory. A sample is just a candidate
        // bend, never evidence that a route is still open. Network clients
        // calculate their own bearings, without sending position histories.
        internal sealed class Trail
        {
            const int Capacity=14;
            readonly Vector3[] points=new Vector3[Capacity];
            int cursor;
            internal int Count {get;private set;}
            internal Vector3 Recent(int offset)=>points[(cursor+Capacity-1-offset)%Capacity];
            internal void Clear(){Count=cursor=0;}
            internal void Record(Vector3 eye,bool freeSwim)
            {
                if(!freeSwim || !float.IsFinite(eye.sqrMagnitude)){Clear();return;}
                if(Count>0)
                {
                    float distance=(eye-Recent(0)).sqrMagnitude;
                    if(distance<1.44f)return;
                    if(distance>36f)Clear(); // boarding, respawn or an interrupted feed
                }
                points[cursor]=eye;
                cursor=(cursor+1)%Capacity;
                Count=Mathf.Min(Count+1,Capacity);
            }
        }
        static bool Clear(Transform eye,FishSchool school,Vector3 start,Vector3 delta)
        {
            float length=delta.magnitude;
            // Longer paths are vertical ascents. ObstructedFrom checks
            // unloaded terrain as well as the loaded colliders.
            float reach=delta.x==0 && delta.z==0 && delta.y>0?384:96;
            return length>=.01f && length<=reach &&
                !Physics.SphereCast(start,.34f,delta/length,out _,length,BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore)
                && !school.ObstructedFrom(eye,start,delta);
        }
        // For an uncharted overhang we can follow the last few actual strokes
        // back out. Stop at the first blocked segment, even if a more distant
        // waypoint is in clear water. Never send someone lower to find air.
        internal static float Retrace(Trail trail,Transform eye,FishSchool school,Vector3 flow,float speed,out Vector3 first)
        {
            first=default;
            if(trail==null || trail.Count<2 || !eye || !school)return float.PositiveInfinity;
            Vector3 from=eye.position,start=from;
            float elapsed=0;
            for(int i=0;i<trail.Count;i++)
            {
                var point=trail.Recent(i);
                var delta=point-start;
                if(delta.sqrMagnitude<.49f)continue;
                if(delta.sqrMagnitude>36 || point.y<from.y-.3f || Boats.DivingBell.Sheltered(point) ||
                    Physics.CheckSphere(point,.34f,BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore) ||
                    !Clear(eye,school,start,delta))break;
                // Backtracking must stay submerged until the open ascent.
                if(!WaterHeightSampler.TrySample(point,out var wave) || wave.height-point.y<.65f)break;
                if(elapsed==0)first=delta;
                elapsed+=Transit(speed,flow,delta)+.55f;
                if(!float.IsFinite(elapsed))break;
                start=point;
                if(WinterLead.Overhead(point))continue;
                var climb=Vector3.up*(wave.height+.8f-point.y);
                if(Clear(eye,school,point,climb))return elapsed+Transit(speed,flow,climb)+.75f;
            }
            return float.PositiveInfinity;
        }
        internal static string Read(BoatTestPlayer motor,PlayerVitals vitals,FishingProfile p,FishSchool school,TideVault known,Trail trail=null)
        {
            if(!motor || !school || !vitals.HeadUnderwater || p.OverLimit)return null;
            if(vitals.UnlimitedOxygen || vitals.GodMode)return "Air   ·   Unlimited";
            const string unknown="Air   ·   Route uncertain";
            if(motor.Struggling || motor.Hooked || motor.Carried || motor.InGuardianAttack || motor.Pulling ||
                motor.Soaring || motor.BuddyOut.sqrMagnitude>.0001f)return unknown;
            var eye=motor.View;
            var from=eye.position;
            float speed=motor.ReturnSpeed*(motor.HaulingRam?(motor.BracedRam?.946f:.73f):1);
            bool insideShell=Boats.DivingBell.Sheltered(from);
            Vector3 flow=insideShell?Vector3.zero:motor.Current+motor.LegendFlow;
            if(speed<.05f)return unknown;
            float best=float.PositiveInfinity;
            string goal=null;
            bool Clear(Vector3 start,Vector3 delta)=>DiveReturn.Clear(eye,school,start,delta);
            void Try(string label,Vector3 delta)
            {
                float time=Transit(speed,flow,delta);
                if(time>=best || !Clear(from,delta))return;
                best=time;goal=label;
            }
            if(insideShell)
            {
                if(!Boats.DivingBell.AirAbove(from,motor.CabinSeat,out var inside))return unknown;
                Try("Cabin",inside-from);
            }
            else if(known?.gannet is {revision:>0} mine && GannetCut.InPassage(from-mine.crossing))
            {
                var junction=mine.crossing+Vector3.up*2.05f;
                // Test the straight gallery first. If the other portal is on
                // a different branch, follow the track via the brake valve.
                void Portal(bool west)
                {
                    Vector3 exit=junction+(west?Vector3.left:Vector3.back)*14.32f;
                    if(WinterLead.Overhead(exit))return;
                    Vector3 climb=Vector3.up*(vitals.DepthMeters+.8f+from.y-exit.y);
                    if(climb.y<=0 || !Clear(exit,climb))return;
                    Vector3 leg=exit-from;
                    bool via=west?from.z<junction.z-1.32f:Mathf.Abs(from.x-junction.x)>1.32f;
                    if(via)leg=junction-from;
                    if(!Clear(from,leg))return;
                    float total=Transit(speed,flow,leg)+Transit(speed,flow,climb)+.75f;
                    if(via)
                    {
                        var next=exit-junction;
                        if(!Clear(junction,next))return;
                        total+=Transit(speed,flow,next)+.75f;
                    }
                    if(total>=best)return;
                    best=total;
                    goal=(via?"Junction":west?"West exit":"South exit")+" · "+Passages.Turn(-leg,eye.forward);
                }
                Portal(true);Portal(false);
            }
            else
            {
                var riseToWater=Vector3.up*(vitals.DepthMeters+.8f);
                if(!WinterLead.Overhead(from))Try("Surface",riseToWater);
                else
                {
                    var ice=OceanRenderer.Active.packIce;
                    var opening=WinterLead.Opening(ice,from);
                    var swim=opening-from;
                    // Do not recommend a turn if the sampled break is too
                    // narrow, the swimmer cannot hold course or the exit is blocked.
                    if(vitals.DepthMeters>=.26f && WinterLead.Edge(ice,opening)>.35f &&
                        Clear(from,swim) && Clear(opening,riseToWater))
                    {
                        float via=Transit(speed,flow,swim)+Transit(speed,flow,riseToWater)+.75f;
                        if(via<best)
                        {
                            goal="Ice · "+Passages.Turn(-swim,eye.forward);
                            best=via;
                        }
                    }
                }
                if(known!=null)
                {
                    var center=known.origin+TideVault.Center;
                    var above=new Vector3(from.x,center.y+TideVault.Waterline+.29f,from.z);
                    if(known.Bell(above)>.6f)Try("Petrel ↑",above-from);
                    else if((from-center).sqrMagnitude<64)
                    {
                        var air=center+Vector3.up*(TideVault.Waterline+.34f);
                        Try("Petrel",air-from);
                        var turn=center+Vector3.up*TideVault.Entry.y;
                        var approach=turn-from;
                        var rise=air-turn;
                        if(Mathf.Abs(approach.x)<1.23f && Mathf.Abs(approach.y)<.91f && approach.z is >1 and <6.8f)
                        {
                            float via=Transit(speed,flow,approach)+Transit(speed,flow,rise)+.75f;
                            if(via<best && Clear(from,approach) && Clear(turn,rise))
                            {
                                goal="Petrel via arch";
                                best=via;
                            }
                        }
                    }
                }
                if(goal==null && trail!=null && !WinterLead.Overhead(from))
                {
                    best=Retrace(trail,eye,school,flow,speed,out var step);
                    if(float.IsFinite(best))
                    {
                        bool steep=step.y>0 && step.y*step.y>.8f*step.sqrMagnitude;
                        goal="Retrace · "+(steep?"rise":Passages.Turn(-step,eye.forward));
                    }
                }
            }
            if(goal==null || !float.IsFinite(best))return unknown;
            int seconds=Mathf.CeilToInt(1.2f*best+2);
            int need=Mathf.CeilToInt(seconds*vitals.DrainRate);
            return $"{goal}   ~{seconds}s   ·   {need} air"+(need>vitals.Oxygen?"   LOW":"");
        }
    }
}
