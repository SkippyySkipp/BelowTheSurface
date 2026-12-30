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
            internal string Rig => string.IsNullOrEmpty(source) ? id : source;
            internal string source;
            internal int pattern;
            internal Color crest;
            internal Species Lineage(int i,string name)
            {
                var form=(Species)MemberwiseClone();
                form.source=id;
                form.id="crown"+i.ToString("D3");
                form.title=name;
                form.pattern=1+i%10;
                form.crest=Color.HSVToRGB(Mathf.Repeat(i*.381966f,.999f),.82f,1);
                form.fieldNote="Hold your view for "+(2+i%5)+" seconds. "+fieldNote;
                form.reward=Mathf.RoundToInt(reward*(1.18f+.09f*(i%5)));
                form.duration=duration*(.92f+.04f*(i%6));
                form.bend=bend*(.65f+.08f*(i%5));
                form.bob=bob*(.65f+.065f*(i%6));
                return form;
            }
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
                        var image = Resources.Load<Texture2D>("Colossi/"+Rig+"Portrait");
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
        [Range(0,1)] public float lineageChance=.58f;
        [NonSerialized] Species[] journal;
        internal Species[] Journal
        {
            get
            {
                if(journal!=null) return journal;
                string[] prefix={"Saffron","Nightglass","Ivory","Saltfire","Violet","Bone","Sapphire","Copper","Solar","Bloodmoon"};
                string[] line={"Atoll Guardian","Choir Bell","Maw","Reefback","Sea Veil","Devourer","Citadel","Phantom Medusa","Rift Hunter","Trench King"};
                journal=new Species[entries.Length+100];
                Array.Copy(entries,journal,entries.Length);
                for(int i=0;i<100;i++)
                    journal[entries.Length+i]=entries[Mathf.Min(i%10,8)%3].Lineage(i,prefix[i/10]+" "+line[i%10]);
                return journal;
            }
        }
        internal Species Select(Species basis)
        {
            if(UnityEngine.Random.value>=lineageChance)return basis;
            int slot=UnityEngine.Random.Range(0,basis.motion==Motion.Undulate?4:3);
            return Journal[entries.Length+UnityEngine.Random.Range(0,10)*10+(slot==3?9:3*slot+(int)basis.motion)];
        }
        internal static ColossusCatalog Load() => Resources.Load<ColossusCatalog>("Colossi/Migrations");
        internal Species Find(string id)
        {
            foreach (var entry in Journal) if (entry.id==id) return entry;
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
        // Reef turtles have a much wider swimming envelope than the trigger
        // on the shell. Reserve the whole lift column, even during a descent.
        // Work in course coordinates so we can steer an entire pass to one
        // side without snapping the head round on first contact.
        public Vector3 SafeCenter(ColossusCatalog.Species species)
        {
            var ocean=OceanRenderer.Active;
            if (!ocean) return center;
            var frame=Quaternion.Euler(0,bearing,0);
            var origin=center;
            float bend=curl*species.bend, run=species.run;
            float slope=2*bend/run;
            float reach=Mathf.Max(species.halfSpan,Mathf.Max(species.body.z*.5f+Mathf.Abs(species.center.z),species.body.x*.5f+Mathf.Abs(species.center.x)))+1.5f;
            Vector2 Excluded(Boats.BoatPrefab vessel)
            {
                if (!vessel || !vessel.HasBell || (!vessel.Bell.Out && !vessel.AtRest && vessel.AnchorDown<=0)) return default;
                // A disc centred slightly towards the hatch encloses the whole
                // shell, lock and fittings at maximum span on any pressure tier.
                Vector3 pivot=vessel.Bell.Point(vessel,new Vector3(0,0,1.31f));
                Vector3 p=Quaternion.Inverse(frame)*(pivot-origin);
                float reserved=(reach+8.42f)*(vessel.Bell.Out || vessel.AtRest ? 1 : Mathf.Clamp01(vessel.AnchorDown));
                if (Mathf.Abs(p.z)>run+reserved) return default;
                float u=Mathf.Clamp(p.z/run,-1,1);
                float dx=p.x-bend*u*u;
                // The maximum slope of x(z) bounds the separation between
                // samples, including the flipper sweep on a curved course.
                float pad=reserved*Mathf.Sqrt(1+slope*slope);
                return new Vector2(dx-pad,dx+pad);
            }
            Span<Vector2> zones=stackalloc Vector2[6] {Excluded(ocean.Vessel),Excluded(ocean.OtherVessel),
                Excluded(ocean.ThirdVessel),Excluded(ocean.FourthVessel),Excluded(ocean.FifthVessel),Excluded(ocean.SixthVessel)};
            Vector2 a=default;
            for(int pass=0;pass<zones.Length;pass++)
            {
                var prior=a;
                foreach(var b in zones)
                    if(b.x<=a.y && b.y>=a.x) a=new Vector2(Mathf.Min(a.x,b.x),Mathf.Max(a.y,b.y));
                if(prior.Equals(a)) break;
            }
            if (a.x>=0 || a.y<=0) return center;
            float shift=-a.x<a.y ? a.x-.02f : a.y+.02f;
            return center+frame*Vector3.right*shift;
        }

        public Vector3 Point(ColossusCatalog.Species species, float t)
        {
            float a = Mathf.Clamp01(t)*2-1;
            float u = a*(.74f+.26f*a*a);
            return SafeCenter(species) + Quaternion.Euler(0,bearing,0)*new Vector3(
                curl*species.bend*u*u, species.bob*Mathf.Sin(5*a), species.run*u);
        }
        public Quaternion Facing(ColossusCatalog.Species species,float t) =>
            Quaternion.LookRotation(Point(species,t+.008f)-Point(species,t-.008f));
    }
}
