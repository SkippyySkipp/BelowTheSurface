using UnityEngine;
namespace BelowTheSurface.Ocean
{
    public sealed partial class Seafloor
    {
        // Leave clearance above the bed for flippers and tendrils.
        internal static bool FitCourse(ref Migration course, ColossusCatalog.Species s, float depth, bool manual=false)
        {
            var ocean=OceanRenderer.Active;
            if (!ocean || !ocean.HasFloor) return false;
            float sea=ocean.Settings.waterLevel;
            float low=float.NegativeInfinity, high=sea-1;
            float pad=s.clearanceAbove+s.clearanceBelow+2*s.bob;
            for (int k=0;k<=16;k++)
            {
                float t=k/16f;
                var p=course.Point(s,t);
                var rot=course.Facing(s,t);
                if(k==0) p-=rot*Vector3.forward*s.body.z*.52f;
                if(k==16) p+=rot*Vector3.forward*s.body.z*.52f;
                for (int side=-1;side<=1;side++)
                {
                    var q=p+rot*Vector3.right*(s.halfSpan*side);
                    low=Mathf.Max(low,DeepWater.Surface(q)+.35f);
                    if (high-low<pad) return false;
                }
            }
            course.center.y=Mathf.Clamp(sea-depth,low+s.clearanceBelow+s.bob,high-s.clearanceAbove-s.bob);
            return Mathf.Abs(course.center.y-sea+depth)<s.sightRange*.75f && (manual || s.Eligible(sea-course.center.y));
        }
    }
}
