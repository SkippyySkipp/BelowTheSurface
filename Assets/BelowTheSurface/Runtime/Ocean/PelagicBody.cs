using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Ocean
{
    // A swimmer, a catch in the hand and a loose deck fish use the same recipe.
    // Each live body owns one mesh. Rebuild it in place only on a species change.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    internal sealed partial class PelagicBody : MonoBehaviour
    {
        internal static float MainHue(int number)=>builder.Hue(number-1);
        private static Material paint;
        private Mesh mesh;
        internal static GameObject Create(int number, Transform parent)
        {
            var go = new GameObject();
            go.transform.SetParent(parent,false);
            go.AddComponent<PelagicBody>().Bind(number);
            return go;
        }

        internal void Bind(int number)
        {
            if (!mesh)
            {
                mesh = new Mesh();
                gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = gameObject.AddComponent<MeshRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                // The persistent material is shared with held, dropped and in-transit
                // catches. Retiring a school must never destroy another fish's finish.
                if (!paint) paint = Resources.Load<Material>("PelagicSkin");
                renderer.sharedMaterial = paint;
            }
            mesh.name = name = PelagicCatalog.All[number-1].DisplayName;
            builder.Build(mesh,number-1);
        }

        private void OnDestroy()
        {
            if (!mesh) return;
            Destroy(mesh);
        }

        // Main-thread scratch buffers shared across the bounded school.
        [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
        private static readonly Sculpt builder = new();
        private sealed partial class Sculpt
        {
            private readonly List<Vector3> points = new(1800);
            private readonly List<Color32> colors = new(1800);
            private readonly List<Vector4> detail = new(1800);
            private readonly List<int> tris = new(6000);
            private PelagicCatalog.Family kind;
            private float h,w,span,tip,height,forehead,bend,glow;
            private int id,v;
            private bool lowerJaw;
            private Color back,side,belly,ink,accent,light;
            // Keep complementary fins in the coral, amber and blue ranges as well.
            private static float MarineHue(float hue)
            {
                hue = Repeat(hue, 1);
                if (hue < .785f || hue > .975f) return hue;
                return hue < .885f ? Lerp(.755f,.605f,(hue-.785f)/.1f) :
                    Lerp(.106f,.018f,(hue-.885f)/.09f);
            }

            private readonly float[] daylight = { .52f,.02f,.72f,.14f,.57f,.09f,.43f,.76f,.11f,.45f,.94f,.095f,
                .055f,.60f,.55f,.49f,.88f,.52f,.69f,.04f,.02f,.12f,.66f,.135f,.39f };
            private readonly float[] midnight = { .56f,.73f,.79f,.095f,.61f,.98f,.59f,.68f,.41f,.78f,.01f,.70f,
                .09f,.51f,.27f,.19f,.045f,.53f,.74f,.24f,.62f,.065f,.82f,.997f,.88f };
            internal float Hue(int index)
            {
                bool deep=PelagicCatalog.Families[index/PelagicCatalog.Variants].Horror;
                return MarineHue((deep?midnight:daylight)[index%PelagicCatalog.Variants]+.025f*Sin(index*4.7f));
            }
            private const float Tau = 2*PI;
            private static readonly Color shadow = new(.024f,.028f,.065f);
            private static readonly Color ivory = new(.98f,.89f,.67f);

            private void Vertex(Vector3 p,Color c,float emission=0,float surface=0,float u=0,float t=0)
            {
                points.Add(p);
                colors.Add(c);
                detail.Add(new Vector4(u,t,emission,lowerJaw ? -2 : surface));
            }

            private void Quad(int a,int b,int c,int d)
            {
                tris.Add(a); tris.Add(b); tris.Add(c);
                tris.Add(a); tris.Add(c); tris.Add(d);
            }

            // Sweep a tapered section along a bone, with an optional bright tip.
            private void Rod(Vector3 a,Vector3 b,float r,float end,Color root,Color edge,float shine=0,int count=5)
            {
                var axis = (b-a).normalized;
                var x = Vector3.Cross(axis,Abs(axis.y)>.92f ? Vector3.right : Vector3.up).normalized;
                var y = Vector3.Cross(axis,x);
                int first = points.Count;
                for(int j=0;j<count;j++)
                {
                    float angle = Tau*j/count;
                    var unit = x*Cos(angle)+y*Sin(angle);
                    Vertex(a+unit*r,root);
                    Vertex(b+unit*end,edge,shine);
                    int k=first+2*j, next=first+2*((j+1)%count);
                    Quad(k,next,next+1,k+1);
                }
                for(int i=2;i<count;i++)
                {
                    tris.Add(first); tris.Add(first+2*i); tris.Add(first+2*i-2);
                    tris.Add(first+1); tris.Add(first+2*i-1); tris.Add(first+2*i+1);
                }
            }

            private void Bead(Vector3 p,float r,Color tint,float shine=0)
            {
                int first = points.Count;
                int n=r<.008f ? 5 : 8;
                // A single vertex at each pole closes the iris and light
                // organs without the old pinholes or any extra triangles.
                int rings=r<.008f ? 3 : 4;
                Vertex(p+Vector3.up*r,tint,shine);
                int bottom=first+1+rings*n;
                for(int i=0;i<rings;i++)
                {
                    float angle = PI*(i+1)/(rings+1);
                    for(int j=0;j<n;j++)
                    {
                        float a=j*Tau/n;
                        Vertex(p+r*new Vector3(Sin(angle)*Cos(a),Cos(angle),Sin(angle)*Sin(a)),tint,shine);
                        int b=first+1+i*n+j, c=first+1+i*n+(j+1)%n;
                        if(i==0){tris.Add(first);tris.Add(c);tris.Add(b);}
                        else Quad(b-n,c-n,c,b);
                        if(i==rings-1){tris.Add(b);tris.Add(c);tris.Add(bottom);}
                    }
                }
                Vertex(p-Vector3.up*r,tint,shine);
            }

            // Centreline and cross section are sampled by fins, eyes, gill plates and teeth.
            private Vector3 Section(float t)
            {
                float bulk = Pow(Max(.001f,Sin(PI*Pow(t,forehead))),kind.Has('E') ? .44f : .63f);
                float taper = SmoothStep(.16f,1,Clamp01(t*3.1f));
                float radius = Lerp(.15f,bulk,taper);
                float y = bend * Sin(PI*t) + (kind.Horror ? h*.26f*SmoothStep(0,1,(t-.61f)*3) : 0);
                return new Vector3(w*radius,h*radius,y);
            }
            private Vector3 Skin(float t,float a)
            {
                var s = Section(t);
                float y = s.y*Cos(a);
                if (kind.Horror && y<0) y *= 1-.69f*SmoothStep(0,1,(t-.54f)*4);
                return new Vector3(s.x*Sin(a),s.z+y,Lerp(-.14f,tip,t));
            }

            private void Trunk()
            {
                const int columns=20, rings=16;
                for(int i=0;i<=columns;i++)
                {
                    float t=i/(float)columns;
                    for(int j=0;j<rings;j++)
                    {
                        float a=j*Tau/rings;
                        var p=Skin(t,a);
                        float level=Cos(a);
                        Color c=Color.Lerp(side,level>0 ? back : belly,Abs(level));
                        c=Color.Lerp(c,accent,.17f*SmoothStep(0,1,t));
                        Vertex(p,c,0,1+id%9,t,level);
                        if(i==0) continue;
                        int k=i*rings+j, next=i*rings+(j+1)%rings;
                        Quad(k-rings,k,next,next-rings);
                    }
                }
                for(int j=2;j<rings;j++)
                {
                    tris.Add(0);tris.Add(j-1);tris.Add(j);
                    int k=columns*rings;
                    tris.Add(k);tris.Add(k+j);tris.Add(k+j-1);
                }
            }

            // A fluted membrane between two edges. Alternating ribs catch the light.
            private void Web(Vector3 root, Vector3 end, int i, float u, float shine)
            {
                int n=points.Count;
                Vector3 mid = Vector3.Lerp(root,end,.69f);
                mid.x += (i%2==0 ? 1 : -1)*.0025f;
                Vertex(root,side);
                Vertex(mid,Color.Lerp(ink,accent,i%2==0 ? .85f : .43f),0,-1,u,.68f);
                Vertex(end,Color.Lerp(accent,light,.56f),shine,-1,u,1);
                if(i<=0) return;
                Quad(n-3,n,n+1,n-2);
                Quad(n-2,n+1,n+2,n-1);
            }

            private void Fins()
            {
                float fork=kind.Has('F') ? -.018f : .034f+.006f*(v%4);
                Vector3 lower=default,upper=default;
                for(int i=0;i<=16;i++)
                {
                    float t=i/16f, a=2*t-1;
                    var edge = new Vector3(0,a*span,-.237f+fork*(1-Abs(a))+.006f*Sin(t*PI*6));
                    Web(new Vector3(0,a*h*.12f,-.124f),edge,i,t,v%3==0 ? glow : glow*.2f);
                    if(i==0)lower=edge;
                    if(i==16)upper=edge;
                }
                // Web joins the preceding three vertices. Inserting a streamer
                // between rows detached the lower edge and twisted the membrane.
                if(kind.Has('T'))
                {
                    Filament(lower,new Vector3(.01f,-.03f,-.047f),new Vector3(.019f,-.008f,-.091f),false);
                    Filament(upper,new Vector3(.01f,.03f,-.047f),new Vector3(.019f,.008f,-.091f),false);
                }

                for(int sign=-1;sign<=1;sign+=2)
                {
                    float k=sign>0 ? 1 : kind.Has('S') ? .65f : .32f;
                    for(int i=0;i<=16;i++)
                    {
                        float u=i/16f, t=Lerp(.08f,.79f,u);
                        Vector3 root=Skin(t,sign>0 ? 0 : PI);
                        root.y -= sign*.004f;
                        float rise=height*Pow(Max(0,Sin(PI*u)),.58f)*(.53f+u*.65f);
                        if(kind.Has('P') && i%2==0) rise *= .6f;
                        var edge=root+new Vector3(0,sign*(.004f+k*rise),-rise*(.22f+.09f*(v%5)));
                        Web(root,edge,i,u,glow*.3f);
                    }

                    bool ray=kind.Has('R');
                    for(int i=0;i<=12;i++)
                    {
                        float u=i/12f;
                        float t=ray ? Lerp(.19f,.9f,u) : Lerp(.53f,.68f,u);
                        Vector3 root=Skin(t,sign*1.82f);
                        root.x*=.78f;
                        float extent=Pow(Max(0,Sin(u*PI)),ray ? 1.35f : .65f);
                        var edge = root+new Vector3(sign*kind.wing*extent*(.86f+.07f*(v%5)),
                            extent*(ray ? .034f : -.046f)+.025f*(u-.5f),
                            -(ray ? .045f : .108f)*extent);
                        Web(root,edge,i,u,glow*.47f);
                    }
                }
            }

            private void Filament(Vector3 root,Vector3 mid,Vector3 end,bool lure)
            {
                // Transport one ring along the curve. The shared edge removes
                // the seams and internal caps between short sections.
                const int steps=6,sides=5;
                int first=points.Count;
                Vector3 axis=Vector3.right;
                for(int i=0;i<=steps;i++)
                {
                    float t=i/(float)steps;
                    var centre=root+2*t*(1-t)*mid+t*t*end;
                    var tangent=((1-2*t)*mid+t*end).normalized;
                    var second=Vector3.Cross(tangent,axis).normalized;
                    axis=Vector3.Cross(second,tangent);
                    var color=t<.5f?Color.Lerp(back,accent,t*2):Color.Lerp(accent,light,2*t-1);
                    for(int j=0;j<sides;j++)
                    {
                        float a=j*Tau/sides;
                        Vertex(centre+(.0045f-.0028f*t)*(axis*Cos(a)+second*Sin(a)),color,glow*t*.48f);
                        int k=first+i*sides+j,next=first+i*sides+(j+1)%sides;
                        if(i>0)Quad(k-sides,next-sides,next,k);
                    }
                }
                int last=first+steps*sides;
                for(int j=2;j<sides;j++)
                {
                    tris.Add(first);tris.Add(first+j);tris.Add(first+j-1);
                    tris.Add(last);tris.Add(last+j-1);tris.Add(last+j);
                }
                if (lure) Bead(root+end,.012f,light,glow*1.6f);
            }

            private void Face(int sign)
            {
                int eyes=kind.Has('M') ? 3 : 1;
                for(int i=0;i<eyes;i++)
                {
                    float t=(kind.Has('J') ? .755f : .835f)-i*.087f;
                    float radius=Min(.023f,h*.264f)*(.84f+.06f*(v%6))*(i==0 ? 1 : .61f);
                    var p=Skin(t,sign*(kind.Has('R') ? .63f : 1.25f-i*.12f));
                    var normal=new Vector3(sign*(kind.Has('R') ? .56f : 1),kind.Has('R') ? .88f : .22f,.32f).normalized;
                    p-=normal*.002f;
                    Bead(p,radius*1.1f,shadow);
                    Rod(p+normal*radius*.47f,p+normal*radius*1.03f,radius,radius*.82f,
                        ink,light,kind.Horror ? glow*1.32f : glow*.75f,12);
                    var pupil=p+normal*radius*1.04f;
                    if (kind.Horror)
                        Rod(pupil-Vector3.up*radius*.67f,pupil+Vector3.up*radius*.67f,radius*.17f,radius*.19f,shadow,shadow);
                    else
                        Rod(pupil,pupil+normal*.001f,radius*.56f,radius*.56f,shadow,shadow,0,10);
                    Bead(pupil+normal*.002f+Vector3.up*radius*.31f,radius*.16f,Color.white,.5f);
                }
                // Gill slits and dotted lateral line.
                for(int i=0;i<3;i++)
                {
                    float t=.69f-i*.028f;
                    var a=Skin(t,1.13f*sign);
                    var b=Skin(t-.024f,1.54f*sign);
                    var c=Skin(t,1.97f*sign);
                    Color stripe=v%3==1 ? light : ink;
                    float shine=v%3==1 ? glow : 0;
                    Rod(a,b,.001f,.0036f,stripe,stripe,shine);
                    Rod(b,c,.0036f,.0008f,stripe,stripe,shine);
                }
                int dots=3+(v%6);
                for(int i=0;i<dots;i++)
                {
                    float t=.18f+i*.39f/dots;
                    Vector3 p=Skin(t,sign*(1.38f+.18f*Sin(i+v)));
                    Bead(p,.0026f+.003f*t,light,glow*(v%3==2 ? .96f : .21f));
                }
                if (kind.Has('H'))
                {
                    var root=Skin(.76f,sign*.64f);
                    var horn=root+new Vector3(sign*.03f,.042f,-.018f);
                    Rod(root,horn,.017f,.010f,side,ink);
                    Rod(horn,horn+new Vector3(sign*.014f,.028f,-.051f),.010f,.0006f,ink,light,glow);
                }
                if (kind.Has('B'))
                    Filament(Skin(.86f,sign*1.91f),new(sign*.055f,-.067f,.028f),new(sign*.09f,-.111f,-.039f),v%2==1);
                if (!kind.Horror)
                {
                    Rod(Skin(.924f,sign*1.89f),Skin(.998f,sign*1.73f),.002f,.003f,shadow,ink);
                    return;
                }

                float gape=h*(.52f+.085f*(v%5));
                var hinge=Skin(.66f,sign*1.93f);
                float chinDepth=tip+.007f;
                Vector3 Gum(float u)
                {
                    float arc = u*PI*.5f;
                    return new Vector3(hinge.x*Cos(arc),
                        Lerp(hinge.y,-gape,Sin(arc))+.24f*gape*u*u,
                        Lerp(hinge.z,chinDepth,Sin(arc)));
                }

                // Loft the lip, lining and throat as one contoured mandible.
                // Matching centre seams at x=0 meet the opposite side of the jaw.
                Color lining=Color.Lerp(new Color(.29f,.014f,.095f),light,.12f);
                lowerJaw=true;
                for (int i=0; i<=10; i++)
                {
                    float u=i/10f;
                    var lip=Gum(u);
                    float thick=h*(.13f+.095f*(1-u));
                    int first=points.Count;
                    Vector3 inward = new Vector3(-sign*Cos(u*PI*.5f),0,-Sin(u*PI*.5f));
                    var throat=lip+inward*thick*.76f;
                    Vertex(new Vector3(0,throat.y-thick*.48f,throat.z),lining*.6f);
                    Vertex(throat,lining);
                    Vertex(lip+Vector3.up*(thick*.15f),Color.Lerp(lining,accent,.45f),glow*.15f);
                    Vertex(lip-inward*thick*.25f-Vector3.up*thick*.46f,side);
                    Vertex(lip+inward*thick*.14f-Vector3.up*thick,ink);
                    Vertex(new Vector3(0,lip.y-thick*1.3f,lip.z-thick*.14f),belly*.58f);
                    if(i>0) for (int j=first;j<first+5;j++) Quad(j-6,j,j+1,j-5);
                }
                int teeth=6+v%4;
                for(int i=0;i<teeth;i++)
                {
                    float u=(i+.45f)/teeth;
                    float t=.695f+.30f*Sin(u*PI*.5f);
                    var top=Skin(t,sign*(2.25f+.34f*u));
                    var jaw=Gum(u);
                    float r=Min(.0054f,w*.093f);
                    float height=Max(.004f,top.y-jaw.y);
                    // Interlocking, recurved teeth. Shorter near the hinge.
                    float size=height*(i%2==0 ? .7f : .39f);
                    lowerJaw=false;
                    var mid=top+new Vector3(-sign*.002f,-size*.61f,.001f);
                    Rod(top+Vector3.up*.002f,mid,r,r*.53f,ivory,ivory,.04f,4);
                    Rod(mid,top+new Vector3(-sign*.005f,-size,-.006f),r*.55f,.0002f,ivory,Color.white,.14f,4);
                    lowerJaw=true;
                    var lower=Gum(u-.027f);
                    Rod(lower+Vector3.down*.002f,lower+new Vector3(-sign*.003f,
                        height*(i%2==0 ? .28f : .51f),-.005f),r,.0003f,ivory,Color.white,.07f,4);
                }
                lowerJaw=false;
            }

            internal void Build(Mesh mesh,int index)
            {
                points.Clear(); tris.Clear(); colors.Clear(); detail.Clear();
                id=index;
                kind=PelagicCatalog.Families[index/PelagicCatalog.Variants];
                v=index%PelagicCatalog.Variants;
                h=kind.height*(.83f+.085f*(v%5));
                w=kind.width*(.82f+.085f*(v/5));
                tip=kind.Has('J') ? .247f : .205f;
                height=kind.crest*(.68f+.16f*((v*3)%5));
                span=kind.tail*(.8f+.09f*(v/5));
                forehead=kind.Has('J') ? .92f : kind.Has('E') ? 1.31f : 1.55f+.095f*(v%5);
                bend=h*(.07f+.064f*(v/5));
                bool horror=kind.Horror;
                // Variant names describe the main pigments. Family shifts keep
                // siblings recognisable across a reef without identical palettes.
                float hue = Hue(index);
                Color Dye(float shift,float sat,float value) => Color.HSVToRGB(MarineHue(hue+shift),sat,value);
                side=Dye(0,.79f,horror ? .4f : .94f);
                back=Color.Lerp(shadow,side,horror ? .16f : .41f);
                ink=Color.Lerp(back,shadow,.38f);
                belly=Color.Lerp(side,new Color(.93f,.97f,1),horror ? .22f : .72f);
                accent=Dye(.46f,.85f,horror ? .68f : 1);
                light=horror ? (((v+index/25)%4) switch { 0 => new Color(1,.11f,.04f), 1=>new Color(.1f,1,.86f),
                    2=>new Color(.46f,.51f,1), _=> new Color(1,.65f,.07f) }) : Dye(.4f,.60f,1);
                glow=.13f+.14f*PelagicCatalog.Band(index)+.013f*v;
                Trunk(); Fins(); Face(-1); Face(1);
                if (kind.Has('L'))
                {
                    var start=Skin(.71f,0);
                    Filament(start,new Vector3(0,.112f,.056f),new Vector3(0,.055f,.137f),true);
                }
                if (kind.Has('P'))
                    for(int i=0;i<7;i++)
                    {
                        var start=Skin(.24f+.085f*i,0);
                        Rod(start,start+new Vector3(0,height*(.78f+.75f*Sin(i*.52f)),-.035f),
                            .009f,.0006f,back,light,glow);
                    }

                mesh.Clear();
                mesh.SetVertices(points);
                mesh.SetColors(colors);
                mesh.SetUVs(0,detail);
                mesh.SetTriangles(tris,0);
                mesh.RecalculateNormals();
                var bounds=mesh.bounds;
                bounds.Expand(new Vector3(.13f,.045f,.01f));
                mesh.bounds=bounds;
            }
        }
    }
}
