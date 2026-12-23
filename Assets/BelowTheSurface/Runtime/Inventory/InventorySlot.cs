using System;
using System.Collections.Generic;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    // Snapshot the value at capture so equally named fish can share a slot without losing their measurements.
    [Serializable]
    public struct FishCatch
    {
        public float length, depth;
        public int price;
        public bool gale, electrified, bloodMoon, corrupted;
        internal bool Heavy(ItemDefinition species) => corrupted || depth>=15 && (int)species.Rarity>=(int)FishRarity.Rare;
        internal bool Charge()
        {
            if(electrified)return false;
            electrified=true;
            price=(int)Math.Min(int.MaxValue,(price*135L+99)/100);
            return true;
        }
        public string Grade(ItemDefinition species) => (corrupted ? "Corrupted " : "") + (bloodMoon ? "Blood Moon " : "") + (electrified ? "Electrified " : "") + (gale
            ? "Gale " + (FishRarity)Mathf.Min((int)FishRarity.Exceptional, (int)species.Rarity + 1)
            : species.Rarity.ToString());

        public FishCatch(ItemDefinition species, float length, float depth)
        {
            this.length = length;
            this.depth = depth;
            corrupted=false;
            electrified=false;
            gale = Ocean.OceanRenderer.Gale;
            price = species.Price(length, depth);
            bloodMoon=Ocean.OceanRenderer.BloodMoon;
            // Lock the premium at capture. Cap the double event at 2.4x.
            if (bloodMoon || gale)price=(int)Math.Min(int.MaxValue,((long)price*(bloodMoon?(gale?240:185):175)+99)/100);
        }
    }

    [Serializable]
    public sealed class InventorySlot
    {
        [SerializeField] private ItemDefinition item;
        [SerializeField, Min(1)] private int quantity = 1;

        [SerializeField] private List<FishCatch> catches = new();
        public IReadOnlyList<FishCatch> Catches => catches;
        public ItemDefinition Item => item;
        public int Quantity => quantity;
        public bool IsEmpty => item == null || quantity <= 0;

        public InventorySlot(ItemDefinition definition, int amount, FishCatch? specimen = null)
        {
            item = definition;
            quantity = 0;
            Add(Mathf.Max(1, amount), specimen);
        }

        internal InventorySlot(ItemDefinition definition, int amount, IEnumerable<FishCatch> specimens)
        {
            item = definition;
            quantity = amount;
            catches.AddRange(specimens);
        }

        public int Add(int amount, FishCatch? specimen = null)
        {
            int accepted = Mathf.Min(amount, item.MaximumStack - quantity);
            if (item.IsFish)
                for (int i = 0; i < accepted; i++)
                    catches.Add(specimen ?? new FishCatch(item, .45f, 0));
            quantity += accepted;
            return amount - accepted;
        }

        public void Remove(int amount)
        {
            quantity = Mathf.Max(0, quantity - amount);
            if (catches.Count > quantity) catches.RemoveRange(quantity, catches.Count - quantity);
        }

        internal bool Charge(int index)
        {
            var fish=catches[index];
            if(!fish.Charge())return false;
            catches[index]=fish;
            return true;
        }

        internal int Sell(int index)
        {
            if (index < 0 || index >= catches.Count) return 0;
            int price = catches[index].price;
            catches.RemoveAt(index);
            quantity--;
            return price;
        }
    }
}
