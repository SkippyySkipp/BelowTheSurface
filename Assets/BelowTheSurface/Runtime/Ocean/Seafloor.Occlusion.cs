using System.Collections.Generic;
using UnityEngine;

namespace BelowTheSurface.Ocean
{
    public sealed partial class Seafloor
    {
        readonly BedOcclusion relief=new();
        internal int OcclusionTested=>relief.Tested;
        internal int OccludedColonies=>relief.Hidden;
        internal int OccludedTriangles=>relief.Triangles;

        // Each bucket spans a narrow fan of rays in the XZ plane. A valid
        // occluder has two cross-sections on ONE continuous, submitted tile.
        // At the front every ray must be above the bed. At the back every ray
        // must be below it. This also works with an eye underneath a ledge.
        internal sealed class BedOcclusion
        {
            const int Centre=10,Bins=2*Centre+1;
            const float HalfFan=.123f;
            struct Band
            {
                internal float low,high,front,back,score;
            }
            readonly Band[] bands=new Band[4*Bins];
            Vector3 eye,planeNormal;
            float near,margin;
            bool ready,enabled;
            internal int Tested {get;private set;}
            internal int Hidden {get;private set;}
            internal int Triangles {get;private set;}

            internal void Begin(Vector3 camera,Plane clip,bool perspective)
            {
                Tested=Hidden=Triangles=0;
                ready=false;
                eye=camera;
                margin=.035f+.000002f*(Mathf.Abs(eye.x)+Mathf.Abs(eye.y)+Mathf.Abs(eye.z));
                planeNormal=clip.normal;
                near=-clip.GetDistanceToPoint(eye)+margin;
                enabled=perspective && near>margin && margin<.5f;
                if(enabled)System.Array.Clear(bands,0,bands.Length);
            }

            internal void Submit(int tileX,int tileZ,float[] heights)
            {
                if(!enabled)return;
                float x=tileX*Width-eye.x,z=tileZ*Width-eye.z;
                // A tile covering the camera can face more than one axis.
                if(x+Width>3)Sweep(0, x,z,1,Row,heights);
                if(x< -3)Sweep(1,-x-Width,z,1,Row,heights);
                if(z+Width>3)Sweep(2, z,x,Row,1,heights);
                if(z< -3)Sweep(3,-z-Width,x,Row,1,heights);
            }

            void Sweep(int face,float start,float side,int along,int across,float[] heights)
            {
                // Beyond 32 m a crest can only hide the most distant LODs.
                float end=Mathf.Min(32,start+Width);
                if(start>30 || side>end*(1+HalfFan) || side+Width< -end*(1+HalfFan))return;
                for(int bin=-Centre;bin<=Centre;bin++)
                {
                    float bearing=bin*(1f/Centre);
                    float low=float.PositiveInfinity,front=0;
                    ref Band best=ref bands[face*Bins+Centre+bin];
                    for(int row=0;row<=Cells;row++)
                    {
                        float d=start+row*Step;
                        if(d<.5f)continue;
                        if(d>end)break;
                        float left=(bearing-HalfFan)*d-side-margin;
                        float right=(bearing+HalfFan)*d-side+margin;
                        if(left<0 || right>Width)continue;
                        // The bed is linear along a grid edge. Include both
                        // endpoints of every segment touched by the fan.
                        int offset=((face&1)==0?row:Cells-row)*along;
                        int from=offset+(int)(left/Step)*across;
                        int to=offset+Mathf.CeilToInt(right/Step)*across;
                        float min=heights[from],max=min;
                        for(int i=from+across;i<=to;i+=across)
                        {
                            min=Mathf.Min(min,heights[i]);
                            max=Mathf.Max(max,heights[i]);
                        }
                        float high=(min-eye.y-margin)/d;
                        float score=(high-low)/(1+d*.08f);
                        if(score>best.score)
                        {
                            best=new Band{low=low,high=high,front=front,back=d,score=score};
                            ready=true;
                        }
                        float lower=(max-eye.y+margin)/d;
                        if(lower<low){low=lower;front=d;}
                    }
                }
            }

            internal bool Behind(Vector3 centre,float radius)
            {
                if(!ready)return false;
                Vector3 v=centre-eye;
                bool x=Mathf.Abs(v.x)>Mathf.Abs(v.z);
                float major=x?v.x:v.z,side=x?v.z:v.x;
                float distance=Mathf.Abs(major);
                radius+=margin;
                if(distance<4 || radius>=distance*HalfFan)return false;
                int bin=Mathf.RoundToInt(Centre*side/distance);
                int face=(x?0:2)+(major<0?1:0);
                ref Band band=ref bands[face*Bins+Centre+bin];
                float first=distance-radius,last=distance+radius;
                if(band.back<=0 || first<=band.back)return false;
                // Bound the projection of the entire sphere by its enclosing
                // box. Nothing touching either edge of the fan is rejected.
                float slope=bin*(1f/Centre);
                if((side-radius)/(side<radius?first:last)<=slope-HalfFan ||
                   (side+radius)/(side> -radius?first:last)>=slope+HalfFan ||
                   (v.y-radius)/(v.y<radius?first:last)<=band.low ||
                   (v.y+radius)/(v.y> -radius?first:last)>=band.high)return false;
                // The crossing must survive the current lens's near clip,
                // including off-axis, very wide and close photographic views.
                return (Vector3.Dot(v,planeNormal)-radius)*band.front>near*last;
            }

            internal void Cull(List<Matrix4x4> group,Mesh mesh)
            {
                if(!ready || group.Count==0)return;
                Bounds local=mesh.bounds;
                local.Encapsulate(Vector3.zero); // Low detail contracts toward the pivot.
                Vector3 centre=local.center;
                float radius=local.extents.magnitude;
                int count=group.Count,kept=0;
                Tested+=count;
                for(int i=0;i<count;i++)
                {
                    var pose=group[i];
                    // Place() only emits uniformly scaled TRS matrices.
                    if(Behind(pose.MultiplyPoint3x4(centre),radius*pose.MultiplyVector(Vector3.up).magnitude))continue;
                    if(kept!=i)group[kept]=pose;
                    kept++;
                }
                if(kept==count)return;
                group.RemoveRange(kept,count-kept);
                Hidden+=count-kept;
                Triangles+=(int)(mesh.GetIndexCount(0)/3)*(count-kept);
            }
        }
    }
}
