using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BelowTheSurface.Ocean
{
    // A single faceted, vertex-painted mesh per assembly. Alpha marks the lens.
    internal sealed class MarineFixture : MonoBehaviour
    {
        internal static readonly Color Brass = new(.87f,.54f,.22f), Edge = new(1,.79f,.43f),
            Slate = new(.13f,.21f,.25f), Enamel = new(.18f,.43f,.45f), Rubber = new(.075f,.09f,.13f),
            Lens = new(.46f,.8f,.91f,0);
        private List<Vector3> points = new();
        private List<Color> colors = new();
        private List<int> faces = new();
        private Material finish;
        private Mesh mesh;
        private static readonly int Glow = Shader.PropertyToID("_Glow");

        internal static MarineFixture At(Transform parent, string label, Vector3 point)
        {
            var go = new GameObject(label);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = point;
            return go.AddComponent<MarineFixture>();
        }

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color tint)
        {
            int i = points.Count;
            points.Add(a); points.Add(b); points.Add(c); points.Add(d);
            for (int n=0; n<4; n++) colors.Add(tint.linear);
            faces.Add(i); faces.Add(i+1); faces.Add(i+2);
            if (c != d) { faces.Add(i); faces.Add(i+2); faces.Add(i+3); }
        }

        internal void Box(Vector3 p, Vector3 size, Color tint)
        {
            Vector3 x = Vector3.right*size.x*.5f, y = Vector3.up*size.y*.5f, z = Vector3.forward*size.z*.5f;
            for (int s=-1; s<=1; s+=2)
            {
                Vector3 a=x*s, b=y*s, c=z*s;
                Quad(p+c-a-y,p+c+a-y,p+c+a+y,p+c-a+y,tint);
                Quad(p+b-c-x,p+b+c-x,p+b+c+x,p+b-c+x,tint);
                Quad(p+a-b-z,p+a+b-z,p+a+b+z,p+a-b+z,tint);
            }
        }

        // Clipped corners and a chamfered rim for painted instrument housings.
        // The viewing face is at p, with the backing extending along local +Z.
        internal void Bezel(Vector3 p, Vector2 size, float depth, float clip, float bevel, Color tint)
        {
            float x = size.x*.5f, y = size.y*.5f;
            Vector3 Corner(int i, float inset, float z)
            {
                float w=x-inset, h=y-inset, c=clip-.586f*inset;
                Vector2 q = (i & 7) switch {
                    0 => new(-w+c,h), 1 => new(w-c,h), 2 => new(w,h-c), 3 => new(w,-h+c),
                    4 => new(w-c,-h), 5 => new(-w+c,-h), 6 => new(-w,-h+c), _ => new(-w,h-c)
                };
                return p + new Vector3(q.x,q.y,z);
            }
            Vector3 back = p+Vector3.forward*depth;
            for (int i=0;i<8;i++)
            {
                var a=Corner(i,bevel,0); var b=Corner(i+1,bevel,0);
                var c=Corner(i,0,bevel); var d=Corner(i+1,0,bevel);
                var e=Corner(i,0,depth); var f=Corner(i+1,0,depth);
                Quad(p,a,b,b,tint);
                Quad(a,c,d,b,Color.Lerp(tint,Color.white,i==0?.26f:.075f));
                Quad(c,e,f,d,Color.Lerp(tint,Rubber,.24f));
                Quad(back,f,e,e,tint);
            }
        }

        internal void Inlay(Vector3 a, Vector3 b, float width, Color tint)
        {
            var n = Vector3.Cross(Vector3.forward,b-a).normalized*(width*.5f);
            Quad(a+n,b+n,b-n,a-n,tint);
        }

        internal void Disc(Vector3 center, float radius, float thickness, Color tint, int sides = 12)
        {
            Vector3 back = center - Vector3.forward*thickness*.5f;
            Vector3 front = center + Vector3.forward*thickness*.5f;
            Vector3 a = Vector3.right*radius;
            for (int i=1; i<=sides; i++)
            {
                float angle = i*2*Mathf.PI/sides;
                Vector3 b = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0)*radius;
                Quad(back+a, back+b, front+b, front+a, tint);
                Quad(front, front+a, front+b, front+b, tint);
                Quad(back, back+b, back+a, back+a, tint);
                a=b;
            }
        }

        internal void Lamp(Vector3 p, float r, Color glass)
        {
            Disc(p, r, r*1.18f, Slate);
            Disc(p-Vector3.forward*r*.39f,r*1.04f,r*.18f,Brass);
            Disc(p+Vector3.forward*r*.53f,r*1.14f,r*.35f,Brass);
            Disc(p+Vector3.forward*r*.72f,r*.97f,r*.08f,Edge);
            Disc(p+Vector3.forward*r*.77f,r*.88f,r*.08f,Rubber);
            Disc(p+Vector3.forward*r*.81f,r*.76f,r*.08f,glass);
            for (int i=0; i<4; i++)
                Disc(p + new Vector3(Mathf.Cos(i*1.571f)*.98f,Mathf.Sin(i*1.571f)*.98f,.77f)*r, r*.075f,r*.09f,Slate,6);
        }

        internal void Finish()
        {
            mesh = new Mesh { name = name };
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetTriangles(faces,0);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.sharedMaterial = finish = new Material(Resources.Load<Shader>("MarineFixture"));
            points = null; colors = null; faces = null;
        }

        internal void Illuminate(Color color, float strength) => finish.SetVector(Glow, color.linear * strength);

        private void OnDestroy()
        {
            if (mesh) Destroy(mesh);
            if (finish) Destroy(finish);
        }
    }
}
