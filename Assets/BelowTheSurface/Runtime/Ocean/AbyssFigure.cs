using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;
using Object=UnityEngine.Object;

namespace BelowTheSurface.Ocean
{
    internal enum OceanSign { None, Ray, Wake, Iris, Watcher, Beacon, EmptySuit, Reflection, Veil,
        Arch, Crag, Unnamed, Door, Forest, Village, Void, Bait, Keel, Brood, Listener, Dynamo, Sentry, Lure }

    // Coloured geometry is baked once per sighting. Only flexible extremities move in the shader.
    internal sealed partial class AbyssFigure
    {
        internal readonly Transform root;
        readonly OceanSign sign;
        readonly Material ink;
        readonly List<Mesh> owned=new();
        readonly System.Random rng;
        Transform lid;
        Light decoy;
        readonly List<Vector3> points=new(),flex=new();
        readonly List<Color> paint=new();
        readonly List<Vector4> weathering;
        readonly List<int> triangles=new();
        static readonly Color night=new(.003f,.006f,.012f,0), hide=new(.016f,.042f,.055f,0),
            shale=new(.052f,.093f,.11f,0), bone=new(.31f,.37f,.29f,0), brass=new(.49f,.235f,.069f,0),
            flame=new(1,.48f,.12f,1.45f), frost=new(.25f,.83f,.84f,1.35f), rust=new(.2f,.064f,.042f,0);

        float R(float a,float b)=>Lerp(a,b,(float)rng.NextDouble());
        static Vector3 Rad(float a)=>new(Cos(a),Sin(a),0);
        internal AbyssFigure(Transform owner,OceanSign kind,int seed,Vector3 datum=default)
        {
            sign=kind;
            if(kind==OceanSign.Village)weathering=new();
            rng=new System.Random(seed);
            root=new GameObject("Undercurrent").transform;
            root.SetParent(owner,false);
            if(kind==OceanSign.Lure)
            {
                // Share the imported atlas and mesh across sightings. Only the
                // material is instance-owned so each mouth can animate independently.
                ink=new Material(Resources.Load<Shader>("Abyss/Mimic"));
                ink.SetTexture("_Paint",Resources.Load<Texture2D>("Abyss/MimicPaint"));
                ink.SetTexture("_NormalMap",Resources.Load<Texture2D>("Abyss/MimicNormal"));
                ink.SetTexture("_Surface",Resources.Load<Texture2D>("Abyss/MimicSurface"));
                var prefab=Resources.Load<GameObject>("Abyss/Mimic");
                var mesh=prefab.GetComponentInChildren<MeshFilter>().sharedMesh;
                root.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                var skin=root.gameObject.AddComponent<MeshRenderer>();
                skin.sharedMaterial=ink;
                skin.shadowCastingMode=ShadowCastingMode.Off;
                var bounds=mesh.bounds;
                bounds.Expand(new Vector3(1.1f,.72f,.54f));
                skin.localBounds=bounds;
                return;
            }
            ink=new Material(Resources.Load<Shader>("Abyss/Penumbra"));
            ink.SetFloat("_Mist",kind is OceanSign.Wake or OceanSign.Iris or OceanSign.Crag or OceanSign.Unnamed ? .030f :
                kind is OceanSign.Ray or OceanSign.Reflection or OceanSign.EmptySuit ? .09f : .061f);
            switch(kind)
            {
                case OceanSign.Listener:
                case OceanSign.Sentry:
                case OceanSign.Dynamo: SoundBeast(kind); break;
                case OceanSign.Wake: Wing(7.6f,false);break;
                case OceanSign.Ray: Wing(1.15f,true);break;
                case OceanSign.Watcher: case OceanSign.Beacon: Lantern(kind==OceanSign.Beacon);break;
                case OceanSign.Veil: Lantern(false);break;
                case OceanSign.EmptySuit: case OceanSign.Reflection: break;
                case OceanSign.Crag: Reef(false);break;
                case OceanSign.Arch: Reef(true);break;
                case OceanSign.Unnamed: Fragments();break;
                case OceanSign.Iris: Eye();break;
                case OceanSign.Brood: Brood(seed);break;
                case OceanSign.Keel:
                    // Something with a skiff's waterline, but the keel has breathing slits.
                    Oval(zero,new(2.5f,.92f,6.8f),night,24);
                    Oval(up*.45f,new(2.76f,.58f,7.3f),hide,22);
                    Rod(back*5.9f,forward*6.9f,.43f,.05f,shale);
                    for(int s=-1;s<=1;s+=2)
                    {
                        for(int j=-5;j<=5;j++)
                        {
                            float z=j*.86f;
                            float w=Sqrt(1-z*z/46);
                            Rod(new(s*.18f,-.92f*w,z),new(s*1.92f*w,-.59f*w,z+.38f),.078f,.012f,shale);
                            if(j%2==0)Oval(new(s*.62f,-.89f*w,z+.09f),new(.24f,.039f,.036f),flame);
                        }
                        for(int j=0;j<9;j++)
                            Rod(new(s*.65f,-.15f*j,-5-j*.58f),new(s*.65f,-.15f*(j+1),-5-(j+1)*.58f),
                                .15f-j*.015f,.135f-j*.015f,hide,7,j*.09f,(j+1)*.09f);
                    }
                    break;
                case OceanSign.Bait:
                    Oval(zero,new(.075f,.128f,.244f),frost,14);
                    for(int s=-1;s<=1;s+=2)
                    {
                        Rod(back*.15f,new(0,s*.11f,-.38f),.015f,.054f,flame,6,0,.028f);
                        Oval(new(s*.073f,0,0),new(.008f,.019f,.167f),flame);
                        Oval(new(s*.052f,.035f,.136f),one*.028f,night);
                        Oval(new(s*.073f,.046f,.136f),one*.01f,frost);
                    }
                    break;
                case OceanSign.Door: Door();break;
                case OceanSign.Village: Village(datum);break;
                case OceanSign.Forest: Forest(datum);break;
                case OceanSign.Void:
                    Oval(zero,one*8,night,32);
                    for(int j=0;j<11;j++)
                    {
                        float a=j*2.4f;
                        for(int k=0;k<14;k++)
                        {
                            var p=Quaternion.Euler(j*21,j*68,0)*Rad(a+k*.087f)*(8.8f+k*.078f);
                            Oval(p,one*R(.025f,.082f),k%5==0?frost:shale,5);
                        }
                    }
                    break;
            }
            Bake(root);
        }

        void Vertex(Vector3 p,Color c,float flap=0,float drift=0)
        {
            points.Add(p);
            weathering?.Add(new Vector4(p.x+p.z*.518f,p.y+p.z*.81f,0,0));
            paint.Add(c);
            flex.Add(new(flap,drift,0));
        }
        void Face(int a,int b,int c,int d)
        {
            triangles.Add(a);triangles.Add(b);triangles.Add(c);
            triangles.Add(a);triangles.Add(c);triangles.Add(d);
        }
        void Bake(Transform t)
        {
            if(points.Count==0)return;
            var mesh=new Mesh{name="Pelagic relief"};
            if(points.Count>65534) mesh.indexFormat=IndexFormat.UInt32;
            mesh.SetVertices(points);
            mesh.SetColors(paint);
            mesh.SetUVs(0,flex);
            if(weathering!=null){mesh.SetUVs(1,weathering);weathering.Clear();}
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            var bounds=mesh.bounds;
            bounds.Expand(5);
            mesh.bounds=bounds;
            mesh.UploadMeshData(true);
            owned.Add(mesh);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=t.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=ink;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            points.Clear();paint.Clear();triangles.Clear();flex.Clear();
        }

        void Oval(Vector3 center,Vector3 size,Color c,int sides=10,float swing=0)
        {
            int bands=Max(4,sides/2);
            for(int k=0;k<=bands;k++)
            {
                float h=PI*(k/(float)bands-.5f);
                for(int i=0;i<sides;i++)
                {
                    float a=2*PI*i/sides;
                    var n=new Vector3(Cos(a)*Cos(h),Sin(h),Sin(a)*Cos(h));
                    int j=points.Count,l=i==0?j+sides-1:j-1;
                    Vertex(center+Scale(n,size),c,swing);
                    if(k>0) Face(l-sides,l,j,j-sides);
                }
            }
        }

        void Rod(Vector3 a,Vector3 b,float r,float end,Color color,int sides=7,float sway=0,float tip=0)
        {
            var dir=(b-a).normalized;
            var u=Cross(dir,Abs(dir.y)>.95f?right:up).normalized;
            var v=Cross(dir,u);
            int start=points.Count;
            for(int k=0;k<2;k++)
                for(int i=0;i<sides;i++)
                {
                    float t=i*PI*2/sides;
                    Vertex((k==0?a:b)+(u*Cos(t)+v*Sin(t))*(k==0?r:end),color,0,k==0?sway:tip);
                }
            for(int i=0;i<sides;i++)
            {
                int j=start+i,l=start+(i+1)%sides;
                Face(j,l,l+sides,j+sides);
            }
        }

        void Block(Vector3 pos,Vector3 size,Color c,float roll=0)
        {
            int n=points.Count;
            var rotation=Quaternion.Euler(0,0,roll);
            for(int i=0;i<8;i++)
            {
                var corner=Scale(size,new Vector3((i&1)-.5f,((i>>1)&1)-.5f,((i>>2)&1)-.5f));
                Vertex(pos+rotation*corner,c);
                if(weathering==null || c.a>0 || c==night || c==shale)continue;
                // Planks carry their grain coordinates through the tilt of the entire ruin.
                bool slate=size.y<.1f && size.z>.48f && Abs(roll)>20;
                bool upright=size.y>size.x && size.y>size.z;
                float along=upright?corner.y:size.z>size.x?corner.z:corner.x;
                float across=upright?corner.x:corner.y;
                float half=(upright?size.x:size.y)*.5f;
                weathering[n+i]=slate ? new Vector4(corner.x,corner.z,2,n%97) :
                    new Vector4(along,across,1+across/half*.1f,n%97);
            }
            Face(n,n+2,n+3,n+1);Face(n+4,n+5,n+7,n+6);
            Face(n,n+1,n+5,n+4);Face(n+2,n+6,n+7,n+3);
            Face(n,n+4,n+6,n+2);Face(n+1,n+3,n+7,n+5);
        }

        void Wing(float s,bool hunter)
        {
            if(hunter)
            {
                var gum=new Color(.29f,.092f,.084f,0);
                var tooth=new Color(.56f,.68f,.53f,.16f);
                // Recessed mouth and two staggered combs of inward-pointing teeth.
                Oval(new Vector3(0,-.044f,1.58f)*s,new Vector3(.35f,.172f,.131f)*s,gum,20);
                Oval(new Vector3(0,-.044f,1.625f)*s,new Vector3(.336f,.133f,.113f)*s,night,20);
                Vector3 Lip(float u,int row)
                {
                    float curve=Sqrt(Max(0,1-u*u));
                    return new Vector3(u*.331f,-.044f+row*.131f*curve,1.641f+curve*.09f);
                }
                for(int row=-1;row<=1;row+=2)
                    for(int i=-9;i<9;i++) Rod(Lip(i/9f,row)*s,Lip((i+1)/9f,row)*s,.032f*s,.032f*s,gum);
                for(int i=-8;i<=8;i++)
                {
                    float u=i/9f;
                    float curve=Sqrt(1-u*u);
                    for(int row=-1;row<=1;row+=2)
                    {
                        var at=Lip(u,row);
                        Rod(at*s,(at+new Vector3(-.014f*u,-row*curve*R(.035f,.093f),.02f))*s,
                            .016f*s,.001f,tooth,5);
                    }
                }
                for(int side=-1;side<=1;side+=2)
                {
                    for(int i=0;i<5;i++)
                    {
                        var p=new Vector3(side*(.29f+.037f*i),.295f-i*.011f,.63f-.18f*i);
                        Rod(p*s,(p+new Vector3(side*.28f,-.122f,-.15f))*s,.032f,.005f,bone);
                    }
                    Oval(new Vector3(side*.48f,.031f,1.79f)*s,new Vector3(.084f,.069f,.052f)*s,flame);
                    Oval(new Vector3(side*.48f,.032f,1.829f)*s,new Vector3(.023f,.064f,.025f)*s,night);
                }
            }
            // Split leading horns, high swept pectorals and a trailing ribbon tail.
            Oval(zero,new Vector3(.71f,.4f,1.65f)*s,hide,22);
            for(int side=-1;side<=1;side+=2)
            {
                for(int i=0;i<=18;i++)
                {
                    float t=i/18f;
                    float reach=Pow(t,.83f);
                    for(int k=0;k<=9;k++)
                    {
                        float v=k/9f;
                        var p=new Vector3(side*(.32f+2.37f*reach),.25f*Sin(v*PI)*(1-t)+.24f*t*t,
                            1.33f-2.16f*reach-2.35f*v*(1-t)+.41f*Sin(PI*t));
                        int n=points.Count;
                        Vertex(p*s,k==0?shale:k==1&&i%3==0?bone:hide,s*t*t*.62f);
                        if(i>0 && k>0)Face(n-11,n-10,n,n-1);
                    }
                }
                Oval(new Vector3(.49f*side,0,1.19f)*s,new Vector3(.21f,.16f,.65f)*s,night);
                for(int i=0;i<5;i++)
                    Oval(new Vector3(side*(.48f+.025f*i),.131f,1.52f-.174f*i)*s,one*(.076f-i*.011f)*s,
                        hunter?flame:frost,8);
            }
            for(int j=0;j<14;j++)
                Oval(new Vector3(0,.3f-.012f*j,1.1f-.21f*j)*s,new Vector3(.17f,.21f,.11f)*s*(1-j*.05f),shale,7);
            for(int j=0;j<16;j++)
            {
                float r=.19f*(1-j/16f);
                Rod(back*s*(1.27f+j*.24f),back*s*(1.27f+(j+1)*.24f),r*s,(r-.011f)*s,hide,7,s*j*.022f,s*(j+1)*.022f);
            }
        }

        void Lantern(bool beacon)
        {
            Oval(zero,new(.61f,.72f,1.57f),night,18);
            for(int j=0;j<9;j++)
            {
                var axis=Rad(j*2*PI/9);
                var p=axis*.41f;
                for(int i=1;i<=8;i++)
                {
                    var q=axis*(.6f+.19f*Sin(i*.84f))+back*(i*.36f);
                    Rod(p,q,.11f-i*.011f,.102f-i*.011f,hide,6,(i-1)*.032f,i*.032f);
                    p=q;
                }
            }
            if(beacon)
            {
                Rod(up*.46f,up*1.2f+forward,.056f,.032f,shale);
                Oval(up*1.2f+forward,one*.14f,frost);
                var lamp=new GameObject("False light").transform;
                lamp.SetParent(root,false);
                lamp.localPosition=up*1.2f+forward*1.2f;
                decoy=lamp.gameObject.AddComponent<Light>();
                decoy.type=LightType.Spot;
                decoy.range=11;
                decoy.spotAngle=36;
                decoy.color=new Color(.53f,.86f,1);
                decoy.shadows=LightShadows.None;
                decoy.intensity=0;
                for(int i=0;i<29;i++)
                {
                    var p=up*1.2f+forward*(1+i*.15f)+Rad(R(0,2*PI))*R(.01f,.025f*i);
                    Oval(p,one*R(.006f,.018f),frost,5);
                }
            }
            else for(int s=-1;s<2;s+=2)
                for(int j=0;j<3;j++) Oval(new(s*(.22f+j*.076f),.13f-j*.08f,1.46f-j*.083f),
                    new(.06f,.043f,.034f),sign==OceanSign.Veil?flame:frost);
        }

        void Eye()
        {
            // Layered folds follow the curvature of the socket and recede into the dark.
            Oval(back*2.9f,new(12,8,3.28f),night,40);
            for(int row=0;row<5;row++)
            {
                Vector3 Fold(float a)
                {
                    float r=1+row*.136f+.018f*Sin(7*a+row*.3f);
                    return new Vector3(5.78f*r*Cos(a),3.17f*r*Sin(a),.18f-.28f*row+.11f*Cos(5*a));
                }
                for(int k=0;k<64;k++)
                {
                    float a=k*PI/32;
                    float b=(k+1)*PI/32;
                    float w=.24f+row*.068f;
                    Rod(Fold(a),Fold(b),w+.052f*Sin(11*a),w+.052f*Sin(11*b),row==0?shale:hide,9);
                }
            }
            lid=new GameObject("Nictitating membrane").transform;
            lid.SetParent(root,false);
            // The membrane compresses with the iris while the surrounding ridge stays still.
            Oval(zero,new(5.6f,3.1f,1.41f),new(.17f,.27f,.24f,-1),48);
            Oval(new(-.49f,.97f,1.38f),new(.26f,.13f,.065f),frost);
            Oval(new(-.87f,.69f,1.38f),new(.084f,.058f,.046f),frost);
            Bake(lid);
        }

        void Fragments()
        {
            // No central body. Several discontinuous, differently tilted cross sections disappear into fog.
            for(int j=0;j<6;j++)
            {
                Quaternion turn=Quaternion.Euler(R(-52,52),R(-45,45),R(-180,180));
                float r=4+j*2.3f;
                for(int i=0;i<28;i++)
                {
                    float a=i*.094f;
                    var p=turn*Rad(a)*r;
                    var q=turn*Rad(a+.095f)*r;
                    float g=Sin(PI*i/28);
                    Rod(p,q,r*.054f*g,r*.054f*Sin(PI*(i+1)/28),night,9);
                    Rod(p,p*1.34f,.16f*g,.008f,hide);
                    if(i%3==0) Oval(p*.93f,one*.087f,frost,7);
                }
            }
        }

        internal void Draw(float clock,float opacity,float response)
        {
            ink.SetFloat("_Clock",clock);
            ink.SetFloat("_Opacity",Clamp01(opacity));
            if(sign!=OceanSign.Lure) ink.SetFloat("_Opening",response);
            if((int)sign>=(int)OceanSign.Listener) ink.SetFloat("_Gape",response);
            if(decoy)
            {
                decoy.intensity=Clamp01(opacity)*2.7f;
                decoy.transform.localRotation=Quaternion.Euler(15+Sin(clock)*9,18*Cos(clock*.72f),0);
            }
            if(lid) lid.localScale=new(1,Max(.001f,response),1);
        }

        internal void Dispose()
        {
            if(root)
            {
                root.gameObject.SetActive(false);
                Object.Destroy(root.gameObject);
            }
            Object.Destroy(ink);
            foreach(var mesh in owned) Object.Destroy(mesh);
        }
    }
}
