using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Ocean
{
    // Placement belongs to the chart. Only draw distance depends on the viewer.
    internal sealed class OuterIsles : System.IDisposable
    {
        readonly Mesh[] mountains = new Mesh[6], shores = new Mesh[8];
        readonly Mesh menuPass;
        static readonly string[] headlands=PassageAtlas.Summits;
        readonly Mesh[] banks=new Mesh[OffshoreBank.Shapes];
        readonly Material paint = new(Resources.Load<Shader>("OuterIsles"));
        readonly MaterialPropertyBlock block = new();
        static readonly int Island = Shader.PropertyToID("_Island");
        Camera lens;
        readonly Mesh[] sand=new Mesh[PassageAtlas.BankOffset+OffshoreBank.Shapes];
        Mesh Beach(int id)=>sand[id]??=CoastMesh.Load("Cay"+id.ToString("00"));

        internal OuterIsles()
        {
            CoastMesh.BindRelief(paint);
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

        // Sights retain their band identifiers in saved transects. A band
        // now resolves to the same real coast from either side of the sea.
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
            float wanted=k*400+170;
            float best=float.PositiveInfinity;
            foreach(var island in PassageAtlas.Islands)
            {
                if(Sign(island.centre.x)!=side || island.model>=8)continue;
                float score=Abs(island.centre.z-wanted)+.25f*Abs(island.centre.x);
                if(score>=best)continue;
                best=score;
                var point=island.centre;
                point.y=eye.y;
                float fade=Visibility((point-eye).magnitude,island.a);
                shore=new Headland(point,island.model,island.SummitScale.x,fade,(h&255)/255f);
            }
            return best<float.PositiveInfinity;
        }

        static float Visibility(float distance,float radius)=>
            1-SmoothStep(0,1,InverseLerp(730+radius,1120+radius,distance));

        internal void Draw(Transform viewer, OceanRenderer sea,bool distantTitleHills=false)
        {
            if (!lens || lens.transform!=viewer) lens = viewer.GetComponent<Camera>();
            if (!lens || !paint.shader.isSupported) return;
            Vector3 eye = viewer.position;
            float y = sea.Settings.waterLevel;
            if (eye.y<y-18) return;
            float passage = Passage(eye.z);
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
                IslandAt(mountains[1],-308,665,new(186,distantTitleHills?68:143,532),-86,false);
                IslandAt(mountains[4],355,811,new(232,distantTitleHills?85:181,496),87,false);
                IslandAt(menuPass,81,491,new(102,distantTitleHills?30:70,223),72,false);
                if(distantTitleHills)return; // title residence gets only distant silhouettes, never the near islands
                IslandAt(shores[1],-89,168,Vector3.one*.52f,14,true);
                IslandAt(shores[2],206,211,Vector3.one*.66f,-35,true);
                float framing=Clamp(lens.aspect/1.778f,.67f,1.34f);
                IslandAt(shores[0],39*framing,93,Vector3.one*.49f,-9,true);
                return;
            }
            int seed = sea.FloorSeed;
            int east=OffshoreBank.Column(eye.x),north=FloorToInt(eye.z/OffshoreBank.Span);
            for(int dx=-2;dx<=2;dx++)
            for(int dz=-2;dz<=2;dz++)
            {
                var bank=OffshoreBank.Sector(seed,east+dx,north+dz);
                if(!bank.Exposed)continue;
                var p=bank.centre+Vector3.up*y;
                float range=Vector3.Distance(eye,p);
                if(range>=506)continue;
                float visibility=1-SmoothStep(0,1,InverseLerp(390,506,range));
                block.SetVector(Island,new Vector4(1,passage,visibility,bank.turn/360));
                var mesh=banks[bank.shape]??=CoastMesh.Load("Skerry"+bank.shape);
                var pose=Matrix4x4.TRS(p,Quaternion.Euler(0,bank.turn,0),Vector3.one);
                Graphics.RenderMesh(draw,mesh,0,pose);
                Graphics.RenderMesh(draw,Beach(PassageAtlas.BankOffset+bank.shape),0,pose);
            }
            foreach(var island in PassageAtlas.Islands)
            {
                var at=island.centre+Vector3.up*y;
                float range=Vector3.Distance(at,eye);
                float fade=Visibility(range,island.a);
                if(fade<=0 || eye.y<y-1 && range>island.a*1.29f+94)continue;
                int model=island.model;
                var peak=model<8?shores[model]:island.Ridge?mountains[model-8]:
                    banks[model-14]??=CoastMesh.Load(island.Summit);
                // Northwind has glacial stone, Blackwater has warm strata.
                float tint=island.id is >=10 and <20 ? 1.5f:island.id is >=30 and <40?-1:Repeat(island.phase,1);
                block.SetVector(Island,new Vector4(island.Ridge?-1:2,passage,fade,tint));
                Graphics.RenderMesh(draw,peak,0,Matrix4x4.TRS(at,island.Rotation,island.SummitScale));
                if(range>island.a+590)continue;
                block.SetVector(Island,new Vector4(2,passage,fade,tint));
                Graphics.RenderMesh(draw,Beach(island.id),0,Matrix4x4.TRS(at,island.Rotation,Vector3.one));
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
