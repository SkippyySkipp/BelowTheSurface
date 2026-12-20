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
        [SerializeField] private RectTransform upgradeMenu;
        private readonly Text[] gearRows = new Text[3];
        private Text gearPage;
        private Text gearStatus;
        private readonly Button[] gearButtons = new Button[3];
        private Button gearPrevious, gearNext;
        private bool ShopOpen => upgradeMenu && upgradeMenu.gameObject.activeSelf;
        private int page;
        private float hideAt;
        public bool Open => panel.activeSelf || ShopOpen;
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
            previous.onClick.AddListener(() =>
            {
                if (market && upgradeMenu && page == 0) ShowStationPage(true);
                else { page--; Refresh(); }
            });
            next.onClick.AddListener(() => { page++; Refresh(); });
            sellAll.onClick.AddListener(() => Sell(-1));
            for (int i = 0; i < rows.Length; i++)
            {
                int row = i;
                rows[i].sell.onClick.AddListener(() => Sell(row));
            }
            UpdateBalance();
            if (upgradeMenu)
            {
                gearRows[0] = GearLabel("Backpack Row", 0, 0);
                gearRows[1] = GearLabel("Oxygen Tank Row", 0, 0);
                gearRows[2] = GearLabel("Fish Vacuum Row", 0, 0);
                gearPage = GearLabel("Upgrades Title", -44, 0);
                gearStatus = GearLabel("Upgrade Background", -265, 0);
                gearStatus.fontSize = 19;
                for (int i = 0; i < gearRows.Length; i++)
                {
                    int item = i;
                    gearButtons[i] = ButtonFor(gearRows[i].transform.parent.GetComponent<Image>());
                    gearButtons[i].onClick.AddListener(() => Buy(item));
                }
                gearPrevious = GearArrow("Previous Page", -1);
                gearNext = GearArrow("Next Page", 1);
                upgradeMenu.gameObject.SetActive(false);
            }
        }

        private Text GearLabel(string parent, float y, float x)
        {
            var label = new GameObject("Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(upgradeMenu.Find(parent), false);
            var rect = label.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = new Vector2(-12, 0);
            rect.anchoredPosition = new Vector2(x, y);
            label.font = title.font;
            label.fontSize = y == 0 ? 29 : 18;
            label.color = Color.black;
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            return label;
        }

        private Button GearArrow(string name, int delta)
        {
            var graphic = upgradeMenu.Find(name).GetComponent<Image>();
            var button = ButtonFor(graphic);
            var label = GearLabel(name, 0, delta * -18);
            label.fontSize = 20;
            label.text = delta < 0 ? "1" : "2";
            button.onClick.AddListener(() => ShowStationPage(false));
            return button;
        }

        private static Button ButtonFor(Image graphic)
        {
            graphic.raycastTarget = true;
            var button = graphic.GetComponent<Button>();
            if (!button) button = graphic.gameObject.AddComponent<Button>();
            button.targetGraphic = graphic;
            return button;
        }

        private void RefreshGear()
        {
            gearPage.text = "Page 1 / 2";
            gearPrevious.interactable = false;
            gearNext.interactable = true;
            gearRows[0].text = $"Backpack {profile.PackLevel}/{profile.MaximumPackLevel}   " +
                (profile.PackMaxed ? "Max level" : $"[B] Buy ${profile.UpgradePrice}");
            gearRows[1].text = $"Oxygen Tank {profile.TankLevel}/{profile.MaximumTankLevel}   {profile.TankOffer}";
            gearRows[2].text = $"Fish Vacuum {(profile.HasVacuum ? 1 : 0)}/1   {profile.VacuumOffer}";
            gearStatus.text = $"${profile.Balance:N0}   •   Click a row to buy   •   Next page to sell fish   •   Esc to close";
            gearButtons[0].interactable = !profile.PackMaxed;
            gearButtons[1].interactable = profile.GearAvailable && profile.TankLevel < profile.MaximumTankLevel;
            gearButtons[2].interactable = profile.GearAvailable && !profile.HasVacuum;
        }

        private void OnDestroy()
        {
            if (!profile) return;
            profile.Discovered -= Announce;
            profile.Sold -= RefreshBalance;
            profile.Sold -= PlaySale;
        }

        private void Announce(ItemDefinition item)
        {
            discovery.text = "New species   /   " + item.DisplayName;
            discovery.transform.parent.gameObject.SetActive(true);
            hideAt = Time.time + 2.8f;
        }

        private void UpdateBalance() => balance.text = $"${profile.Balance:N0}";

        private void RefreshBalance()
        {
            UpdateBalance();
            if (ShopOpen) RefreshGear();
        }

        internal void ShowPurchaseFeedback(string message)
        {
            if (!Open || !market) return;
            if (ShopOpen) gearStatus.text = message;
            else footer.text = message;
        }

        private void Update()
        {
            var keys = UnityEngine.InputSystem.Keyboard.current;
            if (!Open || !market || keys == null) return;
            if (upgradeMenu && keys.uKey.wasPressedThisFrame) ShowStationPage(!ShopOpen);
            if (keys.bKey.wasPressedThisFrame) Buy(0);
            else if (keys.tKey.wasPressedThisFrame) Buy(1);
            else if (keys.vKey.wasPressedThisFrame) Buy(2);
        }

        private void Buy(int item)
        {
            if (!Open || !market || !CanTrade) return;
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
            inventory.MenuOpen = true;
            motor.SetMenuOpen(true);
            ShowStationPage(sell && upgradeMenu);
        }

        private void ShowStationPage(bool shop)
        {
            page = 0;
            if (upgradeMenu)
            {
                if (shop) upgradeMenu.SetAsLastSibling();
                upgradeMenu.gameObject.SetActive(shop);
            }
            panel.SetActive(!shop);
            SetPanelVisible(panel, !market);
            if (upgradeMenu) SetPanelVisible(upgradeMenu.gameObject, false);
            Refresh();
        }

        private static void SetPanelVisible(GameObject root, bool visible)
        {
            var group = root.GetComponent<CanvasGroup>();
            if (!group) group = root.AddComponent<CanvasGroup>();
            group.alpha = visible ? 1 : 0;
            group.blocksRaycasts = group.interactable = visible;
        }

        private void PlaySale() => BelowTheSurface.Player.DiveAudio.Play("Bell", .24f);

        private void OnGUI()
        {
            if (!market || !Open || !profile) return;
            var old = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 810f, Screen.height / 540f);
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width-760*scale)/2,(Screen.height-480*scale)/2),
                Quaternion.identity, Vector3.one*scale);
            DiveDisplay.Fill(new Rect(0,0,760,480),DiveDisplay.Ink);
            DiveDisplay.Fill(new Rect(0,0,760,4),DiveDisplay.Mint);
            DiveDisplay.Caption(new Rect(28,17,360,24),"B O A T   E X C H A N G E",14,DiveDisplay.Mint,true);
            DiveDisplay.Caption(new Rect(28,45,450,55),ShopOpen?"Diving equipment":"Fish market",38,Color.white,true);
            DiveDisplay.Caption(new Rect(525,44,180,55),"$" + profile.Balance.ToString("N0"),24,DiveDisplay.Mint,true);
            if(DiveDisplay.ActionButton(new Rect(698,14,49,38),"×")) Close();
            if(DiveDisplay.ActionButton(new Rect(28,105,215,40),"Equipment",ShopOpen)) ShowStationPage(true);
            if(DiveDisplay.ActionButton(new Rect(250,105,215,40),"Sell catch",!ShopOpen)) ShowStationPage(false);
            if(ShopOpen)
            {
                for(int i=0;i<3;i++)
                    if(DiveDisplay.ActionButton(new Rect(28,167+i*67,704,57),gearRows[i].text)) Buy(i);
                DiveDisplay.Caption(new Rect(28,406,704,42),gearStatus.text.StartsWith("$") ?
                    "Select equipment to purchase an upgrade." : gearStatus.text,16,DiveDisplay.Mint);
            }
            else
            {
                int visible = Mathf.Min(rows.Length, catches.Count-page*rows.Length);
                int rowHeight = 210 / Mathf.Max(1,rows.Length);
                for(int i=0;i<visible;i++)
                    if(DiveDisplay.ActionButton(new Rect(28,176+i*rowHeight,704,rowHeight-3),
                        rows[i].name.text+"     "+rows[i].info.text+"     Sell "+rows[i].value.text)) Sell(i);
                if(visible==0) DiveDisplay.Caption(new Rect(28,208,685,50),"Your carried catch is empty.",22,Color.white);
                DiveDisplay.Caption(new Rect(28,148,704,28),summary.text,16,DiveDisplay.Mint);
                if(page>0 && DiveDisplay.ActionButton(new Rect(28,411,120,42),"‹ Previous")) {page--;Refresh();}
                if(next.interactable && DiveDisplay.ActionButton(new Rect(155,411,105,42),"Next ›")) {page++;Refresh();}
                if(sellAll.interactable && DiveDisplay.ActionButton(new Rect(510,411,222,42),"Sell all fish",true)) Sell(-1);
            }
            GUI.matrix=old;
        }

        public void Close()
        {
            if (upgradeMenu) upgradeMenu.gameObject.SetActive(false);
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
            if (ShopOpen) { RefreshGear(); return; }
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
            previous.interactable = page > 0 || (market && upgradeMenu);
            next.interactable = page + 1 < pages;
            pageNumber.text = market && upgradeMenu ? $"Shop 2 / 2   •   {page + 1} / {pages}" : $"{page + 1} / {pages}";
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
            if (market && upgradeMenu) footer.text = "[U] Back to upgrades   •   " + footer.text;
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
