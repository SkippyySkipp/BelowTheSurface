using System.Linq;
using System.Collections.Generic;
using BelowTheSurface.Inventory;
using UnityEngine;

namespace BelowTheSurface.Boats
{
    [DisallowMultipleComponent]
    public sealed class BoatPrefab : MonoBehaviour
    {
        [SerializeField] private BoatProfile profile;
        [SerializeField] private Transform[] playerSpawns;
        [SerializeField] private BoatAttachmentPoint[] attachmentPoints;

        public BoatProfile Profile => profile;
        public Transform[] PlayerSpawns => playerSpawns;
        public BoatAttachmentPoint[] AttachmentPoints => attachmentPoints;


        [System.Serializable]
        internal struct Cargo
        {
            public string item;
            public FishCatch fish;
            public bool vacuum;
        }

        [System.Serializable]
        internal sealed class Hold
        {
            public List<Cargo> contents = new();
            public int legacyCount, legacyValue, revision;
            public int capacityLevel, lengthLevel, speedLevel;
        }

        [Header("Shared boat storage")]
        [SerializeField, Min(1)] private int holdCapacity = 35;
        [SerializeField] private int[] vacuumCapacities = { 18, 25, 30 };
        [SerializeField] private int[] storagePrices = { 3500, 8500 };
        [SerializeField] private int[] lengthPrices = { 2000, 5000 };
        [SerializeField] private int[] speedPrices = { 2500, 6000 };
        [SerializeField, Min(1)] private float extraMetres = 50;
        [SerializeField, Min(.1f)] private float speedBonus = .5f;
        internal Hold Storage { get; private set; } = new();
        internal System.Func<string, ItemDefinition> Resolve;
        internal int Capacity => holdCapacity;
        internal int VacuumCapacity => vacuumCapacities.Length == 0 ? 0 : Mathf.Min(holdCapacity, vacuumCapacities[Mathf.Min(Storage.capacityLevel, vacuumCapacities.Length - 1)]);
        internal float ExtraLength => extraMetres * Storage.lengthLevel;
        internal float Speed => 1 + speedBonus * Storage.speedLevel;
        public int HoldCount => Storage.legacyCount + Storage.contents.Count;
        public int HoldValue => Storage.legacyValue + Storage.contents.Sum(c => c.fish.price);
        internal int VacuumCount => Storage.legacyCount + Storage.contents.Count(c => c.vacuum);
        internal int Level(int row) => row == 0 ? Storage.capacityLevel : row == 1 ? Storage.lengthLevel : Storage.speedLevel;
        private int[] Prices(int row) => row == 0 ? storagePrices : row == 1 ? lengthPrices : speedPrices;
        internal int MaxLevel(int row) => row == 0 ? Mathf.Min(storagePrices.Length, vacuumCapacities.Length - 1) : Prices(row).Length;
        internal int Cost(int row) => row < 0 || row > 2 || Level(row) >= MaxLevel(row) ? 0 : Prices(row)[Level(row)];
        internal void Upgrade(int row)
        {
            if (row == 0) Storage.capacityLevel++;
            else if (row == 1) Storage.lengthLevel++;
            else Storage.speedLevel++;
            SaveHold();
        }

        private string holdKey;
        internal void LoadHold(string key)
        {
            holdKey = key + ".cargo";
            // Older saves have sale totals but no species or specimen records.
            Storage = PlayerPrefs.HasKey(holdKey) ? JsonUtility.FromJson<Hold>(PlayerPrefs.GetString(holdKey)) :
                new Hold { legacyCount = PlayerPrefs.GetInt(key + ".count"), legacyValue = PlayerPrefs.GetInt(key + ".value") };
        }

        internal void ReceiveHold(Hold state)
        {
            holdKey = null;
            Storage = state;
        }

        private void SaveHold()
        {
            Storage.revision++;
            if (holdKey == null) return;
            PlayerPrefs.SetString(holdKey, JsonUtility.ToJson(Storage));
            PlayerPrefs.Save();
        }

        internal bool Store(ItemDefinition species, FishCatch specimen)
        {
            if (HoldCount >= holdCapacity || VacuumCount >= VacuumCapacity) return false;
            Storage.contents.Add(new Cargo { item = species.ItemId, fish = specimen, vacuum = true });
            SaveHold();
            return true;
        }

        internal bool Transfer(PlayerInventory pack, int index, bool deposit)
        {
            if (index < 0) return false;
            if (deposit)
            {
                if (index >= pack.Slots.Count || HoldCount >= holdCapacity) return false;
                var slot = pack.Slots[index];
                if (slot.IsEmpty || !Resolve(slot.Item.ItemId)) return false;
                Storage.contents.Add(new Cargo { item = slot.Item.ItemId,
                    fish = slot.Item.IsFish ? slot.Catches[slot.Catches.Count - 1] : default });
                pack.RemoveOne(slot);
            }
            else
            {
                if (index >= Storage.contents.Count) return false;
                var cargo = Storage.contents[index];
                var item = Resolve(cargo.item);
                if (!item || (item.IsFish ? !pack.RecoverFish(item, cargo.fish) : pack.AddItem(item) != 0)) return false;
                Storage.contents.RemoveAt(index);
            }
            SaveHold();
            return true;
        }

        internal int Unload()
        {
            int value = HoldValue;
            Storage.contents.RemoveAll(c => c.fish.price > 0);
            Storage.legacyCount = Storage.legacyValue = 0;
            SaveHold();
            return value;
        }

        public void Configure(BoatProfile newProfile)
        {
            profile = newProfile;
            RefreshPoints();
        }

        [ContextMenu("Refresh Attachment Points")]
        public void RefreshPoints()
        {
            attachmentPoints = GetComponentsInChildren<BoatAttachmentPoint>(true);
            playerSpawns = attachmentPoints
                .Where(point => point.AttachmentType == BoatAttachmentType.PlayerSpawn)
                .OrderBy(point => point.AttachmentId)
                .Select(point => point.transform)
                .ToArray();
        }
    }
}
