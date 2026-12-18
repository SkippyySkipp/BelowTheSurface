using System.Collections.Generic;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.UI;

namespace BelowTheSurface.Inventory
{
    /// <summary>Shared list panel for the market and the player's field journal.</summary>
    public sealed class FishingHUD : MonoBehaviour
    {
        [System.Serializable]
        public struct Row
        {
            public Image icon;
            public Text name, info, value;
            public Button sell;
        }

        [SerializeField] private FishSchool school;
        [SerializeField] private Text balance, region, discovery;
        [SerializeField] private GameObject panel;
        [SerializeField] private Text title, summary, empty, footer, pageNumber;
        [SerializeField] private Button close, previous, next, sellAll;
        [SerializeField] private Row[] rows;
        private PlayerInventory inventory;
        private FishingProfile profile;
        private BoatTestPlayer motor;
        private PlayerVitals vitals;
        private readonly List<ItemDefinition> species = new();
        private readonly List<(InventorySlot slot, int index)> catches = new();
        private bool market;
        private int page;
        private float hideAt;
        public bool Open => panel.activeSelf;
        public bool CanTrade => profile.AtStation;

        private void Start()
        {
            inventory = GetComponent<PlayerInventory>();
            motor = GetComponent<BoatTestPlayer>();
            vitals = GetComponent<PlayerVitals>();
            profile = GetComponent<FishingProfile>();
            foreach (var zone in school.Zones)
                foreach (var group in zone.populations)
                    if (group.species && !species.Contains(group.species)) species.Add(group.species);
            profile.Discovered += Announce;
            profile.Sold += UpdateBalance;
            close.onClick.AddListener(Close);
            previous.onClick.AddListener(() => { page--; Refresh(); });
            next.onClick.AddListener(() => { page++; Refresh(); });
            sellAll.onClick.AddListener(() => Sell(-1));
            for (int i = 0; i < rows.Length; i++)
            {
                int row = i;
                rows[i].sell.onClick.AddListener(() => Sell(row));
            }
            UpdateBalance();
        }

        private void OnDestroy()
        {
            if (!profile) return;
            profile.Discovered -= Announce;
            profile.Sold -= UpdateBalance;
        }

        private void Announce(ItemDefinition item)
        {
            discovery.text = "New species   /   " + item.DisplayName;
            discovery.transform.parent.gameObject.SetActive(true);
            hideAt = Time.time + 2.8f;
        }

        private void UpdateBalance() => balance.text = $"${profile.Balance:N0}";

        private void Update()
        {
            var keys = UnityEngine.InputSystem.Keyboard.current;
            if (!Open || !market || keys == null) return;
            if (keys.bKey.wasPressedThisFrame)
            {
                if (profile.RequestUpgrade != null) profile.RequestUpgrade();
                else if (profile.BuyBackpack()) Refresh();
            }
            else if (profile.GearAvailable && (keys.tKey.wasPressedThisFrame || keys.vKey.wasPressedThisFrame))
            {
                bool vacuum = keys.vKey.wasPressedThisFrame;
                if (profile.OnlineGearPurchase != null) profile.OnlineGearPurchase(vacuum);
                else if (profile.BuyGear(vacuum)) Refresh();
                else footer.text = "Purchase unavailable. Check your balance and owned equipment.";
            }
        }

        private void LateUpdate()
        {
            if (Open && (!motor.enabled || (market && !CanTrade))) Close();
            if (hideAt > 0 && Time.time > hideAt)
            {
                discovery.transform.parent.gameObject.SetActive(false);
                hideAt = 0;
            }
            bool submerged = vitals.HeadUnderwater;
            var tag = region.transform.parent.gameObject;
            if (submerged != tag.activeSelf) tag.SetActive(submerged);
            if (submerged) region.text = school.ZoneAt(vitals.DepthMeters).name;
        }

        public void Show(bool sell)
        {
            if (sell && !CanTrade) return;
            if (inventory.IsOpen) inventory.SetOpen(false);
            market = sell;
            page = 0;
            panel.SetActive(true);
            inventory.MenuOpen = true;
            motor.SetMenuOpen(true);
            Refresh();
        }

        public void Close()
        {
            panel.SetActive(false);
            inventory.MenuOpen = false;
            motor.SetMenuOpen(false);
        }

        private void Sell(int row)
        {
            if (!Open || !market) return;
            if (profile.OnlineSell != null)
            {
                if (row < 0) profile.OnlineSell(-1, -1);
                else if (page * rows.Length + row < catches.Count)
                {
                    var entry = catches[page * rows.Length + row];
                    for (int slot = 0; slot < inventory.Slots.Count; slot++)
                        if (inventory.Slots[slot] == entry.slot) profile.OnlineSell(slot, entry.index);
                }
                return;
            }
            if (row < 0) profile.Sell();
            else
            {
                var entry = catches[page * rows.Length + row];
                profile.Sell(entry.slot, entry.index);
            }
            Refresh();
        }

        public void RefreshOnline() { if (Open) Refresh(); }

        private void Refresh()
        {
            catches.Clear();
            int total = 0, known = 0;
            foreach (var slot in inventory.Slots)
                for (int i = 0; i < slot.Catches.Count; i++)
                {
                    catches.Add((slot, i));
                    total += slot.Catches[i].price;
                }
            foreach (var item in species)
                if (profile.Find(item) != null) known++;

            int count = market ? catches.Count : species.Count;
            int pages = Mathf.Max(1, Mathf.CeilToInt((float)count / rows.Length));
            page = Mathf.Clamp(page, 0, pages - 1);
            previous.interactable = page > 0;
            next.interactable = page + 1 < pages;
            pageNumber.text = $"{page + 1} / {pages}";
            title.text = market ? "Fish market" : "Dive journal";
            summary.text = market ? $"{count} fish    /    ${total:N0}" : $"{known} / {species.Count} discovered";
            sellAll.gameObject.SetActive(market);
            int stored = profile.Boat ? profile.Boat.HoldCount : 0;
            if (market && stored > 0) summary.text += $"    Hold {stored} (${profile.Boat.HoldValue})";
            sellAll.interactable = count > 0 || stored > 0;
            empty.gameObject.SetActive(count == 0 && (!market || stored == 0));
            footer.text = market ? (profile.PackMaxed ? $"Backpack full size · {inventory.FishCapacity} fish"
                : $"[B] Upgrade backpack   ${profile.UpgradePrice}   ·   {inventory.FishCapacity} fish capacity") : "Catch a species to record it.";
            for (int i = 0; i < rows.Length; i++)
            {
                int n = page * rows.Length + i;
                Row row = rows[i];
                row.icon.transform.parent.gameObject.SetActive(n < count);
                if (n >= count) continue;
                row.sell.gameObject.SetActive(market);
                var item = market ? catches[n].slot.Item : species[n];
                var record = profile.Find(item);
                bool visible = market || record != null;
                row.icon.sprite = item.Icon;
                row.icon.color = visible ? Color.white : new Color32(9, 26, 44, 255);
                row.name.text = visible ? item.DisplayName : "Undiscovered";
                if (market)
                {
                    var fish = catches[n].slot.Catches[catches[n].index];
                    row.info.text = $"{item.Rarity}   /   {fish.length * 100:F0} cm   /   {fish.depth:F1} m deep";
                    row.value.text = $"${fish.price:N0}";
                }
                else
                {
                    row.value.text = visible ? item.Rarity.ToString() : "";
                    row.info.text = visible
                        ? $"{record.caught} caught    /    Best {record.longest * 100:F0} cm    /    First at {record.firstDepth:F1} m"
                        : Habitat(item);
                }
            }
            if (market && profile.GearAvailable)
            {
                footer.resizeTextForBestFit = true;
                footer.text = $"[B] Pack {(profile.PackMaxed ? "max" : "$" + profile.UpgradePrice)}   {profile.TankOffer}   {profile.VacuumOffer}";
            }
        }

        private string Habitat(ItemDefinition item)
        {
            foreach (var zone in school.Zones)
                foreach (var group in zone.populations)
                    if (group.species == item) return $"{zone.name}    /    From {zone.startsAt:0} m";
            return "";
        }
    }
}
