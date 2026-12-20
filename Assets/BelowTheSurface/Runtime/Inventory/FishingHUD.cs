using System.Collections.Generic;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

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
<<<<<<< Updated upstream
        private bool market, pump, deposit, deck, food;
        private Button deckTab, foodTab, hullTab, buyHull;
=======
        private bool market, pump, deposit, deck;
        private Button deckTab, hullTab, buyHull;
>>>>>>> Stashed changes
        private GameObject hullCard;
        private Text hullStats;
        private bool hull;
        private FishingProfile.Station station;
        private bool StorageOpen => market && station == FishingProfile.Station.Storage;
        private readonly List<int> cargoRows = new();
        private int shownRevision;
        private int StorageRevision => profile.Cargo.revision + profile.Boat.Storage.revision;
        [SerializeField] private RectTransform upgradeMenu;
        private bool ShopOpen { get; set; }
        private Button equipmentTab, marketTab;
        private Text stock;
        private readonly Image[] levels = new Image[4];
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
            InteractionText.Apply(region, 26, 238, 1.45f);
            InteractionText.Apply(discovery, 28, 640, 1.6f);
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

        private GameObject wallet;
        private Text walletBalance, walletAmount;
        private Button creditButton;
        private int amount;

        private void BuildWallet()
        {
            var card = Block(panel.transform.parent, "Wallet", Ink);
            wallet = card.gameObject;
            card.raycastTarget = true;
            Place(card.transform, 0, 0, 494, 298);
            Place(Label(card.transform, "Title", "Wallet", 28, Color.white).transform, -169, 107, 112, 44);
            walletBalance = Label(card.transform, "Current balance", "", 23, Gold);
            walletBalance.alignment = TextAnchor.MiddleRight;
            walletBalance.resizeTextForBestFit = true;
            walletBalance.resizeTextMaxSize = 23;
            Place(walletBalance.transform, 9, 107, 224, 44);

            Button Action(string caption, float x, float y, float width, UnityEngine.Events.UnityAction click)
            {
                var button = Instantiate(close, card.transform, false);
                button.name = caption;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.onClick = new Button.ButtonClickedEvent();
                button.onClick.AddListener(click);
                Place(button.transform, x, y, width, 44);
                var label = button.GetComponentInChildren<Text>(true);
                label.text = caption;
                label.fontSize = 18;
                Place(label.transform, 0, 0, width - 8, 42);
                return button;
            }

            Action("Close", 183, 107, 84, CloseWallet);
            Action("+$1,000", -152, 36, 146, () => Credit(1000));
            Action("+$12,000", 0, 36, 146, () => Credit(12000));
            Action("+$100,000", 152, 36, 146, () => Credit(100000));
            Place(Block(card.transform, "Amount background", Slate).transform, -76, -29, 298, 44);
            walletAmount = Label(card.transform, "Custom amount", "", 19, Color.white);
            Place(walletAmount.transform, -76, -29, 290, 42);
            creditButton = Action("Add money", 152, -29, 146, () => Credit(amount));
            creditButton.image.color = Mint;
            creditButton.GetComponentInChildren<Text>().color = Ink;
            Place(Label(card.transform, "Keys", "Type an amount and press Enter    /    Esc to close", 16, Mint).transform,
                0, -103, 460, 34);
        }

        private void Credit(int value)
        {
            if (!wallet.activeSelf || !profile.CreditWallet(value)) return;
            SetAmount(0);
        }

        private void SetAmount(int value)
        {
            amount = value;
            walletAmount.text = amount == 0 ? "Type an amount" : "$" + amount.ToString("N0");
            walletBalance.text = "$" + profile.Balance.ToString("N0");
            creditButton.interactable = amount > 0;
        }

        private void CloseWallet()
        {
            wallet.SetActive(false);
            inventory.MenuOpen = false;
            motor.SetMenuOpen(false);
        }

        internal bool HandleWallet(bool allowed)
        {
            var keys = Keyboard.current;
            bool toggle = keys != null && keys.ctrlKey.isPressed && keys.equalsKey.wasPressedThisFrame;
            if (!wallet || !wallet.activeSelf)
            {
                if (!toggle || !allowed || !motor || !motor.enabled || motor.Climbing) return false;
                if (Open) Close();
                if (inventory.IsOpen) inventory.SetOpen(false);
                if (inventory.MenuOpen || motor.MenuOpen) return false;
                if (!wallet) BuildWallet();
                wallet.transform.SetAsLastSibling();
                wallet.SetActive(true);
                SetAmount(0);
                inventory.MenuOpen = true;
                motor.SetMenuOpen(true);
                return true;
            }
            if (!allowed || !motor.enabled || toggle || keys?.escapeKey.wasPressedThisFrame == true)
                CloseWallet();
            else if (keys != null)
            {
                if (keys.backspaceKey.wasPressedThisFrame) SetAmount(amount / 10);
                for (int i = 0; i <= 9 && amount < 100000000; i++)
                {
                    var digit = i == 0 ? Key.Digit0 : (Key)((int)Key.Digit1 + i - 1);
                    if (keys[digit].wasPressedThisFrame || keys[(Key)((int)Key.Numpad0 + i)].wasPressedThisFrame)
                        SetAmount(amount * 10 + i);
                }
                if (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame)
                    Credit(amount);
            }
            return true;
        }

        private Button Tab(string caption, float x, bool gear)
        {
            var tab = Instantiate(close, panel.transform, false);
            tab.name = caption;
            tab.onClick = new Button.ButtonClickedEvent();
            tab.onClick.AddListener(() =>
            {
                if (StorageOpen) deposit = gear;
<<<<<<< Updated upstream
                else { hull = food = deck = false; pump = !gear; }
                page = 0;
                Refresh();
            });
            Place(tab.transform, x, 159, 160, 44);
            var label = tab.GetComponentInChildren<Text>(true);
            label.text = caption;
            label.fontSize = 17;
            Place(label.transform, 0, 0, 158, 42);
=======
                else { hull = deck = false; pump = !gear; }
                page = 0;
                Refresh();
            });
            Place(tab.transform, x, 159, 200, 44);
            var label = tab.GetComponentInChildren<Text>(true);
            label.text = caption;
            label.fontSize = 19;
            Place(label.transform, 0, 0, 196, 42);
>>>>>>> Stashed changes
            return tab;
        }

        private void BuildExchange()
        {
<<<<<<< Updated upstream
            equipmentTab = Tab("Dive gear", -332, true);
            marketTab = Tab("Fish market", -166, false);
            deckTab = Tab("Boat gear", 0, false);
            foodTab = Tab("Fish food", 332, false);
            hullTab = Tab("Boat upgrades", 166, false);
            hullTab.onClick.RemoveAllListeners();
            hullTab.onClick.AddListener(() => { hull = true; food = deck = pump = false; Refresh(); });
            BuildHullCard();
            foodTab.onClick.RemoveAllListeners();
            foodTab.onClick.AddListener(() => { food = true; hull = deck = pump = false; Refresh(); });
            deckTab.onClick.RemoveAllListeners();
            deckTab.onClick.AddListener(() => { deck = true; hull = food = pump = false; Refresh(); });
=======
            equipmentTab = Tab("Diving equipment", -312, true);
            marketTab = Tab("Fish market", -104, false);
            deckTab = Tab("Boat gear", 104, false);
            deckTab.onClick.RemoveAllListeners();
            deckTab.onClick.AddListener(() => { deck = true; hull = pump = false; Refresh(); });
            hullTab = Tab("Boat upgrades", 312, false);
            hullTab.onClick.RemoveAllListeners();
            hullTab.onClick.AddListener(() => { hull = true; deck = pump = false; Refresh(); });
            BuildHullCard();
>>>>>>> Stashed changes
            stock = Label(panel.transform, "Storage summary", "", 18, Mint);
            stock.alignment = TextAnchor.MiddleRight;
            Place(stock.transform, 218, 159, 386, 44);
            for (int i = 0; i < levels.Length; i++)
            {
                Transform card = rows[i].icon.transform.parent;
                var track = Block(card, "Upgrade progress", Ink);
                Place(track.transform, -104, -34, 376, 4);
                levels[i] = Block(track.transform, "Purchased", Mint);
                levels[i].rectTransform.pivot = new Vector2(0, .5f);
            }
        }

        private void BuildHullCard()
        {
            var card = Block(panel.transform, "Crownfin upgrade", Ink);
            hullCard = card.gameObject;
            Place(card.transform, 0, -37, 824, 326);
            var preview = new GameObject("Crownfin portrait", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            preview.transform.SetParent(card.transform, false);
            preview.texture = profile.Boat ? profile.Boat.CrownfinPreview : null;
            preview.raycastTarget = false;
            Place(preview.transform, -158, 0, 478, 292);
            var heading = Label(card.transform, "Vessel", "Crownfin", 30, Gold);
            Place(heading.transform, 246, 106, 300, 46);
            hullStats = Label(card.transform, "Capacities", "", 19, Color.white);
            Place(hullStats.transform, 246, 16, 300, 126);
            buyHull = Instantiate(close, card.transform, false);
            buyHull.name = "Upgrade shared boat";
            buyHull.onClick = new Button.ButtonClickedEvent();
            buyHull.onClick.AddListener(() =>
            {
<<<<<<< Updated upstream
                if (Open && ShopOpen && hull)
                    CargoAction(profile.Boat.HasCrownfin ? "hullStorage" : "hull", 0);
=======
                if (Open && ShopOpen && hull && !profile.Boat.HasCrownfin) CargoAction("hull", 0);
>>>>>>> Stashed changes
            });
            Place(buyHull.transform, 246, -97, 272, 52);
            var caption = buyHull.GetComponentInChildren<Text>(true);
            caption.fontSize = 20;
            Place(caption.transform, 0, 0, 264, 50);
            hullCard.SetActive(false);
        }

        private void RefreshHull()
        {
            var boat = profile.Boat;
            bool owned = boat.HasCrownfin;
<<<<<<< Updated upstream
            int price = owned ? boat.CrownfinStorageCost(profile.Cargo) : boat.CrownfinPrice;
            hullStats.text = owned
                ? $"Your storage\n{profile.CargoCount} / {profile.CargoLimit} items\n" +
                    (price > 0 ? $"Next tier   {boat.CrownfinNextCapacity(profile.Cargo)} items" : "Fully upgraded")
                : $"Upgrade from Tidefin\n{boat.CrownfinStartingCapacity} slots per player\nFish and gear";
            bool affordable = profile.Balance >= price;
            buyHull.interactable = price > 0 && affordable;
            buyHull.image.color = buyHull.interactable ? Mint : Slate;
            var label = buyHull.GetComponentInChildren<Text>(true);
            label.color = buyHull.interactable ? Ink : Mint;
            label.text = price <= 0 ? "Max storage" : owned ? $"Expand   ${price:N0}" : $"Upgrade   ${price:N0}";
            footer.text = owned ? "Your vacuum catches and deposits use this space." :
                "Upgrade the crew’s boat. Everyone keeps their cargo and gear.";
=======
            hullStats.text = owned
                ? $"In service\nCargo   {boat.Capacity} slots\nBarrel   {boat.VacuumCapacity} fish"
                : $"Upgrade from Tidefin\nCargo   {boat.Capacity}  →  {boat.CrownfinCapacity} slots\nBarrel   {boat.VacuumCapacity}  →  {boat.CrownfinBarrelCapacity} fish";
            bool affordable = profile.Balance >= boat.CrownfinPrice;
            buyHull.interactable = !owned && affordable;
            buyHull.image.color = owned ? Slate : Mint;
            var label = buyHull.GetComponentInChildren<Text>(true);
            label.color = owned ? Mint : Ink;
            label.text = owned ? "Owned" : $"Upgrade   ${boat.CrownfinPrice:N0}";
            footer.text = owned ? "Crownfin is the crew’s current boat." :
                affordable ? "Upgrade for the whole crew. All cargo and gear carry over." :
                $"Earn ${boat.CrownfinPrice - profile.Balance:N0} more to upgrade the crew’s boat.";
>>>>>>> Stashed changes
        }

        private static void SelectTab(Button tab, bool selected)
        {
            tab.image.color = selected ? Mint : Slate;
            tab.GetComponentInChildren<Text>(true).color = selected ? Ink : Color.white;
        }

        // Small palette sprites avoid depending on an installed emoji font.
        private readonly Sprite[] gearIcons = new Sprite[10];
        private static readonly string[] glyphs =
        {
            ".++..++../.+x+.+x+./.+++.+++./.oo..oo../.oo..oo../ooo.oooo./ooo.oooo./ooo.oooo./oo..ooo..",
            "...xxx.../..x...x../.ooooooo./oo+++++oo/oo.....oo/ooo@@@ooo/o+ooooo+o/o+ooooo+o/.ooooooo.",
            "...@@@.../....x..../..+++++../.+@@@@@+./.+ooooo+./.+@@@@@+./.+@@@@@+./.+ooooo+./..xxxxx..",
            ".+++++.../+.....+../+..oo.+../+..oo.+../+.ooooo../+.o@@@o../+.ooooo../x.x...x../xx.......",
            "........./+++++++++/+ooooooo+/++ooooo++/+o++o++o+/+ooo+ooo+/+o++o++o+/++ooooo++/+++++++++",
            "..+++++../.+.....+./+..ooo..+/+.o...o.+/+.o.+.o.+/+.o.+.o.+/+..++..o./.+....oo./..++++...",
            "....o..../...oo..../..oo...+./.oooooo../....oo.../...oo..+./..oo...../.o......./.........",
            "..ooooo../.o+++++o./o+ooooo+o/o+o...o+o/o+o.o.o+o/o+o.ooo+o/o++o...+o/.ooo+++o./....ooooo",
            "....+..../...+.+.../....+..../..+++++../....+..o./+...+.ooo/++..+..o./.++++..../....+....",
            "....+..../...+.+.../....+..o./..++++ooo/....+..o./+...+..o./++..+..../.++++..../....+...."
        };

        private Sprite GearIcon(int index)
        {
            if (gearIcons[index]) return gearIcons[index];
            var texture = new Texture2D(9, 9, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var lines = glyphs[index].Split('/');
            for (int y = 0; y < 9; y++)
                for (int x = 0; x < 9; x++)
                    texture.SetPixel(x, 8 - y, lines[y][x] switch {
                        'o' => Gold, '+' => Mint, '@' => Color.white, 'x' => Color.gray, _ => Color.clear });
            texture.Apply(false, true);
            return gearIcons[index] = Sprite.Create(texture, new Rect(0, 0, 9, 9), Vector2.one * .5f, 9, 0, SpriteMeshType.FullRect);
        }

        private void GearRow(int i, string name, string detail, int level, int max, int cost)
        {
            Row row = rows[i];
            bool available = i == 0 || profile.GearAvailable;
            bool complete = level >= max;
            row.icon.sprite = GearIcon(i == 3 ? 0 : (deck ? 7 : pump ? 4 : 1) + i);
            row.icon.color = Color.white;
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
            hullCard.SetActive(hull);
            for (int i = 0; i < levels.Length; i++)
                rows[i].icon.transform.parent.gameObject.SetActive(!hull);
            if (hull) { RefreshHull(); return; }
<<<<<<< Updated upstream
            bool personal = !deck && !pump && !food;
            for (int i = 0; i < levels.Length; i++)
            {
                var card = rows[i].icon.transform.parent;
                levels[i].transform.parent.gameObject.SetActive(!food);
                card.gameObject.SetActive(personal || i < 3);
                if (personal) Place(card, 0, 88 - i * 79, 824, 76);
                else Place(card, 0, 78 - i * 104, 824, 92);
            }
            if (food)
            {
                int count = inventory.FoodCount;
                for (int i = 0; i < 3; i++)
                {
                    var item = ItemDefinition.Food(i);
                    int price = profile.FoodCost(i);
                    Row row = rows[i];
                    row.icon.sprite = item.Icon;
                    row.icon.color = Color.white;
                    row.name.text = item.DisplayName;
                    row.info.text = item.Description;
                    row.value.text = "$" + price.ToString("N0");
                    row.value.color = Gold;
                    row.sell.interactable = count < PlayerInventory.FoodLimit && profile.Balance >= price;
                    row.sell.GetComponentInChildren<Text>(true).text = count >= PlayerInventory.FoodLimit ? "Full" : "Buy";
                }
                footer.text = $"Food: {count} / {PlayerInventory.FoodLimit}    Select food and press {inventory.DropFishKey} underwater.";
                return;
            }
=======
>>>>>>> Stashed changes
            if (deck)
            {
                string[] labels = { "Rescue pull speed", "Anchor drop speed", "Anchor reel speed" };
                for (int i = 0; i < 3; i++)
                {
                    int level = profile.Boat.Level(i + 3);
                    int max = profile.Boat.MaxLevel(i + 3);
                    string info = $"Speed: {Boats.BoatPrefab.Factor(level):0.#}x";
                    if (level < max) info += $"   /   Next: {Boats.BoatPrefab.Factor(level + 1):0.#}x";
                    GearRow(i, labels[i], info, level, max, profile.Boat.Cost(i + 3));
                }
                footer.text = "Shared by everyone aboard";
                return;
            }
            if (pump)
            {
                var boat = profile.Boat;
                stock.text = $"Vacuum    {profile.VacuumCount} / {profile.VacuumLimit}";
                string[] names = { "Vacuum storage", "Extended hose", "Suction speed" };
                string[] details = { $"Current limit: {profile.VacuumLimit} fish", $"Current range: {profile.Range:0} m",
                    $"Current speed: {profile.VacuumSpeed:0.##}x" };
                for (int i = 0; i < 3; i++)
                {
                    GearRow(i, names[i], details[i], boat.Level(i, profile.Cargo), boat.MaxLevel(i), boat.Cost(i, profile.Cargo));
                    if (!profile.HasVacuum) rows[i].sell.interactable = false;
                    if (i == 0 && boat.HasCrownfin)
                    {
                        rows[i].name.text = "Your storage";
                        rows[i].info.text = "Expand under Boat upgrades";
                        rows[i].value.text = "";
                        rows[i].sell.GetComponentInChildren<Text>(true).text = "See Boat";
                        rows[i].sell.interactable = false;
                    }
                }
                footer.text = profile.HasVacuum ? "Your vacuum upgrades" : "Buy a fish vacuum under Dive gear first.";
                return;
            }
            stock.text = $"Backpack    {inventory.FishCount} / {inventory.FishCapacity} fish";
            GearRow(0, "Backpack", profile.PackMaxed ? $"Carries {inventory.FishCapacity} fish" :
                $"Carry {profile.NextPackCapacity} fish per dive", profile.PackLevel, profile.MaximumPackLevel, profile.UpgradePrice);
            GearRow(1, "Oxygen tank", profile.TankLevel == profile.MaximumTankLevel ? "Maximum oxygen capacity" :
                $"Increase capacity to {profile.NextTankCapacity} oxygen", profile.TankLevel, profile.MaximumTankLevel, profile.NextTankPrice);
            GearRow(2, "Fish vacuum", profile.HasVacuum ? "Take it from the pole beside storage" :
                "Send catches directly to the boat", profile.HasVacuum ? 1 : 0, 1, profile.VacuumPrice);
            GearRow(3, "Swim fins", $"Swim speed: +{profile.SwimBonus * 100:0}%",
                profile.FinLevel, profile.FinLimit, profile.FinCost);
            footer.text = "Buy fish food, select it and press Q underwater.";
        }

        private void OnDestroy()
        {
            if (wallet) Destroy(wallet);
            foreach (var icon in gearIcons)
                if (icon) { Destroy(icon.texture); Destroy(icon); }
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



        private void Buy(int item)
        {
            if (!Open || !ShopOpen || !profile.Near(FishingProfile.Station.Gear)) return;
            if (food) { if (item < 3) CargoAction("buyFood", item); return; }
            if (item == 3) { if (!deck && !pump) CargoAction("fins", 0); return; }
            if (deck) { CargoAction("pump", item + 3); return; }
            if (pump)
            {
                if (item != 0 || !profile.Boat.HasCrownfin) CargoAction("pump", item);
                return;
            }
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

        private readonly Text[] signs = new Text[7];
        private int lastRevision = -1, anchorPercent = -1;

        private void BuildSigns()
        {
            string[] names = { "Market", "Upgrades", "Storage", "Storage count", "E  Anchor", "E  Rope", "Vacuum" };
            for (int i = 0; i < signs.Length; i++)
            {
                var canvas = new GameObject(names[i], typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                var rect = (RectTransform)canvas.transform;
                rect.SetParent(profile.Boat.transform, false);
                rect.sizeDelta = new Vector2(240, 54);
                var target = (FishingProfile.Station)(i < 3 ? i : i - 1);
                float height = i == 3 ? .61f : target == FishingProfile.Station.Storage ? .75f : .46f;
                rect.position = profile.StationPoint(target) + profile.Boat.transform.up * (i == 6 ? .08f : height);
                var label = signs[i] = Label(rect, "Label", names[i], 36, Color.white);
                Place(label.transform, 0, 0, 240, 54);
                InteractionText.Apply(label, i == 3 ? 30 : 36, 240, 1.8f, false);
            }
        }

        private void UpdateSigns()
        {
            if (!signs[0]) return;
            bool visible = motor.enabled && !Open && !motor.IsSwimming && !motor.MenuOpen && !inventory.IsOpen;
            var focus = visible ? (int)profile.Focus : -1;
            for (int i = 0; i < signs.Length; i++)
            {
                var sign = signs[i].transform.parent;
                if (sign.gameObject.activeSelf != visible) sign.gameObject.SetActive(visible);
                if (!visible) continue;
                sign.rotation = motor.View.rotation;
                bool focused = (i < 3 ? i : i - 1) == focus;
                sign.localScale = Vector3.one * (focused ? .00178f : .0016f);
            }
            if (visible)
            {
                int percent = Mathf.RoundToInt(profile.Boat.AnchorDown * 100);
                if (anchorPercent != percent)
                {
                    anchorPercent = percent;
                    signs[4].text = percent == 100 ? "E  Raise" : percent == 0 ? "E  Drop" : $"E   {percent}%";
                }
                signs[5].text = motor.Hooked ? "E  Unclip" : "E  Clip";
            }
            var boat = profile.Boat;
            if (lastRevision == StorageRevision) return;
            lastRevision = StorageRevision;
            signs[3].text = $"{profile.VacuumCount} / {profile.VacuumLimit}";
        }

        private void LateUpdate()
        {
            UpdateSigns();
            if (Open && (!motor.enabled || (market && !profile.Near(station)))) Close();
            if (Open && market && shownRevision != StorageRevision)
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
<<<<<<< Updated upstream
            hull = food = deck = deposit = pump = false;
=======
            hull = deck = deposit = pump = false;
>>>>>>> Stashed changes
            ShowStationPage(sell && station == FishingProfile.Station.Gear);
        }

        private void ShowStationPage(bool shop)
        {
            page = 0;
            ShopOpen = shop;
            panel.SetActive(true);
            panel.transform.SetAsLastSibling();
            title.text = !market ? "Dive journal" : shop ? "Upgrade shop" : StorageOpen ? "Boat storage" : "Fish market";
            equipmentTab.GetComponentInChildren<Text>(true).text = shop ? "Dive gear" : "Deposit";
            marketTab.GetComponentInChildren<Text>(true).text = shop ? "Vacuum" : "Withdraw";
            equipmentTab.gameObject.SetActive(shop || StorageOpen);
            marketTab.gameObject.SetActive(shop || StorageOpen);
            stock.gameObject.SetActive(market && !shop);
            deckTab.gameObject.SetActive(shop);
<<<<<<< Updated upstream
            foodTab.gameObject.SetActive(shop);
=======
>>>>>>> Stashed changes
            hullTab.gameObject.SetActive(shop);
            hullCard.SetActive(false);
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
                card.gameObject.SetActive(!shop || i < levels.Length);
                if (shop) Place(card, 0, 78 - i * 104, 824, 92);
                else if (market) Place(card, 0, 88 - i * 79, 824, 73);
                else Place(card, 0, 133 - i * 91, 824, 81);
                row.icon.gameObject.SetActive(true);
                row.sell.gameObject.SetActive(market);
                row.sell.interactable = true;
                row.sell.GetComponentInChildren<Text>(true).text = "Sell";
                row.value.color = Gold;
                if (i >= levels.Length) continue;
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
            if (!profile) return;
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
            if (n < cargoRows.Count && shownRevision == StorageRevision)
                CargoAction(deposit ? "deposit" : "withdraw", cargoRows[n]);
        }

        private void RefreshStorage()
        {
            var boat = profile.Boat;
            var cargo = profile.Cargo.contents;
            cargoRows.Clear();
            for (int i = 0; i < (deposit ? inventory.Slots.Count : cargo.Count); i++)
                if (!deposit || (!inventory.Slots[i].IsEmpty && inventory.Slots[i].Item.ItemId != "fishing_net")) cargoRows.Add(i);
            int pages = Mathf.Max(1, (cargoRows.Count + rows.Length - 1) / rows.Length);
            page = Mathf.Clamp(page, 0, pages - 1);
            previous.interactable = page > 0;
            next.interactable = page + 1 < pages;
            pageNumber.text = $"{page + 1} / {pages}";
            summary.text = $"Storage   {profile.CargoCount} / {profile.CargoLimit}";
            stock.text = boat.HasCrownfin ? "Personal storage" : $"Vacuum   {profile.VacuumCount} / {profile.VacuumLimit}";
            empty.gameObject.SetActive(cargoRows.Count == 0);
            empty.text = deposit ? "Nothing to deposit" : "No items to withdraw";
            footer.text = profile.Cargo.legacyCount > 0 ? "Older catches: sell at market" : "Personal storage";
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
                row.sell.interactable = item && (!deposit || profile.CargoCount < profile.CargoLimit);
                row.sell.GetComponentInChildren<Text>(true).text = deposit ? "Store" : "Take";
            }
        }

        private void Refresh()
        {
            if (market)
            {
                shownRevision = StorageRevision;
                bool left = StorageOpen ? deposit : !pump;
<<<<<<< Updated upstream
                SelectTab(equipmentTab, !hull && !food && !deck && left);
                SelectTab(marketTab, !hull && !food && !deck && !left);
                SelectTab(foodTab, food);
                SelectTab(hullTab, hull);
=======
                SelectTab(equipmentTab, !deck && !hull && left);
                SelectTab(marketTab, !deck && !hull && !left);
>>>>>>> Stashed changes
                SelectTab(deckTab, deck);
                SelectTab(hullTab, hull);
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
            shownHoldCount = profile.Boat ? profile.CargoCount : 0;
            shownHoldValue = profile.Boat ? profile.CargoValue : 0;
            summary.text = market ? balance.text : $"{known} / {species.Count} discovered";
            stock.text = $"Fish  {count}     /     Storage  {shownHoldCount} items";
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
                    row.info.text = $"{fish.Grade(item)}   /   {fish.length * 100:F0} cm   /   {fish.depth:F1} m deep";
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
