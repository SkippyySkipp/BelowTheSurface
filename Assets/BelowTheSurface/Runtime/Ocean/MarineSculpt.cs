using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Ocean
{
    // Swept, fluted, closed cross sections. A continuous frame keeps striations
    // registered down the full length of a feather, shell lip or bending stalk.
    internal sealed class MarineSculpt
    {
        readonly List<Vector3> p=new(16384);
        readonly List<Vector4> uv=new(16384);
        readonly List<Color32> col=new(16384);
        readonly List<int> triangles=new(85000);
        internal float joint,kind;
        readonly int stride;
        internal MarineSculpt(int stride=1){this.stride=stride;}
        internal static Vector3 Dir(float a)=>new(Cos(a),0,Sin(a));
        internal static Color Paint(int rgb,float glow=0)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,(byte)(255*Clamp01(glow)));
        int prev;
        Vector3 right;
        internal void Ring(bool first,int sides,float t,Vector3 center,Vector3 tangent,Vector3 reference,
            float width,float breadth,Color color,int flutes=0,float relief=0,float twist=0)
        {
            tangent.Normalize();
            if(first)right=reference;
            right=Vector3.ProjectOnPlane(right,tangent);
            if(right.sqrMagnitude<.0001f)right=Vector3.Cross(tangent,Abs(tangent.y)>.85f?Vector3.right:Vector3.up);
            right.Normalize();
            var other=Vector3.Cross(tangent,right);
            int start=p.Count;
            for(int i=0;i<sides;i++)
            {
                float a=i*(PI*2/sides);
                float ridge=relief==0?0:relief*Cos(flutes*a+twist);
                p.Add(center+(1+ridge)*(right*(width*Cos(a))+other*(breadth*Sin(a))));
                col.Add(new Color(color.r*(1+ridge*.53f),color.g*(1+ridge*.44f),color.b*(1+ridge*.32f),color.a));
                uv.Add(new Vector4(t,Cos(a),joint,kind));
                if(first)continue;
                int j=(i+1)%sides;
                triangles.Add(prev+i);triangles.Add(prev+j);triangles.Add(start+i);
                triangles.Add(start+i);triangles.Add(prev+j);triangles.Add(start+j);
            }
            prev=start;
        }
        internal void Oval(Vector3 origin,Vector3 radii,Color c,int steps=12,int sides=20,Quaternion rot=default)
        {
            if(rot.Equals(default(Quaternion)))rot=Quaternion.identity;
            if(stride>1){steps=Max(4,steps/stride);sides=Max(6,sides/stride);}
            for(int i=0;i<=steps;i++)
            {
                float t=(float)i/steps,a=PI*(t-.5f),r=Max(.0001f,Cos(a));
                Ring(i==0,sides,t,origin+rot*Vector3.up*(Sin(a)*radii.y),rot*Vector3.up,
                    rot*Vector3.right,r*radii.x,r*radii.z,c);
            }
        }
        internal void Sweep(Vector3 a,Vector3 b,Vector3 c,float r,float end,Color baseColor,Color tip,int steps=12,
            int sides=10,float flat=1,float swell=.18f,Vector3 across=default,int grooves=0)
        {
            if(across==default)across=Vector3.right;
            if(stride>1){steps=Max(4,steps/stride);sides=Max(5,sides/stride);}
            for(int i=0;i<=steps;i++)
            {
                float t=(float)i/steps;
                var ab=Vector3.Lerp(a,b,t);var bc=Vector3.Lerp(b,c,t);
                float w=Lerp(r,end,t)+r*swell*Sin(PI*t);
                var tangent=bc-ab;
                if(tangent.sqrMagnitude<1e-10f)tangent=c-a;
                Ring(i==0,sides,t,Vector3.Lerp(ab,bc,t),tangent,across,w,w*flat,
                    Color.Lerp(baseColor,tip,t*t),grooves,grooves==0?0:.12f,t*4);
            }
        }
        internal Mesh Finish(string label,float margin=0)
        {
            var mesh=new Mesh{name=label};
            if(p.Count>65534)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(p);mesh.SetColors(col);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            var bounds=mesh.bounds;bounds.Expand(margin);mesh.bounds=bounds;
            p.Clear();col.Clear();uv.Clear();triangles.Clear();joint=kind=0;
            return mesh;
        }
    }
}
