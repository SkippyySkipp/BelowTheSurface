using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Patch = BelowTheSurface.Ocean.BiomeCatalog.Patch;

namespace BelowTheSurface.Ocean
{
    // Clients stream a bounded window. The host samples the same surface at any coordinate.
    public sealed class Seafloor : MonoBehaviour
    {
        const int Step = 2, Cells = 12, Width = Cells * Step, Row = Cells + 1;
        const int Radius = 3, Side = Radius * 2 + 1;
        readonly Tile[] pool = new Tile[Side * Side];
        readonly Vector3[] points = new Vector3[Row * Row];
        readonly Color[] colors = new Color[Row * Row];
        readonly int[] triangles = new int[Cells * Cells * 6];
        readonly Dictionary<Patch,List<Matrix4x4>> batches = new();
        readonly Dictionary<Patch,List<Matrix4x4>> distant = new();
        readonly Dictionary<Patch,Mesh> lod = new();
        readonly Plane[] frustum = new Plane[6];
        readonly List<Vector3> footprints = new(192);
        Material sand, glaze, foliage;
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
            public int seed;
        }

        // Fold broad shelves into channels. Local relief blends continuously across the shelf breaks.
        static float Sample(OceanRenderer owner, float x, float z)
        {
            var config = owner.Settings;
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
            // Rare outer rifts continue past the current suit progression.
            depth += config.riftDrop * Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.018f,1.17f,basin));
            float t = owner.Biomes.Blend(depth,out var a,out var b);
            float wavelength = Mathf.Lerp(a.wavelength,b.wavelength,t);
            float relief = Mathf.PerlinNoise(x/wavelength+phase,z/wavelength+53)-.5f;
            depth += (2*relief+.23f*Mathf.Sin(.62f*x+.44f*z+curl*7))*Mathf.Lerp(a.relief,b.relief,t);
            return config.waterLevel - Mathf.Max(6,depth);
        }

        // Use the exact diagonal of the rendered triangles even on a headless host.
        public static float Height(Vector3 p) => Height(p, out _);

        static float Height(Vector3 p, out Vector3 normal)
        {
            normal = Vector3.up;
            var owner = OceanRenderer.Active;
            if (!owner || !owner.HasFloor) return float.NegativeInfinity;
            float x = Mathf.Floor(p.x / Step)*Step, z = Mathf.Floor(p.z / Step)*Step;
            float u = (p.x-x)/Step, v = (p.z-z)/Step;
            float right = Sample(owner,x+Step,z), top = Sample(owner,x,z+Step);
            if (u+v <= 1)
            {
                float low = Sample(owner,x,z);
                normal = new Vector3(low-right,Step,low-top);
                return low*(1-u-v) + right*u + top*v;
            }
            float high = Sample(owner,x+Step,z+Step);
            normal = new Vector3(top-high,Step,right-high);
            return high*(u+v-1) + right*(1-v) + top*(1-u);
        }

        void Start()
        {
            ocean = GetComponent<OceanRenderer>();
            book = ocean.Biomes;
            glaze = Resources.Load<Material>("Seafloor/Colony");
            foliage = new Material(glaze);
            foliage.SetFloat("_Sway",1);
            sand = new Material(glaze.shader);
            var simplified = Resources.Load<GameObject>("Seafloor/Outer").GetComponentsInChildren<MeshFilter>(true);
            foreach (var band in book.levels)
            foreach (var table in new[]{band.structures,band.vegetation,band.details,band.landmarks})
            foreach (var patch in table)
            {
                if (!patch.mesh) continue;
                batches[patch] = new List<Matrix4x4>(128);
                string lodName = patch.mesh.name+"_Far";
                var far = System.Array.Find(simplified,m => m.name == lodName);
                if (!far) continue;
                lod[patch] = far.sharedMesh;
                distant[patch] = new List<Matrix4x4>(256);
            }
            int n = 0;
            for (int z = 0; z < Cells; z++)
            for (int x = 0; x < Cells; x++)
            {
                int a = z*Row + x;
                triangles[n++] = a;
                triangles[n++] = a+Row;
                triangles[n++] = a+1;
                triangles[n++] = a+1;
                triangles[n++] = a+Row;
                triangles[n++] = a+Row+1;
            }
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

        void Fill(Tile tile, Vector2Int key)
        {
            tile.key = key;
            tile.seed = ocean.FloorSeed;
            float sea = ocean.Settings.waterLevel;
            var corner = new Vector3(key.x*Width,0,key.y*Width);
            for (int i = 0; i < points.Length; i++)
            {
                float x = corner.x + i%Row*Step;
                float z = corner.z + i/Row*Step;
                float y = Sample(ocean,x,z);
                points[i] = new Vector3(x,y,z);
                float t = book.Blend(sea-y,out var a,out var b);
                colors[i] = Color.Lerp(a.sediment,b.sediment,t).linear;
            }
            bool fresh = tile.mesh.vertexCount == 0;
            tile.mesh.vertices = points;
            tile.mesh.colors = colors;
            if (fresh) tile.mesh.triangles = triangles;
            tile.mesh.RecalculateBounds();
            tile.garden.Clear();
            footprints.Clear();
            System.Array.Clear(irradiance,0,irradiance.Length);
            var stream = new Stream { state = unchecked((uint)(key.x*73856093 ^ key.y*19349663 ^ tile.seed)) };
            // A vault gets a clear approach. Choose on the flatter shelves and align to the contour.
            if (stream.Roll() < .58f)
            {
                for (int i = 0; i < 5; i++)
                {
                    var p = corner + new Vector3(6+12*stream.Roll(),0,6+12*stream.Roll());
                    p.y = Height(p,out var slope);
                    slope.Normalize();
                    if (slope.y < .94f) continue;
                    var item = stream.Pick(book.At(sea-p.y).landmarks);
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
                if (cover < .34f || stream.Roll() > band.coverage) continue;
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
            tile.footprint.SetPixels32(irradiance);
            tile.footprint.Apply(false);
        }

        bool Place(Tile tile, Vector3 p, Patch item, ref Stream rng, bool landmark)
        {
            if (item == null) return false;
            float size = Mathf.Lerp(item.scale.x,item.scale.y,rng.Roll());
            float radius = item.radius*size;
            float x = p.x - tile.key.x*Width, z = p.z - tile.key.y*Width;
            if (x < radius || z < radius || x > Width-radius || z > Width-radius) return false;
            foreach (var other in footprints)
            {
                float dx = x-other.x, dz = z-other.z;
                float gap = other.y+radius;
                if (dx*dx+dz*dz < gap*gap) return false;
            }
            p.y = TileHeight(x,z,out var n);
            n.Normalize();
            if (n.y < .58f || p.y+item.mesh.bounds.max.y*size > ocean.Settings.waterLevel-.75f) return false;
            float yaw = rng.Roll()*360;
            if (landmark && radius > 2.6f)
            {
                yaw = Mathf.Atan2(n.x,n.z)*Mathf.Rad2Deg;
                var axis = Quaternion.Euler(0,yaw,0)*Vector3.right*2.6f*size;
                float left = Height(p-axis), right = Height(p+axis);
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
            p -= n * (.065f*size);
            tile.garden.Add((item,Matrix4x4.TRS(p,rotation,Vector3.one*size)));
            Stamp(x,z,radius,item.spill);
            footprints.Add(new Vector3(x,radius,z));
            return true;
        }

        void LateUpdate()
        {
            var camera = Camera.main;
            if (!camera || !ocean.HasFloor) return;
            Vector3 eye = camera.transform.position;
            var center = new Vector2Int(Mathf.FloorToInt(eye.x/Width),Mathf.FloorToInt(eye.z/Width));
            GeometryUtility.CalculateFrustumPlanes(camera,frustum);
            foreach (var batch in batches.Values) batch.Clear();
            foreach (var batch in distant.Values) batch.Clear();
            var draw = new RenderParams(sand) { camera = camera, shadowCastingMode = ShadowCastingMode.Off };
            int budget = 2;
            // Concentric rings ensure teleports reveal the nearest terrain first.
            for (int ring = 0; ring <= Radius; ring++)
            for (int z = -ring; z <= ring; z++)
            for (int x = -ring; x <= ring; x++)
            {
                if (Mathf.Max(Mathf.Abs(x),Mathf.Abs(z)) != ring) continue;
                Vector2Int key = center + new Vector2Int(x,z);
                int slot = (key.x%Side+Side)%Side + Side*((key.y%Side+Side)%Side);
                var tile = pool[slot];
                if (tile == null || tile.key != key || tile.seed != ocean.FloorSeed)
                {
                    if (budget == 0) continue;
                    budget--;
                    tile = pool[slot] ??= new Tile();
                    Fill(tile,key);
                }
                if (tile.mesh.bounds.SqrDistance(eye) > 72*72) continue;
                var bounds = tile.mesh.bounds;
                bounds.Expand(16);
                if (!GeometryUtility.TestPlanesAABB(frustum,bounds)) continue;
                draw.matProps = tile.lighting;
                Graphics.RenderMesh(draw,tile.mesh,0,Matrix4x4.identity);
                if (tile.mesh.bounds.SqrDistance(eye) > 52*52) continue;
                foreach (var (kind,pose) in tile.garden)
                {
                    float d = ((Vector3)pose.GetColumn(3)-eye).sqrMagnitude;
                    if (d >= kind.distance*kind.distance) continue;
                    if (d > 14*14 && distant.TryGetValue(kind,out var far)) far.Add(pose);
                    else batches[kind].Add(pose);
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
                draw.material = entry.Key.sways ? foliage : glaze;
                for (int first = 0; first < group.Count; first += 500)
                    Graphics.RenderMeshInstanced(draw, far ? lod[entry.Key] : entry.Key.mesh, 0, group,
                        Mathf.Min(500,group.Count-first), first);
            }
        }

        void OnDestroy()
        {
            foreach (var tile in pool)
                if (tile != null) { Destroy(tile.mesh); Destroy(tile.footprint); }
            if (sand) Destroy(sand);
            if (foliage) Destroy(foliage);
        }
    }
}
