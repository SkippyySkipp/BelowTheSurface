using UnityEngine;

namespace BelowTheSurface.Ocean
{
    // A thick plate, separate from the surface slush. XZ is its centre, Y its radius.
    // Share the same distance function with StylizedOcean. Negative distance is ice.
    internal static class WinterLead
    {
        internal const float Radius=14;
        internal static bool Valid(Vector3 region)=>float.IsFinite(region.sqrMagnitude) &&
            (region.Equals(Vector3.zero) || region.y==Radius);
        internal static float Edge(Vector3 region,Vector3 p)
        {
            if(region.y<=0)return float.PositiveInfinity;
            float x=p.x-region.x,z=p.z-region.z;
            float r=Mathf.Sqrt(x*x+z*z);
            // Low harmonics break the large outline, fine fissures nibble the edge.
            float sideX=(x<0?x+8:x-8)*.89f,sideZ=(x<0?z-3:z-1.36f)*1.1f;
            float side=Mathf.Sqrt(sideX*sideX+sideZ*sideZ);
            float tooth=Mathf.Sin(3.8f*x+2.7f*z)*Mathf.Cos(4.3f*z-x)+.42f*Mathf.Sin(7*x-9.2f*z);
            float bend=.76f*Mathf.Sin(.76f*z)+.39f*Mathf.Cos(1.48f*z);
            float slit=Mathf.Min(1.65f+.24f*Mathf.Sin(1.81f*z)-Mathf.Abs(x+bend),-z);
            float rim=r-region.y+.74f*Mathf.Sin(.62f*x+.31f*z)+.58f*Mathf.Sin(1.16f*z-.47f*x)+.25f*tooth;
            float holes=Mathf.Max(3.17f-r+.36f*Mathf.Sin(1.4f*x-.91f*z),2.28f-side+.32f*Mathf.Cos(2.4f*z+.64f*x));
            return Mathf.Max(rim,Mathf.Max(holes,slit)+tooth*.18f);
        }
        internal static bool Overhead(Vector3 p)=>OceanRenderer.Active && Edge(OceanRenderer.Active.packIce,p)<0;
        internal static Vector3 Opening(Vector3 region,Vector3 position)
        {
            Vector3 center=new(region.x,position.y,region.z);
            var hole=center+new Vector3(position.x<center.x?-8:8,0,position.x<center.x?3:1.36f);
            var delta=position-center;
            var outside=center+delta.normalized*(region.y+2.14f);
            float z=Mathf.Min(0,delta.z);
            Vector3 slot=center+new Vector3(-.76f*Mathf.Sin(.76f*z)-.39f*Mathf.Cos(1.48f*z),0,z);
            Vector3 best=(hole-position).sqrMagnitude<(slot-position).sqrMagnitude?hole:slot;
            return (best-position).sqrMagnitude<(outside-position).sqrMagnitude?best:outside;
        }
        internal static string Guide(Transform eye)
        {
            var sea=OceanRenderer.Active;
            if(!sea || sea.packIce.y<=0 || !eye)return null;
            var p=eye.position;
            var ice=sea.packIce;
            var center=new Vector3(ice.x,p.y,ice.z);
            if((center-p).sqrMagnitude>324)return null;
            float edge=Edge(ice,p);
            if(edge>=0)return (center-p).sqrMagnitude>196?"Pack ice ahead   ·   Look for bright water":
                "Open lead   ·   Clear water overhead";
            var escape=Opening(ice,p);
            return $"Ice above   ·   {Passages.Turn(p-escape,eye.forward)}   ·   {(escape-p).magnitude:0.0} m to air lane";
        }
        internal static Vector3 Limit(Vector3 ice,Vector3 eye,Vector3 motion,float water)
        {
            if(ice.y<=0 || eye.y+Mathf.Max(0,motion.y)<water-.26f)return motion;
            // A half-metre swim step can start and end in open water
            // while crossing a tooth of ice along the lead.
            bool solid=Edge(ice,eye+motion)<0;
            if(!solid && eye.y>water-.26f && motion.x*motion.x+motion.z*motion.z>.01f &&
                Mathf.Abs(ice.x-eye.x)<18 && Mathf.Abs(ice.z-eye.z)<18)
                for(int k=1;k<5 && !solid;k++)solid=Edge(ice,eye+motion*(k*.2f))<0;
            if(!solid)return motion;
            if(eye.y>water-.26f && Edge(ice,eye)>=0)
            {
                // Surface swimmers can dive beneath a lip, never clip into it sideways.
                motion.x=motion.z=0;
            }
            else if(motion.y>0)motion.y=Mathf.Min(motion.y,Mathf.Max(0,water-.26f-eye.y));
            return motion;
        }
    }

    public sealed partial class OceanRenderer
    {
        internal Vector3 packIce;
        internal Vector4 LeadUniform=>new(packIce.x,packIce.z,packIce.y,0);
    }
}
