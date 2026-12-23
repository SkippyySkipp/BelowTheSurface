using System.Collections.Generic;
using UnityEngine;

namespace BelowTheSurface.Ocean
{
    public sealed partial class Seafloor
    {
        internal struct Site
        {
            public DiscoveryCatalog.Entry entry;
            public Vector3 position;
            public Quaternion rotation;
            public Vector3Int cell;
            public int seed, variation, tier;
            public float rank, loot, depth;
            public int catchValue;
            public string Key => $"{seed}.{cell.x}.{cell.y}.{cell.z}.{entry.id}";
            public Vector3 Point(int index) => position + rotation * entry.interactions[index];
        }

        // Cache decisions, never scene objects. A cold query must yield the same answer
        // for physics, a dedicated server and a client arriving from the opposite side.
        internal sealed class DiscoveryMap
        {
            readonly Dictionary<Vector3Int, Site> candidates = new();
            readonly Dictionary<Vector3Int, Site> resolved = new();
            readonly Dictionary<Vector2Int, DeepWater.Stack> spires = new();
            float spireCoverage,sunlitChance;
            internal bool Tower(OceanRenderer owner,int x,int z,out DeepWater.Stack stone)
            {
                if (seed!=owner.FloorSeed || water!=owner.Settings.waterLevel) Reset(owner);
                if (sunlitChance!=owner.Settings.sunlitSpireChance || spireCoverage!=owner.Settings.spireCoverage || spires.Count>=512)
                {
                    sunlitChance=owner.Settings.sunlitSpireChance;
                    spireCoverage=owner.Settings.spireCoverage;
                    spires.Clear();
                }
                var key=new Vector2Int(x,z);
                if (!spires.TryGetValue(key,out stone)) spires[key]=stone=DeepWater.PlaceTower(owner,x,z);
                return stone.layers>0;
            }
            int seed;

            // Physics, anchor and fish queries repeatedly visit the same 2 m vertices.
            // A direct-mapped cache bounds memory even when crews separate by kilometres.
            struct Vertex
            {
                public float x, z, y;
                public bool valid;
            }
            readonly Vertex[] vertices = new Vertex[128*128];
            float water;
            internal float VertexHeight(OceanRenderer owner, float x, float z)
            {
                if (seed != owner.FloorSeed || water != owner.Settings.waterLevel)
                    Reset(owner);
                int slot = ((int)(x / Step) & 127) + (((int)(z / Step) & 127) << 7);
                ref Vertex cell = ref vertices[slot];
                if (cell.valid && cell.x == x && cell.z == z) return cell.y;
                float y = Sample(owner,x,z,0);
                cell = new Vertex { x=x,z=z,y=y,valid=true };
                return y;
            }

            void Reset(OceanRenderer owner)
            {
                seed = owner.FloorSeed;
                water = owner.Settings.waterLevel;
                spires.Clear();
                candidates.Clear();
                resolved.Clear();
                System.Array.Clear(vertices,0,vertices.Length);
            }

            internal Site Get(OceanRenderer owner, Vector3Int cell)
            {
                if (seed != owner.FloorSeed || water != owner.Settings.waterLevel) Reset(owner);
                if (candidates.Count >= 4096)
                {
                    candidates.Clear();
                    resolved.Clear();
                }
                if (resolved.TryGetValue(cell, out var site)) return site;
                site = Candidate(owner, cell);
                if (site.entry != null && !Wins(owner, site)) site = default;
                resolved[cell] = site;
                return site;
            }

            bool Wins(OceanRenderer owner, Site site)
            {
                // Jitter stays inside +/- 6 m and separation is capped at two cells.
                for (int z = -2; z <= 2; z++)
                    for (int x = -2; x <= 2; x++)
                    {
                        if (x == 0 && z == 0) continue;
                        var adjacent = Candidate(owner, site.cell + new Vector3Int(x, 0, z));
                        if (adjacent.entry == null || adjacent.rank < site.rank) continue;
                        if (adjacent.rank == site.rank && (x < 0 || x == 0 && z < 0)) continue;
                        float gap = Mathf.Max(site.entry.separation, adjacent.entry.separation);
                        if (PlanarDistanceSquared(adjacent.position, site.position) < gap * gap) return false;
                    }
                return true;
            }

            Site Candidate(OceanRenderer owner, Vector3Int cell)
            {
                if (!candidates.TryGetValue(cell, out var candidate))
                    candidates[cell] = candidate = Propose(owner, cell);
                return candidate;
            }

            Site Propose(OceanRenderer owner, Vector3Int cell)
            {
                var atlas = DiscoveryCatalog.Current;
                if (!atlas) return default;
                int layer = cell.y;
                var random = new Stream
                {
                    state = unchecked((uint)(seed ^ cell.x * 73856093 ^
                    cell.z * 19349663 ^ layer * 83492791 ^ 0x57ab463))
                };
                random.Roll(); random.Roll();
                bool nursery = layer == 0 && cell.x == -1 && cell.z == 0;
                if (random.Roll() >= atlas.density && (!nursery || atlas.density <= 0)) return default;
                // Most of the upper shelf is sloped. Try another sheltered spot before
                // leaving a cell empty, without relaxing any of the clearance checks.
                for (int i = 0; i < (layer == 0 ? 3 : 1); i++)
                {
                    var proposal = Fit(owner, atlas, cell, nursery, ref random);
                    if (proposal.entry != null) return proposal;
                }
                return default;
            }

            Site Fit(OceanRenderer owner, DiscoveryCatalog atlas, Vector3Int cell, bool nursery, ref Stream random)
            {
                int layer = cell.y;
                float x = (cell.x + .5f) * Width, z = (cell.z + .5f) * Width;
                float sea = owner.Settings.waterLevel;
                float depth = sea - Natural(owner, x, z, layer);
                var band = owner.Biomes.At(depth);
                var entry = atlas.Choose(band, depth, random.Roll());
                if (entry == null) return default;
                float radius = entry.radius;
                float jitter = Mathf.Clamp(Width * .5f - radius - 2, 0, 6);
                x += (random.Roll() * 2 - 1) * jitter;
                z += (random.Roll() * 2 - 1) * jitter;
                float height = Natural(owner, x, z, layer);
                depth = sea - height;
                if (depth < entry.minimumDepth || owner.Biomes.At(depth) != band) return default;
                // Reject steep escarpments rather than making a terrace across a cliff.
                for (int k = 0; k < 8; k++)
                {
                    float angle = k * (Mathf.PI * .25f);
                    float px = x + radius * Mathf.Cos(angle), pz = z + radius * Mathf.Sin(angle);
                    if (Mathf.Abs(Natural(owner, px, pz, layer) - height) > 3.6f) return default;
                }
                return new Site
                {
                    entry = entry,
                    cell = cell,
                    seed = seed,
                    position = new Vector3(x, height, z),
                    rotation = Quaternion.Euler(0, random.Roll() * 360, 0),
                    depth = depth,
                    tier = band.requiredTier,
                    variation = (int)(random.Roll() * entry.variations.Length),
                    rank = nursery ? 2 : random.Roll(),
                    loot = random.Roll(),
                    catchValue = band.catchValue
                };
            }
        }

        static float PlanarDistanceSquared(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return dx * dx + dz * dz;
        }

        internal static Site At(OceanRenderer owner, float x, float z, int layer) =>
            owner.Discoveries.Get(owner, new Vector3Int(Mathf.FloorToInt(x / Width), layer, Mathf.FloorToInt(z / Width)));

        internal static bool Reserved(OceanRenderer owner, float x, float z, int layer, float radius)
        {
            var site = At(owner, x, z, layer);
            if (site.entry == null) return false;
            float gap = site.entry.radius + radius;
            return PlanarDistanceSquared(new Vector3(x, 0, z), site.position) < gap * gap;
        }

        static float Sample(OceanRenderer owner, float x, float z, int layer)
        {
            float bed = Natural(owner, x, z, layer);
            var site = At(owner, x, z, layer);
            if (site.entry == null) return bed;
            float distance = Mathf.Sqrt(PlanarDistanceSquared(new Vector3(x, 0, z), site.position));
            float edge = Mathf.Min(Width * .5f - Mathf.Abs(x - (site.cell.x + .5f) * Width),
                Width * .5f - Mathf.Abs(z - (site.cell.z + .5f) * Width));
            float skirt = Mathf.Min(edge, site.entry.radius + 3 - distance);
            return Mathf.SmoothStep(bed, site.position.y, skirt / 1.75f);
        }

        internal static void Nearby(OceanRenderer ocean, Vector3 eye, float range, List<Site> results)
        {
            const int layer=0;
            {
                for (int z = Mathf.FloorToInt((eye.z - range) / Width); z <= Mathf.FloorToInt((eye.z + range) / Width); z++)
                    for (int x = Mathf.FloorToInt((eye.x - range) / Width); x <= Mathf.FloorToInt((eye.x + range) / Width); x++)
                    {
                        var site = ocean.Discoveries.Get(ocean, new Vector3Int(x, layer, z));
                        if (site.entry != null && (site.position - eye).sqrMagnitude < range * range) results.Add(site);
                    }
            }
        }
    }
}
