using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Ocean
{
    // Decorative surface scenery. Build the reusable meshes once, then draw
    // only the bands surrounding the viewer without colliders or scene objects.
    internal sealed class OuterIsles : System.IDisposable
    {
        readonly Mesh[] mountains = new Mesh[6], shores = new Mesh[8];
        readonly Mesh menuPass;
        readonly Mesh[] banks=new Mesh[OffshoreBank.Shapes];
        readonly Builder coast=new();
        readonly Material paint = new(Resources.Load<Shader>("OuterIsles"));
        readonly MaterialPropertyBlock block = new();
        static readonly int Island = Shader.PropertyToID("_Island");
        Camera lens;

        internal OuterIsles()
        {
            var kit = new Builder();
            for (int i=0; i<mountains.Length; i++) mountains[i] = kit.Range(i);
            menuPass = kit.Saddle(1);
            for (int i=0; i<shores.Length; i++) shores[i] = i<6 ? kit.Headland(i) : kit.Glacier(i);
        }

        internal static float Passage(float z) => SmoothStep(0,1,InverseLerp(0,1350,z));

        static uint Stamp(int seed, int n, int side)
        {
            uint h = unchecked((uint)(seed ^ n*73856093 ^ side*19349663));
            h = unchecked((h^(h>>16))*0x7feb352du);
            h = unchecked((h^(h>>15))*0x846ca68bu);
            return h^(h>>16);
        }

        // Match the two nearest ridgelines and the islands visible from the
        // launch. Use the real render inputs. A separate floor seed keeps new
        // survey sites, legends and wrecks independent of the photographed trip.
        internal static int BayFromPrint(int source,int weatherStamp,int variation)
        {
            var rng=new System.Random(unchecked(weatherStamp*196613 ^ variation));
            int chosen=~source;
            float best=float.PositiveInfinity;
            for(int i=0;i<4096;i++)
            {
                int candidate=unchecked(rng.Next() ^ (i%2==0?int.MinValue:0));
                if(candidate==source)continue;
                float score=0;
                for(int k=0;k<=1 && score<best;k++)
                for(int sign=-1;sign<=1;sign+=2)
                {
                    uint a=Stamp(source,k,sign),b=Stamp(candidate,k,sign);
                    bool left=Shore(a,k,sign,Vector3.zero,out var there);
                    bool right=Shore(b,k,sign,Vector3.zero,out var here);
                    if(left!=right || left && there.style!=here.style){score+=100;continue;}
                    if(left)
                    {
                        float d=there.size-here.size;
                        score+=(there.position-here.position).sqrMagnitude*(k==0?.00063f:.00011f)+d*d*48;
                    }
                    if((a>>24)%3!=(b>>24)%3)score+=k==0?9:1;
                    score+=Abs((int)((a>>16)&255)-(int)((b>>16)&255))*.006f;
                }
                if(score<best){best=score;chosen=candidate;}
            }
            return chosen;
        }

        // Navigation and rendering must agree even outside the central 90 m
        // of the passage, where the distant coastline follows the viewer.
        internal readonly struct Headland
        {
            internal readonly Vector3 position;
            internal readonly int style;
            internal readonly float size,fade,variation;
            internal Headland(Vector3 at,int art,float width,float opacity,float tint)
            {position=at;style=art;size=width;fade=opacity;variation=tint;}
        }
        internal static bool Shore(int seed,int k,int side,Vector3 eye,out Headland shore)
            =>Shore(Stamp(seed,k,side),k,side,eye,out shore);
        static bool Shore(uint h,int k,int side,Vector3 eye,out Headland shore)
        {
            shore=default;
            if(k!=1 && side==(k%2==0?1:-1) && (h&3)!=0)return false;
            float a=(h&255)/255f,b=((h>>8)&255)/255f,c=((h>>16)&255)/255f;
            float z=(k+.22f+b*.5f)*400;
            float scale=Passage(eye.z*.78f+z*.22f);
            float shoreZ=z+(side>0?80:15);
            float fade=1-SmoothStep(0,1,InverseLerp(780,1140,Abs(shoreZ-eye.z)));
            if(fade<=0)return false;
            int style=k==1 ? (side<0?0:1)
                : k>=7 && (k%3!=0 || side<0) ? 6+(int)(h&1)
                : k%6==3 && side>0 ? 3 : k%6==2 && side<0 ? 4
                : (h&1)==0 ? 1 : (h&2)==0 ? 2 : 5;
            float size=(.78f+.35f*a)*(.79f+scale*.38f);
            float x=eye.x-Clamp(eye.x,-45,45)+side*(128+46*c+size*52);
            shore=new Headland(new Vector3(x,eye.y,shoreZ),style,size,fade,b);
            return true;
        }

        internal void Draw(Transform viewer, OceanRenderer sea)
        {
            if (!lens || lens.transform!=viewer) lens = viewer.GetComponent<Camera>();
            if (!lens || !paint.shader.isSupported) return;
            Vector3 eye = viewer.position;
            float y = sea.Settings.waterLevel;
            if (eye.y<y-1.5f) return;
            float passage = Passage(eye.z);
            float x = eye.x-Clamp(eye.x,-45,45);
            var draw = new RenderParams(paint) { camera=lens, matProps=block, receiveShadows=false,
                shadowCastingMode=ShadowCastingMode.Off, lightProbeUsage=LightProbeUsage.Off };
            if (!sea.HasFloor)
            {
                // Frame the keeper's house and tower to starboard of the menu
                // boat. The menu has no active seabed or expedition seed.
                var yaw=Quaternion.Euler(0,viewer.eulerAngles.y,0);
                Vector3 origin=new(eye.x,y,eye.z);
                void IslandAt(Mesh mesh,float lateral,float forward,Vector3 scale,float turn,bool rock)
                {
                    block.SetVector(Island,new Vector4(rock?1:0,.14f,1,.32f));
                    Graphics.RenderMesh(draw,mesh,0,Matrix4x4.TRS(origin+yaw*new Vector3(lateral,0,forward),
                        yaw*Quaternion.Euler(0,turn,0),scale));
                }
                IslandAt(mountains[1],-308,665,new(186,143,532),-86,false);
                IslandAt(mountains[4],355,811,new(232,181,496),87,false);
                IslandAt(menuPass,81,491,new(102,70,223),72,false);
                IslandAt(shores[1],-89,168,Vector3.one*.52f,14,true);
                IslandAt(shores[2],206,211,Vector3.one*.66f,-35,true);
                float framing=Clamp(lens.aspect/1.778f,.67f,1.34f);
                IslandAt(shores[0],39*framing,93,Vector3.one*.49f,-9,true);
                return;
            }
            int seed = sea.FloorSeed;
            // These islands are fixed in the world, unlike the skyline. Build
            // each profile only once and keep the visible set camera-local.
            int east=OffshoreBank.Column(eye.x),north=FloorToInt(eye.z/OffshoreBank.Span);
            for(int dx=-2;dx<=2;dx++)
            for(int dz=-2;dz<=2;dz++)
            {
                var bank=OffshoreBank.Sector(seed,east+dx,north+dz);
                if(!bank.Exists)continue;
                var p=bank.centre+Vector3.up*y;
                float range=Vector3.Distance(eye,p);
                if(range>=506)continue;
                float visibility=1-SmoothStep(0,1,InverseLerp(390,506,range));
                block.SetVector(Island,new Vector4(1,passage,visibility,bank.turn/360));
                var mesh=banks[bank.shape]??=coast.Bank(bank.shape);
                Graphics.RenderMesh(draw,mesh,0,Matrix4x4.TRS(p,Quaternion.Euler(0,bank.turn,0),new(1,visibility,1)));
            }
            int band = FloorToInt(eye.z/400);
            for (int k=band-5; k<=band+5; k++)
            for (int side=-1; side<=1; side+=2)
            {
                uint h = Stamp(seed,k,side);
                float a = (h&255)/255f, b = ((h>>8)&255)/255f, c = ((h>>16)&255)/255f;
                // Run a range along the passage. Its seaward foothills,
                // divide and far peaks all share one render submission.
                float center = (k+.48f+(b-.5f)*.25f)*400;
                float distance = Abs(center-eye.z);
                if (distance<1840)
                {
                    float relief = Passage(center);
                    float highNorth = SmoothStep(0,1,InverseLerp(1050,2900,center));
                    float peak = (161+167*relief)*(.73f+.39f*c)*(1+.17f*highNorth);
                    float ridgeX = side*(697+58*a);
                    float span = 376+75*b;
                    float visibility = 1-SmoothStep(0,1,InverseLerp(1580,1840,distance));
                    block.SetVector(Island,new Vector4(0,passage,visibility,a));
                    Graphics.RenderMesh(draw,mountains[2*(int)((h>>24)%3)+(k&1)],0,Matrix4x4.TRS(
                        new Vector3(x+ridgeX,y,center),Quaternion.Euler(0,side<0 ? 180 : 0,0),
                        new Vector3(213+22*a,peak,span)));
                }

                // Leave the channel open. The foothills are part of the range
                // so a separate fading pass can't mask them near the water.
                // Shore placement stays independent of the ridgeline.
                if(!Shore(h,k,side,eye,out var head))continue;
                block.SetVector(Island,new Vector4(1,passage,head.fade,b));
                Graphics.RenderMesh(draw,shores[head.style],0,Matrix4x4.TRS(new Vector3(head.position.x,y,head.position.z),
                    Quaternion.Euler(0,side*(18+head.variation*29),0),new Vector3(head.size,head.size*head.fade,head.size)));
            }
        }

        public void Dispose()
        {
            foreach (var m in mountains) Object.Destroy(m);
            Object.Destroy(menuPass);
            foreach (var m in shores) Object.Destroy(m);
            foreach (var m in banks) if(m)Object.Destroy(m);
            Object.Destroy(paint);
        }

        internal sealed class Builder
        {
            readonly List<Vector3> points = new(9600);
            readonly List<Vector2> uv = new(9600);
            readonly List<int> indices = new(42000);
            System.Random rng;
            float Roll(float a,float b) => Lerp(a,b,(float)rng.NextDouble());
            const float Turn = 2*PI;

            // Each surface carries its paint index and relative elevation in UV0.
            void Vertex(Vector3 p, int kind, float height)
            {
                points.Add(p);
                uv.Add(new Vector2(kind,height));
            }

            void Join(int row, int n)
            {
                for (int i=0; i<n; i++)
                {
                    int a = row+i, b = row+(i+1)%n;
                    indices.Add(a); indices.Add(a+n); indices.Add(b);
                    indices.Add(b); indices.Add(a+n); indices.Add(b+n);
                }
            }

            void Cap(int n, Vector3 p, int kind, float height)
            {
                int top = points.Count;
                Vertex(p,kind,height);
                for (int i=0; i<n; i++)
                {
                    indices.Add(top-n+i); indices.Add(top); indices.Add(top-n+(i+1)%n);
                }
            }

            Mesh Finish(string label)
            {
                var mesh = new Mesh { name=label };
                mesh.SetVertices(points);
                mesh.SetUVs(0,uv);
                mesh.SetTriangles(indices,0);
                mesh.RecalculateNormals();
                mesh.UploadMeshData(true);
                points.Clear();
                uv.Clear();
                indices.Clear();
                return mesh;
            }

            // Elevation in hundredths along each spine. Neighbouring bands
            // alternate between odd and even profiles to stagger the summits.
            // UV0 paint IDs on the ranges: 0 rock, -1 far rock, -2 hills, -3 firs, -4 wooded slopes.
            static readonly int[][] Skylines =
            {
                new[] { 0,16,28,34,53,51,68,86,100,92,70,55,53,39,35,17,0 }, // long western shoulder
                new[] { 0,18,29,45,64,81,74,55,43,52,71,94,89,67,39,18,0 }, // two horns and a pass
                new[] { 0,11,18,30,46,53,44,43,64,68,83,87,100,81,46,21,0 }, // sweeping arete
                new[] { 0,19,37,62,89,98,94,75,70,51,32,25,39,30,26,14,0 }, // broken crown
                new[] { 0,15,32,55,48,39,60,82,79,72,90,64,45,41,30,22,0 }, // glacial cirque
                new[] { 0,17,33,41,63,59,77,100,86,62,45,42,56,65,49,21,0 }  // saddle
            };

            // A grid from the back slope across the crest to the sea. Every
            // cross section descends into the water, with no folded skirts.
            void Ridge(int profile, int kind, Vector3 center, Vector3 extent, int steps, int rows)
            {
                int[] skyline = Skylines[profile];
                int first = points.Count;
                float phase = Roll(0,Turn);
                for (int i=0; i<=steps; i++)
                {
                    float u = i*2f/steps-1;
                    float section = (u+1)*.5f*(skyline.Length-1);
                    int k = Min((int)section,skyline.Length-2);
                    float blend = section-k;
                    // Ease over shoulders without rounding off the main peaks.
                    float altitude = Lerp(skyline[k],skyline[k+1],
                        Lerp(blend,SmoothStep(0,1,blend),kind<=-2?.52f:.24f))*.01f;
                    float edge = Clamp01((1-Abs(u))*5);
                    float nick = (.027f*Sin(32*u+phase)+.013f*Cos(54*u)+Roll(-.021f,.021f))*edge;
                    float top = altitude+nick*(kind<=-2?.32f:.78f);
                    float spine = .126f*Sin(5*u+phase)+.063f*Sin(11*u)+nick*.36f;
                    float spur = .63f*Sin(13*u+phase)+.28f*Sin(29*u-phase)+.17f*Sin(48*u);
                    float lean = .129f*Sin(2*u+phase)+.043f*Sin(6*u);
                    float ravine = Sin(23*u+phase)+.57f*Sin(37*u-phase);
                    float shoulder = .47f+.12f*Sin(7*u+phase)+.06f*spur;
                    for (int j=-rows; j<=rows; j++)
                    {
                        float t = (float)j/rows;
                        float f = Abs(t);
                        float midway = 4*f*(1-f);
                        // Lobes widen below rocky spurs, pinching the snow gullies.
                        float depth = t+spine*(1-f)+Sign(t)*.072f*spur*midway;
                        // Bend the contours in depth order so neighbouring
                        // strips cannot double back through one another.
                        float sweep = depth*depth;
                        float cross = u+lean*sweep+.039f*Sin(5*depth+phase);
                        float bench = Max(0,1-Abs(f-shoulder)*4);
                        float flutes = .061f*spur+.046f*ravine+.042f*Sin(u*15+9*t+phase);
                        float carve = flutes+.033f*Sin(53*u+6*t-phase)+Roll(-.019f,.019f);
                        float relief = kind<=-2 ? .46f*carve+.056f*bench : .83f*carve-.044f+.078f*bench;
                        float rise = top*(1-f+midway*relief);
                        var p = center+Vector3.Scale(extent,new Vector3(depth,rise-.055f,cross));
                        Vertex(p,kind,rise);
                    }
                }

                // Columns run across the ridge. Alternate the diagonal so the
                // triangular planes follow the fall of the rock on both faces.
                int column = 2*rows+1;
                for (int i=0; i<steps; i++)
                for (int j=0; j<column-1; j++)
                {
                    int a = first+i*column+j, b = a+column;
                    if ((i+j)%2==0)
                    {
                        indices.Add(a); indices.Add(b); indices.Add(a+1);
                        indices.Add(b); indices.Add(b+1); indices.Add(a+1);
                    }
                    else
                    {
                        indices.Add(a); indices.Add(b); indices.Add(b+1);
                        indices.Add(a); indices.Add(b+1); indices.Add(a+1);
                    }
                }

                // Small grouped conifers break the outline of the lowest ridge.
                if (kind!=-2) return;
                for (int line=0; line<2; line++)
                for (int i=5; i<steps-5; i++)
                {
                    if (Sin(i*.54f+phase+line*3)<(line==0 ? -.34f : .17f)) continue;
                    int baseIndex = first+i*column+rows-line*2;
                    var a = points[baseIndex];
                    var b = points[baseIndex+column];
                    for (int j=0; j<3; j++)
                    {
                        Vector3 root = Vector3.Lerp(a,b,(j+Roll(.06f,.94f))/3);
                        if (root.y<.019f) continue;
                        float size = Roll(.014f,.048f);
                        root.y -= .008f;
                        // Offset the upper skirt on the taller pines.
                        int tiers = size>.032f ? 2 : 1;
                        for (int tier=0; tier<tiers; tier++)
                        {
                            float width = size*(1-.3f*tier);
                            for (int k=0; k<5; k++)
                            {
                                float angle = k*Turn/5+tier;
                                Vertex(root+new Vector3(.3f*width*Cos(angle),size*.36f*tier,.18f*width*Sin(angle)),-3,0);
                            }
                            Cap(5,root+Vector3.up*size*(tiers==1 || tier==1 ? 1 : .75f),-3,1);
                        }
                    }
                }
            }

            internal Mesh Saddle(int id)
            {
                rng = new System.Random(319+id*71);
                Ridge(id*2+1,-1,Vector3.zero,Vector3.one,48,6);
                return Finish("Far pass "+id);
            }

            internal Mesh Range(int id)
            {
                rng = new System.Random(539+id*389);
                Ridge((id+3)%6,-1,new Vector3(1.54f,0,.53f),new Vector3(1.24f,1.18f,1.17f),80,10);
                Ridge(id,0,Vector3.zero,Vector3.one,96,16);
                Ridge((id+2)%6,-2,new Vector3(-1.13f,0,-.28f),new Vector3(.43f,.235f,.71f),64,5);
                // Offset the shoulders along the coast to link the low wooded
                // spurs with the rock faces without covering the boat route.
                Ridge((id+5)%6,-4,new Vector3(-.72f,0,.21f),new Vector3(.58f,.37f,.84f),48,6);
                return Finish("Coastal range "+id);
            }

            void Spire(Vector3 p, float r, float top, float height, int kind, int n=9)
            {
                int row = points.Count;
                for (int j=0; j<2; j++)
                for (int i=0; i<n; i++)
                {
                    float angle = Turn*i/n;
                    float w = j==0 ? r : top;
                    Vertex(p+new Vector3(w*Cos(angle),j*height,w*Sin(angle)),kind,j);
                }
                Join(row,n);
                Cap(n,p+Vector3.up*height,kind,1);
            }

            void Fir(Vector3 p, float h)
            {
                // Deep, tiered boughs with uneven skirts and a windward lean.
                float sway = .068f*Sin(p.x*.31f+p.z);
                Spire(p-Vector3.up*Max(3,h*.31f),h*.052f,h*.034f,Max(3,h*.31f)+h*.45f,Cedar,5);
                for (int tier=0; tier<3; tier++)
                {
                    for (int i=0; i<8; i++)
                    {
                        float angle = Turn*i/8+tier;
                        float width = (.285f-.062f*tier)*Roll(.77f,1.14f);
                        Vertex(p+h*new Vector3(width*Cos(angle)+sway*tier*.26f,.145f+.232f*tier+Roll(-.06f,.06f),width*Sin(angle)),3,.21f*tier);
                    }
                    Cap(8,p+new Vector3(sway*(.48f+.26f*tier),.59f+.23f*tier,0)*h,3,.65f+.17f*tier);
                }
            }

            // Keep the tower, timberwork and pennant in the headland mesh. The
            // tiny fittings read as bands of colour at sailing distance.
            const int Rock=1, Ivory=4, Red=5, Glass=6, Iron=7, Brass=10, Cedar=11, Teal=12, Flag=13;

            internal Mesh Bank(int form)
            {
                rng=new System.Random(8321+form*3217);
                const int n=104;
                float height=6.4f+form%3*3.5f+Roll(0,1.7f);
                int row=points.Count;
                for(int ring=0;ring<10;ring++)
                {
                    float t=ring switch{0=>-3/height,1=>0,2=>.09f,3=>.17f,4=>.26f,
                        5=>.52f,6=>.68f,7=>.84f,8=>.975f,_=>1};
                    float width=ring switch{0=>1.12f,1=>1,2=>.96f,3=>.83f,4=>.79f,
                        5=>.72f,6=>.74f,7=>.64f,8=>.51f,_=>.32f};
                    for(int j=0;j<n;j++)
                    {
                        float a=j*Turn/n;
                        float strata=Sin(a*4+form)*.52f+.32f*Sin(a*8-form)+Roll(-.24f,.24f);
                        float fold=.12f*Cos(a*3-form)+.075f*Sin(a*7+form)+.04f*Cos(a*16);
                        float r=OffshoreBank.Radius(form,a)*width*(ring>1?1+.079f*strata+fold*t:1);
                        float shoulder=Sin(a+form)*.31f+fold;
                        float rise=ring is >1 and <10 ? t*(1+shoulder*Sin(t*1.72f)*(ring==9?.13f:1)) : t;
                        float y=height*(rise+(ring is >1 and <9?.083f*strata:0));
                        Vertex(new Vector3(Cos(a)*r,y,Sin(a)*r),Rock,t);
                    }
                    if(ring>0)Join(row+(ring-1)*n,n);
                }
                Cap(n,new Vector3(0,height,0),Rock,1);
                // Stagger vertical seams, headlands and green ledges. Each
                // foot overlaps the rock and stays within the keel clearance.
                for(int i=0;i<45;i++)
                {
                    float a=i*Turn/45+Roll(-.043f,.043f);
                    float radius=OffshoreBank.Radius(form,a);
                    float high=height*(.5f+.32f*Sin(a*3-form)+.095f*Cos(a*7));
                    float size=Roll(1.28f,3.53f);
                    float inset=size*1.01f+Roll(-.18f,.65f);
                    Bluff((radius-inset)*Cos(a),(radius-inset)*Sin(a),size,Max(.72f,high*Roll(.38f,1.04f)));
                }
                // Roots and the lantern's stone footing are sunk into the cap.
                bool beacon=form%3==0;
                for(int i=0;i<(beacon?12:29);i++)
                {
                    float a=Roll(0,Turn),d=Roll(beacon?.27f:.03f,.48f)*OffshoreBank.Radius(form,a);
                    float top=height*(1+Sin(a+form)*.24f*InverseLerp(.3f,.48f,d/OffshoreBank.Radius(form,a)));
                    Fir(new Vector3(d*Cos(a),top-.44f,d*Sin(a)),Roll(2.1f,5.8f));
                }
                if(beacon)
                {
                    var p=new Vector3(0,height-.52f,0);
                    Spire(p,2.25f,1.91f,.93f,Rock,24);
                    Spire(p+Vector3.up*.84f,1.58f,1.19f,3.8f,Ivory,28);
                    Spire(p+Vector3.up*4.6f,1.21f,1.02f,1.8f,Red,28);
                    Spire(p+Vector3.up*6.36f,1.04f,.96f,1.24f,Ivory,28);
                    Spire(p+Vector3.up*7.56f,1.51f,1.54f,.23f,Iron,28);
                    Spire(p+Vector3.up*7.79f,.86f,.86f,1.24f,Glass,16);
                    for(int k=0;k<10;k++)
                    {
                        float a=Turn*k/10;
                        Spire(p+new Vector3(.86f*Cos(a),7.77f,.86f*Sin(a)),.052f,.052f,1.31f,Iron);
                    }
                    Spire(p+Vector3.up*9,1.1f,.18f,.85f,Teal,24);
                    Spire(p+Vector3.up*9.77f,.17f,.046f,.67f,Brass);
                }
                return Finish("Outer bank "+form);
            }

            void Panel(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int kind, float u=0, float v=1)
            {
                int i = points.Count;
                Vertex(a,kind,u); Vertex(b,kind,u); Vertex(c,kind,v); Vertex(d,kind,v);
                indices.Add(i); indices.Add(i+1); indices.Add(i+2);
                indices.Add(i+2); indices.Add(i+1); indices.Add(i+3);
            }

            void Beam(Vector3 a, Vector3 b, float radius, int kind)
            {
                var axis = (b-a).normalized;
                var across = Vector3.Cross(axis,Abs(axis.y)>.95f ? Vector3.right : Vector3.up).normalized*radius;
                var up = Vector3.Cross(across,axis);
                int row = points.Count;
                for (int end=0; end<2; end++)
                {
                    var p = end==0 ? a : b;
                    Vertex(p+across+up,kind,end);
                    Vertex(p-across+up,kind,end);
                    Vertex(p-across-up,kind,end);
                    Vertex(p+across-up,kind,end);
                }
                Join(row,4);
            }

            static Vector3 Radial(float angle) => new(Cos(angle),0,Sin(angle));

            void Light(Vector3 p)
            {
                Vector3 At(float y) => p+Vector3.up*y;

                Spire(p,9.2f,8,4,Rock,16);
                Spire(At(3.2f),8,7.65f,.9f,Iron,16);
                Spire(At(4),6.8f,6,7.8f,Ivory,16);
                Spire(At(11.8f),6,5.36f,6.2f,Red,16);
                Spire(At(18),5.36f,4.65f,6.8f,Ivory,16);
                for (int i=0; i<4; i++)
                {
                    var outwards = Radial(i*Turn/4);
                    var across = Vector3.Cross(outwards,Vector3.up)*1.26f;
                    for (int floor=0; floor<2; floor++)
                    {
                        var sill = At(6.3f+13.3f*floor)+outwards*(6.75f-floor*1.39f);
                        var top = sill+Vector3.up*3.4f-outwards*.34f;
                        Panel(sill-across,sill+across,top-across,top+across,Iron);
                        var low = sill+Vector3.up*.5f+outwards*.07f;
                        var high = top-Vector3.up*.5f+outwards*.16f;
                        Panel(low-.6f*across,low+.6f*across,high-.6f*across,high+.6f*across,Glass,.1f,.1f);
                    }
                }

                // Rolled flashing at the masonry courses and projecting sash frames.
                foreach(var y in new[]{4.2f,11.73f,17.95f,23.54f})
                {
                    float r=7.26f-y*.104f;
                    Spire(At(y),r+.32f,r+.26f,.24f,Iron,24);
                    Spire(At(y+.24f),r+.28f,r+.19f,.18f,Brass,24);
                }
                for(int i=0;i<4;i++)
                for(int j=0;j<2;j++)
                {
                    var d=Radial(i*Turn/4);
                    var side=Vector3.Cross(d,Vector3.up);
                    var sill=At(6.3f+j*13.3f)+d*(6.99f-1.39f*j);
                    var high=sill+Vector3.up*3.4f-d*.34f;
                    Beam(sill-side*1.47f,sill+side*1.47f,.21f,Brass);
                    Beam(sill,high,.09f,Iron);
                    var mid=(sill+high)*.5f;
                    Beam(mid-side,mid+side,.11f,Iron);
                    for(int k=-1;k<=1;k+=2)
                    {
                        Beam(high+side*k*1.28f,high+Vector3.up*.79f,.21f,Red);
                        Beam(high+side*k*1.2f,sill+side*k*1.2f,.14f,Cedar);
                    }
                }
                // Bell-shaped corbels, a brass gallery lip and an open rail.
                Spire(At(23.8f),5.1f,7.45f,1.72f,Iron,12);
                Spire(At(25.52f),7.45f,7.45f,.68f,Brass,12);
                for (int i=0; i<12; i++)
                {
                    var post = At(26.2f)+Radial(i*Turn/12)*6.9f;
                    var next = At(26.2f)+Radial((i+1)*Turn/12)*6.9f;
                    var d=Radial(i*Turn/12);
                    Beam(At(22.2f)+d*4.82f,post-Vector3.up*.89f,.26f,Iron);
                    Beam(post+Vector3.up*.81f,next+Vector3.up*.81f,.105f,Brass);
                    Spire(post+Vector3.up*1.8f,.34f,.22f,.46f,Brass,8);
                    Spire(post,.26f,.22f,1.85f,Iron,5);
                    Beam(post+Vector3.up*1.78f,next+Vector3.up*1.78f,.22f,Cedar);
                }
                Spire(At(26.2f),4.2f,4.2f,6.1f,Glass,8);
                Spire(At(26.2f),4.9f,4.55f,1,Iron,8);
                Spire(At(31.55f),4.48f,4.95f,.75f,Brass,8);
                for (int i=0; i<8; i++)
                    Spire(At(27)+Radial(i*Turn/8)*4.15f,.38f,.36f,5.1f,Iron,5);

                Spire(At(32.3f),6.4f,6.4f,.72f,Iron,16);
                Spire(At(33.02f),6.4f,3.2f,1.38f,Red,16);
                Spire(At(34.4f),3.2f,1.05f,3.7f,Red,16);
                for(int i=0;i<8;i++)
                {
                    var d=Radial(i*Turn/8);
                    Beam(At(33)+d*6.39f,At(34.46f)+d*3.23f,.15f,Brass);
                    Beam(At(34.46f)+d*3.23f,At(37.9f)+d*1.16f,.14f,Brass);
                    Beam(At(29.27f)+d*4.23f,At(29.27f)+Radial((i+1)*Turn/8)*4.23f,.115f,Iron);
                }
                Spire(At(37.4f),.53f,.28f,6.9f,Cedar,8);
                Spire(At(37.6f),1.63f,1.21f,1,Brass,12);
                Spire(At(43.2f),.4f,1.06f,1.1f,Teal);
                Spire(At(44.3f),1.06f,.05f,1.36f,Teal);

                // Two strips share the crease and split at the trailing edge.
                Vector3 Silk(float t, int row)
                {
                    float notch = row==0 ? Max(0,t-.67f)*10 : 0;
                    return At(41.16f+row*(1.97f-.65f*t)+.38f*Sin(t*6))
                        +new Vector3(12.3f*t-notch,0,.65f*Sin(t*7));
                }
                for (int j=0; j<8; j++)
                for (int row=-1; row<1; row++)
                {
                    float a = j/8f, b = (j+1)/8f;
                    Panel(Silk(a,row),Silk(a,row+1),Silk(b,row),Silk(b,row+1),Flag,a,b);
                }
            }

            void KeeperHouse(Vector3 p)
            {
                // Steep swept eaves, a short iron flue and warm lit sashes.
                Vector3 P(float x, float y, float z) => p+new Vector3(x,y,z);
                for (int side=-1; side<=1; side+=2)
                {
                    int z = side*5, x = side*7;
                    Panel(P(-7,-3,z),P(7,-3,z),P(-7,7,z),P(7,7,z),Cedar);
                    Panel(P(x,-3,-5),P(x,-3,5),P(x,7,-5),P(x,7,5),Cedar);
                    int gable = points.Count;
                    Vertex(P(x,7,-5),Cedar,1);
                    Vertex(P(x,11.6f,0),Cedar,1);
                    Vertex(P(x,7,5),Cedar,1);
                    indices.Add(gable); indices.Add(gable+1); indices.Add(gable+2);
                    for (int bay=-1; bay<=1; bay+=2)
                    {
                        float u = bay*3.45f, face = z+side*.16f;
                        Panel(P(u-1.8f,2,face),P(u+1.8f,2,face),P(u-1.8f,5,face),P(u+1.8f,5,face),Glass,.1f,.1f);
                        Beam(P(u,1.8f,face),P(u,5.1f,face),.21f,Cedar);
                        Beam(P(u-2,1.9f,face),P(u+2,1.9f,face),.22f,Brass);
                        Beam(P(x,-2,bay*5),P(x,7,bay*5),.54f,Iron);
                    }
                    float front=z+side*.31f;
                    Panel(P(-1.32f,-2,front),P(1.32f,-2,front),P(-1.32f,4.69f,front),P(1.32f,4.69f,front),Iron);
                    Panel(P(-.91f,2.61f,front+side*.09f),P(.91f,2.61f,front+side*.09f),
                          P(-.91f,4.15f,front+side*.09f),P(.91f,4.15f,front+side*.09f),Glass);
                    Beam(P(-1.58f,4.75f,front),P(1.58f,4.75f,front),.25f,Brass);
                    Beam(P(-7,.62f,z),P(7,.62f,z),.29f,Iron);
                    Beam(P(x,6.98f,0),P(x,11.62f,0),.26f,Iron);
                    for(int j=-1;j<=1;j+=2)
                    {
                        float u=j*3.45f;
                        Beam(P(u-1.82f,3.6f,front),P(u+1.82f,3.6f,front),.13f,Iron);
                        Beam(P(u-2,5.2f,front),P(u+2,5.2f,front),.22f,Ivory);
                        Beam(P(j*5.93f,1.91f,front),P(j*5.93f,5.06f,front),.44f,Teal);
                        Beam(P(x,7,j*4.9f),P(x,10,0),.22f,Iron);
                    }
                    float g=x+side*.18f;
                    Panel(P(g,2,-2),P(g,2,2),P(g,5,-2),P(g,5,2),Glass);
                    Beam(P(g,2,0),P(g,5,0),.18f,Iron);
                    Beam(P(g,3.5f,-2),P(g,3.5f,2),.15f,Iron);
                    Beam(P(g,1.88f,-2.4f),P(g,1.88f,2.4f),.23f,Brass);
                    for(int j=-3;j<=3;j++)
                    {
                        float u=j*2.47f;
                        Beam(P(u,12,0),P(u,7.44f,side*4.55f),.125f,Iron);
                        Beam(P(u,7.44f,side*4.55f),P(u,5.96f,side*7.1f),.125f,Iron);
                    }
                    float eave = side*7.1f;
                    Panel(P(-8.3f,5.9f,eave),P(8.3f,5.9f,eave),P(-8.3f,7.4f,side*4.5f),P(8.3f,7.4f,side*4.5f),Teal);
                    Panel(P(-8.3f,7.4f,side*4.5f),P(8.3f,7.4f,side*4.5f),P(-8.3f,12,0),P(8.3f,12,0),Teal);
                    Beam(P(-8.5f,5.9f,eave),P(8.5f,5.9f,eave),.43f,Cedar);
                    Beam(P(side*8.3f,5.9f,-7.1f),P(side*8.3f,7.4f,-4.5f),.37f,Brass);
                    Beam(P(side*8.3f,7.4f,-4.5f),P(side*8.3f,12,0),.37f,Brass);
                    Beam(P(side*8.3f,12,0),P(side*8.3f,7.4f,4.5f),.37f,Brass);
                    Beam(P(side*8.3f,7.4f,4.5f),P(side*8.3f,5.9f,7.1f),.37f,Brass);
                }
                Beam(P(-8.6f,12,0),P(8.6f,12,0),.48f,Brass);
                Spire(P(-4,7,-2),1.12f,.91f,7.2f,Iron,8);
                Spire(P(-4,13.7f,-2),1.28f,1.28f,1,Brass,8);
            }

            // Stepped rock faces overlap the foot of a bluff. Work from the
            // existing rings so every spur follows its parent cliff.
            void Ledges(int first, int sides, Vector3 center, float r, float h, float phase, bool falls)
            {
                const int n = 7;
                for (int i=0; i<sides; i++)
                {
                    float u = i*Turn/sides;
                    float beat = Sin(phase+u*3)+.5f*Cos(u*7);
                    if (beat<-.68f || (falls && Abs(Cos(u))<.39f)) continue;
                    float peak = h*(.26f+.28f*beat+.18f*Sin(5*u+phase));
                    if (peak<3) continue;
                    float width = r*(.126f+.048f*Sin(u*8));
                    var foot = points[first+sides+i]-center;
                    var lip = points[first+3*sides+i]-center;
                    int row = points.Count;
                    for (int j=0; j<5; j++)
                    {
                        float t = j switch { 0=>-5/peak, 1=>.26f, 2=>.84f, 3=>.96f, _=>1 };
                        float scale = j switch { 0=>1.5f, 1=>1.16f, 2=>1, 3=>.89f, _=>.62f };
                        var spine = center+Vector3.Lerp(foot,lip,Clamp01(t*peak/h)*1.5f);
                        for (int k=0; k<n; k++)
                        {
                            float a = Turn*k/n+phase;
                            float w = width*scale*(1+.2f*Sin(a*3+u));
                            var v = spine+Radial(a)*w;
                            v.y = peak*t+w*(.13f*Cos(a+u)+.09f*Sin(3*a));
                            Vertex(v,Rock,j==4?.94f:Max(0,t)*.8f);
                        }
                        if (j>0) Join(row+(j-1)*n,n);
                    }
                    var crown = points[^1]+points[^(1+n/2)];
                    Cap(n,crown*.5f+Vector3.up*(.04f*width),Rock,.97f);
                }
            }

            void Bluff(float x, float z, float r, float h, int trees=0, bool tower=false)
            {
                const int n=21;
                bool falls = r>=58 && h>70;
                float phase = Roll(0,Turn);
                int row = points.Count;
                for (int j=0; j<7; j++)
                {
                    float w = j switch { 0=>1.23f, 1=>1.07f, 2=>.83f, 3=>.75f, 4=>.79f, 5=>.68f, _=>.41f };
                    float t = j switch { 0=>-8f/h, 1=>.12f, 2=>.29f, 3=>.63f, 4=>.84f, 5=>.94f, _=>.988f };
                    for (int i=0; i<n; i++)
                    {
                        float u = Turn*i/n;
                        float radius = r*w*(1+.13f*Sin(3*u+phase)+.067f*Sin(8*u+phase)+Roll(-.03f,.03f));
                        float y = h*t+(j==0 ? 0 : h*(.06f*Sin(3*u+phase)+Roll(-.037f,.037f))*(j==6?.16f:1));
                        float dx = radius*Cos(u), dz = radius*Sin(u)*.81f;
                        if (falls)
                        {
                            float bed = 1-SmoothStep(0,1,InverseLerp(8,23,Abs(dx)));
                            float bank = j switch { 0=>49, 1=>43, 2=>39, 3=>36, 4=>35, 5=>32, _=>18 };
                            dz = Lerp(dz,Sign(dz)*bank,bed);
                            if (j>=4) y = Lerp(y,h*t,bed);
                        }
                        Vertex(new Vector3(x+dx,y,z+dz),Rock,t);
                    }
                    if (j>0) Join(row+(j-1)*n,n);
                }
                Cap(n,new Vector3(x,h,z),1,1);
                if (r>=29) Ledges(row,n,new Vector3(x,0,z),r,h,phase,falls);
                if (tower)
                {
                    Light(new Vector3(x,h-1.4f,z));
                    KeeperHouse(new Vector3(x-18,h-.8f,z-5));
                }
                for (int i=0; i<trees; i++)
                {
                    float u = Roll(0,Turn), d = Roll(.04f,.52f);
                    if (tower && d*r<9) continue;
                    float dx = d*r*Cos(u), dz = d*r*.81f*Sin(u);
                    // Move trees away from the gallery, roof and river inlet.
                    if (tower && (dz<0 || (dx<-7 && dz<5))) dz = Abs(dz)+5;
                    if (falls && Abs(dx)<8 && Abs(dz)>10) dx += Sign(dx)*8;
                    float distance = Sqrt(dx*dx+dz*dz/(.81f*.81f))/r;
                    float root = h*(.974f-.17f*Clamp01((distance-.29f)/.44f));
                    Fir(new Vector3(x+dx,root,z+dz),Roll(6,19));
                }
            }

            void Bridge(float width, float height, float thickness)
            {
                const int n=16, steps=35;
                int row = points.Count;
                for (int j=0; j<=steps; j++)
                {
                    float u = PI*j/steps;
                    Vector3 center = new(width*Cos(u),height*Sin(u)-6,6*Sin(3*u));
                    Vector3 outward = new Vector3(height*Cos(u),width*Sin(u),0).normalized;
                    float size = thickness*(1+.32f*Cos(2*u)+.12f*Sin(9*u)+.085f*Cos(17*u));
                    for (int i=0; i<n; i++)
                    {
                        float a = Turn*i/n;
                        var point = center+size*(outward*Cos(a)+Vector3.forward*Sin(a))*(1+.09f*Sin(5*a)+Roll(-.09f,.09f));
                        Vertex(point,1,point.y/(height+thickness*.56f));
                    }
                    if (j>0) Join(row+(j-1)*n,n);
                }
            }

            // One of the two arches marks the old passage with a hanging
            // harbour lantern. The ends of its cable seat inside the rock.
            void PassageLamp(float width, float height)
            {
                Vector3 Hanger(float t) => new(width*.69f*t,height*(.585f+.125f*t*t),-4+5*t*t);
                for (int i=-6; i<6; i++)
                    Beam(Hanger(i/6f),Hanger((i+1)/6f),.39f,Cedar);
                var hook = Hanger(0);
                Spire(hook-Vector3.up*4,.52f,.52f,4,Iron,6);
                Spire(hook-Vector3.up,1.12f,1.12f,1.7f,Brass,8);
                var bottom = hook-Vector3.up*12;
                Spire(bottom-Vector3.up*2,.48f,2.9f,2,Iron,8);
                Spire(bottom,3.4f,3.45f,.86f,Brass,8);
                Spire(bottom+Vector3.up*.86f,2.52f,3.12f,5.64f,Glass,6);
                for (int i=0; i<6; i++)
                {
                    var side = Radial(Turn*i/6);
                    Beam(bottom+side*2.55f+Vector3.up*.7f,bottom+side*3.2f+Vector3.up*6.9f,.32f,Iron);
                }
                Spire(bottom+Vector3.up*6.5f,4,4,.8f,Brass,8);
                Spire(bottom+Vector3.up*7.3f,4,.75f,2.14f,Teal,8);
            }

            void Cascade(float h, int side)
            {
                // A lip, a broad fall and a thinner side ribbon. The water
                // clears the outcrop at the tide line, even on the high cliffs.
                for (int strand=0; strand<3; strand++)
                {
                    float offset = strand==0 ? -1.45f : strand==1 ? 4.3f : -6.1f;
                    float width = strand==0 ? 3.72f : strand==1 ? 1.32f : .57f;
                    int row = points.Count;
                    for (int j=0; j<=16; j++)
                    {
                        float t = j/16f;
                        float lip = Min(t*6,1);
                        float drop = Max(0,(t-.1667f)*1.2f);
                        float z = 15+20*lip+17*drop+4*drop*drop;
                        float y = h*(1-.047f*lip*lip-.967f*drop*drop);
                        float spread = width*(1-.12f*Sin(t*PI)+.65f*Pow(t,7));
                        float x = offset*(.72f+.34f*t)+.58f*Sin(6*t);
                        Vertex(new Vector3(x-spread,y,side*z),8,t);
                        Vertex(new Vector3(x+spread,y,side*(z+.61f)),8,t);
                        if (j==0) continue;
                        int a = row+(j-1)*2;
                        indices.Add(a); indices.Add(a+1); indices.Add(a+2);
                        indices.Add(a+1); indices.Add(a+3); indices.Add(a+2);
                    }
                }
            }

            internal Mesh Glacier(int id)
            {
                rng = new System.Random(903+id);
                for (int j=0; j<23; j++)
                {
                    float x = Roll(-94,94), z = Roll(-38,38);
                    float size = 1-Abs(x)/124;
                    float h = j==0 ? 86 : Roll(12,82)*size;
                    float r = Roll(13,33), tilt = Roll(-.42f,.42f);
                    float angle = Roll(0,Turn);
                    int start = points.Count;
                    const int n = 11;
                    for (int ring=0; ring<4; ring++)
                    {
                        float t = ring switch { 0=>-9/h, 1=>.18f, 2=>.61f, _=>.9f };
                        float width = ring switch { 0=>1.27f, 1=>1f, 2=>.72f, _=>.43f };
                        for (int i=0; i<n; i++)
                        {
                            float u = i*Turn/n;
                            float outcrop = r*width*(1+.19f*Sin(3*u+angle)+Roll(-.09f,.09f));
                            float v = t+Max(t,0)*(.19f*Cos(u+angle)+Roll(-.06f,.06f));
                            Vertex(new Vector3(x+outcrop*Cos(u)+tilt*t*h,v*h,z+outcrop*Sin(u)),9,v);
                        }
                        if (ring>0) Join(start+(ring-1)*n,n);
                    }
                    Cap(n,new Vector3(x+tilt*h,h,z),9,1);
                }
                return Finish("Calving ice "+id);
            }

            internal Mesh Headland(int id)
            {
                rng = new System.Random(1049+id*547);
                if (id==3 || id==4)
                {
                    bool high = id==4;
                    float width = high ? 54 : 43, height = high ? 114 : 76;
                    Bridge(width,height,high?24:18);
                    if (high) PassageLamp(width,height);
                    for (int side=-1; side<=1; side+=2)
                    {
                        Bluff(side*(high?59:49),0,32,side==1?47:24,5);
                        Bluff(side*81,5,16,Roll(12,31));
                    }
                }
                else
                {
                    float h = id switch { 0=>38, 1=>53, 2=>79, _=>108 };
                    Bluff(0,0,58,h,43,id==0);
                    if (id==5 || id==2)
                    {
                        Cascade(h,-1);
                        Cascade(h,1);
                    }
                    for (int side=-1; side<=1; side+=2)
                    {
                        Bluff(46*side,Roll(-12,12),35,h*Roll(.37f,.81f),21);
                        Bluff(74*side,10,18,h*.28f,5);
                    }
                }
                for (int i=0; i<9; i++)
                {
                    float side = i%2==0 ? 1 : -1;
                    Bluff(side*Roll(39,108),Roll(-39,39),Roll(7,17),Roll(4,20));
                }
                return Finish("Windward headland "+id);
            }
        }
    }
}
