using System;
using UnityEngine;

namespace BelowTheSurface.Ocean
{
    [CreateAssetMenu(menuName = "Below The Surface/Discovery catalog")]
    public sealed partial class DiscoveryCatalog : ScriptableObject
    {
        [Serializable]
        public class Loot
        {
            public string artifact;
            [Min(0)] public float weight = 1;
            [Min(0)] public float saleMultiplier;
        }

        [Serializable]
        public class Entry
        {
            [Tooltip("Stable save key. Never reuse or rename after release.")]
            public string id;
            public string title;
            public string[] biomes;
            [Min(0)] public float minimumDepth;
            [Min(0)] public float weight = 1;
            [Range(12, 48)] public float separation = 32;
            [Range(1, 9.5f)] public float radius;
            public GameObject[] variations;
            public Vector3[] interactions = { Vector3.zero };
            [Tooltip("First survey bonus in units of a typical local catch.")]
            [Min(0)] public float surveyBonus = .45f;
            public Loot[] loot;
            [TextArea] public string journal;
            public Sprite icon;

            internal bool Eligible(BiomeCatalog.Biome biome, float depth) =>
                depth >= minimumDepth && weight > 0 && !string.IsNullOrEmpty(id) &&
                variations?.Length > 0 && interactions?.Length > 0 && loot?.Length > 0 &&
                biomes != null && Array.IndexOf(biomes, biome.title) >= 0;

            internal Loot Roll(float roll)
            {
                float sum = 0;
                foreach (var item in loot) sum += item.weight;
                if (sum <= 0) return new Loot { artifact = "Survey notes" };
                roll *= sum;
                Loot last = null;
                foreach (var item in loot)
                {
                    if (item.weight <= 0) continue;
                    if ((roll -= item.weight) < 0) return item;
                    last = item;
                }
                return last;
            }
        }

        public GameObject cache;
        [Range(0, 1)] public float density = .54f;
        public Entry[] entries;
        [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
        static DiscoveryCatalog catalog;
        public static DiscoveryCatalog Current => catalog ? catalog :
            catalog = Resources.Load<DiscoveryCatalog>("Discoveries/Atlas");

        internal Entry Choose(BiomeCatalog.Biome band, float depth, float roll)
        {
            float total = 0;
            foreach (var e in entries) if (e.Eligible(band, depth)) total += e.weight;
            roll *= total;
            foreach (var e in entries)
                if (e.Eligible(band, depth) && (roll -= e.weight) < 0) return e;
            return null;
        }
    }
}
