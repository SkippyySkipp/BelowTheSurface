using BelowTheSurface.Ocean;
using BelowTheSurface.Inventory;
using UnityEngine;

namespace BelowTheSurface.Player
{
    // Check each leg to breathable air, including solid terrain that has
    // no loaded collider. Never take a shortcut through an unloaded roof.
    internal static class DiveReturn
    {
        internal static float Load(bool panel,bool carry,bool ram,bool braced)
            =>(panel?.79f:1)*(carry?.61f:1)*(ram?(braced?.946f:.73f):1);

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
        internal readonly struct Pace
        {
            readonly float level,rise,ballast;
            readonly Vector3 line;
            internal Pace(float level,float rise,float ballast,Vector3 line)
            {
                this.level=level;this.rise=rise;this.ballast=ballast;this.line=line;
            }
            internal bool Valid=>level>.05f && rise>.05f && ballast>=1 && line.sqrMagnitude<1 &&
                float.IsFinite(level+rise+ballast);

            // Invert the motor's outward-only buddy resistance before testing
            // the fin speed budget. Returning toward a buddy costs no penalty.
            static float Effort(Vector3 velocity,Vector3 away,float resistance,float level,float lift)
            {
                velocity+=away*(resistance*Mathf.Max(0,Vector3.Dot(velocity,away)));
                velocity.x/=level;velocity.z/=level;
                velocity.y/=velocity.y>0?lift:level;
                return velocity.sqrMagnitude;
            }
            internal float TimeFor(Vector3 delta,Vector3 flow,float shallowDepth)
            {
                if(!Valid || !float.IsFinite(delta.sqrMagnitude+flow.sqrMagnitude+shallowDepth))
                    return float.PositiveInfinity;
                float lift=rise*Mathf.Lerp(1,ballast,Mathf.InverseLerp(35,135,shallowDepth));
                float tension=line.magnitude;
                if(tension<=.01f && lift==level)return Transit(level,flow,delta);
                float distance=delta.magnitude;
                if(distance<.01f)return 0;
                var direction=delta/distance;
                flow-=direction*Mathf.Max(0,Vector3.Dot(direction,flow));
                Vector3 away=tension>.01f?line/tension:Vector3.zero;
                float resistance=tension/(1-tension);
                if(flow.sqrMagnitude<.000001f)
                    return Mathf.Sqrt(Effort(delta,away,resistance,level,lift));
                // If the diver cannot even hold station, don't recommend a
                // line that depends on drifting into a very narrow opening.
                if(Effort(-flow,away,resistance,level,lift)>=1)return float.PositiveInfinity;
                float low=0,high=Mathf.Max(level,lift);
                for(int i=0;i<12;i++)
                {
                    float speed=(low+high)*.5f;
                    if(Effort(direction*speed-flow,away,resistance,level,lift)<=1)low=speed;
                    else high=speed;
                }
                return low>.05f?distance/low:float.PositiveInfinity;
            }
            internal bool Ballast=>ballast>1;
        }

        // Open-circuit time is not the same as travel time on deep suits.
        // Integrate by leg so a long level gallery below the switch depth
        // doesn't consume tank air just because its final ascent does.
        internal struct Trip
        {
            readonly Pace pace;
            readonly float circuit;
            float depth;
            Vector3 last;
            internal float Seconds,Open,Metres;
            internal Trip(Pace pace,float depth,float circuit)
            {
                this=default;
                this.pace=pace;this.depth=depth;this.circuit=circuit;
            }
            internal bool Add(Vector3 delta,Vector3 flow,Vector3 sampled=default)
            {
                float length=delta.magnitude;
                if(!float.IsFinite(length) || length<.01f || !float.IsFinite(depth) ||
                    float.IsNaN(circuit) || circuit<0)return false;
                var heading=delta/length;
                if(Metres>0)
                {
                    // Pay for an actual change of bearing, not one stop per
                    // saved position. A quarter-turn takes the original .75s.
                    float turn=.75f*Mathf.Clamp(1-Vector3.Dot(last,heading),0,2);
                    Seconds+=turn;
                    if(depth<circuit)Open+=turn;
                }
                last=heading;
                Metres+=length;
                // Sample lift at the shallower end of each five-metre band.
                int count=pace.Ballast && depth>35 && delta.y>5?
                    Mathf.Clamp(Mathf.CeilToInt(delta.y/5),1,80):1;
                var part=delta/count;
                for(int i=0;i<count;i++)
                {
                    float next=depth-part.y;
                    float shallow=Mathf.Min(depth,next);
                    float time=pace.TimeFor(part,flow,shallow);
                    if(sampled.sqrMagnitude>0 && sampled!=flow)
                        time=Mathf.Max(time,pace.TimeFor(part,sampled,shallow));
                    if(!float.IsFinite(time))return false;
                    float fraction=shallow>=circuit?0:Mathf.Max(depth,next)<=circuit?1:
                        (circuit-shallow)/Mathf.Abs(part.y);
                    Seconds+=time;Open+=time*fraction;
                    depth=next;
                }
                return float.IsFinite(Seconds);
            }
        }

        // A per-diver, per-submersion memory. A sample is just a candidate
        // bend, never evidence that a route is still open. Network clients
        // calculate their own bearings, without sending position histories.
        internal sealed class Trail
        {
            internal const int Capacity=128;
            readonly Vector3[] points=new Vector3[Capacity];
            readonly Vector3[] currents=new Vector3[Capacity];
            int cursor;
            internal int Count {get;private set;}
            internal Vector3 Recent(int offset)=>points[(cursor+Capacity-1-offset)%Capacity];
            internal Vector3 Current(int offset)=>currents[(cursor+Capacity-1-offset)%Capacity];
            internal void Clear(){Count=cursor=0;}
            internal void Record(Vector3 eye,bool freeSwim,Vector3 flow=default)
            {
                if(!freeSwim || !float.IsFinite(eye.sqrMagnitude+flow.sqrMagnitude)){Clear();return;}
                if(Count>0)
                {
                    float distance=(eye-Recent(0)).sqrMagnitude;
                    // A diver following the instrument is swimming *back* down
                    // the trail. Remove the spent bend before writing the new
                    // sample, or the next arrow points back into the cave.
                    if(Count>1 && distance>=.16f && distance<=36)
                    {
                        float prior=(eye-Recent(1)).sqrMagnitude;
                        var back=Recent(1)-Recent(0);
                        float progress=Vector3.Dot(eye-Recent(0),back);
                        // A slow frame can leave a gap wider than the normal
                        // spacing. Recognise the return between samples too.
                        bool following=progress>0 && progress<back.sqrMagnitude &&
                            distance-progress*progress/back.sqrMagnitude<.09f;
                        if(following || prior<.64f && prior<distance)
                        {
                            cursor=(cursor+Capacity-1)%Capacity;
                            Count--;
                            distance=prior;
                        }
                    }
                    if(distance<1.44f){currents[(cursor+Capacity-1)%Capacity]=flow;return;}
                    if(distance>36f)Clear(); // boarding, respawn or an interrupted feed
                }
                points[cursor]=eye;
                currents[cursor]=flow;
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
        // For an uncharted overhang we can follow the recorded strokes
        // back out. Stop at the first blocked segment, even if a more distant
        // waypoint is in clear water. Never send someone lower to find air.
        internal static float Retrace(Trail trail,Transform eye,FishSchool school,Vector3 flow,float speed,out Vector3 first)
        {
            var path=new Trip(new Pace(speed,speed,1,default),0,float.PositiveInfinity);
            return Backtrack(trail,eye,school,flow,ref path,out first)?path.Seconds:float.PositiveInfinity;
        }
        static bool Backtrack(Trail trail,Transform eye,FishSchool school,Vector3 flow,ref Trip path,out Vector3 first)
        {
            first=default;
            if(trail==null || trail.Count==0 || !eye || !school)return false;
            Vector3 from=eye.position,start=from;
            // Check the lower body too. A half-height gate can leave a
            // perfectly clear sightline while blocking the swimmer's fins.
            var body=eye.GetComponentInParent<CharacterController>();
            float span=body?Mathf.Max(0,from.y-body.transform.TransformPoint(body.center).y+
                body.height*.5f-body.radius-body.skinWidth):0;
            var below=Vector3.down*span;
            int mask=BoatTestPlayer.EnvironmentMask;
            for(int i=0;i<trail.Count;i++)
            {
                var point=trail.Recent(i);
                var delta=point-start;
                if(delta.sqrMagnitude<.0001f)continue;
                // A nearby bend may be the first patch of open water. Skip
                // it only if the swimmer has already passed it on the way out.
                if(i==0 && trail.Count>1 && delta.sqrMagnitude<.16f &&
                    Vector3.Dot(delta,trail.Recent(1)-point)<0)continue;
                if(delta.sqrMagnitude>36 || point.y<from.y-.3f || Boats.DivingBell.Sheltered(point) ||
                    Physics.CheckCapsule(start,start+below,.34f,mask,QueryTriggerInteraction.Ignore) ||
                    Physics.CapsuleCast(start,start+below,.34f,delta.normalized,out _,delta.magnitude,mask,QueryTriggerInteraction.Ignore) ||
                    school.ObstructedFrom(eye,start,delta) ||
                    span>0 && school.ObstructedFrom(eye,start+below,delta))break;
                // Backtracking must stay submerged until the open ascent.
                if(!WaterHeightSampler.TrySample(point,out var wave) || wave.height-point.y<.65f)break;
                if(path.Metres==0)first=delta;
                var sampled=trail.Current(i);
                if(!path.Add(delta,flow,sampled))break;
                start=point;
                if(WinterLead.Overhead(point))continue;
                var climb=Vector3.up*(wave.height+.8f-point.y);
                if(!Clear(eye,school,point,climb))continue;
                var surface=path;
                if(!surface.Add(climb,flow,sampled))continue;
                path=surface;
                return true;
            }
            first=default;
            return false;
        }
        // The buddy discount describes the air left at this instant. Don't
        // depend on keeping formation while negotiating turns on the way out.
        internal static int Reserve(float open,float drain,float rescueMargin)
            =>open<=0?0:Mathf.CeilToInt((open+Mathf.Max(rescueMargin,2+.2f*open))*drain);
        internal static int Remaining(float oxygen,float drain,bool inStep)
            =>Mathf.FloorToInt(oxygen/(drain*(inStep?.92f:1)));
        internal static string Read(BoatTestPlayer motor,PlayerVitals vitals,FishingProfile p,FishSchool school,TideVault known,Trail trail=null)
        {
            if(!motor || !school || !p || !vitals || !vitals.HeadUnderwater || p.OverLimit)return null;
            if(vitals.UnlimitedOxygen || vitals.GodMode)return "Air   ·   Unlimited";
            const string unknown="Air   ·   Route uncertain";
            if(motor.Struggling || motor.Hooked || motor.Carried || motor.InGuardianAttack || motor.Pulling ||
                motor.Soaring || !motor.View)return unknown;
            var eye=motor.View;
            var from=eye.position;
            var pace=motor.ReturnPace;
            bool insideShell=Boats.DivingBell.Sheltered(from);
            Vector3 flow=insideShell?Vector3.zero:motor.Current+motor.LegendFlow;
            if(!pace.Valid || !float.IsFinite(flow.sqrMagnitude+from.sqrMagnitude))return unknown;
            var origin=new Trip(pace,vitals.DepthMeters,vitals.ClosedCircuitDepth);
            var best=origin;
            string goal=null;
            bool Clear(Vector3 start,Vector3 delta)=>DiveReturn.Clear(eye,school,start,delta);
            void Try(string label,Vector3 delta)
            {
                var path=origin;
                if(!path.Add(delta,flow) || goal!=null && path.Seconds>=best.Seconds || !Clear(from,delta))return;
                best=path;goal=label;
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
                    var path=origin;
                    if(!Clear(from,leg) || !path.Add(leg,flow))return;
                    if(via)
                    {
                        var next=exit-junction;
                        if(!Clear(junction,next) || !path.Add(next,flow))return;
                    }
                    if(!path.Add(climb,flow) || goal!=null && path.Seconds>=best.Seconds)return;
                    best=path;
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
                        var via=origin;
                        if(via.Add(swim,flow) && via.Add(riseToWater,flow))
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
                            var via=origin;
                            if(via.Add(approach,flow) && via.Add(rise,flow) &&
                                (goal==null || via.Seconds<best.Seconds) && Clear(from,approach) && Clear(turn,rise))
                            {
                                goal="Petrel via arch";
                                best=via;
                            }
                        }
                    }
                }
                if(goal==null && trail!=null && !WinterLead.Overhead(from))
                {
                    if(Backtrack(trail,eye,school,flow,ref best,out var step))
                    {
                        bool steep=step.y>0 && step.y*step.y>.8f*step.sqrMagnitude;
                        goal="Retrace · "+(steep?"rise":Passages.Turn(-step,eye.forward));
                    }
                }
            }
            float drain=vitals.DrainRate*(1-.03f*p.Research(1));
            if(goal==null || !float.IsFinite(best.Seconds+drain+vitals.Oxygen+motor.RescueMargin) || drain<=0)return unknown;
            int seconds=Mathf.CeilToInt(best.Seconds);
            int need=Reserve(best.Open,drain,motor.RescueMargin);
            int left=Remaining(vitals.Oxygen,drain,vitals.InStep);
            string status=vitals.DepthMeters>=vitals.ClosedCircuitDepth?"Loop · "+left+"s tank":left+"s left";
            string turnAt=need>=vitals.Oxygen?"LOW · need "+need:"turn at "+need;
            return $"{goal} · {Mathf.CeilToInt(best.Metres)}m ~{seconds}s · {turnAt} air · {status}";
        }
    }
}
