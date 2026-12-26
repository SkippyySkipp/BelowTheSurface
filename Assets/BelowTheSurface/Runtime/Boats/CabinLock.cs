using UnityEngine;

namespace BelowTheSurface.Boats
{
    // This snapshot is sent in full to late joiners. Only the host advances it.
    [System.Serializable]
    internal struct CabinLock
    {
        internal const float Inner = 4.25f, Outer = 7.24f, Floor = -1.30f;
        public int owner, pump;
        public float inner, outer, water;
        public bool closing, openingFromLock;
        public bool Busy => owner != 0 || pump != 0 || inner > 0 || outer > 0;
        public float Surface => Floor + 2.62f * water;
        public static CabinLock Standby => new() { water = 1 };

        public static bool InLock(Vector3 p) => Mathf.Abs(p.x) < 1.12f && p.y > -1.6f &&
            p.y < 1.25f && p.z >= Inner && p.z <= Outer;
        public static bool AtEntrance(Vector3 p) => Mathf.Abs(p.x) < 1.12f && p.y > -1.55f &&
            p.y < .85f && p.z > Inner - 1.65f && p.z < Outer + 1.85f;

        // A diver's waist must be clear of both seals before the flap can unfold.
        static bool Clear(Vector3 p) => Mathf.Abs(p.z - Outer) > .51f && Mathf.Abs(p.z - Inner) > .51f;
        static bool Outside(Vector3 p) => p.z > Outer;
        public string Hint(int id, Vector3 p)
        {
            if (!AtEntrance(p)) return null;
            if (owner != 0 && owner != id) return "Someone is inside. Wait for green";
            if (pump != 0) return pump > 0 ? $"Flooding   {water:P0}" : $"Draining   {1-water:P0}";
            if (closing) return "Closing the door";
            bool within = InLock(p);
            if (inner == 1 || outer == 1)
            {
                if (!Clear(p)) return "Step away from the zipper";
                if (within && openingFromLock) return outer == 1 ? "Swim outside" : "Walk inside";
                if (within) return outer == 1 ? "[Hold E] Close and drain water" : "[Hold E] Close and fill with water";
                return openingFromLock ? "Leaving airlock" : "Enter airlock";
            }
            if (!within && (Outside(p) ? water < 1 : water > 0)) return "[Hold E] Match air pressure";
            if (inner + outer > 0) return $"[Hold E] Unzipping   {inner+outer:P0}";
            return "[Hold E] Unzip Entrance";
        }

        public void Advance(float dt, float seconds, float zipSeconds, int id, Vector3 p, bool held)
        {
            float step = dt / Mathf.Max(.4f, zipSeconds);
            if (owner != 0 && owner != id)
            {
                // Disconnected, dead or walked away. Seal before releasing the chamber.
                owner = 0;
                closing = true;
            }
            if (pump != 0)
            {
                float level = pump > 0 ? 1 : 0;
                water = Mathf.MoveTowards(water, level, dt / Mathf.Max(1, seconds));
                if (water == level) pump = 0;
                return;
            }
            bool within = id != 0 && InLock(p);
            if (closing)
            {
                if (id != 0 && !Clear(p)) return;
                bool wet = outer > 0;
                inner = Mathf.MoveTowards(inner, 0, step);
                outer = Mathf.MoveTowards(outer, 0, step);
                if (inner + outer == 0)
                {
                    closing = false;
                    if (within) pump = wet ? -1 : 1;
                    else owner = 0;
                }
                return;
            }
            if (id == 0 || !AtEntrance(p)) return;
            if (inner == 1 || outer == 1)
            {
                if (Clear(p) && (openingFromLock ? !within : within && held)) closing = true;
                return;
            }
            if (!held)
            {
                inner = Mathf.MoveTowards(inner, 0, step);
                outer = Mathf.MoveTowards(outer, 0, step);
                if (!within && inner + outer == 0) owner = 0;
                return;
            }
            owner = id;
            openingFromLock = within;
            bool exterior = within ? water == 1 : Outside(p);
            if (exterior && inner == 0)
            {
                if (water < 1) pump = 1;
                else outer = Mathf.MoveTowards(outer, 1, step);
            }
            else if (!exterior && outer == 0)
            {
                if (water > 0) pump = -1;
                else inner = Mathf.MoveTowards(inner, 1, step);
            }
        }
    }
}
