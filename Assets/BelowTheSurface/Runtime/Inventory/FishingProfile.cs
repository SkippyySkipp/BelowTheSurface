using System;
using System.Collections.Generic;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    /// <summary>Per-player ledger. Creature and inventory assets never hold a player's save data.</summary>
    [RequireComponent(typeof(PlayerInventory), typeof(BoatTestPlayer))]
    public sealed class FishingProfile : MonoBehaviour
    {
        [Serializable]
        public class Discovery
        {
            public string speciesId;
            public float firstDepth, longest;
            public int caught;
        }

        [Serializable]
        private class SaveData
        {
            public long balance;
            public int packLevel;
            public List<Discovery> journal = new();
        }

        [Tooltip("Give each local profile a distinct ID. Leave blank for a transient player.")]
        [SerializeField] private string profileId = "solo";
        [SerializeField] private Transform sellingStation;
        [SerializeField, Min(.5f)] private float stationReach = 1.85f;
        private SaveData data;
        private string saveKey;
        private PlayerInventory inventory;
        private BoatTestPlayer motor;

        [SerializeField, Min(1)] private int upgradePrice = 100;
        [SerializeField, Min(1)] private int fishPerUpgrade = 5;
        [SerializeField, Range(1, 6)] private int upgradeLimit = 3;
        public int UpgradePrice => upgradePrice * (1 + data.packLevel);
        public bool PackMaxed => data.packLevel >= upgradeLimit;
        public int PackLevel => data.packLevel;
        public Action RequestUpgrade { get; set; }

        public void SetPackLevel(int level)
        {
            data.packLevel = Mathf.Clamp(level, 0, upgradeLimit);
            inventory.BackpackBonus = data.packLevel * fishPerUpgrade;
        }

        public bool BuyBackpack()
        {
            if (!AtStation || PackMaxed || Balance < UpgradePrice) return false;
            data.balance -= UpgradePrice;
            SetPackLevel(data.packLevel + 1);
            Save();
            Sold?.Invoke();
            return true;
        }

        public long Balance => data.balance;
        public Action<int, int> OnlineSell { get; set; }
        public event Action<ItemDefinition> Discovered;
        public event Action Sold;
        public bool AtStation => sellingStation && sellingStation.gameObject.activeInHierarchy &&
            motor.enabled && !motor.IsSwimming && motor.IsGrounded &&
            (transform.position - sellingStation.position).sqrMagnitude <= stationReach * stationReach;

        private void Awake()
        {
            inventory = GetComponent<PlayerInventory>();
            motor = GetComponent<BoatTestPlayer>();
            Load(profileId);
        }

        public void Load(string id)
        {
            saveKey = string.IsNullOrWhiteSpace(id) ? null : "BelowTheSurface.Fishing.v1." + id;
            data = new SaveData();
            if (saveKey != null && PlayerPrefs.HasKey(saveKey))
            {
                try { data = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(saveKey)) ?? new SaveData(); }
                catch (ArgumentException) { Debug.LogWarning("Could not read fishing profile.", this); }
                data.journal ??= new List<Discovery>();
            }
            SetPackLevel(data.packLevel);
        }

        private void OnEnable() => inventory.FishCaught += Record;
        private void OnDisable() => inventory.FishCaught -= Record;

        public Discovery Find(ItemDefinition species) => data.journal.Find(d => d.speciesId == species.ItemId);
        public IReadOnlyList<Discovery> Journal => data.journal;

        public void ApplyNetworkState(long balance, Discovery[] journal, Func<string, ItemDefinition> resolve, bool announce)
        {
            var previous = data.journal;
            data.journal = new List<Discovery>(journal);
            if (data.balance != balance) { data.balance = balance; Sold?.Invoke(); }
            if (!announce) return;
            foreach (var entry in journal)
                if (!previous.Exists(d => d.speciesId == entry.speciesId) && resolve(entry.speciesId) is ItemDefinition item)
                    Discovered?.Invoke(item);
        }

        private void Record(ItemDefinition species, FishCatch fish)
        {
            Discovery entry = Find(species);
            if (entry == null)
            {
                entry = new Discovery { speciesId = species.ItemId, firstDepth = fish.depth };
                data.journal.Add(entry);
            }
            entry.caught++;
            entry.longest = Mathf.Max(entry.longest, fish.length);
            Save();
            if (entry.caught == 1) Discovered?.Invoke(species);
        }

        public int Sell(InventorySlot slot = null, int index = -1)
        {
            if (!AtStation) return 0;
            int proceeds = inventory.RemoveCatch(slot, index);
            if (proceeds <= 0) return 0;
            data.balance += proceeds;
            Save();
            Sold?.Invoke();
            return proceeds;
        }

        private void Save()
        {
            if (saveKey == null) return;
            PlayerPrefs.SetString(saveKey, JsonUtility.ToJson(data));
            PlayerPrefs.Save();
        }
    }
}
