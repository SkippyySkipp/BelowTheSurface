using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Patch = BelowTheSurface.Ocean.BiomeCatalog.Patch;

namespace BelowTheSurface.Ocean
{
    // Clients stream a bounded window. The host samples the same surface at any coordinate.
    public sealed partial class Seafloor : MonoBehaviour
    {
        const int Step = 2, Cells = 12, Width = Cells * Step, Row = Cells + 1;
        const int Radius = 3, Side = Radius * 2 + 1;
        readonly Tile[] pool = new Tile[Side * Side];
        const int Surface = Row * Row;
        readonly Vector3[] points = new Vector3[Surface];
        readonly Vector3[] normals = new Vector3[Surface];
        readonly Vector2[] strand = new Vector2[Surface];
        readonly Color[] colors = new Color[Surface],columnTint=new Color[Row];
        readonly int[] triangles = BuildIndices();
        readonly Dictionary<Patch,List<Matrix4x4>> batches = new();
        readonly Dictionary<Patch,List<Matrix4x4>> distant = new();
        readonly Dictionary<Patch,List<Matrix4x4>> middle = new();
        readonly Dictionary<Patch,Mesh> midModels = new();
        readonly Dictionary<Patch,Mesh> lod = new();
        readonly Plane[] frustum = new Plane[6];
        readonly List<Vector3> footprints = new(192);
        Material sand, glaze, foliage, abyss, fronds, wisps, finds, tufts;
        readonly Dictionary<Patch,Material> finishes = new();
        readonly HashSet<Patch> crags = new();
        Mesh sparks;
        Material wreck, wreckRibs, salvage;
        enum Detail { Bed, Colonies, Full }
        const float LowRange = 22, FullRange = 72;
        MaterialPropertyBlock fade;
        Vector3 streamingEye;
        int quality;
        DeepWater descent;

        // Measure to the nearest part of each tile. Generate a few metres ahead
        // of the fade so approaching a tile doesn't reveal a bare patch of sand.
        Detail Required(float distanceSq)
        {
            if (quality == 2) return Detail.Full;
            if (quality == 1) return distanceSq <= 38*38 ? Detail.Full : Detail.Colonies;
            if (distanceSq <= 19*19) return Detail.Full;
            return distanceSq <= 27*27 ? Detail.Colonies : Detail.Bed;
        }

        float DrawRange(Patch patch) => quality switch
        {
            0 => Mathf.Min(LowRange,patch.distance*.55f),
            1 => patch.distance,
            _ => FullRange
        };
        OceanRenderer ocean;
        BiomeCatalog book;

        sealed class Tile
        {
            public readonly Mesh mesh = new Mesh { name = "Ocean bed" };
            public readonly float[] bed = new float[Surface];
            public readonly List<(Patch kind, Matrix4x4 pose)> garden = new(192);
            public readonly MaterialPropertyBlock lighting = new();
            public readonly Texture2D footprint = new(Resolution,Resolution,TextureFormat.RGBA32,false,true)
                { wrapMode = TextureWrapMode.Clamp, name = "Seabed light" };
            public Tile() => lighting.SetTexture("_Footprint",footprint);
            public Vector2Int key;
            public Detail detail;
            public int seed, layer, largeCount;
            public Matrix4x4? beacon;
        }

        // Use the same diagonal as the streamed triangles, on every peer.
        public static float Height(Vector3 p)
        {
            var owner=OceanRenderer.Active;
            if(!owner || !owner.HasFloor) return float.NegativeInfinity;
            float x=Mathf.Floor(p.x/Step)*Step,z=Mathf.Floor(p.z/Step)*Step;
            float u=(p.x-x)/Step,v=(p.z-z)/Step;
            var map=owner.Discoveries;
            float right=map.VertexHeight(owner,x+Step,z),top=map.VertexHeight(owner,x,z+Step);
            if(u+v<=1)return map.VertexHeight(owner,x,z)*(1-u-v)+right*u+top*v;
            return map.VertexHeight(owner,x+Step,z+Step)*(u+v-1)+right*(1-v)+top*(1-u);
        }

        // Resolve against the same triangles on the host and client. A vertical
        // cliff must never lift a diver through the shelf or pin their ascent.
        internal static Vector3 SwimMotion(Vector3 feet, Vector3 motion, float height)
        {
            float stride = motion.magnitude;
            Vector3 step = DeepWater.Slide(feet,motion);
            if(OceanRenderer.Active is {HasFloor:true} water)
                step=Soundings.Slide(feet,step,height,water.Settings.waterLevel);
            for (int attempt = 0; attempt < 3; attempt++)
            {
                var end = feet+step;
                var sea=OceanRenderer.Active;
                if(sea && sea.vault?.sound is {revision:>0} chart && chart.derrick!=default &&
                    end.y<sea.Settings.waterLevel+1.21f && (chart.derrick-end).sqrMagnitude<64*64)
                {
                    var d=end-chart.derrick;
                    if(RigChannel.Clearance(d,false)<.23f &&
                        RigChannel.Clearance(d,false)<RigChannel.Clearance(feet-chart.derrick,false))
                    {
                        step.x=step.z=0;
                        end=feet+step;
                    }
                }
                float floor = Height(end)+.12f;
                if (floor <= end.y) return step;
                float dy = floor-feet.y;
                // A network correction can leave the current column overlapping
                // stone. Resolve it vertically only after dropping lateral travel.
                bool sameColumn = step.x == 0 && step.z == 0;
                if (sameColumn || Mathf.Abs(dy) <= stride+.0001f)
                {
                    step.y = dy;
                    return step;
                }
                // Shorten the horizontal stroke on steep slopes. At a sheer
                // edge the last attempt still permits a vertical escape stroke.
                float scale = attempt == 0 ? Mathf.Min(.5f,stride/Mathf.Max(.0001f,Mathf.Abs(dy))) : 0;
                step.x *= scale;
                step.z *= scale;
            }
            return Vector3.zero;
        }

        void Start()
        {
            fade = new MaterialPropertyBlock();
            ocean = GetComponent<OceanRenderer>();
            book = ocean.Biomes;
            var strokes = Resources.Load<Texture2D>("Shoals/Brushwork");
            Material Painted(string kit)
            {
                var mat = new Material(Resources.Load<Material>(kit+"/Colony"));
                mat.SetTexture("_Brush",strokes);
                return mat;
            }
            glaze = Painted("Seafloor");
            foliage = new Material(glaze);
            foliage.SetFloat("_Sway",1);
            sparks = MakeWisps();
            wisps = new Material(Resources.Load<Shader>("Abyss/Wisps"));
            abyss = Painted("Abyss");
            finds = Painted("Shoals");
            Material Timber(Material source, float direction)
            {
                var mat = new Material(source);
                mat.SetTexture("_Timber",finds.GetTexture("_Timber"));
                mat.SetFloat("_Planks",direction);
                return mat;
            }
            wreck = Timber(abyss,1);
            wreckRibs = Timber(glaze,1);
            salvage = Timber(finds,-1);
            tufts = new Material(finds);
            tufts.SetFloat("_Sway",1);
            // Preserve the original first match, without crossing the native
            // name boundary for every pair of patch and mesh in the kit.
            static Dictionary<string,Mesh> Models(string kit)
            {
                var models=new Dictionary<string,Mesh>();
                foreach(var f in Resources.Load<GameObject>(kit+"/Outer").GetComponentsInChildren<MeshFilter>(true))
                    models.TryAdd(f.name,f.sharedMesh);
                return models;
            }
            var small = Models("Shoals");
            fronds = new Material(abyss);
            fronds.SetFloat("_Sway",1);
            sand = new Material(glaze.shader);
            sand.SetTexture("_Brush",strokes);
            sand.SetTexture("_SandNormal",Resources.Load<Texture2D>("Haven/Soundings/LittoralSand"));
            var deep = Models("Abyss");
            var simplified = Models("Seafloor");
            // Only the newly sculpted garden species have a third mesh.
            // Look up names once here rather than per plant or per frame.
            var mid = new Dictionary<string,Mesh>();
            foreach (string region in new[]{"Seafloor","Shoals","Abyss"})
            {
                var library=Resources.Load<GameObject>(region+"/Midwater");
                if(!library)continue;
                foreach(var filter in library.GetComponentsInChildren<MeshFilter>(true))
                    mid[filter.name]=filter.sharedMesh;
            }
            foreach (var band in book.levels)
            foreach (var table in new[]{band.structures,band.vegetation,band.details,band.landmarks,band.groundCover})
            foreach (var patch in table)
            {
                if (!patch.mesh) continue;
                bool low = table == band.groundCover;
                finishes[patch] = low ? (patch.sways ? tufts : finds) :
                    patch.abyss ? (patch.sways ? fronds : abyss) : (patch.sways ? foliage : glaze);
                string model = patch.mesh.name;
                if (model.Contains("Crag")) crags.Add(patch);
                if (model.StartsWith("GalleonSpire")) finishes[patch] = wreck;
                if (model.StartsWith("CanopyCrown")) finishes[patch] = wreckRibs;
                if (model=="Salvage") finishes[patch] = salvage;
                batches[patch] = new List<Matrix4x4>(128);
                if(mid.TryGetValue(model+"_Mid",out var mesh) && mesh)
                {
                    midModels[patch]=mesh;
                    middle[patch]=new List<Matrix4x4>(96);
                }
                string lodName = patch.mesh.name+"_Far";
                if (!(low ? small : patch.abyss ? deep : simplified).TryGetValue(lodName,out var far)) continue;
                lod[patch] = far;
                distant[patch] = new List<Matrix4x4>(256);
            }
        }

        // A single small vertex stream shared by all nearby landmarks. Each
        // quad stores a stable phase, radius and speed for the current shader.
        static Mesh MakeWisps()
        {
            const int count = 68;
            var seed = new Stream { state = 107 };
            var data = new Vector3[count*4];
            var corners = new Vector2[count*4];
            var indices = new int[count*6];
            for (int i=0; i<count; i++)
            {
                var phase = new Vector3(seed.Roll(),seed.Roll(),seed.Roll());
                int v = 4*i, t = 6*i;
                for (int j=0; j<4; j++)
                {
                    data[v+j] = phase;
                    corners[v+j] = new Vector2((j&1)*2-1,(j&2)-1);
                }
                indices[t] = v; indices[t+1] = v+1; indices[t+2] = v+2;
                indices[t+3] = v+2; indices[t+4] = v+1; indices[t+5] = v+3;
            }
            return new Mesh { name="Rift wisps", vertices=data, uv=corners, triangles=indices,
                bounds=new Bounds(Vector3.up*4,Vector3.one*16) };
        }

        static int[] BuildIndices()
        {
            int[] result=new int[Cells*Cells*6];
            int n=0;
            for(int z=0;z<Cells;z++)
            for(int x=0;x<Cells;x++)
            {
                int a=z*Row+x,b=a+Row;
                result[n++]=a;result[n++]=b;result[n++]=a+1;
                result[n++]=a+1;result[n++]=b;result[n++]=b+1;
            }
            return result;
        }

        struct Stream
        {
            public uint state;
            public float Roll()
            {
                state = unchecked(state*1664525u + 1013904223u);
                return (state >> 8) / 16777216f;
            }
            public Patch Pick(Patch[] table)
            {
                float weight = 0;
                foreach (var item in table) if (item.mesh) weight += item.weight;
                float r = Roll()*weight;
                foreach (var item in table) if (item.mesh && (r -= item.weight) < 0) return item;
                return null;
            }
        }

        // Bake contact and bioluminescent spill once per tile. No per-colony lights or shadow passes.
        const int Resolution = Width*5;
        readonly Color32[] irradiance = new Color32[Resolution*Resolution];

        void Stamp(float x, float z, float size, bool luminous)
        {
            float u = x*5-.5f, v = z*5-.5f;
            float radius = Mathf.Max(2.5f,size*9);
            float reach = luminous ? Mathf.Max(8f,radius*1.45f) : radius;
            int first = Mathf.Max(1,Mathf.FloorToInt(u-reach));
            int last = Mathf.Min(Resolution-2,Mathf.CeilToInt(u+reach));
            int end = Mathf.Min(Resolution-2,Mathf.CeilToInt(v+reach));
            for (int j = Mathf.Max(1,Mathf.FloorToInt(v-reach)); j <= end; j++)
            for (int i = first; i <= last; i++)
            {
                float d = (i-u)*(i-u)+(j-v)*(j-v);
                float shadow = Mathf.Max(0,1-d/(radius*radius));
                float energy = Mathf.Max(0,1-d/(reach*reach));
                ref Color32 pixel = ref irradiance[j*Resolution+i];
                pixel.r = (byte)Mathf.Max(pixel.r,210*shadow*shadow);
                if (luminous) pixel.g = (byte)Mathf.Min(255,pixel.g+138*energy*energy*energy);
            }
        }

        float TileHeight(float x, float z, out Vector3 n)
        {
            float fx = x/Step, fz = z/Step;
            int ix = Mathf.Min(Cells-1,Mathf.FloorToInt(fx)), iz = Mathf.Min(Cells-1,Mathf.FloorToInt(fz));
            float u = fx-ix, v = fz-iz;
            int index = iz*Row+ix;
            float right = points[index+1].y, top = points[index+Row].y;
            if (u+v <= 1)
            {
                float low = points[index].y;
                n = new Vector3(low-right,Step,low-top);
                return low*(1-u-v) + right*u + top*v;
            }
            float high = points[index+Row+1].y;
            n = new Vector3(top-high,Step,right-high);
            return high*(u+v-1) + right*(1-v) + top*(1-u);
        }

        void Fill(Tile tile, Vector2Int key, int layer)
        {
            tile.layer = layer;
            tile.key = key;
            tile.seed = ocean.FloorSeed;
            float sea = ocean.Settings.waterLevel;
            var corner = new Vector3(key.x*Width,0,key.y*Width);
            // Past the last threshold, vary the sediment, cover and ruin
            // fragments on seeded shelves, independent of tile order.
            var last = book.levels[book.levels.Length-1];
            int stage=ShelfIndex(tile.seed,corner.x+Width*.5f,corner.z+Width*.5f);
            bool endless = stage>=9;
            var sector = new Stream { state = unchecked((uint)(stage*19349663 ^ tile.seed)) };
            float current = endless ? sector.Roll() : .5f;
            var relics = endless ? book.levels[(int)(sector.Roll()*book.levels.Length)] : last;
            var mineral = new Color(.64f+.72f*current,1,1.36f-.72f*current);
            var court=At(ocean,corner.x+Width*.5f,corner.z+Width*.5f,layer);
            bool palace=MermaidCourt.IsCastle(court);
            // Blend the ecological palette across lateral borders, including shared edge samples.
            for (int i = 0; i < Surface; i++)
            {
                float x = corner.x + i%Row*Step;
                float z = corner.z + i/Row*Step;
                float y = ocean.Discoveries.VertexHeight(ocean,x,z);
                tile.bed[i] = y;
                points[i] = new Vector3(x,y,z);
                // Blend over several rows, not at a tile boundary. The UV is
                // only a weight. Both surfaces project the sand in world space.
                float coastal=Mathf.InverseLerp(3.6f,1.55f,sea-y);
                float home=Mathf.InverseLerp(20,13,ocean.BeachGap(points[i]));
                strand[i]=new Vector2(Mathf.Max(coastal,home),0);
                float t = book.Blend(sea-y,out var a,out var b);
                colors[i] = Color.Lerp(a.sediment,b.sediment,t).linear * mineral;
                if(stage>0 && i<Row)
                {
                    float lane=x/144f;
                    int left=Mathf.FloorToInt(lane);
                    float weight=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.34f,.66f,lane-left));
                    columnTint[i]=Color.Lerp(Sediment(Province(tile.seed,stage,left*144f)),
                        Sediment(Province(tile.seed,stage,(left+1)*144f)),weight);
                }
                if(stage>0)colors[i]*=columnTint[i%Row];
                if(palace)
                {
                    // Vertex tint follows the actual tower feet across tile boundaries.
                    Vector3 local=Quaternion.Inverse(court.rotation)*(points[i]-court.position);
                    float dx=Mathf.Abs(local.x), dz=Mathf.Abs(local.z);
                    float wall=Mathf.Max(dx,dz)-17.5f;
                    float tower=new Vector2(dx-15.76f,dz-15.76f).magnitude-5.4f;
                    float contact=Mathf.SmoothStep(1,0,Mathf.Min(wall,tower)/6);
                    colors[i]*=Color.Lerp(Color.white,new Color(.38f,.42f,.61f),contact);
                }
                colors[i].a = 1;
            }
            // Shared edge samples keep lighting continuous across streamed tiles.
            // These are shading normals only. The swim surface and indices stay exact.
            for (int i = 0; i < Surface; i++)
            {
                Vector3 p = points[i];
                float left = i%Row == 0 ? Sample(ocean,p.x-Step,p.z,layer) : points[i-1].y;
                float right = i%Row == Cells ? Sample(ocean,p.x+Step,p.z,layer) : points[i+1].y;
                float back = i < Row ? Sample(ocean,p.x,p.z-Step,layer) : points[i-Row].y;
                float front = i >= Surface-Row ? Sample(ocean,p.x,p.z+Step,layer) : points[i+Row].y;
                normals[i] = new Vector3(left-right,2*Step,back-front).normalized;
            }
            int count = triangles.Length;
            float blend = book.Blend(sea-points[Surface/2].y,out var shallow,out var deep);
            tile.lighting.SetVector("_Spill",Color.Lerp(shallow.spillColor,deep.spillColor,blend));
            tile.lighting.SetFloat("_Magma",Mathf.Lerp(shallow.magma,deep.magma,blend));
            tile.mesh.vertices = points;
            tile.mesh.normals = normals;
            tile.mesh.uv = strand;
            tile.mesh.colors = colors;
            tile.mesh.SetTriangles(triangles,0,count,0,false);
            tile.mesh.RecalculateBounds();
            tile.garden.Clear();
            tile.beacon = null;
            tile.largeCount = 0;
            tile.detail = Required(tile.mesh.bounds.SqrDistance(streamingEye));
            footprints.Clear();
            System.Array.Clear(irradiance,0,irradiance.Length);
            var site = ocean.Discoveries.Get(ocean,new Vector3Int(key.x,layer,key.y));
            if (site.entry != null)
            {
                Vector3 local = site.position - corner;
                Stamp(local.x,local.z,site.Radius*.59f,false);
            }
            if (count > 0 && tile.detail != Detail.Bed)
                Plant(tile,key,corner,sea,endless,current,relics);
            tile.footprint.SetPixels32(irradiance);
            tile.footprint.Apply(false);
            RefreshBankLight(tile);
        }

        void PlaceVault(Tile tile, Vector3 corner, float sea, bool endless, BiomeCatalog.Biome relics,
            int stage, BiomeCatalog.Biome architecture, ref Stream stream)
        {
            int layer=tile.layer;
            if(Soundings.Near(corner.x+Width*.5f,corner.z+Width*.5f,28)>0)return;
            // A vault gets a clear approach. Choose on the flatter shelves and align to the contour.
            if (stream.Roll() < (layer == 0 ? .58f : .85f))
            {
                for (int i = 0; i < 5; i++)
                {
                    var p = corner + new Vector3(6+12*stream.Roll(),0,6+12*stream.Roll());
                    p.y = TileHeight(p.x-corner.x,p.z-corner.z,out var slope);
                    slope.Normalize();
                    if (slope.y < .94f) continue;
                    var habitat = endless && stream.Roll() < .21f ? relics : book.At(sea-p.y);
                    var item = stream.Pick(stage>0 && stream.Roll()<.65f ? architecture.landmarks : habitat.landmarks);
                    if (Place(tile,p,item,ref stream,true)) break;
                }
            }
        }

        // A remote diver may be several kilometres outside the host camera's tile pool.
        // Reproduce just the first landmark using the same terrain grid and seed.
        Tile surveyTile;
        readonly Dictionary<Vector2Int,Matrix4x4> vaults=new();
        int vaultSeed;
        Matrix4x4 ArchFrame(Vector2Int key)
        {
            if(vaultSeed!=ocean.FloorSeed || vaults.Count>256)
            {
                vaults.Clear();
                vaultSeed=ocean.FloorSeed;
            }
            if(!vaults.TryGetValue(key,out var inverse))
            {
                var tile=surveyTile??=new Tile();
                tile.key=key;
                tile.seed=vaultSeed;
                tile.garden.Clear();
                footprints.Clear();
                var corner=new Vector3(key.x*Width,0,key.y*Width);
                for(int i=0;i<Surface;i++)
                    points[i].y=ocean.Discoveries.VertexHeight(ocean,corner.x+i%Row*Step,corner.z+i/Row*Step);
                int stage=ShelfIndex(vaultSeed,corner.x+Width*.5f,corner.z+Width*.5f);
                int region=Province(vaultSeed,stage,corner.x+Width*.5f);
                var sector=new Stream {state=unchecked((uint)(stage*19349663 ^ vaultSeed))};
                sector.Roll();
                var relics=book.levels[(int)(sector.Roll()*book.levels.Length)];
                var stream=new Stream { state=unchecked((uint)(key.x*73856093 ^ key.y*19349663 ^ vaultSeed)) };
                PlaceVault(tile,corner,ocean.Settings.waterLevel,stage>=9,relics,stage,book.levels[stone[region]],ref stream);
                inverse=Matrix4x4.zero;
                if(tile.garden.Count>0 && IsVault(tile.garden[0].kind))inverse=tile.garden[0].pose.inverse;
                vaults[key]=inverse;
            }
            return inverse;
        }

        // Use the authority's shelter survey even when the client has not
        // streamed the cell. The shoulder can overhang a neighbouring cell.
        internal bool OverlapsArch(Vector3 site,float clearance)
        {
            if(!ocean || !book)return false;
            float reach=clearance+1;
            var lo=BedCell(site.x-reach,site.z-reach);
            var hi=BedCell(site.x+reach,site.z+reach);
            for(int z=lo.y;z<=hi.y;z++)for(int x=lo.x;x<=hi.x;x++)
            {
                var inverse=ArchFrame(new Vector2Int(x,z));
                if(inverse.m33==0)continue;
                var p=inverse.MultiplyPoint3x4(site);
                float pad=clearance*inverse.MultiplyVector(Vector3.right).magnitude;
                if(Mathf.Abs(p.x)<4.05f+pad && Mathf.Abs(p.z)<1.89f+pad)return true;
            }
            return false;
        }

        internal bool UnderArch(Vector3 eye)
        {
            if(!ocean || !book || eye.y-Height(eye)>7)return false;
            var inverse=ArchFrame(BedCell(eye.x,eye.z));
            if(inverse.m33==0)return false;
            var p=inverse.MultiplyPoint3x4(eye);
            return Mathf.Abs(p.x)<1.43f && Mathf.Abs(p.z)<1.32f && p.y>.08f && p.y<2.9f;
        }

        static bool IsVault(Patch item)=>item.mesh.name.Contains("Vault") || item.mesh.name.StartsWith("TempleSpire");

        void Plant(Tile tile, Vector2Int key, Vector3 corner, float sea, bool endless, float current, BiomeCatalog.Biome relics)
        {
            int layer = tile.layer;
            var stream = new Stream { state = unchecked((uint)(key.x*73856093 ^ key.y*19349663 ^ layer*83492791 ^ tile.seed)) };
            int stage=ShelfIndex(tile.seed,corner.x+Width*.5f,corner.z+Width*.5f);
            int region=Province(tile.seed,stage,corner.x+Width*.5f);
            var architecture=book.levels[stone[region]];
            var garden=book.levels[growth[region]];
            int form=region%5;
            PlaceVault(tile,corner,sea,endless,relics,stage,architecture,ref stream);
            // Noise reserves open stretches of sand between irregular islands of growth.
            for (int j = 0; j < 33; j++)
            {
                var p = corner + new Vector3(Width*stream.Roll(),0,Width*stream.Roll());
                p.y = TileHeight(p.x-corner.x,p.z-corner.z,out _);
                if(p.y>sea-2 || Soundings.Near(p.x,p.z,16)>0)continue;
                float t = book.Blend(sea-p.y,out var lower,out var upper);
                var band = stream.Roll() < t ? upper : lower;
                float cover = Mathf.PerlinNoise(p.x*.067f + (tile.seed&1023),p.z*.067f+19);
                if (cover < .34f || stream.Roll() > band.coverage*(.5f+current)) continue;
                bool reef = stream.Roll() < (stage==0 ? .61f : .32f+form*.13f);
                if(stage>0 && stream.Roll()<.66f) band=architecture;
                if (reef && !Place(tile,p,stream.Pick(band.structures),ref stream,false)) continue;
                if(stage>0 && stream.Roll()<.75f) band=garden;
                int members = 5 + (int)(cover*11);
                for (int i = 0; i < members; i++)
                {
                    float angle = 6.283185f * stream.Roll();
                    float radius = (reef ? 1.02f : .12f) + stream.Roll()*1.85f;
                    var q = p + new Vector3(Mathf.Cos(angle)*radius,0,Mathf.Sin(angle)*radius);
                    var table = stream.Roll() < .23f ? band.details : band.vegetation;
                    Place(tile,q,stream.Pick(table),ref stream,false);
                }
            }
            tile.largeCount = tile.garden.Count;
            if (tile.detail == Detail.Full) Dress(tile,corner,sea,new Stream
            {
                state = unchecked((uint)(key.x*19349663 ^ key.y*83492791 ^ layer*73856093 ^ tile.seed ^ 77117))
            });
        }

        // Sample loose drifts rather than rows. An independent random stream keeps
        // the large formations and their approach routes stable when density changes.
        void Dress(Tile tile, Vector3 corner, float sea, Stream rng)
        {
            // Low growth can sit against the feet of an arch without filling
            // its swimming lane. Keep the wide reservation for the tall colonies.
            if (tile.largeCount > 0 && footprints[0].y > 2.6f)
            {
                var (landmark, pose) = tile.garden[0];
                var anchor = footprints[0];
                float radius = anchor.y;
                bool arch = IsVault(landmark);
                if (arch)
                {
                    var cross = pose.MultiplyVector(Vector3.right*(landmark.abyss ? 2 : 2.6f));
                    var foot = new Vector3(anchor.x,1.02f,anchor.z);
                    footprints[0] = foot + cross;
                    footprints.Add(foot - cross);
                }
                var border = new Stream { state = rng.state ^ 0x9e3779b9u };
                for (int i=0; i<30; i++)
                {
                    float angle = border.Roll()*6.283185f;
                    float distance = radius + .13f + border.Roll()*1.55f;
                    var p = new Vector3(anchor.x + distance*Mathf.Cos(angle),0,anchor.z + distance*Mathf.Sin(angle));
                    if (p.x<0 || p.z<0 || p.x>=Width || p.z>=Width) continue;
                    var band = book.At(sea-TileHeight(p.x,p.z,out _));
                    if (border.Roll() < band.groundDensity)
                        Place(tile,p+corner,border.Pick(band.groundCover),ref border,false,true);
                }
            }
            const int trials = 47;
            for (int j=0; j<trials; j++)
            {
                float x = Width*rng.Roll(), z = Width*rng.Roll();
                float y = TileHeight(x,z,out var n);
                if(Soundings.Near(x+corner.x,z+corner.z,4)>0)continue;
                bool wall = n.sqrMagnitude > 11;
                float t = book.Blend(sea-y,out var a,out var b);
                var band = rng.Roll()<t ? b : a;
                if (band.groundCover.Length==0 || rng.Roll() >= band.groundDensity) continue;
                float drift = Mathf.PerlinNoise((corner.x+x)*.126f+tile.layer*7.15f,(corner.z+z)*.126f+(tile.seed&1023));
                int members = wall ? 4 : drift < .32f ? 1 : 3 + (int)(drift*8);
                float bearing = 6.283185f*rng.Roll();
                Vector3 along = new(Mathf.Cos(bearing),0,Mathf.Sin(bearing));
                Vector3 across = new(-along.z,0,along.x);
                var dominant = rng.Pick(band.groundCover);
                for(int k=0; k<members; k++)
                {
                    var patch = k==0 || rng.Roll()<.42f ? dominant : rng.Pick(band.groundCover);
                    var p = corner + new Vector3(x,0,z);
                    if (k!=0) p += along*((rng.Roll()-.5f)*4.8f) + across*((rng.Roll()-.5f)*2.2f);
                    Place(tile,p,patch,ref rng,false,true);
                }
            }
        }

        // A single face normal can leave the far side of a boulder in the air
        // where two triangles meet. Sample the support ring in the existing
        // tile. This changes no random draws, reservations or site locations.
        float Seat(float x,float z,float y,float radius,bool plant,ref Vector3 normal)
        {
            float r=radius*(plant?.39f:.79f),d=r*.70710678f;
            float H(float dx,float dz)=>TileHeight(x+dx,z+dz,out _)-y;
            var cardinals=new Vector4(H(r,0),H(-r,0),H(0,r),H(0,-r));
            var corners=new Vector4(H(d,d),H(-d,d),H(d,-d),H(-d,-d));
            return FitRoots(cardinals,corners,r,ref normal);
        }

        internal static float FitRoots(Vector4 axis,Vector4 corners,float r,ref Vector3 normal)
        {
            if(r<.001f)return 0;
            float a=(corners.x-corners.w)*.70710678f,b=(corners.z-corners.y)*.70710678f;
            float dx=(axis.x-axis.y+a+b)*.25f,dz=(axis.z-axis.w+a-b)*.25f;
            var average=new Vector3(-dx,r,-dz).normalized;
            // Do not tip a colony over the edge of a trench on account of
            // a single very low sample. The original contact remains primary.
            float trust=Mathf.InverseLerp(.47f,.91f,Vector3.Dot(normal,average));
            normal=Vector3.Lerp(normal,average,trust*.88f).normalized;
            dx=-normal.x*r/Mathf.Max(.1f,normal.y);
            dz=-normal.z*r/Mathf.Max(.1f,normal.y);
            a=(dx+dz)*.70710678f;b=(dx-dz)*.70710678f;
            var gaps=new Vector4(dx,-dx,dz,-dz)-axis;
            var other=new Vector4(a,-b,b,-a)-corners;
            // The second largest unsupported edge ignores an isolated nick.
            float high=0,next=0;
            for(int i=0;i<8;i++)
            {
                float gap=i<4?gaps[i]:other[i-4];
                if(gap>high){next=high;high=gap;}
                else if(gap>next)next=gap;
            }
            return Mathf.Min(r*.34f,Mathf.Lerp(next,high,.24f)*.91f);
        }

        bool Place(Tile tile, Vector3 p, Patch item, ref Stream rng, bool landmark, bool low = false)
        {
            if (item == null) return false;
            float size = Mathf.Lerp(item.scale.x,item.scale.y,rng.Roll());
            float radius = item.radius*size;
            if(!landmark && FirstLight(p,3.1f+radius,out _))return false;
            float x = p.x - tile.key.x*Width, z = p.z - tile.key.y*Width;
            if (x < radius || z < radius || x > Width-radius || z > Width-radius) return false;
            if (Reserved(ocean,p.x,p.z,tile.layer,radius) &&
                !(low && MermaidCourt.AllowCover(At(ocean,p.x,p.z,tile.layer),p,radius))) return false;
            foreach (var other in footprints)
            {
                float dx = x-other.x, dz = z-other.z;
                float gap = other.y+radius;
                if (dx*dx+dz*dz < gap*gap) return false;
            }
            p.y = TileHeight(x,z,out var n);
            n.Normalize();
            if (n.y < (low && (item.sways || item.spill) ? .24f : .58f) || p.y+item.mesh.bounds.max.y*size > ocean.Settings.waterLevel-.75f) return false;
            float yaw = rng.Roll()*360;
            if (landmark && radius > 2.6f)
            {
                yaw = Mathf.Atan2(n.x,n.z)*Mathf.Rad2Deg;
                var axis = Quaternion.Euler(0,yaw,0)*Vector3.right*2.6f*size;
                float left = TileHeight(x-axis.x,z-axis.z,out _), right = TileHeight(x+axis.x,z+axis.z,out _);
                if (Mathf.Abs(left-right) > .91f*size || Mathf.Abs((left+right)*.5f-p.y) > .7f) return false;
                p.y = Mathf.Min(p.y,Mathf.Min(left,right));
            }
            // Reject unsupported ends of wrecks and crystal outcrops at sharp ledges.
            else if (landmark)
            {
                var turn = Quaternion.Euler(0,yaw,0);
                float bed = p.y;
                for (int j = 0; j < 8; j++)
                {
                    float angle = j*Mathf.PI*.25f;
                    var edge = turn * new Vector3(Mathf.Cos(angle),0,.62f*Mathf.Sin(angle)) * (radius*.9f);
                    float sample = TileHeight(x+edge.x,z+edge.z,out _);
                    if (Mathf.Abs(sample-p.y) > size*.52f) return false;
                    bed = Mathf.Min(bed,sample);
                }
                p.y = bed;
            }
            if(!landmark)
            {
                // Leave room for rooted foliage at the surface of the bank.
                // A cluster planted under a second layer pokes through in pieces.
                if(ocean.BeachGap(p)<12+radius)return false;
                if(ocean.Settings.waterLevel-p.y<3.1f+radius)
                {
                    if(PassageAtlas.Distance(p)<3.5f+radius)return false;
                    var bank=OffshoreBank.At(tile.seed,p);
                    if(bank.Exposed && bank.BeachDistance(p)<3.5f+radius)return false;
                }
                float bury=Seat(x,z,p.y,radius,item.sways,ref n);
                p.y-=Mathf.Min(bury,size*(item.sways?.079f:low?.085f:.29f));
            }
            var align = landmark ? Quaternion.identity : Quaternion.FromToRotation(Vector3.up,n);
            var rotation = align * Quaternion.Euler(0,yaw,0);
            p -= n * ((low ? .026f : .065f)*size);
            var pose = Matrix4x4.TRS(p,rotation,Vector3.one*size);
            tile.garden.Add((item,pose));
            if (landmark && item.abyss) tile.beacon = pose;
            if (crags.Contains(item))
            {
                // Cast the silt shadow from the actual spread of the cluster.
                // The spacing radius is usually narrower than the outer stones.
                var extent=item.mesh.bounds;
                var drift=pose.MultiplyVector(new Vector3(extent.center.x,0,extent.center.z));
                float spread=(extent.extents.x+extent.extents.z)*.55f*size;
                Stamp(x+drift.x,z+drift.z,Mathf.Max(radius,spread),false);
            }
            Stamp(x,z,radius,item.spill);
            footprints.Add(new Vector3(x,radius,z));
            return true;
        }

        void LateUpdate()=>DrawFor(Camera.main);

        // Terrain is submitted per camera. A field photograph renders through its
        // own lens and needs the same draw list as the diver's view.
        internal void DrawFor(Camera camera)=>RenderTiles(camera,false);

        // A still camera can cut several kilometres between exposures. It must
        // be allowed to finish the tile window before the shutter opens.
        internal void RenderTiles(Camera camera,bool still)
        {
            if (!camera || !ocean || !ocean.HasFloor) return;
            Vector3 eye = streamingEye = camera.transform.position;
            DrawLandmark(camera,eye);
            DrawShallows(camera,eye);
            var center = new Vector2Int(Mathf.FloorToInt(eye.x/Width),Mathf.FloorToInt(eye.z/Width));
            GeometryUtility.CalculateFrustumPlanes(camera,frustum);
            relief.Begin(eye,frustum[4],!camera.orthographic && !camera.stereoEnabled &&
                (camera.cullingMask&1)!=0 && camera.worldToCameraMatrix.MultiplyPoint3x4(eye).sqrMagnitude<.000001f);
            foreach (var batch in batches.Values) batch.Clear();
            foreach (var batch in distant.Values) batch.Clear();
            foreach (var batch in middle.Values) batch.Clear();
            var draw = new RenderParams(sand) { camera = camera, shadowCastingMode = ShadowCastingMode.Off };
            var drift = new RenderParams(wisps) { camera = camera, shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false, lightProbeUsage = LightProbeUsage.Off };
            wisps.SetFloat("_DriftClock",ocean.WaveTime);
            quality = OceanRenderer.SceneryQuality;
            // A camera under a crest can still be above mean sea level.
            // Keep the descent scenery through that wave, including photos.
            if (eye.y < ocean.Settings.waterLevel+.5f || eye.y < ocean.Settings.waterLevel+5 &&
                eye.y < OceanWaveMath.Sample(ocean.Settings,eye,ocean.WaveTime).height+.5f)
            {
                descent??=new DeepWater();
                descent.Draw(camera,ocean,frustum,quality);
            }
            bool liftOut = (ocean.Vessel && ocean.Vessel.HasBell && ocean.Vessel.Bell.Out) ||
                           (ocean.OtherVessel && ocean.OtherVessel.HasBell && ocean.OtherVessel.Bell.Out) ||
                           (ocean.ThirdVessel && ocean.ThirdVessel.HasBell && ocean.ThirdVessel.Bell.Out) ||
                           (ocean.FourthVessel && ocean.FourthVessel.HasBell && ocean.FourthVessel.Bell.Out) ||
                           (ocean.FifthVessel && ocean.FifthVessel.HasBell && ocean.FifthVessel.Bell.Out) ||
                           (ocean.SixthVessel && ocean.SixthVessel.HasBell && ocean.SixthVessel.Bell.Out);
            bool low = quality == 0, high = quality == 2;
            int radius = low ? 2 : Radius;
            float groundRange = low ? 40 : FullRange;
            float detailRange = low ? 8 : high ? 21 : 14;
            // A narrow photo lens makes the near layer occupy more of the
            // frame. A normal diver view keeps the cost limited to arm's reach.
            float closeRange = Mathf.Min(detailRange,(low?3.7f:high?8.4f:5.5f)*
                Mathf.Clamp(.64f/Mathf.Tan(.5f*camera.fieldOfView*Mathf.Deg2Rad),.94f,2.5f));
            float closeSq=closeRange*closeRange;
            float wispRange = low ? 19 : high ? 52 : 29;
            wisps.SetFloat("_WispRange",wispRange);
            sand.SetFloat("_LowDetail",low ? 1 : 0);
            // A single canopy projects onto the native sediment, the banks and
            // imported stone, including where an old save moved the expedition.
            static Vector4 Cut(Vector3 p)=>new Vector4(p.x,p.y,p.z,1);
            sand.SetVector("_BTS_GannetCut",ocean.vault?.gannet is {revision:>0} g?Cut(g.crossing):Vector4.zero);
            sand.SetVector("_BTS_MorrowCut",ocean.vault?.morrow is {revision:>0} m?Cut(m.center):Vector4.zero);
            Vector3 grotto=ocean.vault!=null?ocean.vault.origin+TideVault.Center:default;
            sand.SetVector("_BTS_BellRoof",ocean.vault!=null && (eye-grotto).sqrMagnitude<72*72?Cut(grotto):Vector4.zero);
            sand.SetVector("_BTS_WarmVent",ocean.vault?.survey is {heater:true} bath &&
                (eye-bath.spring).sqrMagnitude<49*49?Cut(bath.spring):Vector4.zero);
            int budget = still ? Side*Side : low ? 2 : 3;
            const int layer=0;
            for (int ring = 0; ring <= radius; ring++)
            {
                for (int z = -ring; z <= ring; z++)
                for (int x = -ring; x <= ring; x++)
                {
                    if (Mathf.Max(Mathf.Abs(x),Mathf.Abs(z)) != ring) continue;
                    Vector2Int key = center + new Vector2Int(x,z);
                    if (low)
                    {
                        float dx = Mathf.Max(0,Mathf.Abs((key.x+.5f)*Width-eye.x)-Width*.5f);
                        float dz = Mathf.Max(0,Mathf.Abs((key.y+.5f)*Width-eye.z)-Width*.5f);
                        if (dx*dx+dz*dz > 44*44) continue;
                    }
                    int slot = BedSlot(key);
                    var tile = pool[slot];
                    bool missing = tile == null || tile.key != key || tile.layer != layer || tile.seed != ocean.FloorSeed;
                    // Keep displaying valid terrain while the budget catches up with
                    // a preset change. Reuse denser cached tiles until the slot rolls over.
                    if (missing || (budget > 0 && tile.detail < Required(tile.mesh.bounds.SqrDistance(eye))))
                    {
                        if (budget == 0) continue;
                        budget--;
                        tile = pool[slot] ??= new Tile();
                        Fill(tile,key,layer);
                    }
                    var bounds = tile.mesh.bounds;
                    float tileDistance = bounds.SqrDistance(eye);
                    if (tile.mesh.GetIndexCount(0)==0 || tileDistance > groundRange*groundRange) continue;
                    bounds.Expand(16);
                    if (!GeometryUtility.TestPlanesAABB(frustum,bounds)) continue;
                    draw.matProps = tile.lighting;
                    Graphics.RenderMesh(draw,tile.mesh,0,Matrix4x4.identity);
                    if (ring<=1) relief.Submit(key.x,key.y,tile.bed);
                    if (low && tileDistance > LowRange*LowRange) continue;
                    if (tile.beacon is Matrix4x4 beacon && ((Vector3)beacon.GetColumn(3)-eye).sqrMagnitude < (wispRange+7)*(wispRange+7))
                    {
                        drift.matProps = tile.lighting;
                        Graphics.RenderMesh(drift,sparks,0,beacon);
                    }
                    if (!high && tileDistance > 52*52) continue;
                    float coverRange = low ? 16 : high ? FullRange : 30;
                    int visible = tileDistance > coverRange*coverRange ? tile.largeCount : tile.garden.Count;
                    for (int index=0; index<visible; index++)
                    {
                        var (kind,pose) = tile.garden[index];
                        float d = ((Vector3)pose.GetColumn(3)-eye).sqrMagnitude;
                        float range = DrawRange(kind);
                        if (d >= range*range) continue;
                        // Clip only the rendered plants and loose rocks. Keep the random
                        // stream and existing site coordinates intact on older voyages.
                        if(ocean.vault is { } petrel)
                        {
                            // Keep wild colonies on the shoulders. The inner
                            // swim channel and the vent have authored growth.
                            Vector3 pos=pose.GetColumn(3);
                            Vector3 offset=pos-petrel.origin-TideVault.Center;
                            bool nearSill=Mathf.Abs(offset.x)<6 && Mathf.Abs(offset.z)<9;
                            var survey=petrel.survey;
                            bool nearSpring=survey is {heater:true} &&
                                Mathf.Abs(pos.x-survey.spring.x)<7 && Mathf.Abs(pos.z-survey.spring.z)<7;
                            if((nearSpring || nearSill) && !IsVault(kind))
                            {
                                float pad=kind.radius*((Vector3)pose.GetColumn(1)).magnitude+(kind.sways?.19f:0);
                                if(nearSpring)
                                {
                                    float dx=pos.x-survey.spring.x,dz=pos.z-survey.spring.z;
                                    float height=kind.mesh.bounds.max.y*((Vector3)pose.GetColumn(1)).magnitude;
                                    float reach=height>1.2f?PetrelSurvey.SpringReach:1.64f;
                                    if(dx*dx+dz*dz<(reach+pad)*(reach+pad))continue;
                                }
                                if(nearSill && Mathf.Abs(offset.x)<1.26f+pad && Mathf.Abs(offset.z)<5.36f+pad)continue;
                            }
                        }
                        if(ocean.vault?.sound?.gorge is {revision:>0} gorge && gorge.Overlap(pose.GetColumn(3),kind.radius))continue;
                        if(ocean.studyBeds.Count!=0 && ocean.InsideStudy(pose.GetColumn(3),kind.radius+(kind.sways?.85f:0)))continue;
                        if(ocean.workBeds.Count!=0 && ocean.InsideWorkshop(pose.GetColumn(3),kind.radius+(kind.sways?.85f:0)))continue;
                        if(ocean.vault?.morrow is {revision:>0} mouth && mouth.Within(pose.GetColumn(3),kind.radius+2.4f))continue;
                        if(ocean.vault?.reef is {revision:>0} harp && harp.UnderReef(pose.GetColumn(3),kind.radius))continue;
                        if(ocean.vault?.gannet is {revision:>0} mine)
                        {
                            Vector3 spot=pose.GetColumn(3);
                            if(mine.UnderTrack(spot,kind.radius))continue;
                            // The two approaches flare out beyond the rails.
                            // Suppress only loose garden props at the portal,
                            // where the cut has its own bank, scree and growth.
                            Vector3 p=spot-mine.crossing;
                            float pad=kind.radius*kind.scale.y+(kind.sways?.52f:0);
                            bool Gully(float run,float across)=>run>9-pad && run<19.8f+pad &&
                                Mathf.Abs(across)<4.1f+.26f*(run-9)+pad;
                            if(Gully(-p.x,p.z) || Gully(-p.z,p.x))continue;
                        }
                        if (liftOut)
                        {
                            var extent=kind.mesh.bounds;
                            float size=pose.lossyScale.y;
                            if (Boats.DivingBell.InLiftColumn(pose.GetColumn(3),
                                Mathf.Max(kind.radius,Mathf.Max(extent.extents.x,extent.extents.z))*size+(kind.sways?1:0),
                                extent.max.y*size+1)) continue;
                        }
                        if (d > detailRange*detailRange && distant.TryGetValue(kind,out var far)) far.Add(pose);
                        else if (d > closeSq && middle.TryGetValue(kind,out var mid)) mid.Add(pose);
                        else batches[kind].Add(pose);
                    }
                }
            }
            draw.matProps = null;
            Draw(draw,batches,null);
            Draw(draw,middle,midModels);
            Draw(draw,distant,lod);
        }

        void Draw(RenderParams draw, Dictionary<Patch,List<Matrix4x4>> groups, Dictionary<Patch,Mesh> models)
        {
            foreach (var entry in groups)
            {
                var group = entry.Value;
                if (group.Count == 0) continue;
                Mesh model=models==null ? entry.Key.mesh : models[entry.Key];
                // Only stable scenery is eligible. Animated foliage, landmarks'
                // drifting lights and the original planting data are untouched.
                if (!entry.Key.sways) relief.Cull(group,model);
                if (group.Count == 0) continue;
                draw.material = finishes[entry.Key];
                // The garden shader settles the last 16% into the planted
                // pivot. Apply that same taper at every active draw distance.
                fade.SetFloat("_FadeDistance",DrawRange(entry.Key));
                draw.matProps = fade;
                for (int first = 0; first < group.Count; first += 500)
                    Graphics.RenderMeshInstanced(draw, model, 0, group,
                        Mathf.Min(500,group.Count-first), first);
            }
        }

        void OnDestroy()
        {
            if(surveyTile!=null){Destroy(surveyTile.mesh);Destroy(surveyTile.footprint);}
            foreach (var tile in pool)
                if (tile != null) { Destroy(tile.mesh); Destroy(tile.footprint); }
            descent?.Dispose();
            if(shallows)Destroy(shallows);
            landmark=null;
            if(littoral)Destroy(littoral);
            if(patina)Destroy(patina);
            if(motes)Destroy(motes);
            if (sparks) Destroy(sparks);
            if (wisps) Destroy(wisps);
            if (wreck) Destroy(wreck);
            if (wreckRibs) Destroy(wreckRibs);
            if (salvage) Destroy(salvage);
            if (glaze) Destroy(glaze);
            if (abyss) Destroy(abyss);
            if (finds) Destroy(finds);
            if (tufts) Destroy(tufts);
            if (sand) Destroy(sand);
            if (foliage) Destroy(foliage);
            if (fronds) Destroy(fronds);
        }
    }
}
