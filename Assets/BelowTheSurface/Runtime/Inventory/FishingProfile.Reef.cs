using UnityEngine;
using BelowTheSurface.Ocean;

namespace BelowTheSurface.Inventory
{
    public sealed partial class FishingProfile
    {
        internal static readonly (string name,string effect,int leaves,int buds)[] Weapons =
        {
            ("Shadethorn knife", "+6 slash damage", 2, 2),
            ("Airleaf spear", "+6 m range and +10 thrown damage", 4, 3)
        };

        internal bool Crafted(int recipe) => recipe switch
        {
            0 => Expedition.thornKnife,
            1 => Expedition.leafSpear,
            _ => false
        };

        internal bool CanCraft(int recipe)
        {
            if ((uint)recipe >= Weapons.Length || Crafted(recipe) || FieldGate(4+recipe)!=null) return false;
            var cost=Weapons[recipe];
            return Expedition.airLeaf>=cost.leaves && Expedition.shadeBud>=cost.buds;
        }

        // Reuse the permanent weapon slot and preserve sharpening, throw and recall upgrades.
        bool CraftWeapon(int recipe)
        {
            if (OnlineCargo!=null || !motor.OnDeck || health.IsDead || !Near(Station.Storage) || !CanCraft(recipe))
                return false;
            ref var e=ref data.expedition;
            e.airLeaf-=Weapons[recipe].leaves;
            e.shadeBud-=Weapons[recipe].buds;
            if (recipe==0)
            {
                e.knife=Mathf.Max(1,e.knife);
                e.thornKnife=true;
            }
            else
            {
                e.spear=Mathf.Max(1,e.spear);
                e.leafSpear=true;
            }
            if (!inventory.ReconcileWeapons(e.knife,e.spear,e.scooter)) NetChanged?.Invoke();
            Save();
            Sold?.Invoke();
            return true;
        }

        // One permanent find per mapped chest. Older saves keep credit for prior finds.
        internal enum Treasure { Whetstone=1, HarvestRing, TideShard, VeilScale, DiversBell }
        internal static readonly (string title,string benefit,string icon)[] Treasures =
        {
            ("Pearl whetstone","+10% weapon damage","InkPearl"),
            ("Harvest ring","Get 1 more herb per plant","OathRing"),
            ("Tide shard","Thrown spears travel 20% faster","DreamShard"),
            ("Veil scale","Hunters must get 15% closer","WorldScale"),
            ("Diver’s bell","Second wind gives back half your air","DrownedBell")
        };
        internal bool HasTreasure(Treasure reward) => data!=null && data.expedition.hoards>=(int)reward;
        internal int HarvestAmount => HasTreasure(Treasure.HarvestRing) ? 2 : 1;
        internal int AirRestorePercent => HasTreasure(Treasure.DiversBell) ? 50 : 32;
        internal float SpearSpeed => LaunchSpeed(Expedition.cast);
        internal float LaunchSpeed(int level) => CastSpeed[level]*(HasTreasure(Treasure.TideShard) ? 1.2f : 1f);
        internal float ThrowRange => Expedition.leafSpear ? 29 : 23;
        internal float WeaponDamage(float damage, bool knife, bool thrown)
        {
            if (knife && Expedition.thornKnife) damage+=6;
            if (thrown && Expedition.leafSpear) damage+=10;
            return HasTreasure(Treasure.Whetstone) ? damage*1.1f : damage;
        }

        // Personal satchel. Brewing primes a single dose, spent by the host on use.
        internal bool CanBrew(int recipe) => recipe switch
        {
            0 => Expedition.airLeaf >= 2 && !Expedition.airDose,
            1 => Expedition.shadeBud >= 2 && !Expedition.inkDose,
            _ => false
        };

        bool Brew(int recipe)
        {
            if (OnlineCargo != null || !motor.OnDeck || health.IsDead || !Near(Station.Storage) || !CanBrew(recipe)) return false;
            ref var e = ref data.expedition;
            if (recipe == 0) { e.airLeaf -= 2; e.airDose = true; }
            else { e.shadeBud -= 2; e.inkDose = true; }
            Save();
            Sold?.Invoke();
            return true;
        }

        internal bool UseDose(bool ink)
        {
            ref var e = ref data.expedition;
            if (OnlineCargo != null || health.IsDead) return false;
            if (ink)
            {
                if (!e.inkDose) return false;
                e.inkDose = false;
            }
            else
            {
                if (!e.airDose || vitals.OxygenNormalized > .30f || !vitals.RestoreOxygen(vitals.MaximumOxygen*(AirRestorePercent*.01f))) return false;
                e.airDose = false;
            }
            Save();
            Sold?.Invoke();
            return true;
        }

        internal bool CourtOpen(string key)
        {
            if(Surveyed(key))return true; // Preserve completed courts in earlier saves.
            for(int i=0;i<MermaidCourt.PearlCount;i++)
                if(!Surveyed(MermaidCourt.PearlKey(key,i)))return false;
            return true;
        }

        internal bool CanTakeSirenPearl(Seafloor.Site site) =>
            MermaidCourt.IsCastle(site) && Suit.tier>=site.tier && site.depth<=DepthLimit && CanReach(site.position);

        internal bool TakeSirenPearl(Seafloor.Site site,int index)
        {
            if(OnlineCargo!=null || (uint)index>=MermaidCourt.PearlCount || !CanTakeSirenPearl(site))return false;
            string key=MermaidCourt.PearlKey(site.Key,index);
            if(Surveyed(key) || Surveyed(site.Key))return false;
            if(saveKey==null)sessionFinds.Add(key);
            else PlayerPrefs.SetInt(saveKey+".site."+key,1);
            Save();
            return true;
        }

        internal bool Harvest(string key, bool shade)
        {
            if (OnlineCargo != null || Surveyed(key)) return false;
            if (saveKey == null) sessionFinds.Add(key);
            else PlayerPrefs.SetInt(saveKey + ".site." + key,1);
            FieldFind(7,vitals.DepthMeters);
            if (shade) data.expedition.shadeBud+=HarvestAmount;
            else data.expedition.airLeaf+=HarvestAmount;
            Save();
            Sold?.Invoke();
            return true;
        }

        internal bool ChartActive(int seed) => Expedition.chartValue > 0 && Expedition.chartSeed == seed;
        internal bool WantsChart(Seafloor.Site site) => !ChartActive(site.seed) &&
            (Expedition.hoards == 0 || site.loot < .42f);

        private string CastleSpoils(Seafloor.Site site, Vector3? target)
        {
            ref var e = ref data.expedition;
            Harbor.royalCourt=true;
            bool map=target.HasValue && WantsChart(site);
            if (map)
            {
                e.chartSeed=site.seed;
                e.chartPoint=target.Value;
                e.chartValue=Mathf.Max(1,site.catchValue*3);
            }
            bool shade=site.loot>=.5f;
            if(shade)e.shadeBud+=2; else e.airLeaf+=2;
            return (map ? "Treasure map  ·  " : "") + (shade ? "2 shade buds" : "2 air leaves");
        }

        internal string OpenHoard(int seed)
        {
            if (OnlineCargo != null || !ChartActive(seed)) return null;
            ref var e=ref data.expedition;
            int value=e.chartValue;
            if(Balance>long.MaxValue-value)return null;
            e.chartValue=0;
            if(e.hoards<int.MaxValue) e.hoards++;
            e.airLeaf+=2;
            e.shadeBud+=2;
            Credit(value);
            Save();
            Sold?.Invoke();
            if(e.hoards>Treasures.Length) return $"Royal chest  ·  +${value:N0}  ·  2 of each herb";
            var find=Treasures[e.hoards-1];
            return $"{find.title}  ·  {find.benefit}  ·  +${value:N0}  ·  2 of each herb";
        }
    }
}
