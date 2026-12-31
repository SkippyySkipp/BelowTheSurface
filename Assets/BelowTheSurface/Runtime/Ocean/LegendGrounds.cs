using UnityEngine;
using BelowTheSurface.Inventory;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Ocean
{
    internal enum Legend { Megalodon, Kraken, Twins, Midgard, Monk, Leviathan, Dreamer }

    // Entries are in permanent save order. Five unique sockets per site in the
    // diver's private ledger. The tier is the purchase that requires the hunt.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    internal sealed class LegendHunt
    {
        internal readonly Legend kind;
        internal bool TeachesCover => kind == Legend.Megalodon;
        internal readonly string name, relic, warning;
        internal readonly int tier, required;
        internal readonly float depth, speed, range, notice, reach;
        LegendHunt(Legend kind,string name,string relic,int tier,int required,float depth,float speed,
            float range,float notice,float reach,string warning)
        {
            this.kind=kind; this.name=name; this.relic=relic;
            this.tier=tier; this.required=required; this.depth=depth; this.speed=speed;
            this.range=range; this.notice=notice; this.reach=reach; this.warning=warning;
        }
        internal static readonly LegendHunt[] All={
            new(Legend.Megalodon,"Megalodon","Fossil teeth",3,3,26,6.6f,14,1.6f,3.1f,"Swim slowly. Lights off. Stay behind its jaws"),
            new(Legend.Kraken,"Kraken","Ink pearls",4,3,40,3.7f,15,2,4.3f,"Keep clear of its arms"),
            new(Legend.Twins,"Scylla & Charybdis","Oath rings",5,4,88,4.1f,13,2.4f,3.8f,"Avoid the whirlpool"),
            new(Legend.Midgard,"Jörmungandr","World scales",6,4,124,5.6f,16,1.8f,3.5f,"Circle behind its head"),
            new(Legend.Monk,"Umibōzu","Drowned bells",7,4,144,4.4f,16,1.8f,3,"Swim slowly in the dark"),
            new(Legend.Leviathan,"Leviathan","Ember plates",9,5,172,5.1f,17,1.75f,4,"Evade its burning gaze"),
            new(Legend.Dreamer,"Cthulhu","Dream shards",12,5,218,4.1f,17,2.3f,4.4f,"Look away from its eyes")
        };

        internal string Territory => kind switch
        {
            Legend.Megalodon=>"Kelp Narrows", Legend.Kraken=>"Coral Escarpment",
            Legend.Twins=>"The Split Strait", Legend.Midgard=>"Serpent's Crown",
            Legend.Monk=>"The Adrift", Legend.Leviathan=>"Black Smokers",
            _=>"Glass Cathedral"
        };
        internal static LegendHunt ForTier(int tier)
        {
            foreach(var h in All) if(h.tier==tier)return h;
            return null;
        }
        internal string Art => "GuardianLoot/" + (kind switch
        {
            Legend.Megalodon => "FossilTooth", Legend.Kraken => "InkPearl",
            Legend.Twins => "OathRing", Legend.Midgard => "WorldScale",
            Legend.Monk => "DrownedBell", Legend.Leviathan => "EmberPlate",
            Legend.Dreamer => "DreamShard",
            _ => throw new System.ArgumentOutOfRangeException()
        });
        Sprite specimen;
        internal Sprite Specimen
        {
            get
            {
                if (!specimen)
                {
                    var tex = Resources.Load<Texture2D>(Art + "Icon");
                    specimen = Sprite.Create(tex, new Rect(0,0,tex.width,tex.height), new Vector2(.5f,.5f));
                }
                return specimen;
            }
        }
        Sprite portrait;
        internal Sprite Portrait
        {
            get
            {
                if(!portrait)
                {
                    var tex=Resources.Load<Texture2D>("Guardians/Guardian"+(int)kind);
                    if(tex)portrait=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),new Vector2(.5f,.5f));
                }
                return portrait;
            }
        }

        internal long Bit(int slot) => 1L << (5*(int)kind+slot);
        internal int Count(long bits)
        {
            int count=0;
            for(int i=0;i<5;i++)if((bits&Bit(i))!=0) count++;
            return count;
        }
    }

    internal sealed class LegendGrounds
    {
        internal const float ShelterRadius=2.45f, Grab=2.15f;
        internal readonly LegendHunt hunt;
        internal readonly ReefPinnacle[] reefs;
        internal readonly int seed;
        internal readonly Vector3 center;
        internal readonly Vector3[] prizes=new Vector3[5], shelters=new Vector3[6];
        internal readonly Vector3 vortex;
        internal static Vector3 Radial(float angle) => new(Sin(angle),0,Cos(angle));

        static Vector3 Origin(OceanRenderer sea,LegendHunt hunt)
        {
            // The old ninth shelf intersects the island at (9,1484) and the
            // west beach shoals over the bell patrol. Leave the full swept
            // habitat in water, keeping species, depths and ledger bits intact.
            if(hunt.kind==Legend.Monk)return new Vector3(84,sea.Settings.waterLevel-hunt.depth,1012);
            if(hunt.kind==Legend.Leviathan)return new Vector3(10,sea.Settings.waterLevel-hunt.depth,1212);
            int shelf=FishingProfile.PassageFor(hunt.tier-1);
            // Off the bow, outside the deployment column of every starting lane.
            float z=hunt.kind==Legend.Megalodon ? Seafloor.ShelfCenter(sea.FloorSeed,2,10)
                : Seafloor.ShelfCenter(sea.FloorSeed,shelf,10)+32;
            return new Vector3(10,sea.Settings.waterLevel-hunt.depth,z);
        }

        // Keep the 11 m relic circuit clear of solid spires. A pillar between
        // two sockets can otherwise break pursuit even in exposed water.
        internal static bool BlocksPatrol(OceanRenderer sea,Vector3 tower,float radius)
        {
            float gap=12f+radius;
            if(tower.x<=10-gap || tower.x>=84+gap)return false;
            foreach(var hunt in LegendHunt.All)
            {
                var d=Origin(sea,hunt)-tower;
                if(d.x*d.x+d.z*d.z<gap*gap)return true;
            }
            return false;
        }

        // A visiting guardian patrols virtual waypoints. It never creates quest loot or terrain.
        internal LegendGrounds(LegendHunt species, Vector3 point)
        {
            hunt=species;
            center=point;
            vortex=point+Vector3.right*5;
            reefs=System.Array.Empty<ReefPinnacle>();
            shelters=System.Array.Empty<Vector3>();
            for(int i=0;i<prizes.Length;i++)prizes[i]=point+Radial(i*PI*2/prizes.Length)*9;
        }

        internal LegendGrounds(OceanRenderer sea,LegendHunt hunt)
        {
            this.hunt=hunt;
            seed=sea.FloorSeed;
            float level=sea.Settings.waterLevel;
            Vector3 site=Origin(sea,hunt);
            // Sample the entire patrol, so the shallow shark has water under its belly.
            float bed=Seafloor.Height(site);
            for(int i=0;i<12;i++)bed=Max(bed,Seafloor.Height(site+Radial(i*PI/6)*14));
            site.y=Min(level-6.5f,Max(site.y,bed+5));
            // Both early hunts can cross an unopened court. Allow for the
            // sealed 20 m roof and the taller towers before the palace streams.
            if(hunt.kind is Legend.Megalodon or Legend.Kraken)
            {
                var sites=new System.Collections.Generic.List<Seafloor.Site>();
                Seafloor.Nearby(sea,site,56,sites);
                foreach(var ruin in sites)
                {
                    if(!MermaidCourt.IsCastle(ruin))continue;
                    var delta=ruin.position-site;
                    const float gap=MermaidCourt.Radius+11+2;
                    if(delta.x*delta.x+delta.z*delta.z>gap*gap)continue;
                    // 1.4 m low socket, 1.8 m capsule, 1.06 m downward grip and clearance.
                    site.y=Min(level-6.5f,Max(site.y,ruin.position.y+MermaidCourt.Roof+4.75f));
                }
            }
            center=DeepWater.ClearStone(site,6f);
            float phase=((seed&255)*.023f+(int)hunt.kind*1.27f);
            for(int i=0;i<5;i++)
            {
                float a=phase+i*(2*PI/5);
                prizes[i]=Settle(center+Radial(a)*(i%2==0 ? 9:11)+Vector3.up*Sin(a*3)*1.4f,level,1.3f);
            }
            vortex=Settle(center+Radial(phase+PI)*5,level,4.5f);
            for(int i=0;i<5;i++)shelters[i]=EscapeRoute(i,phase+i*(2*PI/5),level);
            shelters[5]=Settle(center+Vector3.back*23,level,2.9f);
            reefs=ReefPinnacle.Habitat(sea,this);
        }

        // Start at the actual relic after displacement by rock. Try both sides
        // of its radial line and reject routes that cut across the pillar.
        Vector3 EscapeRoute(int slot,float bearing,float sea)
        {
            var origin=prizes[slot];
            float best=float.NegativeInfinity;
            Vector3 fallback=origin;
            for(int i=0;i<32;i++)
            {
                float offset=((i%16)/2+.5f)*PI/8;
                var dir=Radial(bearing+(i%2==0 ? offset : -offset));
                var p=Settle(origin+dir*(i<16?7.8f:5.6f),sea,2.9f);
                float gap=(p-origin).magnitude;
                if(gap>10.5f || gap<4.8f || (p-center).sqrMagnitude>28*28)continue;
                float clearance=gap;
                foreach(var point in prizes)clearance=Min(clearance,(p-point).magnitude);
                for(int k=0;k<slot;k++)clearance=Min(clearance,(p-shelters[k]).magnitude);
                if(hunt.kind==Legend.Twins)clearance=Min(clearance,(p-vortex).magnitude);
                bool clear=OpenWater(origin,p);
                if(clear && clearance>=4.9f)return p;
                float score=clearance+(clear?12:0);
                if(score>best){best=score;fallback=p;}
            }
            return fallback;
        }

        internal static bool OpenWater(Vector3 from,Vector3 to)
        {
            int n=CeilToInt((to-from).magnitude);
            for(int k=1;k<n;k++)
            {
                var p=Vector3.Lerp(from,to,k/(float)n);
                if(Seafloor.Height(p)+1.1f>p.y || DeepWater.ClearStone(p,.75f)!=p)return false;
            }
            return true;
        }

        static Vector3 Settle(Vector3 p,float sea,float padding)
        {
            p=DeepWater.ClearStone(p,padding);
            p.y=Min(sea-3f,Max(p.y,Seafloor.Height(p)+padding+.7f));
            return p;
        }

        internal int Closest(long bits,Vector3 eye)
        {
            float best=float.PositiveInfinity;
            int slot=-1;
            for(int i=0;i<prizes.Length;i++)
            {
                if((bits&hunt.Bit(i))!=0)continue;
                float sq=(eye-prizes[i]).sqrMagnitude;
                if(sq<best){slot=i;best=sq;}
            }
            return slot;
        }

        // A staggered kelp forest follows every shelf indefinitely. Only the nine
        // cells around a diver need considering. Both sides use the same seed.
        internal const int Cell=34;
        internal static Vector2Int CellOf(Vector3 p) => new(FloorToInt(p.x/Cell),FloorToInt(p.z/Cell));
        internal static Vector3 Grove(OceanRenderer sea,Vector2Int cell)
        {
            uint h=unchecked((uint)(sea.FloorSeed ^ cell.x*73856093 ^ cell.y*19349663));
            h=unchecked((h^(h>>16))*0x7feb352du);
            Vector3 p=new((cell.x+.5f)*Cell+((h&255)-128f)*.054f,0,
                (cell.y+.5f)*Cell+(((h>>8)&255)-128f)*.054f);
            p.y=Seafloor.Height(p)+2.55f;
            p=Settle(p,sea.Settings.waterLevel,2.2f);
            if(sea.ReefAt(p,2.45f,out var rock))p=rock.Push(p,2.45f);
            return p;
        }

        internal static Vector3 Refuge(OceanRenderer sea,LegendGrounds site,Vector3 eye)
        {
            var cell=CellOf(eye);
            Vector3 point=Grove(sea,cell);
            float best=(point-eye).sqrMagnitude;
            if(site!=null)foreach(var p in site.shelters)
            {
                float d=(p-eye).sqrMagnitude;
                if(d<best){best=d;point=p;}
            }
            return point;
        }
    }

    [System.Serializable]
    internal struct GuardianPose
    {
        public byte index,phase;
        public Vector3 position,forward,grip;
        public int victim;
        public float progress;
        public bool ValidAttack => phase<=GuardianAttack.Detect && progress>=0 && progress<=1 &&
            victim>=0 && (!GuardianAttack.Active(phase) || float.IsFinite(grip.sqrMagnitude) &&
            (grip-position).sqrMagnitude<1600) && (!GuardianAttack.Captive(phase) || victim>0);
    }
}

