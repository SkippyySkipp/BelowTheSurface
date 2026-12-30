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
            public float Radius => MermaidCourt.IsCastle(this) ? MermaidCourt.Radius : entry.radius;
            public int catchValue;
            public string Key => $"{seed}.{cell.x}.{cell.y}.{cell.z}.{entry.id}";
            // Use the existing seeded roll. Pooling and streaming never reroll a find.
            public int TreasureGrade => MermaidCourt.IsCastle(this) ? 0 : loot >= .98f ? 2 : loot >= .90f ? 1 : 0;
            public string CofferName => TreasureGrade == 2 ? "Crown of tides" : TreasureGrade == 1 ? "Starfall cache" : "Salvage";
            public Vector3 CacheOffset(int index)
            {
                var p = entry.interactions[index];
                if (MermaidCourt.IsCastle(this)) return p + Vector3.up * (MermaidCourt.VaultY + .115f);
                // Leave raised foundations clear. These sites have exposed sediment under the lid.
                if (entry.id is "whale" or "wyrm" or "skiff" or "geode") p.y -= .115f;
                return p;
            }
            public Vector3 Point(int index) => position + rotation * CacheOffset(index);
        }

        // Cache decisions, never scene objects. A cold query must yield the same answer
        // for physics, a dedicated server and a client arriving from the opposite side.
        internal sealed class DiscoveryMap
        {
            readonly Dictionary<Vector3Int, Site> candidates = new();
            readonly Dictionary<Vector3Int, Site> resolved = new();
            readonly Dictionary<Vector3Int, List<Site>> foundations = new();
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
                foundations.Clear();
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

            // A rotated court can cover parts of nine terrain tiles. Only the centre
            // cell owns the prefab, but all nine must agree on the bed and exclusion zone.
            internal Site Footprint(OceanRenderer owner, Vector3Int cell, float x, float z, float reach, Site own)
            {
                if (MermaidCourt.IsCastle(own)) return own;
                if (!foundations.TryGetValue(cell, out var courts))
                {
                    if (foundations.Count >= 4096) foundations.Clear();
                    for (int dz=-1; dz<=1; dz++)
                        for (int dx=-1; dx<=1; dx++)
                        {
                            var key = cell + new Vector3Int(dx,0,dz);
                            if (!MermaidCourt.IsCastle(Candidate(owner,key))) continue;
                            var court = Get(owner,key);
                            if (court.entry != null) (courts ??= new List<Site>(1)).Add(court);
                        }
                    foundations[cell] = courts;
                }
                if (courts != null)
                    foreach (var court in courts)
                        if (PlanarDistanceSquared(new Vector3(x,0,z),court.position) < reach * reach)
                            return court;
                return own;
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
                        if (MermaidCourt.IsCastle(site) || MermaidCourt.IsCastle(adjacent))
                            gap = Mathf.Max(gap, site.Radius + adjacent.Radius + 9);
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
                var centre=new Vector3((cell.x+.5f)*Width,0,(cell.z+.5f)*Width);
                int landing=Soundings.Near(centre.x,centre.z,31);
                if(landing>0)
                {
                    // Leave the approach clear and put a normal, persistent
                    // survey cache behind each landmark, in the next cell.
                    if(atlas.density<=0 || centre!=Soundings.Position(landing)+Vector3.forward*Width)return default;
                    float depth=Soundings.TargetDepth(landing);
                    var band=owner.Biomes.At(depth);
                    foreach(var entry in atlas.entries)
                    {
                        if(entry.id!=Soundings.Relic(landing) || !entry.Eligible(band,depth))continue;
                        return new Site{entry=entry,cell=cell,seed=seed,rank=4,
                            position=centre+Vector3.up*(owner.Settings.waterLevel-depth),depth=depth,
                            rotation=Quaternion.Euler(0,168,0),variation=(int)(random.Roll()*entry.variations.Length),
                            loot=random.Roll(),tier=band.requiredTier,catchValue=band.catchValue};
                    }
                    return default;
                }
                var bank=OffshoreBank.At(seed,centre);
                if(PassageAtlas.Distance(centre)<17)return default;
                if(bank.WreckCell(cell) && bank.SalvageOpen && atlas.density>0)
                {
                    var band=owner.Biomes.At(bank.depth);
                    foreach(var entry in atlas.entries)
                    {
                        if(entry.id!=bank.salvage || !entry.Eligible(band,bank.depth))continue;
                        // Use the normal survey, treasure, interaction and save paths.
                        // Give the wreck priority over random neighbouring foundations.
                        return new Site{entry=entry,cell=cell,seed=seed,rank=3,
                            position=bank.wreck+Vector3.up*(owner.Settings.waterLevel-bank.depth),
                            depth=bank.depth,rotation=Quaternion.Euler(0,bank.turn,0),
                            variation=(int)(random.Roll()*entry.variations.Length),loot=random.Roll(),
                            tier=band.requiredTier,catchValue=band.catchValue};
                    }
                }
                bool nursery = layer == 0 && cell.x == -1 && cell.z == 0;
                float draw = random.Roll();
                if (draw >= atlas.density && (!nursery || atlas.density <= 0)) return default;
                // Most of the upper shelf is sloped. Try another sheltered spot before
                // leaving a cell empty, without relaxing any of the clearance checks.
                for (int i = 0; i < (layer == 0 ? 3 : 1); i++)
                {
                    var proposal = Fit(owner, atlas, cell, nursery, ref random);
                    if (proposal.entry == null) continue;
                    // Preserve the guaranteed training site, royal courts, seed sequence and claim keys.
                    if (!nursery && !MermaidCourt.IsCastle(proposal) && draw >= atlas.density * .75f) return default;
                    return proposal;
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
                var site = new Site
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
                // Keep the original seed rolls and claim key. A large court needs
                // a flat footprint across tiles and clearance above its pearl spire.
                if (MermaidCourt.IsCastle(site))
                {
                    float cx=(cell.x+.5f)*Width, cz=(cell.z+.5f)*Width;
                    float baseY=Natural(owner,cx,cz,layer);
                    bool fits=sea-baseY>=MermaidCourt.MinimumDepth && owner.Biomes.At(sea-baseY)==band;
                    for(int k=0;fits && k<16;k++)
                    {
                        float a=k*Mathf.PI/8;
                        fits=Mathf.Abs(Natural(owner,cx+MermaidCourt.Radius*Mathf.Cos(a),cz+MermaidCourt.Radius*Mathf.Sin(a),layer)-baseY)<5.5f;
                    }
                    if(fits)
                    {
                        site.position=new Vector3(cx,baseY,cz);
                        site.depth=sea-baseY;
                        site.rank=1.05f+site.rank*.5f;
                    }
                    else if(entry.variations.Length>1)site.variation=1; // original smaller ruin at this location
                    else return default;
                }
                return site;
            }
        }

        static float PlanarDistanceSquared(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return dx * dx + dz * dz;
        }

        internal static Site At(OceanRenderer owner, float x, float z, int layer)
        {
            var cell = new Vector3Int(Mathf.FloorToInt(x / Width),layer,Mathf.FloorToInt(z / Width));
            return owner.Discoveries.Footprint(owner,cell,x,z,MermaidCourt.Skirt,owner.Discoveries.Get(owner,cell));
        }

        internal static bool Reserved(OceanRenderer owner, float x, float z, int layer, float radius)
        {
            var cell = new Vector3Int(Mathf.FloorToInt(x / Width),layer,Mathf.FloorToInt(z / Width));
            var site = owner.Discoveries.Get(owner,cell);
            if (site.entry != null)
            {
                float gap = site.Radius + radius;
                if (PlanarDistanceSquared(new Vector3(x,0,z),site.position) < gap * gap) return true;
                if (MermaidCourt.IsCastle(site)) return false;
            }
            // The widest spires have a larger reach than the terrain blend.
            return MermaidCourt.IsCastle(owner.Discoveries.Footprint(owner,cell,x,z,MermaidCourt.Radius+radius,site));
        }

        static float Sample(OceanRenderer owner, float x, float z, int layer)
        {
            float bed = Natural(owner, x, z, layer);
            var site = At(owner, x, z, layer);
            if (site.entry == null) return bed;
            if (MermaidCourt.IsCastle(site))
                return MermaidCourt.Foundation(site,new Vector3(x,0,z),bed);
            float distance = Mathf.Sqrt(PlanarDistanceSquared(new Vector3(x, 0, z), site.position));
            float edge = Mathf.Min(Width * .5f - Mathf.Abs(x - (site.cell.x + .5f) * Width),
                Width * .5f - Mathf.Abs(z - (site.cell.z + .5f) * Width));
            float skirt = Mathf.Min(edge, site.Radius + 3 - distance);
            return Mathf.SmoothStep(bed, site.position.y, skirt / 1.75f);
        }

        internal static void Nearby(OceanRenderer ocean, Vector3 eye, float range, List<Site> results, float courtExtra = 0)
        {
            const int layer=0;
            float extent = range + courtExtra;
            {
                for (int z = Mathf.FloorToInt((eye.z - extent) / Width); z <= Mathf.FloorToInt((eye.z + extent) / Width); z++)
                    for (int x = Mathf.FloorToInt((eye.x - extent) / Width); x <= Mathf.FloorToInt((eye.x + extent) / Width); x++)
                    {
                        var site = ocean.Discoveries.Get(ocean, new Vector3Int(x, layer, z));
                        if (site.entry == null) continue;
                        float reach = MermaidCourt.IsCastle(site) ? extent : range;
                        if ((site.position - eye).sqrMagnitude < reach * reach) results.Add(site);
                    }
            }
        }
    }
}
