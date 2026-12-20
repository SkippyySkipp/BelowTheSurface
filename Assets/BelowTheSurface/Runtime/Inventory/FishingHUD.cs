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
        private bool market, pump, deposit;
        private FishingProfile.Station station;
        private bool StorageOpen => market && station == FishingProfile.Station.Storage;
        private readonly List<int> cargoRows = new();
        private int shownRevision;
        [SerializeField] private RectTransform upgradeMenu;
        private bool ShopOpen { get; set; }
        private Button equipmentTab, marketTab;
        private Text stock, journalCount;
        private readonly Text[] shortcuts = new Text[3];
        private readonly Image[] levels = new Image[3];
        private int page, shownHoldCount, shownHoldValue;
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
            profile.Sold += RefreshBalance;
            profile.Sold += PlaySale;
            close.onClick.AddListener(Close);
            previous.onClick.AddListener(() => { page--; Refresh(); });
            next.onClick.AddListener(() => { page++; Refresh(); });
            sellAll.onClick.AddListener(() => Sell(-1));
            for (int i = 0; i < rows.Length; i++)
            {
                int row = i;
                rows[i].sell.onClick.AddListener(() =>
                {
                    if (StorageOpen) Transfer(row);
                    else if (ShopOpen) Buy(row);
                    else Sell(row);
                });
            }
            if (upgradeMenu) upgradeMenu.gameObject.SetActive(false);
            StyleWallet();
            BuildExchange();
            if (profile.Boat && profile.HoseAnchor) BuildSigns();
            UpdateBalance();
        }

        private static readonly Color Gold = new Color32(255, 209, 132, 255);
        private static readonly Color Mint = new Color32(115, 240, 216, 255);
        private static readonly Color Slate = new Color32(26, 56, 79, 255);
        private static readonly Color Ink = new Color32(9, 28, 47, 255);

        private static void Place(Transform element, float x, float y, float width, float height)
        {
            var rect = (RectTransform)element;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private Text Label(Transform parent, string name, string content, int size, Color color)
        {
            var text = Instantiate(balance, parent, false);
            text.name = name;
            text.text = content;
            text.resizeTextForBestFit = false;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            return text;
        }

        private static Image Block(Transform parent, string name, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private void StyleWallet()
        {
            var wallet = (RectTransform)balance.transform.parent;
            wallet.sizeDelta = new Vector2(346, 78);
            wallet.GetComponent<Image>().color = new Color32(9, 28, 47, 240);
            Place(wallet.Find("Rule"), -4, 0, 2, 44);
            for (int i = 0; i < 3; i++)
                Place(Block(wallet, "Journal stripe", i == 2 ? Gold : Mint).transform,
                    -153 + 7 * i, -9 + i * 4, 4, 12 + i * 8);
            var caption = Label(wallet, "Balance caption", "BALANCE", 13, Mint);
            caption.alignment = TextAnchor.MiddleLeft;
            Place(caption.transform, -68, 16, 112, 20);
            Place(balance.transform, -68, -10, 112, 34);
            balance.resizeTextForBestFit = true;
            balance.resizeTextMinSize = 14;
            balance.resizeTextMaxSize = 26;
            var hint = wallet.Find("Journal hint").GetComponent<Text>();
            hint.text = "Journal";
            hint.alignment = TextAnchor.MiddleLeft;
            hint.color = Color.white;
            Place(hint.transform, 111, 11, 92, 26);
            journalCount = Label(wallet, "Species found", "", 15, Mint);
            journalCount.alignment = TextAnchor.MiddleLeft;
            Place(journalCount.transform, 113, -12, 96, 23);
            var key = Block(wallet, "Journal key", Slate);
            key.sprite = wallet.GetComponent<Image>().sprite;
            key.type = Image.Type.Sliced;
            Place(key.transform, 32, 0, 36, 38);
            Place(Label(key.transform, "Shortcut", "J", 20, Mint).transform, 0, 0, 36, 38);
        }

        private Button Tab(string caption, float x, bool gear)
        {
            var tab = Instantiate(close, panel.transform, false);
            tab.name = caption;
            tab.onClick = new Button.ButtonClickedEvent();
            tab.onClick.AddListener(() =>
            {
                if (StorageOpen) deposit = gear;
                else pump = !gear;
                page = 0;
                Refresh();
            });
            Place(tab.transform, x, 159, 208, 44);
            var label = tab.GetComponentInChildren<Text>(true);
            label.text = caption;
            label.fontSize = 19;
            Place(label.transform, 0, 0, 204, 42);
            return tab;
        }

        private void BuildExchange()
        {
            equipmentTab = Tab("Diving equipment", -308, true);
            marketTab = Tab("Fish market", -88, false);
            stock = Label(panel.transform, "Storage summary", "", 18, Mint);
            stock.alignment = TextAnchor.MiddleRight;
            Place(stock.transform, 218, 159, 386, 44);
            string[] keys = { "B", "T", "V" };
            for (int i = 0; i < keys.Length; i++)
            {
                Transform card = rows[i].icon.transform.parent;
                shortcuts[i] = Label(card, "Upgrade shortcut", keys[i], 26, Mint);
                Place(shortcuts[i].transform, -358, 0, 56, 54);
                var track = Block(card, "Upgrade progress", Ink);
                Place(track.transform, -104, -34, 376, 4);
                levels[i] = Block(track.transform, "Purchased", Mint);
                levels[i].rectTransform.pivot = new Vector2(0, .5f);
            }
        }

        private static void SelectTab(Button tab, bool selected)
        {
            tab.image.color = selected ? Mint : Slate;
            tab.GetComponentInChildren<Text>(true).color = selected ? Ink : Color.white;
        }

        private void GearRow(int i, string name, string detail, int level, int max, int cost)
        {
            Row row = rows[i];
            bool available = i == 0 || profile.GearAvailable;
            bool complete = level >= max;
            row.name.text = $"{name}    <color=#73F0D8>{level} / {max}</color>";
            row.info.text = detail;
            row.value.text = !available ? "Unavailable" : complete ? "Owned" : "$" + cost.ToString("N0");
            row.value.color = complete ? Mint : Gold;
            row.sell.interactable = available && !complete;
            row.sell.GetComponentInChildren<Text>(true).text = complete ? "Max" : "Buy";
            Place(levels[i].transform, -188, 0, 376f * level / Mathf.Max(1, max), 4);
        }

        private void RefreshGear()
        {
            if (pump)
            {
                var boat = profile.Boat;
                stock.text = $"Vacuum    {boat.VacuumCount} / {boat.VacuumCapacity}";
                string[] names = { "Vacuum storage", "Extended hose", "Suction speed" };
                string[] details = { $"Current limit: {boat.VacuumCapacity} fish", $"Current range: {profile.Range:0} m",
                    $"Current speed: {boat.Speed:0.##}x" };
                for (int i = 0; i < 3; i++)
                {
                    GearRow(i, names[i], details[i], boat.Level(i), boat.MaxLevel(i), boat.Cost(i));
                    if (!profile.HasVacuum) rows[i].sell.interactable = false;
                }
                footer.text = profile.HasVacuum ? "Shared boat upgrades    /    B   Storage      T   Hose      V   Speed" : "Buy a fish vacuum under Diving equipment first.";
                return;
            }
            stock.text = $"Backpack    {inventory.FishCount} / {inventory.FishCapacity} fish";
            GearRow(0, "Backpack", profile.PackMaxed ? $"Carries {inventory.FishCapacity} fish" :
                $"Carry {profile.NextPackCapacity} fish per dive", profile.PackLevel, profile.MaximumPackLevel, profile.UpgradePrice);
            GearRow(1, "Oxygen tank", profile.TankLevel == profile.MaximumTankLevel ? "Maximum oxygen capacity" :
                $"Increase capacity to {profile.NextTankCapacity} oxygen", profile.TankLevel, profile.MaximumTankLevel, profile.NextTankPrice);
            GearRow(2, "Fish vacuum", profile.HasVacuum ? "Empty your hand and press E near a fish" :
                "Send catches directly to the boat", profile.HasVacuum ? 1 : 0, 1, profile.VacuumPrice);
            footer.text = "B / T / V   Buy upgrade                 U   Vacuum upgrades";
        }

        private void OnDestroy()
        {
            foreach (var sign in signs) if (sign) Destroy(sign.transform.parent.gameObject);
            if (!profile) return;
            profile.Discovered -= Announce;
            profile.Sold -= RefreshBalance;
            profile.Sold -= PlaySale;
        }

        private void Announce(ItemDefinition item)
        {
            UpdateBalance();
            discovery.text = "New species   /   " + item.DisplayName;
            discovery.transform.parent.gameObject.SetActive(true);
            hideAt = Time.time + 2.8f;
        }

        private void UpdateBalance()
        {
            balance.text = "$" + profile.Balance.ToString("N0");
            journalCount.text = $"{profile.Journal.Count} / {species.Count} found";
            if (Open && market) summary.text = balance.text;
        }

        private void RefreshBalance()
        {
            UpdateBalance();
            if (ShopOpen) RefreshGear();
        }

        internal void ShowPurchaseFeedback(string message)
        {
            if (!Open || !market) return;
            footer.text = message;
        }

        private void Update()
        {
            var keys = UnityEngine.InputSystem.Keyboard.current;
            if (!Open || !market || keys == null) return;
            if (!ShopOpen) return;
            if (keys.uKey.wasPressedThisFrame) { pump = !pump; Refresh(); return; }
            if (keys.bKey.wasPressedThisFrame) Buy(0);
            else if (keys.tKey.wasPressedThisFrame) Buy(1);
            else if (keys.vKey.wasPressedThisFrame) Buy(2);
        }

        private void Buy(int item)
        {
            if (!Open || !ShopOpen || !profile.Near(FishingProfile.Station.Gear)) return;
            if (pump) { CargoAction("pump", item); return; }
            bool purchased;
            if (item == 0)
            {
                if (profile.RequestUpgrade != null) { profile.RequestUpgrade(); return; }
                purchased = profile.BuyBackpack();
            }
            else
            {
                if (!profile.GearAvailable) return;
                bool vacuum = item == 2;
                if (profile.OnlineGearPurchase != null) { profile.OnlineGearPurchase(vacuum); return; }
                purchased = profile.BuyGear(vacuum);
            }
            if (purchased) Refresh();
            else ShowPurchaseFeedback("Purchase unavailable. Check your balance and upgrade level.");
        }

        private readonly Text[] signs = new Text[4];
        private int lastCount = -1;

        private void BuildSigns()
        {
            string[] names = { "MARKET", "UPGRADES", "STORAGE", "BARREL" };
            for (int i = 0; i < signs.Length; i++)
            {
                var canvas = new GameObject(names[i], typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                var rect = (RectTransform)canvas.transform;
                rect.SetParent(profile.Boat.transform, false);
                rect.sizeDelta = new Vector2(240, 54);
                rect.localScale = Vector3.one * .0016f;
                rect.position = i == 3 ? profile.HoseAnchor.position + Vector3.up * .59f :
                    profile.StationPoint((FishingProfile.Station)i) + Vector3.up * .46f;
                var plate = Block(rect, "Plate", Ink);
                Place(plate.transform, 0, 0, 240, 54);
                signs[i] = Label(rect, "Label", names[i], 32, Mint);
                Place(signs[i].transform, 0, 0, 240, 54);
            }
        }

        private void UpdateSigns()
        {
            if (!signs[0]) return;
            bool visible = motor.enabled && !Open && !motor.IsSwimming && !motor.MenuOpen && !inventory.IsOpen;
            var focus = visible && CanTrade ? (int)profile.Focus : -1;
            for (int i = 0; i < signs.Length; i++)
            {
                var sign = signs[i].transform.parent;
                if (sign.gameObject.activeSelf != visible) sign.gameObject.SetActive(visible);
                if (!visible) continue;
                sign.rotation = motor.View.rotation;
                signs[i].color = i == focus ? Gold : Mint;
            }
            if (lastCount == profile.Boat.HoldCount) return;
            lastCount = profile.Boat.HoldCount;
            signs[3].text = $"{lastCount} / {profile.Boat.Capacity}";
        }

        private void LateUpdate()
        {
            UpdateSigns();
            if (Open && (!motor.enabled || (market && !profile.Near(station)))) Close();
            if (Open && market && shownRevision != profile.Boat.Storage.revision)
                Refresh();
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
            inventory.MenuOpen = true;
            motor.SetMenuOpen(true);
            station = sell ? profile.Focus : FishingProfile.Station.Market;
            deposit = pump = false;
            ShowStationPage(sell && station == FishingProfile.Station.Gear);
        }

        private void ShowStationPage(bool shop)
        {
            page = 0;
            ShopOpen = shop;
            panel.SetActive(true);
            panel.transform.SetAsLastSibling();
            title.text = !market ? "Dive journal" : shop ? "Upgrade shop" : StorageOpen ? "Boat storage" : "Fish market";
            equipmentTab.GetComponentInChildren<Text>(true).text = shop ? "Diving equipment" : "Deposit";
            marketTab.GetComponentInChildren<Text>(true).text = shop ? "Vacuum upgrades" : "Withdraw";
            equipmentTab.gameObject.SetActive(shop || StorageOpen);
            marketTab.gameObject.SetActive(shop || StorageOpen);
            stock.gameObject.SetActive(market);
            SelectTab(equipmentTab, shop);
            SelectTab(marketTab, !shop);
            previous.gameObject.SetActive(!shop);
            next.gameObject.SetActive(!shop);
            pageNumber.gameObject.SetActive(!shop);
            sellAll.gameObject.SetActive(market && !shop && !StorageOpen);
            empty.gameObject.SetActive(false);
            summary.color = market ? Gold : Mint;
            footer.resizeTextForBestFit = true;
            footer.resizeTextMinSize = 13;
            footer.resizeTextMaxSize = market ? 18 : 22;
            if (shop) Place(footer.transform, 0, -244, 810, 50);
            else Place(footer.transform, 25, -244, 350, 50);

            for (int i = 0; i < rows.Length; i++)
            {
                Row row = rows[i];
                Transform card = row.icon.transform.parent;
                card.gameObject.SetActive(!shop || i < shortcuts.Length);
                if (shop) Place(card, 0, 78 - i * 104, 824, 92);
                else if (market) Place(card, 0, 88 - i * 79, 824, 73);
                else Place(card, 0, 133 - i * 91, 824, 81);
                row.icon.gameObject.SetActive(!shop);
                row.sell.gameObject.SetActive(market);
                row.sell.interactable = true;
                row.sell.GetComponentInChildren<Text>(true).text = "Sell";
                row.value.color = Gold;
                if (i >= shortcuts.Length) continue;
                shortcuts[i].gameObject.SetActive(shop);
                levels[i].transform.parent.gameObject.SetActive(shop);
            }
            Refresh();
        }

        private void PlaySale() => DiveAudio.Play("Bell", .24f);

        public void Close()
        {
            ShopOpen = false;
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

        public void RefreshOnline()
        {
            if (!journalCount) return;
            UpdateBalance();
            if (Open) Refresh();
        }

        private void CargoAction(string action, int index)
        {
            if (profile.OnlineCargo != null) { profile.OnlineCargo(action, index); return; }
            bool ok = profile.CargoAction(action, index);
            Refresh();
            if (!ok) ShowPurchaseFeedback("Check capacity, balance and equipment.");
        }

        private void Transfer(int row)
        {
            int n = page * rows.Length + row;
            if (n < cargoRows.Count && shownRevision == profile.Boat.Storage.revision)
                CargoAction(deposit ? "deposit" : "withdraw", cargoRows[n]);
        }

        private void RefreshStorage()
        {
            var boat = profile.Boat;
            var cargo = boat.Storage.contents;
            cargoRows.Clear();
            for (int i = 0; i < (deposit ? inventory.Slots.Count : cargo.Count); i++)
                if (!deposit || !inventory.Slots[i].IsEmpty) cargoRows.Add(i);
            int pages = Mathf.Max(1, (cargoRows.Count + rows.Length - 1) / rows.Length);
            page = Mathf.Clamp(page, 0, pages - 1);
            previous.interactable = page > 0;
            next.interactable = page + 1 < pages;
            pageNumber.text = $"{page + 1} / {pages}";
            summary.text = $"Crate   {boat.HoldCount} / {boat.Capacity}";
            stock.text = $"Vacuum   {boat.VacuumCount} / {boat.VacuumCapacity}";
            empty.gameObject.SetActive(cargoRows.Count == 0);
            empty.text = deposit ? "Nothing to deposit" : "No items to withdraw";
            footer.text = boat.Storage.legacyCount > 0 ? "Older catches: sell at market" : "Shared by the crew";
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                int n = page * rows.Length + i;
                row.icon.transform.parent.gameObject.SetActive(n < cargoRows.Count);
                if (n >= cargoRows.Count) continue;
                int index = cargoRows[n];
                var slot = deposit ? inventory.Slots[index] : null;
                var item = deposit ? slot.Item : boat.Resolve(cargo[index].item);
                row.icon.sprite = item ? item.Icon : null;
                row.icon.color = Color.white;
                row.name.text = item ? item.DisplayName : "Unavailable";
                row.info.text = deposit ? $"Backpack   x{slot.Quantity}" : cargo[index].vacuum ? "Vacuum" : "Stored by crew";
                row.value.text = item && item.IsFish ? "$" + (deposit ? slot.Catches[slot.Catches.Count - 1] : cargo[index].fish).price : "";
                row.sell.interactable = item && (!deposit || boat.HoldCount < boat.Capacity);
                row.sell.GetComponentInChildren<Text>(true).text = deposit ? "Store" : "Take";
            }
        }

        private void Refresh()
        {
            if (market)
            {
                shownRevision = profile.Boat.Storage.revision;
                bool left = StorageOpen ? deposit : !pump;
                SelectTab(equipmentTab, left);
                SelectTab(marketTab, !left);
                if (StorageOpen) { RefreshStorage(); return; }
            }
            if (ShopOpen)
            {
                summary.text = balance.text;
                RefreshGear();
                return;
            }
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
            shownHoldCount = profile.Boat ? profile.Boat.HoldCount : 0;
            shownHoldValue = profile.Boat ? profile.Boat.HoldValue : 0;
            summary.text = market ? balance.text : $"{known} / {species.Count} discovered";
            stock.text = $"Fish  {count}     /     Crate  {shownHoldCount} items";
            sellAll.interactable = count > 0 || shownHoldValue > 0;
            empty.gameObject.SetActive(count == 0);
            empty.text = shownHoldValue > 0 ? "Your backpack is empty. Use Sell All to sell the boat hold." : "No fish to sell yet.";
            footer.text = market ? "Total   $" + (total + shownHoldValue).ToString("N0") : "Catch a species to record it.";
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
