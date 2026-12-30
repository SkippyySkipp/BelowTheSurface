using BelowTheSurface.Boats;
using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Player
{
    // Use the pose actually displayed on this client, including interpolated
    // guest boats. A mooring cannot issue movement commands to a network hull.
    internal struct BuoyHull
    {
        BoatPrefab vessel;
        internal Vector3 centre,velocity;
        internal float beam,bow,aft,yaw,turn;

        internal void Follow(BoatPrefab boat,float dt)
        {
            if(!boat || !boat.gameObject.activeInHierarchy){this=default;return;}
            var at=boat.transform.position;
            at.y=0;
            var forward=boat.transform.forward;
            float facing=Atan2(forward.x,forward.z)*Rad2Deg;
            var travel=at-centre;
            float angle=DeltaAngle(yaw,facing);
            // Initial placement, docking teleports and replica corrections
            // separate the float from the hull without faking an impact.
            bool moving=vessel==boat && dt>0 && travel.magnitude<.12f+dt*24 && Abs(angle)<2+dt*155;
            velocity=moving?travel/dt:default;
            turn=moving?angle/dt:0;
            centre=at;
            yaw=facing;
            vessel=boat;
            boat.SailingSize(out beam,out bow,out aft);
        }

        internal bool Nearby(Vector3 anchor)
        {
            if(beam<=0)return false;
            float reach=Max(bow,aft)+beam+10;
            return (anchor-centre).sqrMagnitude<reach*reach;
        }
    }

    // Horizontal tether, float heave and righting torque have different
    // periods. They act relative to the moving water, never the ocean datum.
    internal struct BuoyMotion
    {
        internal Vector3 offset,lean,splashSide;
        internal int lastFrame;
        internal bool struck;
        Vector3 speed,roll;
        internal float heave,impact,age;
        float lift;
        internal bool Active=>impact>0 && age<1.2f || offset.sqrMagnitude+speed.sqrMagnitude+
            lean.sqrMagnitude+roll.sqrMagnitude+heave*heave+lift*lift>.000001f;

        internal void Step(Vector3 anchor,float size,System.ReadOnlySpan<BuoyHull> fleet,float dt)
        {
            // Sweep the waterline, including a turning stern, at low frame rates.
            struck=false;
            int steps=Max(1,CeilToInt(dt*90));
            float h=dt/steps;
            for(int i=steps-1;i>=0;i--)
            {
                speed-=(offset*10+speed*2.8f)*h;
                offset+=speed*h;
                lift-=(heave*72+lift*4.1f)*h;
                heave+=lift*h;
                roll-=(lean*32+roll*2.9f)*h;
                lean+=roll*h;
                age+=h;
                for(int n=0;n<fleet.Length;n++)
                {
                    ref readonly var hull=ref fleet[n];
                    if(!hull.Nearby(anchor))continue;
                    Resolve(anchor,size,hull,i*h);
                }
            }
        }

        void Resolve(Vector3 anchor,float size,in BuoyHull hull,float remaining)
        {
            var heading=Quaternion.Euler(0,hull.yaw-hull.turn*remaining,0);
            var arm=anchor+offset-(hull.centre-hull.velocity*remaining);
            var local=Quaternion.Inverse(heading)*arm;
            // A rounded stem and squarer transom let a grazing float slip
            // along the rail. The widest part of the rubber fender is 1.137 m.
            float corner=hull.beam*(local.z>0?1:.43f);
            float half=hull.beam-corner;
            var delta=local-new Vector3(Clamp(local.x,-half,half),0,
                Clamp(local.z,corner-hull.aft,hull.bow-corner));
            float radius=corner+1.137f*size;
            if(delta.sqrMagnitude>=radius*radius)return;
            // A restored boat can start directly over the tether.
            bool inside=delta.sqrMagnitude<.000001f;
            var away=inside ? Vector3.right*Sign(local.x) : delta.normalized;
            var normal=heading*away;
            offset+=normal*(inside ? radius+half-Abs(local.x) : radius-delta.magnitude);
            var surface=hull.velocity+Vector3.Cross(Vector3.up,arm)*(hull.turn*Deg2Rad);
            float closing=Vector3.Dot(surface-speed,normal);
            if(closing<=0)return;
            speed+=normal*(closing*1.36f);
            // A dead-centre strike must also roll off the bow, rather than
            // being pushed ahead of the ship for the rest of the voyage.
            var tangent=heading*new Vector3(Abs(away.z)*Sign(local.x),0,-Abs(away.x)*Sign(away.z));
            speed+=tangent*(closing*.66f*Abs(away.z));
            if(closing<.32f || impact>0 && age<.64f || Vector3.Dot(surface,normal)<.1f)return;
            struck=true;
            splashSide=(normal*.62f+tangent*.85f)*size;
            age=0;
            impact=Clamp01(closing/8);
            lift=-3.9f*Sqrt(impact);
            roll=normal*(4.1f*Sqrt(impact));
        }
    }
}
