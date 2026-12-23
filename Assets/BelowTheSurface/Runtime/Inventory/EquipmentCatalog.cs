using System;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    // Values are serialized in the catalogue. Append new kinds without renumbering.
    public enum Gear
    {
        Pack = 0, Tank = 1, Fins = 2, Net = 3, Lamp = 4,
        Sonar = 5, Drive = 6, Recovery = 7, Hold = 8
    }

    public sealed partial class EquipmentCatalog : ScriptableObject
    {
        [Serializable]
        public class Tier
        {
            public string label;
            [Min(0)] public float value;
            [Min(1)] public int suit = 1, hull = 1, level = 1;
            [Min(1)] public float catches = 8;
            public GameObject model;
            public Sprite icon;
        }

        [Serializable]
        public class Track
        {
            public Gear kind;
            public string title;
            public float starter;
            [Tooltip("Maximum additional range or thrust approached by repeated calibrations. Zero disables mastery.")]
            [Min(0)] public float masteryGain;
            public Tier[] tiers;
            public int Count => tiers?.Length ?? 0;
            public bool CanTrain => masteryGain > 0 && kind is Gear.Sonar or Gear.Drive or Gear.Recovery;
            public Tier At(int rank) => rank <= 0 || Count == 0 ? null : tiers[Mathf.Min(Count, rank) - 1];
            public float Value(int rank, int mastery = 0) =>
                (At(rank)?.value ?? starter) + masteryGain * mastery / (mastery + 5f);
        }

        [Min(.01f)] public float priceScale = 1;
        [Min(1)] public int masterySuit = 8;
        [Min(1)] public float masteryCatches = 24, extraCatchesPerRank = 3;
        public GameObject starterLamp;
        public Sprite starterLampIcon;
        [Tooltip("Tier positions are saved ranks. Append generations to the end of a track.")]
        public Track[] tracks;

        [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
        private static EquipmentCatalog current;
        public static EquipmentCatalog Current => current ? current : current = Resources.Load<EquipmentCatalog>("ExpeditionGear");

        public static Track Get(Gear kind)
        {
            foreach (var track in Current.tracks)
                if (track.kind == kind) return track;
            throw new InvalidOperationException($"Missing expedition gear track {kind}");
        }

        // A price is fixed by the *required* suit, so a later suit never reprices old stock.
        public int Cost(Gear kind, int owned, int mastery = 0)
        {
            var track = Get(kind);
            bool repeat = owned >= track.Count;
            if (repeat && !track.CanTrain) return 0;
            var next = track.At(owned + 1);
            if (next == null || next.value <= track.Value(Mathf.Min(owned, track.Count - 1))) return 0;
            int suit = repeat ? Mathf.Max(masterySuit, next.suit) : next.suit;
            int gold = 1;
            foreach (var biome in Ocean.BiomeCatalog.Current.levels)
                if (biome.requiredTier <= suit) gold = Mathf.Max(gold, biome.catchValue);
            float catches = repeat ? masteryCatches + extraCatchesPerRank * mastery : next.catches;
            return 5 * Mathf.Clamp(Mathf.RoundToInt(Mathf.Min(200000000f, priceScale * catches * gold / 5)), 1, 200000000);
        }
    }
}
