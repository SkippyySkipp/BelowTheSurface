using UnityEngine;
using System;

namespace BelowTheSurface.Ocean
{
    [CreateAssetMenu(menuName = "Below The Surface/Colossus Catalog")]
    public sealed class ColossusCatalog : ScriptableObject
    {
        public enum Motion { Row, Pulse, Undulate }
        [Serializable]
        public class Species
        {
            public string id, title, fieldNote;
            public string[] biomes;
            public Motion motion;
            public float minDepth, maxDepth;
            [Range(0,1)] public float probability;
            [Min(30)] public float cooldown;
            [Min(24)] public float duration;
            [Min(18)] public float run;
            public float bend, bob, clearanceAbove, clearanceBelow, halfSpan;
            [Min(4)] public float sightRange;
            [Min(1)] public int reward;
            public int companions;
            public Vector3 body, center;
            [NonSerialized] private Sprite portrait;
            internal Sprite Portrait
            {
                get
                {
                    if (!portrait)
                    {
                        var image = Resources.Load<Texture2D>("Colossi/"+id+"Portrait");
                        if (image) portrait = Sprite.Create(image,new Rect(0,0,image.width,image.height),new Vector2(.5f,.5f));
                    }
                    return portrait;
                }
            }
            internal bool Eligible(float depth) => depth>=minDepth && (maxDepth<=0 || depth<=maxDepth) &&
                Array.IndexOf(biomes,BiomeCatalog.Current.At(depth).title)>=0;
        }

        [Min(5)] public float interval = 24;
        [Min(0)] public float rest = 90;
        public Species[] entries;
        internal static ColossusCatalog Load() => Resources.Load<ColossusCatalog>("Colossi/Migrations");
        internal Species Find(string id)
        {
            foreach (var entry in entries) if (entry.id==id) return entry;
            return null;
        }
    }

    // One immutable course per encounter. Clients sample it using the interpolated server clock.
    [Serializable]
    internal struct Migration
    {
        public string id;
        public float start, bearing, curl;
        public Vector3 center;
        public Vector3 Point(ColossusCatalog.Species species, float t)
        {
            float a = Mathf.Clamp01(t)*2-1;
            float u = a*(.74f+.26f*a*a);
            return center + Quaternion.Euler(0,bearing,0)*new Vector3(
                curl*species.bend*u*u, species.bob*Mathf.Sin(5*a), species.run*u);
        }
        public Quaternion Facing(ColossusCatalog.Species species,float t) =>
            Quaternion.LookRotation(Point(species,t+.008f)-Point(species,t-.008f));
    }
}
