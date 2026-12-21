using System;
using System.Collections.Generic;
using UnityEngine;

namespace BelowTheSurface.Ocean
{
    [CreateAssetMenu(menuName = "Below The Surface/Biome Catalog")]
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public sealed partial class BiomeCatalog : ScriptableObject
    {
        [Serializable]
        public class Patch
        {
            public Mesh mesh;
            [Min(.01f)] public float weight = 1;
            public Vector2 scale = new(.7f,1.35f);
            [Min(.05f)] public float radius = .4f;
            [Min(2)] public float distance = 28;
            public bool sways, spill, abyss;
        }

        [Serializable]
        public class Biome
        {
            public string title;
            [Min(0)] public float minDepth;
            [Tooltip("Zero extends the last biome to any depth.")]
            [Min(0)] public float maxDepth;
            [Min(1)] public int requiredTier = 1;
            [Min(.1f)] public float transition = 3;
            public Color water, fog, ambient, sediment, plankton;
            public Color spillColor = new(.49f,.007f,.11f);
            [Range(0,1)] public float magma;
            [Tooltip("Target for a typical catch. Zero uses the legacy species value.")]
            [Min(0)] public int catchValue;
            [Range(.01f,.12f)] public float density;
            [Range(0,2)] public float particles = 1;
            [Range(0,1)] public float jellyChance;
            public AudioClip sound;
            [Range(0,1)] public float volume = .2f;
            [Header("Terrain and colonies")]
            [Min(0)] public float relief = 1;
            [Min(1)] public float wavelength = 9;
            [Range(0,1)] public float coverage = .7f;
            [Range(0,1)] public float kelp = 1;
            public Patch[] vegetation = Array.Empty<Patch>();
            public Patch[] structures = Array.Empty<Patch>();
            public Patch[] details = Array.Empty<Patch>();
            [Tooltip("Low, nonblocking growth and small finds between the larger colonies.")]
            [Range(0,1)] public float groundDensity = .75f;
            public Patch[] groundCover = Array.Empty<Patch>();
            public Patch[] landmarks = Array.Empty<Patch>();
            [Tooltip("Fish sub-bands in increasing depth order. Each sub-band supports one pearl spawn.")]
            public FishSchool.Zone[] fish = Array.Empty<FishSchool.Zone>();
            [Header("Hazards")]
            public bool sharks;
            [Range(0,50)] public float biteDamage = 18;
        }

        public Biome[] levels;
        private static BiomeCatalog cached;
        public static BiomeCatalog Current
        {
            get
            {
                if (!cached) cached = Resources.Load<BiomeCatalog>("Seafloor/Biomes");
                return cached;
            }
        }

        public Biome At(float depth)
        {
            foreach (var b in levels)
                if (depth < b.maxDepth || b.maxDepth <= 0) return b;
            return levels[levels.Length-1];
        }

        // Blend across each boundary without moving the progression threshold.
        public float Blend(float depth, out Biome a, out Biome b)
        {
            a = b = levels[0];
            for (int i = 1; i < levels.Length; i++)
            {
                var next = levels[i];
                float width = Mathf.Max(.1f,next.transition);
                float delta = depth - next.minDepth;
                if (delta < -width) break;
                b = next;
                if (delta < width) return Mathf.SmoothStep(0,1,.5f+.5f*delta/width);
                a = b;
            }
            return 0;
        }

        public FishSchool.Zone[] Schools()
        {
            var result = new List<FishSchool.Zone>();
            foreach (var level in levels)
                result.AddRange(level.fish);
            return result.ToArray();
        }

        private void OnValidate()
        {
            if (levels == null) return;
            for (int i = 0; i < levels.Length; i++)
            {
                var b = levels[i];
                b.minDepth = i == 0 ? 0 : levels[i-1].maxDepth;
                int count = b.fish?.Length ?? 0;
                b.maxDepth = i == levels.Length-1 ? 0 : Mathf.Max(b.maxDepth,b.minDepth+2*count+3);
                if (b.fish == null || b.fish.Length == 0) continue;
                b.fish[0].startsAt = b.minDepth;
                for (int j = 1; j < b.fish.Length; j++)
                {
                    float end = b.maxDepth == 0 ? float.MaxValue : b.maxDepth-2*(count-j);
                    b.fish[j].startsAt = Mathf.Clamp(b.fish[j].startsAt,b.fish[j-1].startsAt+2,end);
                }
            }
        }
    }
}
