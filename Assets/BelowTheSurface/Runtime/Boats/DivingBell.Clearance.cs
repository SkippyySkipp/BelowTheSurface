using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Boats
{
    public sealed partial class BoatPrefab
    {
        [Header("Nautilus clearance (metres)")]
        [SerializeField, Range(.12f,1f)] internal float hullBuffer = .34f;
        [SerializeField, Range(.5f,4f)] internal float swimAnticipation = 1.65f;
        [SerializeField, Range(1.2f,3f)] internal float anchorGap = 1.85f;
    }

    internal sealed partial class DivingBell
    {
        // Separate from diver collision. This works on the host without an instantiated
        // renderer, and on clients while the lift interpolates between snapshots.
        internal static Vector3 Outside(Vector3 point,float radius)
        {
            var ocean=OceanRenderer.Active;
            if (!ocean) return point;
            KeepClear(ocean.Vessel,ref point,radius);
            KeepClear(ocean.OtherVessel,ref point,radius);
            KeepClear(ocean.ThirdVessel,ref point,radius);
            KeepClear(ocean.FourthVessel,ref point,radius);
            KeepClear(ocean.FifthVessel,ref point,radius);
            KeepClear(ocean.SixthVessel,ref point,radius);
            return point;
        }

        internal static bool Intersects(Vector3 point,float radius) =>
            (Outside(point,radius)-point).sqrMagnitude > .000001f;

        // Do not cut a chord through the bell when the orbit target is on the other
        // side. Approach tangentially while retaining a deterministic passing side.
        internal static Vector3 Swim(Vector3 prior, Vector3 goal, float radius, float step, ref Vector3 heading)
        {
            var ocean=OceanRenderer.Active;
            if (!ocean) return goal;
            Steer(ocean.Vessel,prior,ref goal,radius,step,ref heading);
            Steer(ocean.OtherVessel,prior,ref goal,radius,step,ref heading);
            Steer(ocean.ThirdVessel,prior,ref goal,radius,step,ref heading);
            Steer(ocean.FourthVessel,prior,ref goal,radius,step,ref heading);
            Steer(ocean.FifthVessel,prior,ref goal,radius,step,ref heading);
            Steer(ocean.SixthVessel,prior,ref goal,radius,step,ref heading);
            return goal;
        }

        static void Steer(BoatPrefab boat,Vector3 prior,ref Vector3 goal,float radius,float step,ref Vector3 heading)
        {
            if (!boat || !boat.HasBell) return;
            Vector3 offset=prior-Center(boat,boat.Bell.Depth);
            float range=13+radius+boat.swimAnticipation;
            if (step>0 && offset.sqrMagnitude<range*range)
            {
                Vector3 delta=goal-prior;
                float stride=Mathf.Min(step,delta.magnitude);
                if (stride>.0001f)
                {
                    Vector3 dir=delta.normalized;
                    Vector3 probe=prior+dir*(stride+boat.swimAnticipation);
                    Vector3 edge=probe;
                    KeepClear(boat,ref edge,radius);
                    if ((probe-edge).sqrMagnitude>.00001f)
                    {
                        Vector3 normal=(edge-probe).normalized;
                        if (Vector3.Dot(dir,normal)<0)
                        {
                            Vector3 slide=Vector3.ProjectOnPlane(dir,normal);
                            if (slide.sqrMagnitude<.03f) slide=Vector3.Cross(Vector3.up,normal);
                            float turn=Mathf.Clamp01((edge-probe).magnitude/boat.swimAnticipation);
                            dir=Vector3.Slerp(dir,slide.normalized,turn);
                        }
                    }
                    goal=prior+dir*stride;
                    heading=Vector3.RotateTowards(heading,dir,Time.deltaTime*5f,0);
                }
            }
            KeepClear(boat,ref goal,radius);
        }

        internal static void KeepClear(BoatPrefab boat,ref Vector3 point,float radius)
        {
            if (!boat || !boat.HasBell) return;
            var bell=boat.Bell;
            float pad=radius+boat.hullBuffer;
            Vector3 origin=Center(boat,bell.Depth);
            Vector3 delta=point-origin;
            float lag=bell.Direction!=0 && bell.displayedDepth>=Dock ? bell.Depth-bell.displayedDepth : 0;
            float y=Mathf.Abs(delta.y-Mathf.Clamp(delta.y,Mathf.Min(0,lag),Mathf.Max(0,lag)));
            if (y>5.2f+pad || Mathf.Abs(delta.x)>12+pad || Mathf.Abs(delta.z)>12+pad) return;
            float depth=bell.Depth-Mathf.Min(0,lag);
            float pack=1-Mathf.InverseLerp(Dock,Deployed,depth);
            float open=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.05f,1,pack));
            float width=Span(boat,depth);
            float span=width*Mathf.Lerp(.26f,1,open);
            float vertical=Mathf.Lerp(.61f,5.12f,open)+pad;
            if (y>=vertical) return;
            float hull=5.29f*span+pad;
            // Flat belt, tanks and window trim stand proud of the pressure sphere.
            float u=Mathf.Max(0,y-1.4f*open)/(vertical-1.4f*open);
            float rim=hull*Mathf.Sqrt(1-u*u);
            float outer=span*Mathf.Lerp(7.65f,4.43f,Mathf.SmoothStep(0,1,pack/.36f));
            if (delta.x*delta.x+delta.z*delta.z>Mathf.Pow(Mathf.Max(rim,outer+pad+2*span),2)) return;
            Quaternion frame=Heading(boat);
            Vector3 p=Quaternion.Inverse(frame)*delta;
            bool changed=false;
            if (p.x*p.x+p.z*p.z<rim*rim)
            {
                Vector2 axis=new(p.x,p.z);
                axis=axis.sqrMagnitude<.00001f ? Vector2.right : axis.normalized;
                p.x=axis.x*rim; p.z=axis.y*rim;
                changed=true;
            }
            // A box around the lock also covers the side sockets as the fabric unfolds.
            float side=1.89f*span+pad;
            if (y<1.78f*open+pad && p.z>3.24f*span-pad && p.z<outer+pad && Mathf.Abs(p.x)<side)
            {
                if (outer+pad-p.z<side-Mathf.Abs(p.x)) p.z=outer+pad;
                else p.x=Mathf.Sign(p.x)*side;
                changed=true;
            }
            if (changed) point=origin+frame*p;
        }

        // Fixed scenery has no colliders on a dedicated host. Keep the launch
        // corridor clear of decorative growth; solid sites cap actual travel.
        internal static bool InLiftColumn(Vector3 point,float radius,float height)
        {
            var ocean=OceanRenderer.Active;
            if (!ocean) return false;
            return Covered(ocean.Vessel) || Covered(ocean.OtherVessel) || Covered(ocean.ThirdVessel) || Covered(ocean.FourthVessel) || Covered(ocean.FifthVessel) || Covered(ocean.SixthVessel);
            bool Covered(BoatPrefab boat)
            {
                if (!boat || !boat.HasBell || !boat.Bell.Out) return false;
                var p=point-Center(boat,0);
                float gap=radius+10.2f;
                return p.x*p.x+p.z*p.z<gap*gap && p.y+height>=-Mathf.Max(boat.Bell.Depth,boat.Bell.Target)-6;
            }
        }

        internal static Vector3 PortSide(BoatPrefab boat,Vector3 point)
        {
            if (!boat || !boat.HasBell) return point;
            Vector3 port=Heading(boat)*Vector3.left;
            float distance=Vector3.Dot(port,point-boat.transform.position);
            return point+port*Mathf.Max(0,5.4f*Beam(boat)+boat.anchorGap-distance);
        }
    }
}
