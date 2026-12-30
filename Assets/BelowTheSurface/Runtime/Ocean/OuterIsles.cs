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
        static readonly string[] headlands = { "KeeperPoint", "WestWood", "Cascade", "GullArch",
            "LanternArch", "HighFalls", "Seracs", "IceWall" };
        readonly Mesh[] banks=new Mesh[OffshoreBank.Shapes];
        readonly Material paint = new(Resources.Load<Shader>("OuterIsles"));
        readonly MaterialPropertyBlock block = new();
        static readonly int Island = Shader.PropertyToID("_Island");
        Camera lens;

        internal OuterIsles()
        {
            paint.SetTexture("_Estuary",Resources.Load<Texture2D>("Haven/Soundings/Estuary"));
            for (int i=0; i<mountains.Length; i++) mountains[i] = CoastMesh.Load("Divide"+i);
            menuPass = CoastMesh.Load("TarnPass");
            for (int i=0; i<shores.Length; i++) shores[i] = CoastMesh.Load(headlands[i]);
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
            // Keep the western waterfall and the keeper on opposite shoulders
            // of the home channel. Sight-taking and drawing share this layout.
            bool falls=k==0 && side<0;
            bool keeper=k==1 && side<0;
            if(falls)shoreZ=50+33*b;
            if(keeper)shoreZ=312+24*b;
            float fade=1-SmoothStep(0,1,InverseLerp(780,1140,Abs(shoreZ-eye.z)));
            if(fade<=0)return false;
            int style=k==1 ? (side<0?0:1)
                : k>=7 && (k%3!=0 || side<0) ? 6+(int)(h&1)
                : k%6==3 && side>0 ? 3 : k%6==2 && side<0 ? 4
                : (h&1)==0 ? 1 : (h&2)==0 ? 2 : 5;
            float size=(.78f+.35f*a)*(.79f+scale*.38f);
            float x=eye.x-Clamp(eye.x,-45,45)+side*(128+46*c+size*52);
            if(falls){x=eye.x-Clamp(eye.x,-45,45)-335-32*c;style=2;size=1.08f+.14f*a;}
            if(keeper)
            {
                // The keeper is a distant bearing. Keep the full headland
                // outside the graveyard as the boat sails up the chart.
                float clearance=1-SmoothStep(0,1,InverseLerp(68,310,Abs(shoreZ-eye.z)));
                x=eye.x-Lerp(Clamp(eye.x,-45,45)+21+10*c,214,clearance);
                size=.81f+.08f*a;
            }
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
                    block.SetVector(Island,new Vector4(rock?2:0,.14f,1,.32f));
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
                var mesh=banks[bank.shape]??=CoastMesh.Load("Skerry"+bank.shape);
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
                var shore=shores[head.style];
                block.SetVector(Island,new Vector4(2,passage,head.fade,b));
                Graphics.RenderMesh(draw,shore,0,Matrix4x4.TRS(new Vector3(head.position.x,y,head.position.z),
                    Quaternion.Euler(0,k==0 && side<0?-69:side*(18+head.variation*29),0),
                    new Vector3(head.size*(k==0 && side<0?1.12f:1.06f),head.size*head.fade*(head.style==2?.79f:1),head.size)));
            }
        }

        // Only the material is private. The menu and the ocean share the
        // imported meshes. Cinematics dispose their own instances at teardown.
        public void Dispose() => Object.Destroy(paint);

        internal sealed class Builder
        {
            internal Mesh Range(int id) => Object.Instantiate(CoastMesh.Load("Divide"+id));
            internal Mesh Headland(int id) => Object.Instantiate(CoastMesh.Load(headlands[id]));
        }
    }
}
