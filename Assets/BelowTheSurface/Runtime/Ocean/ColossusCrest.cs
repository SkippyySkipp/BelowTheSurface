using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;
using Motion=BelowTheSurface.Ocean.ColossusCatalog.Motion;

namespace BelowTheSurface.Ocean
{
    // A single attached mesh per lineage. The broad forms ride their actual animated joint.
    internal static class ColossusCrest
    {
        internal static Mesh Attach(ColossusCatalog.Species animal,Transform root,Transform joint,Material skin)
        {
            var points=new List<Vector3>();
            var uv=new List<Vector2>();
            var indices=new List<int>();
            int shape=animal.pattern;
            var random=new System.Random(int.Parse(animal.id.Substring(5))+43);
            float Range(float min,float max)=>Mathf.Lerp(min,max,(float)random.NextDouble());
            void Frond(Vector3 p,Vector3 control,Vector3 end,Vector3 across,float width,float thickness,float light)
            {
                // Rounded cross section, broad pressure rib and luminous scalloped outer margin.
                const int rings=11,sides=10;
                for(int row=0;row<=rings;row++)
                {
                    float t=row/(float)rings;
                    Vector3 a=Vector3.Lerp(p,control,t),b=Vector3.Lerp(control,end,t);
                    var normal=Cross(b-a,across).normalized;
                    var wide=Cross(normal,b-a).normalized;
                    var center=Vector3.Lerp(a,b,t);
                    float r=Pow(Mathf.Max(.0001f,Sin(PI*(.08f+.92f*t))),.53f)*
                        (.91f+.09f*Sin((3+shape%5)*PI*t));
                    for(int j=0;j<sides;j++)
                    {
                        float angle=j*PI*2/sides;
                        int k=points.Count;
                        points.Add(center+(wide*(width*Cos(angle))+normal*(thickness*Sin(angle)))*r);
                        uv.Add(new Vector2(-1-Abs(Cos(angle)),t*light));
                        if(row==0)continue;
                        int q=j==0?k+sides-1:k-1;
                        indices.Add(q-sides);indices.Add(q);indices.Add(k);
                        indices.Add(q-sides);indices.Add(k);indices.Add(k-sides);
                    }
                }
            }
            if(animal.motion==Motion.Row)
            {
                int colonies=6+shape;
                for(int i=0;i<colonies;i++)
                {
                    float a=i*PI*2/colonies;
                    Vector3 radial=new(Cos(a),0,Sin(a));
                    var tangent=Cross(up,radial);
                    float t=Range(.48f,.82f);
                    var foot=new Vector3(3.46f*Cos(a)*t,1.71f*Pow(1-t*t,.71f)-.19f,4.5f*Sin(a)*t-.14f);
                    float rise=Range(1.25f,2.37f);
                    for(int j=-2;j<=2;j++)
                    {
                        var tip=foot+radial*(.52f+.13f*shape)+up*(rise-.19f*Abs(j))+tangent*(j*.34f);
                        Frond(foot,foot+up*rise*.77f+tangent*(j*.18f),tip,tangent,.186f,.093f,Range(.53f,1));
                    }
                }
            }
            else if(animal.motion==Motion.Pulse)
            {
                int count=6+shape;
                for(int i=0;i<count;i++)
                {
                    float a=i*PI*2/count;
                    Vector3 radial=new(Cos(a),0,Sin(a));
                    var tangent=Cross(up,radial);
                    var origin=radial*2.22f+up*4.39f;
                    Frond(origin,radial*3.91f+up*Range(5.8f,7.1f)+tangent,radial*5.13f+up*(3.18f+Sin(i)),
                        tangent,.61f,.125f,.98f);
                    for(int j=-1;j<=1;j+=2)
                        Frond(radial*4.16f+up*1.78f,radial*5.32f+tangent*(j*.9f)+down*1.5f,
                            radial*4.57f+tangent*(j*1.35f)+down*Range(2,4.4f),tangent,.193f,.078f,.73f);
                }
            }
            else
            {
                for(int s=-1;s<=1;s+=2)
                for(int i=0;i<5+shape/2;i++)
                {
                    float f=i/(4f+shape/2);
                    Vector3 foot=new(s*(1.68f+f*.77f),1.18f-2.16f*f,6.22f-f*2.87f);
                    var tip=foot+new Vector3(s*Range(2.6f,4.43f),Range(1.74f,3.31f)-4.56f*f,-3.91f-f*2);
                    Frond(foot,foot+new Vector3(3.45f*s,1.38f-3*f,0),tip,up,.67f-f*.26f,.178f,.91f);
                    Frond(foot,foot+right*(3.87f*s),tip+back*.95f,up,.135f,.091f,1);
                }
            }
            var mesh=new Mesh{name=animal.title+" crest"};
            mesh.SetVertices(points);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            var go=new GameObject("Crown fronds");
            go.transform.SetParent(root,false);
            if(joint)go.transform.SetParent(joint,true);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var render=go.AddComponent<MeshRenderer>();
            render.sharedMaterial=skin;
            render.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            return mesh;
        }
    }
}
