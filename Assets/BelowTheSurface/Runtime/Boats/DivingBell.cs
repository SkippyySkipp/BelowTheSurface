using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Boats
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    internal sealed partial class DivingBell
    {
        internal const float Dock = 5f, Deployed = 12f;
        internal float Depth = Dock;
        internal int Direction, Occupants;
        internal bool Blocked, shallow;
        internal CabinLock Lock = CabinLock.Standby;
        internal bool Out => Depth > Dock || Direction != 0;
        internal bool Ready => !Wreck && Depth >= Deployed && Direction == 0;
        private float limit, nextCommand;
        static float Sea => OceanRenderer.Active ? OceanRenderer.Active.Settings.waterLevel : 0f;
        static Vector3 Center(BoatPrefab boat, float depth)
        {
            Vector3 p = boat.transform.position;
            p.y = Sea - depth;
            return p;
        }

        static Quaternion Heading(BoatPrefab boat) => Quaternion.Euler(0, boat.transform.eulerAngles.y, 0);
        // All station, seal and collision coordinates stay in the authored frame.
        // Only the horizontal span grows. Headroom, floor height and lift travel are fixed.
        static float Beam(BoatPrefab boat) => 1 + .09f * Mathf.Max(0,boat.HabitatTier(0)-1);
        static float Span(BoatPrefab boat,float depth) =>
            Mathf.Lerp(1,Beam(boat),Mathf.SmoothStep(0,1,Mathf.InverseLerp(Dock,Deployed,depth)));

        internal Vector3 Local(BoatPrefab boat, Vector3 feet)
        {
            var p = Quaternion.Inverse(Heading(boat)) * (feet + Vector3.up * .8f - Center(boat, Depth));
            float width = Span(boat,Depth);
            return new Vector3(p.x/width,p.y,p.z/width);
        }

        internal Vector3 Point(BoatPrefab boat, Vector3 p)
        {
            float width = Span(boat,Depth);
            return Center(boat,Depth) + Heading(boat) * new Vector3(p.x*width,p.y,p.z*width);
        }

        internal Vector3 Socket(BoatPrefab boat,bool rope) => Point(boat,new(rope ? 1.55f : -1.55f,-.39f,4.61f));
        internal Vector3 Approach(BoatPrefab boat) => Point(boat,new(0,-1.18f,8.35f));

        // Keep an approaching line outboard of the shell until it clears the vestibule.
        static Vector3 Route(Vector3 p)
        {
            Vector3 end = new(0,-.38f,8.35f);
            if (p.z >= 7.92f) return end;
            float sign = p.x < 0 ? -1 : 1;
            if (p.z >= 5.06f)
                return new Vector3(3*sign,-.38f,8.35f);
            if (p.z < 0 && Mathf.Abs(p.x) < 5.02f)
                return new Vector3(5.75f*sign,Mathf.Clamp(p.y,-5.65f,5.65f),-5.45f);
            return new Vector3(5.75f*sign,Mathf.Clamp(p.y,-4,4),5.5f);
        }
        internal float RescueDistance(BoatPrefab boat, Vector3 waist)
        {
            float distance = 0;
            for(int i=0;i<4;i++)
            {
                Vector3 next = Route(waist);
                distance += Vector3.Distance(Point(boat,waist),Point(boat,next));
                waist = next;
            }
            return distance;
        }
        internal Vector3 RescueWaypoint(BoatPrefab boat, Vector3 feet, int id, bool emergency)
        {
            var p = Local(boat,feet);
            bool admitted = emergency && Lock.owner == id && Lock.outer == 1 && Mathf.Abs(p.x)<.22f &&
                Mathf.Abs(p.y+.38f)<.18f && p.z >= CabinLock.Outer && p.z <= 8.57f;
            if (emergency && Lock.owner == id && CabinLock.InLock(p)) admitted = true;
            Vector3 target = admitted ? new Vector3(0,-.38f,5.79f) : Route(p);
            if (emergency && Lock.owner != id && p.z >= 7.92f) target = new(2.45f,-.38f,8.91f);
            return Point(boat,target-Vector3.up*.8f);
        }

        internal static bool Room(Vector3 p) => p.z < CabinLock.Inner && p.y >= -1.47f && p.sqrMagnitude < 4.46f*4.46f;

        // Either crew may be close enough to see through the other pressure shell.
        private static readonly System.Collections.Generic.List<DivingBell> cabins = new(2);
        internal static bool Sheltered(Vector3 world)
        {
            foreach (var cabin in cabins)
            {
                if(!cabin.Ready || !cabin.model) continue;
                var p=cabin.model.transform.InverseTransformPoint(world);
                if(Room(p) || CabinLock.InLock(p)) return true;
            }
            return false;
        }

        internal static bool AirAbove(Vector3 world,int seat,out Vector3 point)
        {
            point=default;
            foreach(var bell in cabins)
            {
                if(!bell.Ready || !bell.model || seat<=0 || bell.Lock.owner!=seat)continue;
                var t=bell.model.transform;
                var p=t.InverseTransformPoint(world);
                // A refilling chamber may still contain a thin layer of
                // air. It can vanish before the diver reaches that height.
                if(!CabinLock.InLock(p) || bell.Lock.Surface>.75f || bell.Lock.pump>0 ||
                    bell.Lock.outer>0 || bell.Lock.closing || p.y>bell.Lock.Surface)continue;
                p.y=bell.Lock.Surface+.16f;
                point=t.TransformPoint(p);
                return IsDry(bell,point);
            }
            return false;
        }

        internal static bool Dry(Vector3 world)
        {
            foreach (var cabin in cabins)
                if (IsDry(cabin, world)) return true;
            return false;
        }

        // Keep ocean fog, sky and day/night live through clear pressure glass.
        // Only cut underwater particles and shaft scattering out of the air pocket.
        internal static bool PublishAir(Vector3 viewer)
        {
            DivingBell first=null,second=null;
            bool inside=false;
            foreach (var cabin in cabins)
            {
                if (!cabin.Ready || !cabin.model || (cabin.model.transform.position-viewer).sqrMagnitude>56*56) continue;
                if (IsDry(cabin,viewer))
                {
                    second=first;
                    first=cabin;
                    inside=true;
                }
                else if(first==null) first=cabin;
                else second=cabin;
            }
            // Keep both dry volumes available to plankton even from the wet side
            // of a window. The first flag alone indicates the camera is in air.
            Publish(first,"_BTS_Air","_BTS_ToCabin",inside);
            Publish(second,"_BTS_OtherAir","_BTS_ToOtherCabin",false);
            return inside;

            static void Publish(DivingBell cabin,string volume,string matrix,bool dry)
            {
                if (cabin==null) { Shader.SetGlobalVector(volume,Vector4.zero); return; }
                Shader.SetGlobalMatrix(matrix,cabin.model.transform.worldToLocalMatrix);
                Shader.SetGlobalVector(volume,new Vector4(dry?1:0,cabin.Lock.Surface,CabinLock.Inner,CabinLock.Outer));
            }
        }

        private static bool IsDry(DivingBell active, Vector3 world)
        {
            if (!active.Ready || !active.model) return false;
            Vector3 p = active.model.transform.InverseTransformPoint(world);
            return Room(p) || CabinLock.InLock(p) && p.y > active.Lock.Surface;
        }

        // The physical flap opens for everybody. Only its owner can cross the threshold.
        internal static Vector3 Passage(Vector3 feet, Vector3 motion, int id)
        {
            foreach (var cabin in cabins) motion = CheckDoor(cabin, feet, motion, id);
            return motion;
        }

        // RestoreMotion bypasses CharacterController.Move. Sweep ordinary corrections
        // in the moving shell's frame, leaving spawn, rescue and explicit warps authoritative.
        internal static Vector3 Reconcile(Vector3 feet,Vector3 target,int id)
        {
            foreach(var cabin in cabins)
            {
                if(!cabin.model || !cabin.envelope || !cabin.envelope.enabled) continue;
                var t=cabin.envelope.transform;
                Vector3 a=t.InverseTransformPoint(feet+.8f*Vector3.up);
                Vector3 b=t.InverseTransformPoint(target+.8f*Vector3.up);
                Vector3 d=b-a;
                float dd=d.sqrMagnitude;
                if(dd<.000001f) continue;
                float nearest=Mathf.Clamp01(-Vector3.Dot(a,d)/dd);
                const float radius=4.485f;
                bool inside=a.sqrMagnitude<radius*radius;
                if(inside ? b.sqrMagnitude<radius*radius : (a+d*nearest).sqrMagnitude>=radius*radius) continue;
                float mid=-Vector3.Dot(a,d)/dd;
                float delta=Mathf.Sqrt(Mathf.Max(0,(radius*radius-(a+d*mid).sqrMagnitude)/dd));
                Vector3 p=a+d*(inside ? mid+delta : mid-delta);
                if(cabin.Ready && p.z>4.1f && Mathf.Abs(p.x)<.86f && p.y>-.99f && p.y<.91f &&
                    Mathf.Min(a.z,b.z)>-4 && Mathf.Max(a.z,b.z)<CabinLock.Outer+.4f)
                {
                    // Both points may already be in the vestibule while the inner flap is closed.
                    if(Mathf.Min(a.z,b.z)>CabinLock.Inner ||
                        (id!=0 && cabin.Lock.owner==id && cabin.Lock.inner>=1 && !cabin.Lock.closing)) continue;
                }
                return feet;
            }
            return target;
        }

        private static Vector3 CheckDoor(DivingBell active, Vector3 feet, Vector3 motion, int id)
        {
            if (!active.Ready || !active.model || active.Lock.owner == id && id != 0) return motion;
            var t = active.model.transform;
            Vector3 p = t.InverseTransformPoint(feet + .8f*Vector3.up);
            if (Mathf.Abs(p.x) > 1.65f || Mathf.Abs(p.y) > 1.65f) return motion;
            Vector3 d = t.InverseTransformDirection(motion);
            if (p.z <= CabinLock.Inner && d.z > 0)
                d.z = Mathf.Min(d.z, Mathf.Max(0, CabinLock.Inner - .44f - p.z));
            if (p.z >= CabinLock.Outer && d.z < 0)
                d.z = Mathf.Max(d.z, Mathf.Min(0, CabinLock.Outer + .44f - p.z));
            return t.TransformDirection(d);
        }

        private static float Clearance(BoatPrefab boat)
        {
            float safe = boat.PressureRating;
            float width = Beam(boat);
            var facing = Heading(boat);
            var ocean=OceanRenderer.Active;
            var originAtSea=Center(boat,0);
            safe=DeepWater.Limit(ocean,originAtSea,originAtSea+facing*Vector3.forward*(7.65f*width),width,safe);
            for (int x = -6; x <= 6; x++)
            for (int z = -6; z <= 9; z++)
            {
                if (x*x + z*z > 36 && !(z > 0 && Mathf.Abs(x) <= 3)) continue;
                var sample=Center(boat,0)+facing*new Vector3(x*width,0,z*width);
                float bed = Seafloor.Height(sample);
                if (ocean && ocean.HasFloor && Seafloor.Reserved(ocean,sample.x,sample.z,0,1.25f))
                {
                    var site=Seafloor.At(ocean,sample.x,sample.z,0);
                    bed=Mathf.Max(bed,site.position.y+(MermaidCourt.IsCastle(site) ? MermaidCourt.Roof : site.Radius*2));
                }
                if (float.IsFinite(bed)) safe = Mathf.Min(safe, Sea - bed - 5.45f);
            }
            // Solid site geometry can sit above the sampled seabed. Exclude the
            // travelling rig and divers, whose clearance is checked every host tick.
            if (safe >= Deployed)
            {
                const float launch=6.8f;
                var origin=Center(boat,launch);
                // Trace the wider footprint without adding the extra width to draft.
                for(int i=0;i<(width>1 ? 10 : 2);i++)
                {
                    Vector3 offset=i==0 ? Vector3.zero : i==1 ? Vector3.forward*(5.86f*width) :
                        Quaternion.Euler(0,(i-2)*45,0)*Vector3.forward*(5.5f*(width-1));
                    var point=origin+facing*offset;
                    float radius=i==1 ? 2.86f*width : 5.42f;
                    int mask=Physics.DefaultRaycastLayers & ~LayerMask.GetMask("Divers");
                    foreach(var c in Physics.OverlapSphere(point,radius,mask,QueryTriggerInteraction.Ignore))
                        if (!boat.Bell.Owns(c) && !c.transform.IsChildOf(boat.transform)) return Dock;
                    foreach(var hit in Physics.SphereCastAll(point,radius,Vector3.down,safe-launch,mask,QueryTriggerInteraction.Ignore))
                        if (!boat.Bell.Owns(hit.collider) && !hit.collider.transform.IsChildOf(boat.transform)) safe=Mathf.Min(safe,launch+hit.distance-.28f);
                    if (safe<Deployed) return Dock;
                }
            }
            return Mathf.Max(Dock, safe);
        }

        bool Owns(Collider c) => model && c.transform.IsChildOf(model.transform);
        internal float Target = Dock;
        internal bool Command(BoatPrefab boat, int command)
        {
            if (Wreck || Repairer!=0 || !boat.HasBell || boat.AnchorDown < 1 || boat.WinchDirection != 0 ||
                command < -1 || command > 1 || Time.unscaledTime < nextCommand) return false;
            if (command == 0)
            {
                Direction = 0;
                Target = Depth;
                shallow = false;
                return true;
            }
            if (Direction != 0 || Blocked || Lock.Busy || (command < 0 && Depth <= Dock)) return false;
            if (command > 0)
            {
                limit = Clearance(boat);
                shallow = limit < Deployed || Depth >= limit && Depth < boat.PressureRating;
                if (shallow || Depth >= limit) return false;
                Target = Target > Depth ? Mathf.Clamp(Target, Deployed, limit) : limit;
            }
            else Target = Target >= Deployed && Target < Depth ? Target : Dock;
            Direction = command;
            nextCommand = Time.unscaledTime + .25f;
            return true;
        }

        internal bool Near(BoatPrefab boat, Vector3 feet)
        {
            Vector3 d = Local(boat, feet);
            float f = Mathf.InverseLerp(Dock, Deployed, Depth);
            float r = Mathf.Lerp(2.4f, 5.55f, f);
            return Mathf.Abs(d.y) < r + 1.75f && (d.x*d.x + d.z*d.z < r*r ||
                Mathf.Abs(d.x) < 2.15f && d.z > 0 && d.z < Mathf.Lerp(3, 8.6f, f));
        }

        internal void Tick(BoatPrefab boat, bool occupied)
        {
            Blocked = occupied || Lock.Busy || Wreck || Repairer!=0;
            if (boat.AnchorDown < 1) shallow=false;
            if (Blocked || boat.AnchorDown < 1 || !boat.HasBell) Direction = 0;
            if (Direction == 0) return;
            float speed = Direction > 0 ? boat.LowerSpeed : boat.ReturnSpeed;
            if (Depth < Deployed || Depth == Deployed && Direction < 0) speed = Mathf.Min(speed, 2);
            Depth = Mathf.MoveTowards(Depth, Target, speed * Mathf.Min(Time.deltaTime, .1f));
            if (Depth < Deployed) Lock = CabinLock.Standby;
            if (Depth == Target) Direction = 0;
        }
    }
}
