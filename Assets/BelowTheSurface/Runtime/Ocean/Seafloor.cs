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
        readonly Tile[] pool = new Tile[Side * Side + 3 * 25];
        const int Surface = Row * Row, Padded = Cells + 2;
        readonly Vector3[] points = new Vector3[2 * Surface];
        readonly Vector3[] normals = new Vector3[2 * Surface];
        readonly Color[] colors = new Color[2 * Surface];
        readonly bool[] openings = new bool[Padded * Padded];
        // Top, underside and at most four exposed edges per cell.
        readonly int[] triangles = new int[Cells * Cells * 6 * 6];
        readonly Dictionary<Patch,List<Matrix4x4>> batches = new();
        readonly Dictionary<Patch,List<Matrix4x4>> distant = new();
        readonly Dictionary<Patch,Mesh> lod = new();
        readonly Plane[] frustum = new Plane[6];
        readonly List<Vector3> footprints = new(192);
        Material sand, glaze, foliage, abyss, fronds, wisps, finds, tufts;
        readonly Dictionary<Patch,Material> finishes = new();
        Mesh sparks;
        Material wreck, wreckRibs, salvage;
        enum Detail { Bed, Colonies, Full }
        const float LowRange = 22, FullRange = 72;
        MaterialPropertyBlock fade;
        Vector3 streamingEye;
        int quality;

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

        // Each shaft has a clear central route at every depth. The flared lips of
        // successive terraces retreat independently around that shared centre.
        const float Interval = 36, First = 112, Pitch = 112;
        static float Shelf(int layer) => First + Interval*(layer-1);
        public static Vector2 NearestShaft(Vector3 p) => new(
            48 + Pitch*Mathf.Round((p.x-48)/Pitch), Pitch*Mathf.Round(p.z/Pitch));

        static float Rim(OceanRenderer owner, float x, float z, int layer)
        {
            var shaft = NearestShaft(new Vector3(x,0,z));
            float phase = (unchecked(owner.FloorSeed ^ layer*73856093) & 65535)*.0625f;
            float width = layer == 0 ? 11 : 10 + 8*Mathf.PerlinNoise(x*.071f+phase,z*.071f);
            return Vector2.Distance(new Vector2(x,z),shaft) - width;
        }

        static bool Open(OceanRenderer owner, float x, float z, int layer) =>
            Rim(owner,x+Step*.5f,z+Step*.5f,layer) < 0;

        static float Thickness(OceanRenderer owner, float x, float z, int layer)
        {
            float phase = (unchecked(owner.FloorSeed ^ layer*19349663) & 65535)*.0625f;
            return 1.9f + 3.1f*Mathf.PerlinNoise(x*.107f+phase,z*.107f+37);
        }

        static float Natural(OceanRenderer owner, float x, float z, int layer)
        {
            var config = owner.Settings;
            float rim = Rim(owner,x,z,layer);
            if (layer > 0)
            {
                float centre = Shelf(layer);
                var band = owner.Biomes.At(centre);
                float offset = (unchecked(owner.FloorSeed ^ layer*83492791) & 65535)*.0625f;
                float ridges = Mathf.PerlinNoise(x/band.wavelength+offset,z/band.wavelength+107);
                float shelves = Mathf.PerlinNoise(.025f*x+offset,.028f*z+54);
                float stratumDepth = centre + (ridges-.5f)*band.relief*2 + (shelves-.5f)*8;
                // Steep rock lips turn down into the next chamber.
                // Flatten the last cell at the lip so adjacent rim vertices meet
                // at similar heights even when noise shifts the opening sideways.
                stratumDepth += 10 * Mathf.SmoothStep(0,1,Mathf.InverseLerp(5,1.2f,rim));
                return config.waterLevel-stratumDepth;
            }
            float spacing = Mathf.Max(40,config.basinSpacing);
            float u = x/spacing, v = z/spacing;
            float phase = (owner.FloorSeed & 65535) * .00373f;
            float curl = Mathf.PerlinNoise(u*1.4f+phase,v*1.4f+41)-.5f;
            float shelf = Mathf.PerlinNoise(u*.77f+70,v*.77f+phase);
            float channel = Mathf.Abs(Mathf.Sin(2.24f*(u*.72f+v*.47f+.68f*curl)+.46f*Mathf.Sin(4*v+phase)));
            float basin = channel * (.73f+.47f*shelf);
            // Leave a shallow nursery around the starting boat, with a nearby ledge.
            basin *= Mathf.SmoothStep(0,1,Mathf.InverseLerp(10,46,Mathf.Sqrt(x*x+z*z)));
            float depth = 9.6f + 3.4f*curl + 15*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.19f,.44f,basin))
                + 29*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.51f,.76f,basin))
                + (config.trenchDepth-54)*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.82f,1.13f,basin));
            // Compress outer basins above the first cavern, preserving the nursery.
            depth += config.riftDrop * Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.018f,1.17f,basin));
            depth = Mathf.Lerp(depth, 88, Mathf.SmoothStep(0,1,Mathf.InverseLerp(25,4,rim)));
            depth = Mathf.Min(depth, 89) + 5*Mathf.SmoothStep(0,1,Mathf.InverseLerp(4,1.2f,rim));
            float t = owner.Biomes.Blend(depth,out var a,out var b);
            float wavelength = Mathf.Lerp(a.wavelength,b.wavelength,t);
            float relief = Mathf.PerlinNoise(x/wavelength+phase,z/wavelength+53)-.5f;
            depth += (2*relief+.23f*Mathf.Sin(.62f*x+.44f*z+curl*7))*Mathf.Lerp(a.relief,b.relief,t);
            return config.waterLevel - Mathf.Max(6,depth);
        }

        // Use the exact diagonal of the rendered triangles even on a headless host.
        public static float Height(Vector3 p) => WaterColumn(p, false, out _);

        static float WaterColumn(Vector3 p, bool swimming, out float ceiling)
        {
            ceiling = float.PositiveInfinity;
            var owner = OceanRenderer.Active;
            if (!owner || !owner.HasFloor) return float.NegativeInfinity;
            float x = Mathf.Floor(p.x / Step)*Step, z = Mathf.Floor(p.z / Step)*Step;
            float u = (p.x-x)/Step, v = (p.z-z)/Step;
            // Resolve the first support below the query. A shelf already
            // overhead cannot drag the diver (or a fish) up to another level.
            float depth = owner.Settings.waterLevel-p.y;
            int first = depth <= 104 ? 0 : Mathf.Max(1,1+Mathf.FloorToInt((depth-First)/Interval));
            for (int layer=first;layer<=first+2;layer++)
            {
                if (Open(owner,x,z,layer)) continue;
                float right = Sample(owner,x+Step,z,layer), top = Sample(owner,x,z+Step,layer);
                bool lower = u+v <= 1;
                float cx = lower ? x : x+Step, cz = lower ? z : z+Step;
                float corner = Sample(owner,cx,cz,layer);
                float y = lower ? corner*(1-u-v) + right*u + top*v :
                    corner*(u+v-1) + right*(1-v) + top*(1-u);
                if (y <= p.y+1.5f) return y;
                if (!swimming || y-p.y > 9) continue;
                float a = Thickness(owner,cx,cz,layer);
                float b = Thickness(owner,x+Step,z,layer), c = Thickness(owner,x,z+Step,layer);
                float thickness = lower ? a*(1-u-v) + b*u + c*v : a*(u+v-1) + b*(1-v) + c*(1-u);
                ceiling = Mathf.Min(ceiling,y-thickness);
            }
            return float.NegativeInfinity;
        }

        // Resolve against the same triangles on the host and client. A vertical
        // rift wall must never lift a diver through the shelf or pin their ascent.
        internal static Vector3 SwimMotion(Vector3 feet, Vector3 motion, float height)
        {
            float stride = motion.magnitude;
            Vector3 step = motion;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                var end = feet+step;
                float floor = WaterColumn(end,true,out float ceiling)+.12f;
                ceiling -= height+.14f;
                if (floor <= end.y && end.y <= ceiling) return step;
                float dy = Mathf.Clamp(end.y,floor,ceiling)-feet.y;
                // A network correction can leave the current column overlapping
                // stone. Resolve it vertically only after dropping lateral travel.
                bool sameColumn = step.x == 0 && step.z == 0;
                if (floor <= ceiling && (sameColumn || Mathf.Abs(dy) <= stride+.0001f))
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
            var small = Resources.Load<GameObject>("Shoals/Outer").GetComponentsInChildren<MeshFilter>(true);
            fronds = new Material(abyss);
            fronds.SetFloat("_Sway",1);
            sand = new Material(glaze.shader);
            sand.SetTexture("_Brush",strokes);
            var deep = Resources.Load<GameObject>("Abyss/Outer").GetComponentsInChildren<MeshFilter>(true);
            var simplified = Resources.Load<GameObject>("Seafloor/Outer").GetComponentsInChildren<MeshFilter>(true);
            foreach (var band in book.levels)
            foreach (var table in new[]{band.structures,band.vegetation,band.details,band.landmarks,band.groundCover})
            foreach (var patch in table)
            {
                if (!patch.mesh) continue;
                bool low = table == band.groundCover;
                finishes[patch] = low ? (patch.sways ? tufts : finds) :
                    patch.abyss ? (patch.sways ? fronds : abyss) : (patch.sways ? foliage : glaze);
                string model = patch.mesh.name;
                if (model.StartsWith("GalleonSpire")) finishes[patch] = wreck;
                if (model.StartsWith("CanopyCrown")) finishes[patch] = wreckRibs;
                if (model=="Salvage") finishes[patch] = salvage;
                batches[patch] = new List<Matrix4x4>(128);
                string lodName = patch.mesh.name+"_Far";
                var far = System.Array.Find(low ? small : patch.abyss ? deep : simplified,m => m.name == lodName);
                if (!far) continue;
                lod[patch] = far.sharedMesh;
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

        int BuildIndices(Vector3 corner, int layer)
        {
            // Sample one cell past the tile so only true shaft boundaries get walls.
            for (int z = 0; z < Padded; z++)
            for (int x = 0; x < Padded; x++)
                openings[z*Padded+x] = Open(ocean,corner.x+(x-1)*Step,corner.z+(z-1)*Step,layer);

            int n = 0;
            void Quad(int a, int b, int c, int d)
            {
                triangles[n++] = a;
                triangles[n++] = b;
                triangles[n++] = c;
                triangles[n++] = c;
                triangles[n++] = b;
                triangles[n++] = d;
            }
            for (int z = 0; z < Cells; z++)
            for (int x = 0; x < Cells; x++)
            {
                int i = (z+1)*Padded+x+1;
                if (openings[i]) continue;
                int a = z*Row+x, b = a+Row, c = a+1, d = b+1;
                Quad(a,b,c,d);
                Quad(a+Surface,c+Surface,b+Surface,d+Surface);
                if (openings[i-1])      Quad(b,a,b+Surface,a+Surface);
                if (openings[i+1])      Quad(c,d,c+Surface,d+Surface);
                if (openings[i-Padded]) Quad(a,c,a+Surface,c+Surface);
                if (openings[i+Padded]) Quad(d,b,d+Surface,b+Surface);
            }
            return n;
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
            // fragments in seeded groups of chambers, independent of tile order.
            var last = book.levels[book.levels.Length-1];
            bool endless = layer > 0 && Shelf(layer) > last.minDepth + 2*Interval;
            var sector = new Stream { state = unchecked((uint)(layer/3*19349663 ^ tile.seed)) };
            float current = endless ? sector.Roll() : .5f;
            var relics = endless ? book.levels[(int)(sector.Roll()*book.levels.Length)] : last;
            var mineral = new Color(.64f+.72f*current,1,1.36f-.72f*current);
            for (int i = 0; i < Surface; i++)
            {
                float x = corner.x + i%Row*Step;
                float z = corner.z + i/Row*Step;
                float y = Sample(ocean,x,z,layer);
                points[i] = new Vector3(x,y,z);
                points[i+Surface] = new Vector3(x,y-Thickness(ocean,x,z,layer),z);
                float t = book.Blend(sea-y,out var a,out var b);
                colors[i] = Color.Lerp(a.sediment,b.sediment,t).linear * mineral;
                // Terrain alpha separates the planted surface from the rock underneath.
                colors[i].a = 1;
                colors[i+Surface] = colors[i];
                colors[i+Surface].a = 0;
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
                normals[i+Surface] = -normals[i];
            }
            int count = BuildIndices(corner,layer);
            float blend = book.Blend(sea-points[Surface/2].y,out var shallow,out var deep);
            tile.lighting.SetVector("_Spill",Color.Lerp(shallow.spillColor,deep.spillColor,blend));
            tile.lighting.SetFloat("_Magma",Mathf.Lerp(shallow.magma,deep.magma,blend));
            tile.mesh.vertices = points;
            tile.mesh.normals = normals;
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
                Stamp(local.x,local.z,site.entry.radius*.59f,false);
            }
            if (count > 0 && tile.detail != Detail.Bed)
                Plant(tile,key,corner,sea,endless,current,relics);
            tile.footprint.SetPixels32(irradiance);
            tile.footprint.Apply(false);
        }

        void Plant(Tile tile, Vector2Int key, Vector3 corner, float sea, bool endless, float current, BiomeCatalog.Biome relics)
        {
            int layer = tile.layer;
            var stream = new Stream { state = unchecked((uint)(key.x*73856093 ^ key.y*19349663 ^ layer*83492791 ^ tile.seed)) };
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
                    var item = stream.Pick(habitat.landmarks);
                    if (Place(tile,p,item,ref stream,true)) break;
                }
            }
            // Noise reserves open stretches of sand between irregular islands of growth.
            for (int j = 0; j < 33; j++)
            {
                var p = corner + new Vector3(Width*stream.Roll(),0,Width*stream.Roll());
                p.y = TileHeight(p.x-corner.x,p.z-corner.z,out _);
                float t = book.Blend(sea-p.y,out var lower,out var upper);
                var band = stream.Roll() < t ? upper : lower;
                float cover = Mathf.PerlinNoise(p.x*.067f + (tile.seed&1023),p.z*.067f+19);
                if (cover < .34f || stream.Roll() > band.coverage*(.5f+current)) continue;
                bool reef = stream.Roll() < .61f;
                if (reef && !Place(tile,p,stream.Pick(band.structures),ref stream,false)) continue;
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
                bool arch = landmark.mesh.name.Contains("Vault") || landmark.mesh.name.StartsWith("TempleSpire");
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

        bool Place(Tile tile, Vector3 p, Patch item, ref Stream rng, bool landmark, bool low = false)
        {
            if (item == null) return false;
            float size = Mathf.Lerp(item.scale.x,item.scale.y,rng.Roll());
            float radius = item.radius*size;
            float x = p.x - tile.key.x*Width, z = p.z - tile.key.y*Width;
            if (x < radius || z < radius || x > Width-radius || z > Width-radius) return false;
            if (Reserved(ocean,p.x,p.z,tile.layer,radius)) return false;
            if (Rim(ocean,p.x,p.z,tile.layer) < radius + 1.5f) return false;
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
            var align = landmark ? Quaternion.identity : Quaternion.FromToRotation(Vector3.up,n);
            var rotation = align * Quaternion.Euler(0,yaw,0);
            p -= n * ((low ? .026f : .065f)*size);
            var pose = Matrix4x4.TRS(p,rotation,Vector3.one*size);
            tile.garden.Add((item,pose));
            if (landmark && item.abyss) tile.beacon = pose;
            Stamp(x,z,radius,item.spill);
            footprints.Add(new Vector3(x,radius,z));
            return true;
        }

        void LateUpdate()
        {
            var camera = Camera.main;
            if (!camera || !ocean.HasFloor) return;
            Vector3 eye = streamingEye = camera.transform.position;
            var center = new Vector2Int(Mathf.FloorToInt(eye.x/Width),Mathf.FloorToInt(eye.z/Width));
            GeometryUtility.CalculateFrustumPlanes(camera,frustum);
            foreach (var batch in batches.Values) batch.Clear();
            foreach (var batch in distant.Values) batch.Clear();
            var draw = new RenderParams(sand) { camera = camera, shadowCastingMode = ShadowCastingMode.Off };
            var drift = new RenderParams(wisps) { camera = camera, shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false, lightProbeUsage = LightProbeUsage.Off };
            wisps.SetFloat("_DriftClock",ocean.WaveTime);
            quality = OceanRenderer.SceneryQuality;
            bool low = quality == 0, high = quality == 2;
            int radius = low ? 2 : Radius;
            float groundRange = low ? 40 : FullRange;
            float detailRange = low ? 8 : high ? 21 : 14;
            float wispRange = low ? 19 : high ? 52 : 29;
            wisps.SetFloat("_WispRange",wispRange);
            sand.SetFloat("_LowDetail",low ? 1 : 0);
            int budget = low ? 2 : 3;
            float depth = ocean.Settings.waterLevel-eye.y;
            int nearest = Mathf.Max(1,1+Mathf.RoundToInt((depth-First)/Interval));
            // Concentric rings ensure teleports reveal the nearest terrain first.
            for (int ring = 0; ring <= radius; ring++)
            for (int pass=0; pass<4; pass++)
            {
                int layer = pass switch { 0 => 0, 1 => nearest, 2 => nearest+1, _ => nearest-1 };
                if (pass==0 ? depth>157 : layer<1 || ring>2 || Mathf.Abs(Shelf(layer)-depth)>55) continue;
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
                    int slot = (key.x%Side+Side)%Side + Side*((key.y%Side+Side)%Side);
                    if (layer>0)
                        slot = Side*Side + layer%3*25 + (key.x%5+5)%5 + 5*((key.y%5+5)%5);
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
                        if (d > detailRange*detailRange && distant.TryGetValue(kind,out var far)) far.Add(pose);
                        else batches[kind].Add(pose);
                    }
                }
            }
            draw.matProps = null;
            Draw(draw,batches,false);
            Draw(draw,distant,true);
        }

        void Draw(RenderParams draw, Dictionary<Patch,List<Matrix4x4>> groups, bool far)
        {
            foreach (var entry in groups)
            {
                var group = entry.Value;
                if (group.Count == 0) continue;
                draw.material = finishes[entry.Key];
                if (quality == 0)
                {
                    fade.SetFloat("_FadeDistance",DrawRange(entry.Key));
                    draw.matProps = fade;
                }
                for (int first = 0; first < group.Count; first += 500)
                    Graphics.RenderMeshInstanced(draw, far ? lod[entry.Key] : entry.Key.mesh, 0, group,
                        Mathf.Min(500,group.Count-first), first);
            }
        }

        void OnDestroy()
        {
            foreach (var tile in pool)
                if (tile != null) { Destroy(tile.mesh); Destroy(tile.footprint); }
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
