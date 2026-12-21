using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BelowTheSurface.Ocean
{
    // World-space vertices keep the bottom independent of the surface's follow snap.
    public sealed class Seafloor : MonoBehaviour
    {
        const int Step = 2, Cells = 12, Width = Cells * Step, Row = Cells + 1;
        const int Radius = 3, Side = Radius * 2 + 1;
        readonly Tile[] pool = new Tile[Side * Side];
        readonly Vector3[] points = new Vector3[Row * Row];
        readonly Color[] colors = new Color[Row * Row];
        readonly int[] triangles = new int[Cells * Cells * 6];
        readonly Mesh[] models = new Mesh[8];
        readonly List<Matrix4x4>[] batches = new List<Matrix4x4>[8];
        Material sand, glaze;
        OceanRenderer ocean;
        FishSchool school;

        sealed class Tile
        {
            public readonly Mesh mesh = new Mesh { name = "Ocean bed" };
            public readonly List<(int kind, Matrix4x4 pose)> garden = new(64);
            public Vector2Int key;
            public int seed;
        }

        static float Sample(OceanRenderer owner, float x, float z)
        {
            var config = owner.Settings;
            float frequency = 1f / Mathf.Max(40, config.basinSpacing);
            float u = x * frequency, v = z * frequency;
            float offset = (owner.FloorSeed & 65535) * .0071f;
            float warp = Mathf.PerlinNoise(u + offset, v + 19) - .5f;
            float shelf = Mathf.PerlinNoise(u*.74f + 23, v*.74f + offset);
            float channel = Mathf.Abs(Mathf.Sin(3.14f * (u*.63f + v*.33f + warp*.55f)));
            float basin = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.25f,.95f,channel));
            float relief = Mathf.PerlinNoise(u*4 + offset, v*4 + 17) - .5f;
            float depth = 12 + 12*warp + 6*relief + basin *
                (config.trenchDepth * Mathf.Lerp(.37f,1.12f,shelf) + relief*14);
            // Form ledges between drop-offs without breaking continuity at tile edges.
            depth -= 3.6f * Mathf.Sin((depth-24f) * (Mathf.PI/15f));
            return config.waterLevel - Mathf.Max(7, depth);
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
            school = FindAnyObjectByType<FishSchool>();
            glaze = Resources.Load<Material>("Seafloor/Colony");
            sand = new Material(glaze.shader);
            string[] names = { "Strata", "Rose", "Flute", "Beacon" };
            for (int i = 0; i < models.Length; i++)
            {
                var asset = Resources.Load<GameObject>("Seafloor/" + names[i/2] + i%2);
                models[i] = asset.GetComponentInChildren<MeshFilter>().sharedMesh;
                batches[i] = new List<Matrix4x4>(512);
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

        void Fill(Tile tile, Vector2Int key)
        {
            tile.key = key;
            tile.seed = ocean.FloorSeed;
            var config = ocean.Settings;
            for (int i = 0; i < points.Length; i++)
            {
                float x = key.x*Width + i%Row*Step;
                float z = key.y*Width + i/Row*Step;
                float y = Sample(ocean,x,z);
                points[i] = new Vector3(x,y,z);
                colors[i] = config.sediment.Evaluate((config.waterLevel-y)/100f).linear;
            }
            bool fresh = tile.mesh.vertexCount == 0;
            tile.mesh.vertices = points;
            tile.mesh.colors = colors;
            if (fresh)
                tile.mesh.triangles = triangles;
            tile.mesh.RecalculateBounds();
            tile.garden.Clear();
            if (!school || config.gardens.Length == 0) return;
            var rng = new System.Random(unchecked(key.x*73856093 ^ key.y*19349663 ^ tile.seed));
            float Roll() => (float)rng.NextDouble();
            for (int i = 0; i < 20; i++)
            {
                if (Roll() > config.gardenDensity) continue;
                float x = (key.x+Roll())*Width, z = (key.y+Roll())*Width;
                float size = .45f + Roll()*1.45f;
                int members = 2 + rng.Next(4);
                for (int j = 0; j < members; j++)
                {
                    float angle = Roll()*Mathf.PI*2;
                    float distance = j == 0 ? 0 : size*(.45f+Roll());
                    Vector3 p = new(x+distance*Mathf.Cos(angle),0,z+distance*Mathf.Sin(angle));
                    p.y = Height(p, out var normal);
                    normal.Normalize();
                    float depth = config.waterLevel-p.y;
                    float band = depth + Roll()*10-5;
                    int zone = 0;
                    while (zone+1 < school.Zones.Count && band >= school.Zones[zone+1].startsAt) zone++;
                    var garden = config.gardens[Mathf.Min(zone,config.gardens.Length-1)];
                    int kind = j == 0 || Roll() < garden.rockChance ? 0 : (int)garden.species;
                    float scale = size*(kind == 0 ? .8f : garden.scale*(.32f + Roll()*.6f));
                    Vector3 dimensions = Vector3.one*scale;
                    if (kind == 0) dimensions.y *= Mathf.Lerp(.36f,1.65f,Mathf.Clamp01(depth/95));
                    var rotation = Quaternion.FromToRotation(Vector3.up,normal) * Quaternion.Euler(0,Roll()*360,0);
                    p -= normal*(dimensions.y*.1f);
                    var pose = Matrix4x4.TRS(p,rotation,dimensions);
                    tile.garden.Add((kind,pose));
                }
            }
        }

        void LateUpdate()
        {
            var camera = Camera.main;
            if (!camera || !ocean.HasFloor) return;
            Vector3 eye = camera.transform.position;
            var center = new Vector2Int(Mathf.FloorToInt(eye.x/Width),Mathf.FloorToInt(eye.z/Width));
            foreach (var batch in batches) batch.Clear();
            var draw = new RenderParams(sand) { camera = camera, shadowCastingMode = ShadowCastingMode.Off };
            int budget = 4;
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
                Graphics.RenderMesh(draw,tile.mesh,0,Matrix4x4.identity);
                if (tile.mesh.bounds.SqrDistance(eye) > 44*44) continue;
                foreach (var (kind,pose) in tile.garden)
                {
                    float d = ((Vector3)pose.GetColumn(3)-eye).sqrMagnitude;
                    if (d < 42*42) batches[kind*2 + (d > 14*14 ? 1 : 0)].Add(pose);
                }
            }
            draw.material = glaze;
            for (int i = 0; i < batches.Length; i++)
            for (int first = 0; first < batches[i].Count; first += 500)
                Graphics.RenderMeshInstanced(draw, models[i], 0, batches[i],
                    Mathf.Min(500,batches[i].Count-first), first);
        }

        void OnDestroy()
        {
            foreach (var tile in pool)
                if (tile != null) Destroy(tile.mesh);
            if (sand) Destroy(sand);
        }
    }
}
