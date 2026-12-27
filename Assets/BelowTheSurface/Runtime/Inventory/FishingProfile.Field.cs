using UnityEngine;
using BelowTheSurface.Player;

namespace BelowTheSurface.Inventory
{
    public sealed partial class FishingProfile
    {
        internal static readonly string[] FieldNames={"Basic med kit","Improved med kit","Advanced med kit","Elite med kit",
            "Diving knife","Hunting spear","Throwing speed","Automatic recall"};
        internal static readonly int[] Recovery={10,20,45,50};
        internal static readonly float[] CastSpeed={1,1.25f,1.5f,2};
        internal static readonly float[] ReturnSpeed={0,1,1.5f,2};
        static readonly int[][] Costs={new[]{150,150},new[]{450,450},new[]{600,600},new[]{650,650},
            new[]{150,250,350},new[]{600,600,850,1100},new[]{350,750,1400},new[]{900,1400,1900}};
        internal int Kits=>Expedition.basic+Expedition.improved+Expedition.advanced+Expedition.elite;
        internal int FieldRank(int i)=>i switch {
            0=>Expedition.basic,1=>Expedition.improved,2=>Expedition.advanced,3=>Expedition.elite,
            4=>Expedition.knife,5=>Expedition.spear,6=>Expedition.cast,7=>Expedition.recall,_=>0};
        internal static int FieldMax(int i)=>Costs[i].Length;
        internal int FieldPrice(int i)=>FieldRank(i)>=FieldMax(i) ? 0 : Costs[i][FieldRank(i)];
        internal SuitCatalog.Suit Appearance=>Catalog.suits[Expedition.costume>0 && Expedition.costume<=SuitIndex+1
            ? Expedition.costume-1 : SuitIndex];
        internal void ShowAppearance(byte value)=>data.expedition.costume=value;
        internal string FieldGate(int i)
        {
            if(i<4 && Kits>=2) return "Pouch full";
            if(i==5 && Expedition.knife==0) return "Requires knife";
            if(i>=6 && Expedition.spear==0) return "Requires spear";
            if(i==7 && Expedition.recall==1 && SuitIndex<1) return "You need suit level 2";
            if(i==7 && Expedition.recall==2 && (SuitIndex<2 || !Boat || Boat.HullTier<2)) return "Requires suit 3 + boat 2";
            return null;
        }

        void AddKit(int i,int amount)
        {
            switch(i)
            {
                case 0:data.expedition.basic+=amount;break;
                case 1:data.expedition.improved+=amount;break;
                case 2:data.expedition.advanced+=amount;break;
                case 3:data.expedition.elite+=amount;break;
            }
        }
        // Three empty faces, one kit, one air refill and one cash prize.
        // A full pouch or tank converts the prize to the local cargo value.
        internal string SupplyCrate(int roll,int coins)
        {
            if(OnlineCargo!=null || (uint)roll>=6)return null;
            if(roll<3)return "Empty supply crate";
            if(roll==3 && FieldGate(0)==null)
            {
                AddKit(0,1);
                inventory.ReconcileKits(this);
                Save();
                Sold?.Invoke();
                return "+1 Basic med kit";
            }
            if(roll==4)
            {
                float before=vitals.Oxygen;
                if(vitals.RestoreOxygen(vitals.MaximumOxygen*.35f))
                    return $"Supply crate  ·  +{Mathf.CeilToInt(vitals.Oxygen-before)} oxygen";
            }
            PearlReward(coins);
            return $"Supply crate  ·  +${coins:N0}";
        }

        float kitReadyAt;
        internal bool HealKit(PlayerHealth health,int requested=-1)
        {
            if(OnlineCargo!=null || Time.time<kitReadyAt || health.IsDead || health.CurrentHealth>=health.MaximumHealth) return false;
            int best=-1;
            for(int i=0;i<4;i++)
                if((requested==-1 || requested==i) && FieldRank(i)>0)
                {
                    best=i;
                    if(Recovery[i]>=health.MaximumHealth-health.CurrentHealth) break;
                }
            if(best<0 || !health.RestoreHealth(Recovery[best])) return false;
            kitReadyAt=Time.time+1.6f;
            AddKit(best,-1);
            Save();
            inventory.ReconcileKits(this);
            GetComponent<DiveInteraction>()?.PlayTreatment(inventory.KitDefinition(best));
            Sold?.Invoke();
            return true;
        }
        bool FieldAction(string action,int ticket)
        {
            if(OnlineCargo!=null || !Near(Station.Gear)) return false;
            if(action=="appearance")
            {
                if(ticket<0 || ticket>SuitIndex || Appearance==Catalog.suits[ticket]) return false;
                data.expedition.costume=ticket+1;
            }
            else
            {
                int slot=ticket%10;
                if(ticket<0 || slot>=Costs.Length || ticket/10!=FieldRank(slot) || FieldGate(slot)!=null) return false;
                int cost=FieldPrice(slot);
                if(cost<=0 || Balance<cost) return false;
                PurchaseGear("field."+ticket,cost);
                switch(slot)
                {
                    case 4:data.expedition.knife++;break;
                    case 5:data.expedition.spear++;break;
                    case 6:data.expedition.cast++;break;
                    case 7:data.expedition.recall++;break;
                    default:AddKit(slot,1);break;
                }
                if(slot<4) inventory.ReconcileKits(this,slot);
                if (slot is 4 or 5) inventory.ReconcileWeapons(Expedition.knife,Expedition.spear,Expedition.scooter);
            }
            Save();
            Sold?.Invoke();
            return true;
        }

        internal void RecordStorm(bool completed)
        {
            if(completed) data.expedition.mimicSeen=true;
            else data.expedition.storms++;
            Save();
        }
    }
}
