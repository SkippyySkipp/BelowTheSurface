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
            public bool crownfin;
            public int legacyCount, legacyValue, revision;
            public int capacityLevel, crownfinStorageLevel, lengthLevel, speedLevel, rescueLevel, dropLevel, reelLevel;
        }

        [Header("Crownfin upgrade")]
        [SerializeField] private Transform hullVisuals;
        [SerializeField] private GameObject crownfinModel;
        [SerializeField] private Texture2D crownfinPreview;
        [SerializeField] private BoxCollider canopy;
        [SerializeField, Min(1)] private int crownfinPrice = 12000;
        [SerializeField] private int[] crownfinCapacities = { 40, 75, 100 };
        [SerializeField] private int[] crownfinStoragePrices = { 3500, 8500 };
        internal Texture2D CrownfinPreview => crownfinPreview;
        internal int CrownfinPrice => crownfinPrice;
        internal bool HasCrownfin => Storage.crownfin;
        internal int CrownfinStorageLevel => Mathf.Clamp(Storage.crownfinStorageLevel, 0, CrownfinStorageMax);
        private int CrownfinStorageMax => Mathf.Max(0, Mathf.Min(crownfinStoragePrices.Length, crownfinCapacities.Length - 1));
        private int CrownfinCapacityAt(int tier) => crownfinCapacities.Length == 0 ? 40 : Mathf.Max(1, crownfinCapacities[tier]);
        internal int CrownfinStartingCapacity => CrownfinCapacityAt(0);
        internal int CrownfinNextCapacity => CrownfinCapacityAt(Mathf.Min(CrownfinStorageLevel + 1, CrownfinStorageMax));
        internal int CrownfinStorageCost => HasCrownfin && CrownfinStorageLevel < CrownfinStorageMax
            ? crownfinStoragePrices[CrownfinStorageLevel] : 0;

        internal void UpgradeCrownfinStorage()
        {
            if (CrownfinStorageCost <= 0) return;
            Storage.crownfinStorageLevel = CrownfinStorageLevel + 1;
            SaveHold();
        }

        // Replace only the painted hull meshes. Keep the LOD group, water mask, deck
        // stations, scene-specific fittings and the live rigidbody on the same objects.
        private readonly List<(MeshFilter filter, Mesh original, Material[] materials, MeshFilter upgrade)> hullParts = new();
        private Vector3 oldCanopyPosition, oldCanopySize;
        private bool showingCrownfin;

        private bool PrepareHull()
        {
            if (hullParts.Count == 3) return true;
            if (!crownfinModel || !hullVisuals) return false;
            hullParts.Clear();
            for (int i = 0; i < 3; i++)
            {
                var original = hullVisuals.Find($"Tidefin_LOD{i}");
                var upgrade = crownfinModel.transform.Find($"Crownfin_LOD{i}");
                if (!original || !upgrade || !original.TryGetComponent<MeshFilter>(out var dest) ||
                    !upgrade.TryGetComponent<MeshFilter>(out var source) || !source.sharedMesh) return false;
                hullParts.Add((dest, dest.sharedMesh, dest.GetComponent<MeshRenderer>().sharedMaterials, source));
            }
            if (canopy)
            {
                oldCanopyPosition = canopy.transform.localPosition;
                oldCanopySize = canopy.size;
            }
            return true;
        }

        private void ApplyHull()
        {
            if (showingCrownfin == HasCrownfin || !PrepareHull()) return;
            foreach (var part in hullParts)
            {
                part.filter.sharedMesh = HasCrownfin ? part.upgrade.sharedMesh : part.original;
                part.filter.GetComponent<MeshRenderer>().sharedMaterials = HasCrownfin
                    ? part.upgrade.GetComponent<MeshRenderer>().sharedMaterials : part.materials;
            }
            if (canopy)
            {
                canopy.transform.localPosition = HasCrownfin ? new Vector3(0, 2.13f, -1.67f) : oldCanopyPosition;
                canopy.size = HasCrownfin ? new Vector3(1.65f, .064f, 1.75f) : oldCanopySize;
            }
            if (hullVisuals.TryGetComponent<LODGroup>(out var group)) group.RecalculateBounds();
            showingCrownfin = HasCrownfin;
        }

        internal bool TryUpgradeHull()
        {
            if (HasCrownfin || !PrepareHull()) return false;
            Storage.crownfin = true;
            ApplyHull();
            SaveHold();
            return true;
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
        internal int Capacity => HasCrownfin ? CrownfinCapacityAt(CrownfinStorageLevel) : holdCapacity;
        private int BaseBarrelCapacity => vacuumCapacities.Length == 0 ? 0 :
            vacuumCapacities[Mathf.Clamp(Storage.capacityLevel, 0, vacuumCapacities.Length - 1)];
        internal int VacuumCapacity => HasCrownfin ? Capacity : Mathf.Min(holdCapacity, BaseBarrelCapacity);
        internal float ExtraLength => extraMetres * Storage.lengthLevel;
        internal float Speed => 1 + speedBonus * Storage.speedLevel;
        public int HoldCount => Storage.legacyCount + Storage.contents.Count;
        public int HoldValue => Storage.legacyValue + Storage.contents.Sum(c => c.fish.price);
        internal int VacuumCount => HasCrownfin ? HoldCount : Storage.legacyCount + Storage.contents.Count(c => c.vacuum);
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
            ApplyHull();
        }

        internal void ReceiveHold(Hold state)
        {
            holdKey = null;
            Storage = state;
            ApplyHull();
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
            if (HoldCount >= Capacity || VacuumCount >= VacuumCapacity) return false;
            Storage.contents.Add(new Cargo { item = species.ItemId, fish = specimen, vacuum = true });
            SaveHold();
            return true;
        }

        internal bool Transfer(PlayerInventory pack, int index, bool deposit)
        {
            if (index < 0) return false;
            if (deposit)
            {
                if (index >= pack.Slots.Count || HoldCount >= Capacity) return false;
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
