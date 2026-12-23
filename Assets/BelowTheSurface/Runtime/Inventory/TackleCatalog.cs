using UnityEngine;

namespace BelowTheSurface.Inventory
{
    public sealed partial class TackleCatalog : ScriptableObject
    {
        [System.Serializable]
        public struct Piece
        {
            public GameObject model;
            public Sprite icon;
        }

        public Piece[] intakes, optics, ballast, stealth, food, portions, beacons, snaps, coils;
        public Piece spool, silo;
        public string[] finishes;
        public Color[] lights;

        [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
        private static TackleCatalog current;
        internal static TackleCatalog Current => current ? current : current = Resources.Load<TackleCatalog>("Tackle");
        internal static Piece Tier(Piece[] set, int rank) => rank <= 0 ? default : set[Mathf.Min(rank, set.Length) - 1];
    }
}
