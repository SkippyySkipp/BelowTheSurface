using System;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    [CreateAssetMenu(menuName = "Below The Surface/Suit Catalog")]
    public sealed class SuitCatalog : ScriptableObject
    {
        [Serializable]
        public class Suit
        {
            public string id, displayName;
            [TextArea] public string description;
            [Min(1)] public int tier, requiredLevel;
            [Min(1)] public int requiredBoatTier = 1;
            public bool pressureBalanced;
            [Min(0)] public int price;
            [Min(0)] public float safeDepth, permittedDepth;
            [Tooltip("Gauge pressure in bar. Each bar supports ten metres of seawater.")]
            [Min(.1f)] public float resistance;
            [Min(.1f)] public float oxygenEfficiency = 1;
            [Tooltip("A full suit supplies a replacement mesh at every Brassfin joint.")]
            public bool replacesBody;
            public GameObject model;
            public Material finish;
            public Texture2D icon;
            public float Limit => pressureBalanced ? float.PositiveInfinity : Mathf.Min(permittedDepth, resistance * 10);
        }

        [Tooltip("Ordered from starter to deepest. IDs are permanent save keys.")]
        public Suit[] suits;
        [Range(0,8)] public float vibrationMillimeters = 2.4f;
        [Range(0,1)] public float creakGain = .35f;

        [Header("Visor failure")]
        [Min(.1f)] public float crackSeconds = 5f;
        [Min(.1f)] public float lethalSeconds = 15f;

        public int Index(string id)
        {
            for (int i = 0; i < suits.Length; i++)
                if (suits[i].id == id) return i;
            return 0;
        }

        public bool ValidUpgrade(int index)
        {
            if (index < 1 || index >= suits.Length) return false;
            var next = suits[index];
            var previous = suits[index-1];
            // Both endgame suits have unlimited depth. The next must actually improve life support.
            bool improvedCircuit = previous.pressureBalanced && next.pressureBalanced &&
                next.safeDepth <= previous.safeDepth && next.oxygenEfficiency > previous.oxygenEfficiency;
            return !string.IsNullOrWhiteSpace(next.id) && Index(next.id) == index &&
                next.tier == previous.tier+1 && next.price > 0 &&
                (next.Limit > previous.Limit || improvedCircuit) && next.safeDepth < next.Limit;
        }
    }
}
