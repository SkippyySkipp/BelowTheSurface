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
            public int capacityLevel, lengthLevel, speedLevel, rescueLevel, dropLevel, reelLevel;
        }

        [Header("Shared boat storage")]
        [SerializeField, Min(1)] private int holdCapacity = 35;
        [SerializeField] private int[] vacuumCapacities = { 18, 25, 30 };
        [SerializeField] private int[] storagePrices = { 3500, 8500 };
        [SerializeField] private int[] lengthPrices = { 2000, 5000 };
        [SerializeField] private int[] speedPrices = { 2500, 6000 };
        [SerializeField] private int[] rescuePrices = { 800, 2200, 5000 };
        [SerializeField] private int[] dropPrices = { 600, 1500, 3500 };
        [SerializeField] private int[] reelPrices = { 750, 1800, 4000 };
        [SerializeField] private Vector3 ropePoint = new(.46f, .53f, 1.94f);
        [SerializeField] private Vector3 anchorPoint = new(-.46f, .53f, 1.94f);
        [SerializeField, Min(.5f)] private float bowReach = 1.65f;
        internal Vector3 Bow(bool rope) => transform.TransformPoint(rope ? ropePoint : anchorPoint);
        internal bool AtBow(Player.BoatTestPlayer motor, bool rope) => motor.OnDeck &&
            (motor.transform.position - Bow(rope)).sqrMagnitude <= bowReach * bowReach;
        [SerializeField, Min(.25f)] internal float dropSeconds = 4, reelSeconds = 6;
        internal float AnchorDown;
        internal int WinchDirection;
        internal static float Factor(int level) => level switch { 0 => 1, 1 => 1.2f, 2 => 1.5f, _ => 2 };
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
        internal int Level(int row) => row switch { 0 => Storage.capacityLevel, 1 => Storage.lengthLevel,
            2 => Storage.speedLevel, 3 => Storage.rescueLevel, 4 => Storage.dropLevel, _ => Storage.reelLevel };
        private int[] Prices(int row) => row switch { 0 => storagePrices, 1 => lengthPrices, 2 => speedPrices,
            3 => rescuePrices, 4 => dropPrices, _ => reelPrices };
        internal int MaxLevel(int row) => Mathf.Min(Prices(row).Length, row == 0 ? vacuumCapacities.Length - 1 : 3);
        internal int Cost(int row) => row < 0 || row > 5 || Level(row) >= MaxLevel(row) ? 0 : Prices(row)[Level(row)];
        internal void Upgrade(int row)
        {
            if (row == 0) Storage.capacityLevel++;
            else if (row == 1) Storage.lengthLevel++;
            else if (row == 2) Storage.speedLevel++;
            else if (row == 3) Storage.rescueLevel++;
            else if (row == 4) Storage.dropLevel++;
            else Storage.reelLevel++;
            SaveHold();
        }

        private string holdKey;
        internal void LoadHold(string key)
        {
            holdKey = key + ".cargo";
            // Older saves have sale totals but no species or specimen records.
            Storage = PlayerPrefs.HasKey(holdKey) ? JsonUtility.FromJson<Hold>(PlayerPrefs.GetString(holdKey)) :
                new Hold { legacyCount = PlayerPrefs.GetInt(key + ".count"), legacyValue = PlayerPrefs.GetInt(key + ".value") };
            Storage.contents.RemoveAll(c => c.item == "fishing_net");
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
                if (slot.IsEmpty || slot.Item.ItemId == "fishing_net" || !Resolve(slot.Item.ItemId)) return false;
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
