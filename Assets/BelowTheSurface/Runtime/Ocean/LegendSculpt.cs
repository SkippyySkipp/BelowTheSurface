using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Ocean
{
    // Metres. +Z faces the diver. Each animal is a single indexed surface batch.
    // UV0 carries flexible motion, UV1 the jaw pivot and signed hinge travel,
    // UV2 head identity, material family and secondary opening/closing motion.
    internal sealed partial class LegendSculpt
    {
        readonly List<Vector3> vertices=new(), normals=new();
        readonly List<Vector2> motion=new();
        readonly List<Color32> pigment=new();
        readonly List<int> triangles=new();
        readonly List<Vector4> joints=new(), detail=new();
        static readonly int[] sides={-1,1};
        Vector4 joint, surface;
        const int Hide=1, Scale=2, Enamel=3, Iris=4, Sail=5, Mucosa=6, Horn=7, Reef=8, Fang=9, Plume=10;
        void Bind(Vector3 pivot,float degrees) => joint=At(pivot,degrees*Deg2Rad);
        void Tag(int material,float accent=0) { surface.y=material;surface.z=accent; }
        void Stamp() { joints.Add(joint); detail.Add(surface); }
        const int Ink=0x0a101e, Pearl=0xffe3ad, Throat=0x270d20, Gum=0x953648,
            Brass=0xd58c3e, Fire=0xff682d, Cyan=0x43f6ef;
        static Vector4 P(float x,float y,float z,float r)=>new(x,y,z,r);
        static Vector4 At(Vector3 p,float r)=>new(p.x,p.y,p.z,r);
        static Vector3 V(float x,float y,float z)=>new(x,y,z);
        static Color Paint(int rgb,float glow)
        {
            Color c=new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
            c=c.linear;
            c.a=glow;
            return c;
        }

        void Ring(Vector3 p,Vector3 a,Vector3 b,Color c,int sides,Vector2 weight,bool join,Vector3 bevel=default)
        {
            int start=vertices.Count;
            for(int k=0;k<sides;k++)
            {
                float t=k*PI*2/sides;
                var v=a*Cos(t)+b*Sin(t);
                vertices.Add(p+v);
                Stamp();
                normals.Add((a.normalized*(Cos(t)*b.magnitude)+b.normalized*(Sin(t)*a.magnitude)+bevel).normalized);
                pigment.Add(c);
                motion.Add(weight);
                if(!join)continue;
                int j=start+k,l=start+(k+1)%sides;
                triangles.Add(j-sides); triangles.Add(l-sides); triangles.Add(l);
                triangles.Add(l); triangles.Add(j); triangles.Add(j-sides);
            }
        }

        void Lens(int paint,Vector3 p,Vector3 size,float glow=0,int sides=12)
        {
            int steps=Max(5,sides/2);
            var c=Paint(paint,glow);
            for(int i=0;i<=steps;i++)
            {
                float a=PI*(i/(float)steps-.5f),r=Max(.0001f,Cos(a));
                Ring(p+Vector3.forward*(Sin(a)*size.z),Vector3.right*(size.x*r),Vector3.up*(size.y*r),
                    c,sides,Vector2.zero,i>0,Vector3.forward*(size.x*size.y/size.z*Sin(a)));
            }
        }

        static Vector4 Profile(Vector4[] stops,float t)
        {
            int end=stops.Length-1;
            t=Clamp(t,0,end);
            int i=Min(end-1,FloorToInt(t));
            float u=t-i;
            Vector4 a=stops[Max(0,i-1)],b=stops[i],c=stops[i+1],d=stops[Min(end,i+2)];
            return b+.5f*u*(c-a+u*(2*a-5*b+4*c-d+u*(-a+3*b-3*c+d)));
        }

        // Parallel transport keeps ribbon fins and winding tentacles twist-free.
        void Sweep(int paint,float aspect,int sides,float drift,float glow,params Vector4[] path)
        {
            var c=Paint(paint,glow);
            int steps=(path.Length-1)*(path.Length>14?1:sides<=10?2:sides>18?7:4);
            Vector3 a=Vector3.right,last=Vector3.zero;
            int start=vertices.Count;
            for(int i=0;i<=steps;i++)
            {
                float u=(float)i/steps,t=u*(path.Length-1);
                Vector4 q=Profile(path,t),before=Profile(path,t-.015f),after=Profile(path,t+.015f);
                Vector3 tangent=after-before;
                float slope=Clamp((before.w-after.w)/Max(.00001f,tangent.magnitude),-3,3);
                tangent.Normalize();
                if(i==0 && (Abs(tangent.x)>.85f || (Abs(tangent.y)>.65f && aspect<.3f)))
                    a=Vector3.forward;
                if(i>0)a=Quaternion.FromToRotation(last,tangent)*a;
                a=Vector3.ProjectOnPlane(a,tangent).normalized;
                Vector3 b=Vector3.Cross(tangent,a);
                last=tangent;
                float r=Max(.0005f,q.w);
                Ring(q,a*r,b*(r*aspect),c,sides,new Vector2(drift*u*u,u),i>0,tangent*(r*slope));
            }
            int end=vertices.Count-sides;
            for(int j=1;j<sides-1;j++)
            {
                triangles.Add(start); triangles.Add(start+j+1); triangles.Add(start+j);
                triangles.Add(end); triangles.Add(end+j); triangles.Add(end+j+1);
            }
        }

        void Spine(int paint,params Vector4[] path)=>Sweep(paint,1,10,0,0,path);
        void Strand(int paint,float sway,params Vector4[] path)=>Sweep(paint,1,18,sway,0,path);

        // Bicontinuous strips for skin, fin webs and the roof and floor of a mouth.
        // The outside and mouth lining meet on the same parametric lip curve.
        void Patch(int rows,int cols,int paint,int edge,System.Func<float,float,Vector3> point,
            float glow=0,bool closed=false,System.Func<float,float,float> blend=null)
        {
            int first=vertices.Count,stride=cols+1;
            Color c=Paint(paint,glow),d=Paint(edge,glow);
            for(int i=0;i<=rows;i++)for(int j=0;j<=cols;j++)
            {
                float u=i/(float)rows,v=j/(float)cols;
                int n=vertices.Count;
                vertices.Add(point(u,v));
                Stamp();
                motion.Add(new Vector2(0,u));
                pigment.Add(Color.Lerp(c,d,blend==null?u:blend(u,v)));
                if(i==0 || j==0)continue;
                triangles.Add(n-stride-1);triangles.Add(n-1);triangles.Add(n);
                triangles.Add(n);triangles.Add(n-stride);triangles.Add(n-stride-1);
            }
            for(int i=0;i<=rows;i++)for(int j=0;j<=cols;j++)
            {
                int n=first+i*stride+j;
                Vector3 du=vertices[n+(i==rows?0:stride)]-vertices[n-(i==0?0:stride)];
                Vector3 dv=vertices[n+(j<cols?1:closed?1-cols:0)]-vertices[n-(j>0?1:closed?1-cols:0)];
                var normal=Vector3.Cross(du,dv).normalized;
                normals.Add(normal.sqrMagnitude<.5f?Vector3.up:normal);
            }
        }

        // A curved foil, with a thick leading edge and a fine scalloped trailing edge.
        void Fin(int skin,int rim,Vector3 root,Vector3 knee,Vector3 tip,Vector3 chord,float fold,int rays=8)
        {
            Tag(Sail);
            Vector3 Reach(float u)=>root*(1-u)*(1-u)+2*u*(1-u)*knee+tip*u*u;
            Vector3 Form(float u,float v)
            {
                float span=Pow(1-u,.66f);
                var axis=Vector3.Cross(tip-root,chord).normalized;
                return Reach(u)+chord*(span*(v-.17f)*(1-.012f*Cos(u*rays*2*PI)*v))
                    +axis*(fold*span*Sin(PI*v)*(.81f+.19f*Cos(u*rays*PI*2)));
            }
            Patch(36,12,skin,rim,Form,0,false,(u,v)=>.17f+.55f*u*u+.28f*Pow(v,5));
            Tag(Horn);
            var rail=new Vector4[10];
            for(int j=0;j<rail.Length;j++)rail[j]=At(Form(j/9f,0),(.012f+.052f*(1-j/9f))*chord.magnitude);
            Sweep(skin,1,12,0,0,rail);
            for(int j=1;j<rays;j++)
            {
                float u=j/(float)rays;
                Sweep(rim,1,6,0,.06f,At(Form(u,0),.022f*chord.magnitude),At(Form(u,.45f),.012f*chord.magnitude),At(Form(u,.99f),.001f));
            }
            Tag(Hide);
        }

        void Eye(Vector3 p,float r,int iris,int side,float slit=.52f)
        {
            Tag(Hide);
            var f=V(.66f*side,0,.75f);
            var right=V(.75f,0,-.66f*side);
            Lens(0x101523,p,Vector3.one*r,0,22);
            Tag(Iris);
            Patch(9,28,iris,0x23182b,(u,v)=>{
                float a=v*2*PI;
                return p+r*(f*(1.03f-.32f*u*u)+(right*Cos(a)+Vector3.up*Sin(a))*(.001f+.73f*u));
            },.53f,true,(u,v)=>.59f*Pow(u,6)+.13f*Sin(v*87));
            Patch(6,26,0x04060e,Ink,(u,v)=>p+r*(f*(1.07f-.078f*u*u)+
                (right*Cos(PI*2*v)*slit+Vector3.up*Sin(PI*2*v)*.48f)*u),0,true);
            Lens(0xd0f8f7,p+r*(f*1.01f+Vector3.up*.31f-right*.29f),Vector3.one*(r*.107f),.62f,10);
            Tag(Hide);
        }
        void Relic()
        {
            Vector4[] ring=new Vector4[49];
            for(int i=0;i<49;i++)
            {
                float t=i*PI/24;
                ring[i]=P(.42f*Cos(t),.42f*Sin(t),0,.036f+.004f*Cos(t*8));
            }
            Sweep(Brass,1,7,0,.13f,ring);
            foreach(int s in sides)
            {
                Sweep(Brass,1,12,0,.25f,P(0,.355f*s,0,.105f),P(0,.389f*s,0,.082f),P(0,.47f*s,0,.087f),P(0,.515f*s,0,0));
                Lens(0xffcf50,V(.42f*s,0,0),Vector3.one*.068f,1,8);
            }
            for(int j=0;j<8;j++)
            {
                float a=j*PI/4;
                Lens(0x794023,V(.42f*Cos(a),.42f*Sin(a),.019f),V(.04f,.04f,.037f),.06f,8);
                Lens(Pearl,V(.42f*Cos(a),.42f*Sin(a),.043f),Vector3.one*.019f,.85f,7);
            }
            float[] radii={0,.168f,.22f,.168f,0};
            for(int j=0;j<5;j++)
            {
                float r=Max(.001f,radii[j]);
                Ring(Vector3.up*((j-2)*.195f),Vector3.right*r,-Vector3.forward*r,
                    Paint(j%2==0?0xff8524:0xffcc56,.63f),8,Vector2.zero,j>0,Vector3.up*((j-2)*.09f));
            }
        }

        internal const int Whirlpool=7, Grove=8, Jewel=9;
        internal static Mesh Make(int id)
        {
            var m=new LegendSculpt();
            switch(id)
            {
                case (int)Legend.Megalodon:m.Shark();break;
                case (int)Legend.Kraken:m.Kraken();break;
                case (int)Legend.Twins:m.Hydra();break;
                case (int)Legend.Midgard:m.Serpent();break;
                case (int)Legend.Monk:m.Monk();break;
                case (int)Legend.Leviathan:m.Leviathan();break;
                case (int)Legend.Dreamer:m.Dreamer();break;
                case Whirlpool:m.Charybdis();break;
                case Grove:m.Refuge();break;
                case Jewel:m.Relic();break;
                default:throw new System.ArgumentOutOfRangeException(nameof(id));
            }
            var mesh=m.Finish(id switch {Whirlpool=>"Charybdis",Grove=>"Veil kelp",Jewel=>"Tideheart",
                _=>LegendHunt.All[id].name},id==Jewel?.2f:7f);
            // Unity culls on the resting mesh. Include the full animated reach
            // so a bent tail or wing stays visible after the head leaves view.
            if(id<Whirlpool)
            {
                var shape=GuardianPatrol.Shapes[id];
                var bounds=mesh.bounds;
                bounds.Encapsulate(new Vector3(-shape.span,-shape.below,-shape.span));
                bounds.Encapsulate(new Vector3(shape.span,shape.above,shape.span));
                mesh.bounds=bounds;
            }
            return mesh;
        }

        Mesh Finish(string name,float extra)
        {
            var mesh=new Mesh {name=name};
            if(vertices.Count>65534)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0,motion);
            mesh.SetUVs(1,joints);
            mesh.SetUVs(2,detail);
            mesh.SetColors(pigment);
            mesh.SetTriangles(triangles,0);
            var bounds=mesh.bounds;
            bounds.Expand(extra);
            mesh.bounds=bounds;
            return mesh;
        }
    }
}
