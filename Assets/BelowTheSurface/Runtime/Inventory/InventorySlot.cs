using System;
using System.Collections.Generic;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    // Record each fish's measurements, value and appearance at capture.
    [Serializable]
    public partial struct FishCatch
    {
        public float length, depth;
        public int price;
        // The exhibit number is local to a lodge. This ID follows the same fish
        // through the pack, cargo, market, release, tagging and tank transfers.
        public string specimenId;
        public byte condition,origin;
        public bool studied,parent;
        public void Identify()
        {
            if(string.IsNullOrEmpty(specimenId))specimenId=Guid.NewGuid().ToString("N");
        }
        // Keep the serialized capture price intact, including for pre-premium saves.
        public int SalePrice => (int)Math.Min(int.MaxValue,Math.Round((iced?(price*3L+1)/2:price)*(double)ConditionValue));
        // Zero is an older save with no recorded storm colour. The five fronts use 1–5.
        public byte stormTint;
        internal const byte IceFlag = 1, StormFlag = 2, MoonFlag = 4, ElectricFlag = 8;
        internal int WeatherKey => (iced ? IceFlag : 0) | (gale ? StormFlag : 0) | (bloodMoon ? MoonFlag : 0);
        internal ushort Appearance => (ushort)(mutation << 8 | (scarred ? 2048 : 0) | (condition<<12) | WeatherKey | (electrified ? ElectricFlag : 0) | (gale ? stormTint << 4 : 0));
        internal int EventRate => bloodMoon ? (gale ? 240 : 185) : gale ? 175 : 100;
        internal float WeatherBonus => EventRate * (iced ? 1.5f : 1f) - 100;
        internal string WeatherName => WeatherKey switch
        {
            1 => "Ice", 2 => "Storm", 3 => "Ice Storm", 4 => "Blood Moon",
            5 => "Ice Blood Moon", 6 => "Blood Moon + Storm", 7 => "Ice Blood Moon + Storm", _ => ""
        };
        internal string MarketGrade(ItemDefinition species) => WeatherKey == 0 ? Grade(species) :
            $"{Prefix}{WeatherName} +{WeatherBonus:0.#}%" + (corrupted ? " Corrupted" : "") +
            (electrified ? " Electrified" : "") + " " + RarityName(species);
        internal Sprite Portrait(ItemDefinition species) => Appearance == 0 ? species.Icon :
            IcePortrait.For(species.Icon, iced, gale || electrified, bloodMoon);
        public bool gale, electrified, bloodMoon, corrupted, iced;
        // Session-only ownership. A transfer cannot turn another diver's catch into survey credit.
        [NonSerialized] internal int reefTag;
        internal const float TwoHandLength = .62f;
        internal static bool Broadback(float metres, float depth) =>
            depth >= 6f && depth < 15f && metres >= TwoHandLength;
        internal bool Heavy(ItemDefinition species) => corrupted || Broadback(length, depth) ||
            depth>=15 && (int)species.Rarity>=(int)FishRarity.Rare;
        internal float Drag(ItemDefinition species) => Heavy(species)
            ? Mathf.Clamp(length*.09f,.045f,.13f)+(corrupted?.095f:.04f) : 0;
        internal bool Charge()
        {
            if(electrified)return false;
            electrified=true;
            price=(int)Math.Min(int.MaxValue,(price*135L+99)/100);
            return true;
        }
        private string RarityName(ItemDefinition species) => gale
            ? ((FishRarity)Mathf.Min((int)FishRarity.Exceptional, (int)species.Rarity + 1)).ToString()
            : species.Rarity.ToString();
        public string Grade(ItemDefinition species) => Prefix + (WeatherKey == 0 ? "" : WeatherName + " ") +
            (corrupted ? "Corrupted " : "") + (electrified ? "Electrified " : "") + RarityName(species);

        public FishCatch(ItemDefinition species, float length, float depth)
        {
            specimenId=Guid.NewGuid().ToString("N");parent=false;healing=0;condition=origin=0;studied=false;
            exhibitId=0; passage=fishingSeason=0; mutation=0; scarred=false; reefTag=0;
            this.length = length;
            this.depth = depth;
            iced=Ocean.OceanRenderer.Snowing;
            corrupted=false;
            electrified=false;
            gale = Ocean.OceanRenderer.Gale;
            stormTint = gale ? (byte)(Ocean.OceanRenderer.Active.Front + 1) : (byte)0;
            price = species.Price(length, depth);
            bloodMoon=Ocean.OceanRenderer.BloodMoon;
            // Lock the premium at capture. Cap the double event at 2.4x.
            if (bloodMoon || gale)price=(int)Math.Min(int.MaxValue,((long)price*EventRate+99)/100);
        }
    }

    [Serializable]
    public sealed class InventorySlot
    {
        [SerializeField] private ItemDefinition item;
        [SerializeField, Min(1)] private int quantity = 1;

        [SerializeField] private List<FishCatch> catches = new();
        public IReadOnlyList<FishCatch> Catches => catches;
        // Older stacks equipped their last specimen before being split on load.
        internal FishCatch HeldCatch => catches.Count == 0 ? default : catches[catches.Count - 1];
        internal float HeldLength => Ocean.FishSchool.ValidLength(HeldCatch.length) ? HeldCatch.length : 0;
        public ItemDefinition Item => item;
        public int Quantity => quantity;
        internal Sprite Portrait(int level, FishingProfile owner) => item.IsFish
            ? HeldCatch.Portrait(item) : item.IconAt(level, owner);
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
            int accepted = Mathf.Clamp(amount, 0, Mathf.Max(0, item.MaximumStack - quantity));
            if (item.IsFish)
                for (int i = 0; i < accepted; i++)
                    {
                        var entry=specimen ?? new FishCatch(item,.45f,0);
                        if(i>0)entry.specimenId=null;
                        entry.Identify();
                        catches.Add(entry);
                    }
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
            int price = catches[index].SalePrice;
            catches.RemoveAt(index);
            quantity--;
            return price;
        }
    }
}
