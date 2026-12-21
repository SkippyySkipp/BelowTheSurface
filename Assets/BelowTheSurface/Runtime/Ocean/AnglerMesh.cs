using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Ocean
{
    // In bind space the upper bite plane is at the origin. The skull faces +Z.
    // UV0 carries the tissue type and luminosity, UV1 locks the mottling to the skin.
    internal sealed class AnglerMesh
    {
        internal static readonly Vector3 Bulb = new(0, 1.22f, .67f);
        private const int Jaw = DeepPredatorVisual.Jaw, Lure = DeepPredatorVisual.Lure;
        private const float Hinge = DeepPredatorVisual.Hinge;
        private readonly List<Vector3> positions = new();
        private readonly List<Vector2> tissue = new();
        private readonly List<Color32> colours = new();
        private readonly List<BoneWeight> weights = new();
        private readonly List<int> triangles = new();
        private int bone;
        private static readonly Vector3 Front = Vector3.forward, Up = Vector3.up;
        private static readonly Color32 Skin = new(28, 39, 57, 255), Rim = new(47, 74, 100, 255),
            Web = new(29, 42, 67, 255), Socket = new(5, 4, 14, 255), Gill = new(26, 198, 209, 255),
            Gum = new(106, 33, 60, 255), Ivory = new(195, 235, 226, 255), Iris = new(255, 89, 16, 255),
            Aqua = new(84, 250, 255, 255);

        private void Vertex(Vector3 p, Color32 c, int kind, float intensity)
        {
            float joint = bone == 0 ? Clamp((-p.z - 1) * 2, 0, Jaw - 1) : bone;
            int i = FloorToInt(joint);
            float blend = joint - i;
            weights.Add(new BoneWeight { boneIndex0 = i, boneIndex1 = CeilToInt(joint),
                weight0 = 1 - blend, weight1 = blend });
            triangles.Add(positions.Count);
            positions.Add(p);
            colours.Add(c);
            tissue.Add(new Vector2(kind, intensity));
        }

        private void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, Color32 colour, int kind, float glow)
        {
            if (Vector3.Dot(Vector3.Cross(b-a,c-a), outward) < 0) (b,c) = (c,b);
            Vertex(a,colour,kind,glow);
            Vertex(b,colour,kind,glow);
            Vertex(c,colour,kind,glow);
        }

        private void Panel(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal,
            Color32 colour, int kind = 0, float glow = 0)
        {
            Tri(a,b,c,normal,colour,kind,glow);
            Tri(a,c,d,normal,colour,kind,glow);
        }

        // Quadratic centreline with a tapered section. Keep the radial frame on
        // the same side of the bend, even when the illicium curves back down.
        private void Sweep(Vector3 a, Vector3 mid, Vector3 b, float start, float end,
            Color32 colour, int kind = 0, float glow = 0, int steps = 4, int sides = 5)
        {
            Vector3 axis = Vector3.Cross(mid-a,b-mid);
            if (axis.sqrMagnitude < 1e-10f)
                axis = Vector3.Cross(b-a, Abs((b-a).normalized.y) < .9f ? Up : Front);
            axis.Normalize();
            Vector3 centre = a;
            Vector3 across = Vector3.Cross(axis,mid-a).normalized;
            float radius = start;
            for (int i=1; i<=steps; i++)
            {
                float u = (float)i/steps;
                Vector3 next = (1-u)*(1-u)*a + 2*u*(1-u)*mid + u*u*b;
                Vector3 right = Vector3.Cross(axis,Vector3.Lerp(mid-a,b-mid,u)).normalized;
                float r = Lerp(start,end,u);
                for (int k=0; k<sides; k++)
                {
                    float p = k*2*PI/sides, q = (k+1)*2*PI/sides;
                    Vector3 n = axis*Cos(p)+across*Sin(p), m = axis*Cos(q)+across*Sin(q);
                    Panel(centre+radius*n,centre+radius*m,next+r*(axis*Cos(q)+right*Sin(q)),
                        next+r*(axis*Cos(p)+right*Sin(p)),n+m,colour,kind,glow);
                }
                centre=next;
                across=right;
                radius=r;
            }
        }

        private void Bead(Vector3 centre, Vector3 size, Color32 colour, int kind, float glow,
            int sides=6, int rings=3, float slope=0)
        {
            Vector3 Point(int i,int j)
            {
                float a=i*2*PI/sides, b=PI*j/rings;
                float x=Cos(a)*Sin(b)*size.x;
                return centre+new Vector3(x,Cos(b)*size.y+x*slope,Sin(a)*Sin(b)*size.z);
            }
            for (int i=0;i<sides;i++)
            for (int j=0;j<rings;j++)
            {
                var a=Point(i,j);
                var b=Point(i+1,j);
                var c=Point(i+1,j+1);
                var d=Point(i,j+1);
                if (j>0) Tri(a,b,c,b-centre,colour,kind,glow);
                if (j<rings-1) Tri(a,c,d,d-centre,colour,kind,glow);
            }
        }

        // Side profile of the heavy skull, descending belly and whip-like tail.
        private static readonly Vector3[] Sections = {
            new(1.14f,1.06f,-.94f),new(1.32f,1.22f,-1.30f),new(1.37f,1.24f,-1.73f),
            new(1.25f,1.13f,-2.16f),new(1.06f,.98f,-2.55f),new(.77f,.77f,-2.94f),
            new(.48f,.54f,-3.35f),new(.26f,.35f,-3.77f),new(.14f,.23f,-4.12f),new(.03f,.09f,-4.52f)
        };

        private static Vector3 Ring(int side,int i,float a)
        {
            var s=Sections[i];
            return new Vector3(side*s.x*Sin(a),s.y*Cos(a)+.084f*Sin(i*.79f),s.z);
        }

        private static Vector3 Lip(int side,float a)
        {
            float x=Sin(a);
            return new Vector3(side*1.13f*x,Cos(a)*(.65f+.11f*x*x),-Hinge*Pow(x,4));
        }

        private void Head(int side)
        {
            Vector3 lateral=side*Vector3.right;
            for (int j=0;j<16;j++)
            {
                float a=PI*j/16, b=PI*(j+1)/16;
                bool lower=j>=8;
                var n=lateral*Sin((a+b)/2)+Up*Cos((a+b)/2);
                for (int i=0;i<Sections.Length-1;i++)
                {
                    var c = Color32.Lerp(Skin, Rim, .32f*Max(0, Cos(a))+.12f*Sin(j*4+i));
                    Panel(Ring(side,i,a),Ring(side,i,b),Ring(side,i+1,b),Ring(side,i+1,a),n,c);
                }
                Tri(Ring(side,9,a),Ring(side,9,b),new Vector3(0,0,-4.58f),-Front,Skin,0,0);
                // Both sides of the hinge share the mouth corner. A stretching cheek
                // joins the opening jaw to the unrotated head.
                Vector3 p=Lip(side,a), q=Lip(side,b);
                Vector3 h=Ring(side,0,a), k=Ring(side,0,b);
                Vector3 u=Vector3.Lerp(h,p,.56f)+n*.098f, v=Vector3.Lerp(k,q,.56f)+n*.098f;
                bone=lower ? Jaw : 0;
                Panel(u,v,q,p,n+Front,Skin);
                var inner=new Vector3(.908f,.88f,1);
                var f=Vector3.Scale(p,inner);
                var g=Vector3.Scale(q,inner);
                Panel(p,q,g,f,Front,Gum,1,.11f);
                for (int t=0;t<3;t++)
                {
                    float s=(t+.5f)/3;
                    var root=Vector3.Lerp(f,g,s);
                    float extent=Abs(root.y);
                    if (extent<.058f) continue;
                    float run=.69f+.38f*Cos(j*1.71f+t*2.41f+side*.72f);
                    float len=(extent+.14f)*run;
                    var pull=new Vector3(-side*(.16f+.11f*Sin(j*5+t)),lower ? 1 : -1,-.31f);
                    Sweep(root,root+(pull*.44f+Front*.27f)*len,root+pull*len,.017f+.024f*run,.001f,Ivory,2,.54f+.43f*run);
                    if (t==1) Sweep(root-Front*.093f,root+pull*len*.39f-Front*.12f,
                        root+pull*len*.82f-Front*.24f,.027f,.001f,Ivory,2,.36f,3);
                }
                if (Abs(f.y)>.17f)
                {
                    var root=Vector3.Lerp(f,g,.36f)-Front*.19f;
                    float sign=lower ? 1 : -1;
                    Sweep(root,root+new Vector3(-side*.056f,sign*.08f,-.13f),
                        root+new Vector3(-side*.12f,sign*Abs(f.y)*.63f,-.28f),.043f,.002f,Gum,1,.44f);
                }
                // Mixed-bone edges keep the throat sealed even at full gape.
                void Bridge(Vector3 x,Vector3 y,Vector3 z,Vector3 w,Vector3 outward,Color32 colour,int kind)
                {
                    void Face(Vector3 l,Vector3 m,Vector3 r,bool bl,bool bm,bool br)
                    {
                        if (Vector3.Dot(Vector3.Cross(m-l,r-l),outward)<0) { (l,m)=(m,l); (bl,bm)=(bm,bl); }
                        bone=bl ? Jaw:0; Vertex(l,colour,kind,.12f);
                        bone=bm ? Jaw:0; Vertex(m,colour,kind,.12f);
                        bone=br ? Jaw:0; Vertex(r,colour,kind,.12f);
                    }
                    Face(x,y,z,lower,lower,false);
                    Face(x,z,w,lower,false,false);
                }
                Bridge(u,v,k,h,n+Front*.5f,Skin,0);
                var throat=Front*-1.3f;
                Bridge(f,g,throat+.32f*g,throat+.32f*f,Front,Socket,1);
                bone=0;
                Tri(throat+.32f*f,throat+.32f*g,throat-Front*.22f,Front,Socket,1,0);
            }
        }

        private void Flank(int side)
        {
            Vector3 X(float x,float y,float z) => new(side*x,y,z);
            var eye=X(.758f,.735f,-.46f);
            Bead(eye,new(.307f,.235f,.251f),Socket,0,0,12,6,side*.28f);
            var lens=eye+X(.035f,.006f,.17f);
            Bead(lens,new(.172f,.122f,.115f),Iris,4,1,14,6,side*.37f);
            Bead(lens+Front*.098f,new(.032f,.112f,.029f),Socket,0,0,8,4);
            Bead(lens+X(-.057f,.024f,.113f),Vector3.one*.022f,Ivory,4,2.7f);
            Sweep(X(.29f,.742f,-.27f),X(.97f,.81f,-.2f),X(1.29f,1.5f,-1.47f),.105f,.005f,Rim,0,0,10,8);
            Sweep(X(.91f,.75f,-.57f),X(1.16f,.89f,-.63f),X(1.48f,1.02f,-1.58f),.144f,.003f,Skin);
            for (int i=0;i<4;i++)
            {
                float z=-1.24f-.218f*i;
                Sweep(X(1.15f,.44f,z),X(1.70f,.08f,z-.06f),X(1.11f,-.59f,z-.26f),.07f,.008f,Rim,0,0,7);
                Sweep(X(1.23f,.4f,z+.077f),X(1.66f,.07f,z+.03f),X(1.2f,-.51f,z-.14f),.031f,.003f,Gill,3,.75f,7);
            }
            for (int i=0;i<14;i++)
            {
                float u=i/13f;
                int seg=i/2+1;
                float a=1.01f+.19f*Sin(7*u);
                var centre=Vector3.Lerp(Ring(side,seg,a),Ring(side,seg+1,a),i%2*.5f);
                float r=.016f+.035f*(1-u)*(.5f+.5f*Cos(i*3));
                Bead(centre,new(r,r*.94f,r*1.6f),Gill,3,.85f-u*.47f);
            }
            for (int i=0;i<9;i++)
            {
                float u=i/8f;
                var p=X(1.01f+.21f*Sin(u*2.89f),.54f-.95f*u,-.76f-.22f*u);
                float r=.032f+.018f*Cos(i*2.18f);
                Bead(p,new(r*1.47f,r,r*1.34f),Aqua,3,1.2f-u*.32f);
            }
            // Fanned, torn membranes suspended between pairs of tapering spines.
            Vector3 Base(float u) => X(1.12f,-.02f-.85f*u,-1.48f-.47f*u);
            Vector3 Tip(float u) => X(2.56f-.98f*u,.23f-1.82f*u,-3.58f+.93f*u);
            for (int i=0;i<7;i++)
            {
                float a=i/7f,b=(i+1)/7f;
                Vector3 notch=Vector3.Lerp(Tip((a+b)*.5f),Base((a+b)*.5f),.14f+.03f*(i%3));
                var n=X(.59f,-.36f,.84f);
                Tri(Base(a),Tip(a),notch,n,Web,0,0);
                Tri(Base(a),Base(b),notch,n,Web,0,0);
                Tri(Base(b),Tip(b),notch,n,Web,0,0);
                Sweep(Base(a),Vector3.Lerp(Base(a),Tip(a),.65f)+Up*.038f,Tip(a),.047f,.002f,Rim);
                Sweep(Tip(a),Vector3.Lerp(Tip(a),notch,.43f)+Up*.01f,notch,.011f,.003f,Gill,3,.53f,2);
            }
            for (int i=0;i<4;i++)
            {
                var p=X(.4f+i*.17f,-.59f+i*.063f,-.26f-i*.147f);
                bone=Jaw;
                Sweep(p,p+X(.13f,-.71f,-.08f),p+X(.42f,-.74f+.12f*i,-1.14f),.048f,.003f,Web,0,0,8);
                bone=0;
            }
            for (int i=0;i<5;i++)
            {
                var a=new Vector3(0,side*(.98f-i*.153f),-5.22f+i*.09f);
                var b=a+new Vector3(0,-side*.153f,.09f);
                var basePoint=new Vector3(0,side*.085f,-4.09f);
                Tri(basePoint,a,b,Vector3.right,Web,0,0);
                Sweep(basePoint,(basePoint+a)*.5f+Up*side*.09f,a,.04f,.002f,Rim);
            }
        }

        private void Lantern()
        {
            bone=Lure;
            var root=new Vector3(0,.9f,-1);
            var arch=new Vector3(0,2.28f,-.16f);
            var tip=Bulb+Up*.193f;
            Sweep(root,root+Up*1.39f,arch,.112f,.052f,Skin,0,0,12,8);
            Sweep(arch,new(0,2.28f,.67f),tip,.052f,.032f,Rim,0,0,12,8);
            Sweep(arch+Up*.045f,new(0,2.33f,.71f),tip+Front*.03f,.013f,.011f,Aqua,3,.92f,10);
            Bead(tip,new(.119f,.159f,.119f),Rim,0,0,10,5);
            Bead(Bulb,new(.164f,.227f,.164f),Aqua,5,1,14,8);
            for (int i=0;i<6;i++)
            {
                var axis=new Vector3(Sin(i*PI/3),0,Cos(i*PI/3));
                var end=Bulb+axis*.183f-Up*(.275f+.072f*Sin(i*4));
                Sweep(tip, Bulb+axis*.304f,end,.028f,.004f,Gill,3,.65f,7);
                Bead(end,Vector3.one*.023f,Aqua,5,.43f);
            }
            bone=0;
        }

        internal Mesh Make(Matrix4x4[] bind)
        {
            foreach (int side in new[]{-1,1}) { Head(side); Flank(side); }
            for (int i=1;i<8;i++)
            {
                var origin=Ring(1,i,0)-Up*.09f;
                var tip=origin+new Vector3(.045f*Sin(i*5),.8f-.059f*i,-.79f);
                var next=Ring(1,i+1,0);
                Tri(origin,tip,next,Vector3.right,Web,0,0);
                Sweep(origin,origin+Up*.46f-Front*.24f,tip,.093f,.001f,Rim);
            }
            Lantern();
            var mesh=new Mesh {name="Abyssal angler"};
            mesh.SetVertices(positions);
            mesh.SetColors(colours);
            mesh.SetUVs(0,tissue);
            mesh.SetUVs(1,positions);
            mesh.SetTriangles(triangles,0);
            mesh.boneWeights=weights.ToArray();
            mesh.bindposes=bind;
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
