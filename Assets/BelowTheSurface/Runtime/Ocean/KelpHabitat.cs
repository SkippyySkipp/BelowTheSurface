using UnityEngine;

namespace BelowTheSurface.Ocean
{
    /// <summary>Deterministic kelp locations shared by rendering and fish simulation.</summary>
    public static class KelpHabitat
    {
        public const float CellSize = 8.5f;
        public const float SegmentHeight = 8f;

        public readonly struct Column
        {
            public readonly Vector2 centre;
            public readonly float topDepth, width, yaw;
            public readonly uint seed;

            public Column(Vector2 centre, float topDepth, float width, float yaw, uint seed)
            {
                this.centre = centre;
                this.topDepth = topDepth;
                this.width = width;
                this.yaw = yaw;
                this.seed = seed;
            }
        }

        // Unsigned arithmetic gives the same layout in every local and networked scene.
        private static uint Hash(int x, int z, int salt)
        {
            unchecked
            {
                uint h = (uint)x * 0x85ebca6bu ^ (uint)z * 0xc2b2ae35u ^ (uint)salt * 0x27d4eb2fu;
                h ^= h >> 16;
                h *= 0x7feb352du;
                h ^= h >> 15;
                h *= 0x846ca68bu;
                return h ^ (h >> 16);
            }
        }

        private static float Unit(uint hash) => (hash & 0x00ffffffu) / 16777216f;

        public static Vector2Int Cell(Vector2 position) =>
            new(Mathf.FloorToInt(position.x / CellSize), Mathf.FloorToInt(position.y / CellSize));

        public static int ColumnCount(int x, int z)
        {
            // Sparse clearings lead into dense groves rather than a uniform lattice.
            float patch = Unit(Hash(Mathf.FloorToInt(x / 3f), Mathf.FloorToInt(z / 3f), 71));
            float density = Unit(Hash(x, z, 23));
            if (density < Mathf.Lerp(.42f, .11f, patch)) return 0;
            // Keep the same fishing grounds, but leave a swim lane between plants.
            // Only the richest cells have a second, shorter canopy.
            return density > .82f ? 2 : 1;
        }

        public static Column GetColumn(int x, int z, int index)
        {
            uint seed = Hash(x, z, 171 + index);
            float phase = 360f * Unit(Hash(x, z, 82)) + index * 120f;
            float r = Mathf.Lerp(1.22f, 2.28f, Unit(Hash(x, z, 221 + index)));
            var centre = new Vector2(
                (x + Mathf.Lerp(.32f, .68f, Unit(Hash(x, z, 17)))) * CellSize,
                (z + Mathf.Lerp(.32f, .68f, Unit(Hash(x, z, 89)))) * CellSize);
            centre += new Vector2(Mathf.Cos(phase * Mathf.Deg2Rad), Mathf.Sin(phase * Mathf.Deg2Rad)) * r;
            float depth = index == 0 ? Mathf.Lerp(1.75f, 5.8f, Unit(seed)) : Mathf.Lerp(6f, 14f, Unit(seed));
            float width = Mathf.Lerp(.72f, 1.06f, Unit(Hash(x, z, 412 + index)));
            return new Column(centre, depth, index == 0 ? width : width * .8f,
                360f * Unit(Hash(x, z, 638 + index)), seed);
        }

        internal static bool Grows(Column column,float sea,float bottom)
        {
            var ocean = OceanRenderer.Active;
            if (!ocean || !ocean.HasFloor) return true;
            if (!float.IsFinite(bottom) || sea-bottom <= column.topDepth) return false;
            if (Seafloor.Reserved(ocean,column.centre.x,column.centre.y,0,1.2f)) return false;
            float t = ocean.Biomes.Blend(sea-bottom,out var a,out var b);
            float growth=Mathf.Lerp(a.kelp,b.kelp,t);
            // Narrow, seed-specific kelp corridors throw long silhouettes
            // between shelves, leaving most of the deep basins open.
            if(sea-bottom>62 && Unit(Hash(x:Floor(column.centre.x),z:Floor(column.centre.y),salt:ocean.FloorSeed))<.16f)
                growth=Mathf.Max(growth,.29f);
            return (column.seed & 65535u)/65536f < growth;
            static int Floor(float coord)=>Mathf.FloorToInt(coord/CellSize);
        }

        public static int Variant(Column column, int segment)
        {
            if (segment == 0) return 2;
            // Independent mixes of broad and ribbon sections for neighbouring stalks.
            return (int)(Hash((int)(column.seed >> 1), segment, 19) & 1u);
        }

        // A fish chooses a nearby stalk, then circles in the gaps between the blades.
        public static bool TryFindColumn(Vector2 observer, float depth, float phase, out Column column)
        {
            var cell = Cell(observer);
            var ideal = observer + new Vector2(Mathf.Sin(phase), Mathf.Cos(phase)) * 5.5f;
            float nearest = float.PositiveInfinity;
            column = default;
            for (int z = cell.y - 1; z <= cell.y + 1; z++)
            {
                for (int x = cell.x - 1; x <= cell.x + 1; x++)
                {
                    int count = ColumnCount(x, z);
                    for (int i = 0; i < count; i++)
                    {
                        var candidate = GetColumn(x, z, i);
                        if (depth < candidate.topDepth + .65f || (candidate.centre - observer).sqrMagnitude > 100f)
                            continue;
                        float distance = (candidate.centre - ideal).sqrMagnitude;
                        if (distance >= nearest) continue;
                        var ocean = OceanRenderer.Active;
                        if (ocean && ocean.HasFloor)
                        {
                            float bottom = Seafloor.Height(new Vector3(candidate.centre.x,0,candidate.centre.y));
                            float sea = ocean.Settings.waterLevel;
                            if (sea-depth <= bottom || !Grows(candidate,sea,bottom)) continue;
                        }
                        nearest = distance;
                        column = candidate;
                    }
                }
            }
            return nearest < 100f;
        }
    }
}

