using System.Collections.Generic;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.UI;
using UI = UnityEngine.UIElements;

namespace BelowTheSurface.Inventory
{
    /// <summary>The field journal and boat stations share inventory and trade actions.</summary>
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
        private enum Section { DiveGear, Suits, Vacuum, BoatGear, Hull, Food, Deposit, Withdraw }
        private Section section;
        private FishingProfile.Station station;
        private bool market;
        private bool StorageOpen => market && station == FishingProfile.Station.Storage;
        private bool ShopOpen => market && station == FishingProfile.Station.Gear;
        private bool deposit => section == Section.Deposit;
        private bool pump => section == Section.Vacuum;
        private bool food => section == Section.Food;
        private bool deck => section == Section.BoatGear;
        private readonly List<int> cargoRows = new();
        private int shownRevision;
        private int StorageRevision => profile.Cargo.revision + profile.Boat.Storage.revision;
        [SerializeField] private RectTransform upgradeMenu;
        private int page;
        private float hideAt;
        private readonly (Text label, float start, Vector3 origin)[] xpLabels = new (Text, float, Vector3)[8];
        private int nextXp;
        public bool Open => market || panel.activeSelf;
        public bool CanTrade => profile.AtStation;
        private bool showingSites;
        private Vector2 journalValuePosition;

        private void Start()
        {
            inventory = GetComponent<PlayerInventory>();
            motor = GetComponent<BoatTestPlayer>();
            vitals = GetComponent<PlayerVitals>();
            profile = GetComponent<FishingProfile>();
            foreach (var zone in school.Zones)
                foreach (var group in zone.populations)
                    if (group.species && !species.Contains(group.species)) species.Add(group.species);
            species.AddRange(PelagicCatalog.All);
            profile.Discovered += Announce;
            profile.XpEarned += ShowXp;
            profile.Sold += RefreshBalance;
            profile.Sold += PlaySale;
            close.onClick.AddListener(Close);
            previous.onClick.AddListener(() => { page -= JournalStep(); Refresh(); });
            next.onClick.AddListener(() => { page += JournalStep(); Refresh(); });
            journalValuePosition = rows[0].value.rectTransform.anchoredPosition;
            sellAll.gameObject.SetActive(true);
            sellAll.onClick.AddListener(() => { showingSites = !showingSites; page = 0; Refresh(); });
            foreach (var row in rows) row.sell.gameObject.SetActive(false);
            if (upgradeMenu) upgradeMenu.gameObject.SetActive(false);
            InteractionText.Apply(region, 26, 365, 1.45f);
            InteractionText.Apply(discovery, 28, 640, 1.6f);
            if (profile.Boat && profile.HoseAnchor) BuildSigns();
            UpdateBalance();
        }

        private static readonly Color Gold = new Color32(255, 209, 132, 255);
        private static readonly Color Mint = new Color32(115, 240, 216, 255);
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

        // Build the station overlay once, only for the player who opens it.
        private LanternWatchMenu stationMenu;
        private Canvas hiddenHud;
        private UI.VisualElement view;
        private readonly List<UI.Button> tabs = new();
        private StationRow[] listings;
        private UI.Label note;

        private sealed class StationRow
        {
            internal readonly UI.VisualElement root = new();
            internal readonly UI.Image icon = new() { scaleMode = ScaleMode.ScaleToFit };
            internal readonly UI.Label name = new(), detail = new(), price = new();
            internal readonly UI.Button action = new();
            internal readonly UI.VisualElement track = new(), fill = new();

            internal StationRow(UI.VisualElement parent, System.Action clicked)
            {
                root.AddToClassList("line");
                parent.Add(root);
                icon.AddToClassList("icon");
                root.Add(icon);
                var copy = new UI.VisualElement();
                copy.AddToClassList("item-copy");
                root.Add(copy);
                name.AddToClassList("item-name");
                detail.AddToClassList("detail");
                copy.Add(name);
                copy.Add(detail);
                track.AddToClassList("track");
                fill.AddToClassList("track-fill");
                track.Add(fill);
                copy.Add(track);
                price.AddToClassList("price");
                root.Add(price);
                action.AddToClassList("action");
                action.clicked += clicked;
                root.Add(action);
            }

            internal void Set(Sprite sprite, string title, string info, string value, string button, bool enabled,
                int level = 0, int max = 0)
            {
                icon.sprite = sprite;
                name.text = title;
                detail.text = info;
                price.text = value;
                action.text = button;
                action.SetEnabled(enabled);
                Visible(track, max > 0);
                if (max > 0) fill.style.width = UI.Length.Percent(100f * level / max);
            }
        }

        private static void Visible(UI.VisualElement element, bool show) =>
            element.style.display = show ? UI.DisplayStyle.Flex : UI.DisplayStyle.None;

        private T Find<T>(string id) where T : UI.VisualElement => UI.UQueryExtensions.Q<T>(view, id);
        private UI.Label Caption(string id) => Find<UI.Label>(id);

        private bool CreateStationMenu()
        {
            stationMenu = LanternWatchMenu.Create(gameObject.scene, "BoatStations", 80, true, out view);
            if (!stationMenu) return false;
            note = Caption("note");
            Find<UI.Button>("close").clicked += Close;
            Find<UI.Button>("prev").clicked += () => { page--; Refresh(); };
            Find<UI.Button>("next").clicked += () => { page++; Refresh(); };
            Find<UI.Button>("sell-all").clicked += () => Sell(-1);
            Find<UI.Button>("purchase").clicked += () =>
            {
                if (!ShopOpen) return;
                if (section == Section.Suits && profile.NextSuit != null) CargoAction("suit", profile.NextSuit.tier);
                if (section == Section.Hull) CargoAction(profile.Boat.HasCrownfin ? "hullStorage" : "hull", 0);
            };
            var strip = Find<UI.VisualElement>("sections");
            string[] labels = { "Dive gear", "Suits", "Vacuum", "Boat gear", "Boat upgrades", "Food & lures", "Deposit", "Withdraw" };
            for (int i = 0; i < labels.Length; i++)
            {
                var target = (Section)i;
                var tab = new UI.Button(() => { section = target; page = 0; Refresh(); }) { text = labels[i] };
                tab.AddToClassList("action");
                strip.Add(tab);
                tabs.Add(tab);
            }
            var items = Find<UI.VisualElement>("items");
            listings = new StationRow[rows.Length];
            for (int i = 0; i < listings.Length; i++)
            {
                int row = i;
                listings[i] = new StationRow(items, () =>
                {
                    if (StorageOpen) Transfer(row);
                    else if (ShopOpen) Buy(row);
                    else Sell(row);
                });
            }
            return true;
        }

        private void Preview(Texture2D image, string equipped, string product, string description, string action, bool enabled)
        {
            var portrait = Find<UI.Image>("portrait");
            portrait.image = image;
            portrait.scaleMode = ScaleMode.ScaleToFit;
            Caption("equipped").text = equipped;
            Caption("product").text = product;
            Caption("description").text = description;
            var button = Find<UI.Button>("purchase");
            button.text = action;
            button.SetEnabled(enabled);
        }

        private void RefreshSuit()
        {
            var active = profile.Suit;
            var nextSuit = profile.NextSuit;
            var preview = nextSuit ?? active;
            var catalog = BiomeCatalog.Current;
            float limit = profile.DepthLimit;
            float nextLimit = FishingProfile.LimitFor(preview);
            string zone = catalog.At(limit - .01f).title;
            string access = nextSuit == null ? "Fully equipped" : "";
            if (nextSuit != null)
            {
                if (active.pressureBalanced && preview.pressureBalanced)
                    access = $"Oxygen efficiency   {active.oxygenEfficiency:0.##}× → {preview.oxygenEfficiency:0.##}×";
                foreach (var area in catalog.levels)
                {
                    if (area.minDepth >= limit && area.minDepth < nextLimit)
                        access += (access.Length == 0 ? "Unlocks " : " + ") + area.title;
                }
            }
            bool boatReady = profile.Boat && profile.Boat.HullTier >= preview.requiredBoatTier;
            string rating = float.IsPositiveInfinity(limit) ? "Unlimited depth" : $"{limit:0.#} m  ·  {active.resistance:0.#} bar";
            string nextRating = float.IsPositiveInfinity(nextLimit) ? $"Unlimited depth   ·   Closed circuit from {preview.safeDepth:0} m" :
                $"{preview.resistance:0.#} bar   ·   Safe to {preview.safeDepth:0.#} m   ·   Limit {nextLimit:0.#} m";
            Preview(preview.icon, $"{active.displayName}  ·  {zone}  ·  {rating}",
                $"Tier {preview.tier}   {preview.displayName}",
                $"{preview.description}\n{nextRating}\n{access}",
                nextSuit == null ? "Equipped" : $"Buy and equip   ${preview.price:N0}",
                nextSuit != null && boatReady && profile.Level >= preview.requiredLevel && profile.Balance >= preview.price);
            note.text = !boatReady && nextSuit != null ? $"Requires {Boats.BoatPrefab.HullName(preview.requiredBoatTier)}   ·   Level {preview.requiredLevel}" :
                nextSuit == null ? $"Oxygen efficiency   {active.oxygenEfficiency:0.##}×" :
                $"Requires level {preview.requiredLevel}   ·   Oxygen efficiency {preview.oxygenEfficiency:0.##}×";
        }

        private void RefreshHull()
        {
            var boat = profile.Boat;
            bool owned = boat.HasCrownfin;
            int price = owned ? boat.CrownfinStorageCost(profile.Cargo) : boat.CrownfinPrice;
            string details = owned
                ? $"Your storage   {profile.CargoCount} / {profile.CargoLimit} items\n" +
                    (price > 0 ? $"Next tier   {boat.CrownfinNextCapacity(profile.Cargo)} items" : "Fully upgraded")
                : $"{boat.CrownfinStartingCapacity} slots per player\nFish and gear";
            Preview(boat.CrownfinPreview, owned ? "Current vessel" : "Upgrade from Tidefin", "Crownfin", details,
                price <= 0 ? "Max storage" : owned ? $"Expand   ${price:N0}" : $"Upgrade   ${price:N0}",
                price > 0 && profile.Balance >= price);
            note.text = owned ? "Your vacuum catches and deposits use this space." :
                "Upgrade the crew’s boat. Everyone keeps their cargo and gear.";
        }

        // Small palette sprites avoid depending on an installed emoji font.
        private readonly Sprite[] gearIcons = new Sprite[15];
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
            "....+..../...+.+.../....+..o./..++++ooo/....+..o./+...+..o./++..+..../.++++..../....+....",
            "....++++./...+x.x.+/...+.x.x+/...+x.x.+/...+.x.x+/...o++++./..o....../.o......./o........",
            "...ooo.../..o...o../..o...o../.ooooooo./.oxxxxxo./oxxx@xxxo/oxx@@@xxo/oxxxxxxxo/ooooooooo",
            "........./..ooooo../.oxxxxxo./ox.@@@.xo/ox.@@@.xo/ox.@@@.xo/.oxxxxxo./..ooooo../.........",
            "........./..ooooo../.o.....o./ooooooooo/o++oxo++o/o++oxo++o/oooo.oooo/........./.........",
            "....+..../.+..+..+./..+.+.+../...+++.../+++++++++/...+++.../..+.+.+../.+..+..+./....+...."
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
            bool available = (i == 0 || profile.GearAvailable) && (!pump || profile.HasVacuum);
            bool complete = level >= max;
            string requirement = section == Section.DiveGear && page == 1 && (i == 1 || i == 2)
                ? profile.DiveTierRequirement(level) : null;
            if (requirement != null)
            {
                available = false;
                detail = requirement + $"   ·   Active tier {Mathf.Min(level, profile.DiveTierLimit)}";
            }
            if (food && i == 3 && !complete && !profile.CanUpgradeAttractor)
            {
                detail = $"Requires {Boats.BoatPrefab.HullName(profile.AttractorHull)}   ·   {profile.NextRange:0} m range";
                available = false;
            }
            listings[i].Set(GearIcon(i == 3 ? 0 : (deck ? 7 : pump ? 4 : 1) + i),
                $"{name}    <color=#FFC375>{level} / {max}</color>", detail,
                complete ? "Owned" : $"${cost:N0}", requirement != null ? "Locked" : complete ? "Max" : "Buy",
                available && !complete && profile.Balance >= cost, level, max);
        }

        private void RefreshGear()
        {
            if (section == Section.Suits) { RefreshSuit(); return; }
            if (section == Section.Hull) { RefreshHull(); return; }
            for (int i = 0; i < listings.Length; i++)
                Visible(listings[i].root, section == Section.DiveGear || food || i < 3);
            if (food)
            {
                int count = inventory.FoodCount;
                for (int i = 0; i < 3; i++)
                {
                    var item = ItemDefinition.Food(i);
                    int price = profile.FoodCost(i);
                    bool full = count >= PlayerInventory.FoodLimit;
                    listings[i].Set(item.Icon, item.DisplayName, item.Description, $"${price:N0}",
                        full ? "Full" : "Buy", !full && profile.Balance >= price);
                }
                string range = profile.AttractorLevel == profile.AttractorLimit ? $"{profile.AttractorRange:0} m range" :
                    $"Next range   {profile.NextRange:0} m";
                GearRow(3, "Fish attractor", $"Automatic underwater   ·   {range}",
                    profile.AttractorLevel, profile.AttractorLimit, profile.AttractorCost);
                listings[3].icon.sprite = GearIcon(6);
                note.text = $"Food   {count} / {PlayerInventory.FoodLimit}    ·    Select food and press {inventory.DropFishKey} underwater.";
                return;
            }
            if (deck)
            {
                ShowPage(5, "");
                if (page == 1)
                {
                    var hull = profile.Boat;
                    int chill = hull.ChillLevel, price = hull.ChillPrice;
                    listings[0].Set(GearIcon(14), $"Refrigeration    {chill} / 3",
                        hull.HasCrownfin ? $"Stored fish +{chill * 5}% at sale" + (chill < 3 ? $"   /   Next +{(chill + 1) * 5}%" : "") : "Requires Crownfin",
                        chill == 3 ? "Owned" : $"${price:N0}", !hull.HasCrownfin ? "Locked" : chill == 3 ? "Max Level" : chill == 0 ? "Buy" : "Upgrade",
                        hull.HasCrownfin && price > 0 && profile.Balance >= price, chill, 3);
                    note.text = "Shared cooling for each diver's personal boat storage. Backpack sales are unchanged.";
                    return;
                }
                string[] labels = { "Rescue pull speed", "Anchor drop speed", "Anchor reel speed" };
                for (int i = 0; i < 3; i++)
                {
                    int level = profile.Boat.Level(i + 3);
                    int max = profile.Boat.MaxLevel(i + 3);
                    string info = $"Speed: {Boats.BoatPrefab.Factor(level):0.#}x";
                    if (level < max) info += $"   /   Next: {Boats.BoatPrefab.Factor(level + 1):0.#}x";
                    GearRow(i, labels[i], info, level, max, profile.Boat.Cost(i + 3));
                }
                bool upgraded = profile.Boat.HasCrownfin;
                bool active = upgraded && profile.AutoRescue;
                Visible(listings[3].root, true);
                listings[3].Set(GearIcon(7), "Emergency rescue", upgraded ? "Clip on before diving. Pulls you up on low oxygen." :
                    "Requires Crownfin", active ? "On" : "Off", upgraded ? active ? "Disable" : "Enable" : "Locked", upgraded);
                note.text = "Crew speed upgrades are shared. Emergency rescue is personal.";
                return;
            }
            if (pump)
            {
                var boat = profile.Boat;
                string[] names = { "Vacuum storage", "Extended hose", "Suction speed" };
                string[] details = { $"Current limit: {profile.VacuumLimit} fish", $"Current range: {profile.Range:0} m",
                    $"Current speed: {profile.VacuumSpeed:0.##}x" };
                for (int i = 0; i < 3; i++)
                {
                    if (i == 0 && boat.HasCrownfin)
                        listings[i].Set(GearIcon(4), "Your storage", "Expand under Boat upgrades", "", "See boat", false);
                    else GearRow(i, names[i], details[i], boat.Level(i, profile.Cargo), boat.MaxLevel(i), boat.Cost(i, profile.Cargo));
                }
                note.text = profile.HasVacuum ? $"Vacuum storage   {profile.VacuumCount} / {profile.VacuumLimit}" :
                    "Buy a fish vacuum under Dive gear first.";
                return;
            }
            ShowPage(14, "");
            if (page >= 2)
            {
                bool lamps = page == 2;
                int max = lamps ? 3 : 2, level = lamps ? profile.LampLevel : profile.VisionLevel;
                for (int i = 0; i < max; i++)
                {
                    int slot = lamps ? i + 1 : -i - 1;
                    int price = FishingProfile.OpticPrice(slot);
                    bool owned = profile.OwnsOptic(slot), equipped = profile.Optic == slot, locked = i > level;
                    var (name, detail) = slot switch
                    {
                        1 => ("Basic Headlamp", "12 m narrow beam   /   +20% detection"),
                        2 => ("High-Powered Headlamp", "25 m wide beam   /   +35% detection"),
                        3 => ("Full Diving Suit Lights", "40 m and side lights   /   +50% detection"),
                        -1 => ("Green Night Vision", "Green low-light view   /   silent"),
                        _ => ("Natural Color Night Vision", "Clear underwater colors   /   silent")
                    };
                    listings[i].Set(GearIcon(lamps ? 12 : 13), name,
                        locked ? $"Requires {(lamps ? "lamp" : "goggles")} level {i}" : detail,
                        equipped ? "Equipped" : owned ? "Owned" : $"${price:N0}",
                        equipped ? "Unequip" : owned ? "Equip" : locked ? "Locked" : i == 0 ? "Buy" : "Upgrade",
                        owned || !locked && profile.Balance >= price, level, max);
                }
                note.text = (lamps ? "F   Suit lights" : "N   Night vision") + $"    {level} / {max}" +
                    (level == max ? "   Max Level" : "") +
                    (lamps ? "    |    Auto-on at 65 m. Press F to toggle." : "    |    One mount. Purchases equip powered off.");
                return;
            }
            if (page == 1)
            {
                int total = 1 + Mathf.Min(profile.NetLevel + 1, profile.NetLimit);
                int weights = Mathf.Min(profile.WeightLevel + 1, profile.WeightLimit);
                GearRow(0, "Fishing net", $"Up to {total} fish per scoop   ·   {school.NetRadius:0.#} m radius",
                    profile.NetLevel, profile.NetLimit, profile.NetCost);
                GearRow(1, "Diving weights", $"Hold Shift to descend {profile.DescentBonus(weights):0%} faster",
                    profile.WeightLevel, profile.WeightLimit, profile.WeightCost);
                listings[0].icon.sprite = GearIcon(10);
                listings[1].icon.sprite = GearIcon(11);
                int quiet = Mathf.Min(profile.SilentLevel + 1, profile.SilentLimit);
                GearRow(2, "Silent fins", $"Predator detection range −{profile.DetectionReduction(quiet):0%}",
                    profile.SilentLevel, profile.SilentLimit, profile.SilentCost);
                listings[2].icon.sprite = GearIcon(0);
                note.text = "Equip your net and press E to scoop. Hold Shift while swimming down to use weights.";
                return;
            }
            GearRow(0, "Backpack", profile.PackMaxed ? $"Carries {inventory.FishCapacity} fish" :
                $"Carry {profile.NextPackCapacity} fish per dive", profile.PackLevel, profile.MaximumPackLevel, profile.UpgradePrice);
            GearRow(1, "Oxygen tank", profile.TankLevel == profile.MaximumTankLevel ? "Maximum oxygen capacity" :
                $"Increase capacity to {profile.NextTankCapacity} oxygen", profile.TankLevel, profile.MaximumTankLevel, profile.NextTankPrice);
            GearRow(2, "Fish vacuum", profile.HasVacuum ? "Take it from the pole beside storage" :
                "Send catches directly to the boat", profile.HasVacuum ? 1 : 0, 1, profile.VacuumPrice);
            GearRow(3, "Swim fins", $"Swim speed: +{profile.SwimBonus * 100:0}%",
                profile.FinLevel, profile.FinLimit, profile.FinCost);
            note.text = $"Backpack   {inventory.FishCount} / {inventory.FishCapacity} fish";
        }

        private void OnDestroy()
        {
            if (stationMenu) Destroy(stationMenu.gameObject);
            foreach (var icon in gearIcons)
                if (icon) { Destroy(icon.texture); Destroy(icon); }
            foreach (var sign in signs) if (sign) Destroy(sign.transform.parent.gameObject);
            if (!profile) return;
            profile.Discovered -= Announce;
            profile.XpEarned -= ShowXp;
            foreach (var popup in xpLabels)
                if (popup.label) Destroy(popup.label.transform.parent.gameObject);
            profile.Sold -= RefreshBalance;
            profile.Sold -= PlaySale;
        }

        private void HideStation()
        {
            market = false;
            if (stationMenu) Visible(view, false);
            if (hiddenHud) hiddenHud.enabled = true;
            hiddenHud = null;
        }

        private void OnDisable()
        {
            if (!market) return;
            if (inventory && motor && panel) Close();
            else HideStation();
        }

        private void ShowXp(int gained)
        {
            int index = nextXp;
            nextXp = (nextXp + 1) % xpLabels.Length;
            Text xp = xpLabels[index].label;
            if (!xp)
            {
                var canvas = new GameObject("Catch XP", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.transform.localScale = Vector3.one * .002f;
                xp = Label(canvas.transform, "XP", "", 38, Gold);
                xp.fontStyle = FontStyle.Bold;
                if (!xp.GetComponent<Shadow>()) xp.gameObject.AddComponent<Shadow>();
                Place(xp.transform, 0, 0, 460, 64);
            }
            xpLabels[index] = (xp, Time.unscaledTime, profile.CatchPoint);
            xp.transform.parent.SetPositionAndRotation(profile.CatchPoint, motor.View.rotation);
            xp.color = Gold;
            xp.gameObject.SetActive(true);
            xp.text = $"+{gained} XP";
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
            if (market && !StorageOpen) Caption("right-value").text = balance.text;
        }

        private void RefreshBalance()
        {
            UpdateBalance();
            if (ShopOpen) RefreshGear();
        }

        internal void ShowPurchaseFeedback(string message)
        {
            if (!market) return;
            note.text = message;
            note.AddToClassList("feedback");
        }

        private void Buy(int item)
        {
            if (!Open || !ShopOpen || !profile.Near(FishingProfile.Station.Gear)) return;
            if (deck && page == 1) { CargoAction("refrigerate", profile.Boat.ChillLevel); return; }
            if (section == Section.DiveGear && page >= 2)
            {
                int slot = page == 2 ? item + 1 : -item - 1;
                CargoAction(profile.OwnsOptic(slot) ? "equipOptic" : "buyOptic", profile.Optic == slot ? 0 : slot);
                return;
            }
            if (section == Section.DiveGear && page == 1)
            {
                if (item == 0) CargoAction("net", profile.NetLevel);
                if (item == 1) CargoAction("weights", profile.WeightLevel);
                if (item == 2) CargoAction("silentFins", profile.SilentLevel);
                return;
            }
            if (food)
            {
                if (item == 3) CargoAction("attractor", profile.AttractorLevel);
                else CargoAction("buyFood", item);
                return;
            }
            if (item == 3)
            {
                if (deck) CargoAction("autoRescue", profile.AutoRescue ? 0 : 1);
                else if (!pump) CargoAction("fins", 0);
                return;
            }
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
                signs[5].text = motor.Hooked ? "T  Unclip" : "T  Clip";
            }
            var boat = profile.Boat;
            if (lastRevision == StorageRevision) return;
            lastRevision = StorageRevision;
            signs[3].text = StorageCount;
        }

        private string StorageCount => $"{profile.CargoCount} / {profile.CargoLimit}";

        private void LateUpdate()
        {
            foreach (var popup in xpLabels)
            {
                var xp = popup.label;
                if (!xp || !xp.gameObject.activeSelf) continue;
                float t = Mathf.Clamp01((Time.unscaledTime - popup.start) / 1.65f);
                xp.transform.parent.SetPositionAndRotation(popup.origin + Vector3.up * (.48f * t), motor.View.rotation);
                xp.color = Color.Lerp(Gold, Color.clear, Mathf.InverseLerp(.65f, 1, t));
                if (t >= 1) xp.gameObject.SetActive(false);
            }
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
            if (submerged)
            {
                float stress = profile.Stress;
                region.color = Color.Lerp(Color.white, new Color(1,.39f,.18f), stress);
                region.text = profile.OverLimit ? "VISOR CRACKING!  ASCEND" : stress > .04f
                    ? (stress > .98f ? "Pressure limit" : "High pressure") + $"  {profile.DepthLimit:0.#} m"
                    : DiveRegion();
            }
        }

        private string DiveRegion()
        {
            if (profile.NearbySite != null) return profile.NearbySite + "   ·   Find the glowing chest";
            string title = BiomeCatalog.Current.At(profile.PressureDepth).title;
            if ((!profile.GodMode && profile.Suit.tier < 3) || profile.PressureDepth < 6) return title;
            Vector3 here = profile.transform.position;
            Vector2 shaft = Seafloor.NearestShaft(here);
            var course = new Vector3(shaft.x - here.x, 0, shaft.y - here.z);
            if (course.sqrMagnitude < 64) return title;
            float turn = Vector3.SignedAngle(profile.transform.forward, course, Vector3.up);
            string heading = Mathf.Abs(turn) < 15 ? "ahead" : Mathf.Abs(turn) > 157 ? "behind" : turn < 0 ? "left" : "right";
            return $"{title}   ·   Rift {course.magnitude:0}m {heading}";
        }

        public void Show(bool sell)
        {
            if (sell && (!CanTrade || (!stationMenu && !CreateStationMenu()))) return;
            if (inventory.IsOpen) inventory.SetOpen(false);
            if (!sell) HideStation();
            market = sell;
            inventory.MenuOpen = true;
            motor.SetMenuOpen(true);
            page = 0;
            panel.SetActive(!sell);
            if (sell)
            {
                // Hide the duplicate balance and quick slots while the station owns the screen.
                var hud = panel.GetComponentInParent<Canvas>(true);
                if (hud && hud.enabled)
                {
                    hiddenHud = hud;
                    hud.enabled = false;
                }
                Visible(view, true);
                station = profile.Focus;
                section = StorageOpen ? Section.Withdraw : Section.DiveGear;
                Caption("heading").text = ShopOpen ? "UPGRADE <color=#FFC375>SHOP</color>" :
                    StorageOpen ? "BOAT <color=#FFC375>STORAGE</color>" : "FISH <color=#FFC375>MARKET</color>";
                Caption("left-key").text = ShopOpen ? "DIVER LEVEL" : StorageOpen ? "VACUUM" : "FISH IN PACK";
                Caption("right-key").text = StorageOpen ? "STORAGE" : "BALANCE";
                Visible(Find<UI.VisualElement>("sections"), ShopOpen || StorageOpen);
                Visible(Find<UI.VisualElement>("totals"), !ShopOpen && !StorageOpen);
                Visible(Find<UI.Button>("sell-all"), !ShopOpen && !StorageOpen);
                for (int i = 0; i < tabs.Count; i++)
                    Visible(tabs[i], StorageOpen ? i >= (int)Section.Deposit : i < (int)Section.Deposit);
            }
            else
            {
                panel.transform.SetAsLastSibling();
                title.text = "Dive journal";
                empty.gameObject.SetActive(false);
                summary.color = Mint;
                footer.resizeTextForBestFit = true;
                footer.resizeTextMinSize = 13;
                footer.resizeTextMaxSize = 22;
                Place(footer.transform, 25, -244, 350, 50);
            }
            Refresh();
        }

        private void PlaySale() => DiveAudio.Play("Bell", .24f);

        public void Close()
        {
            HideStation();
            panel.SetActive(false);
            inventory.MenuOpen = false;
            motor.SetMenuOpen(false);
        }

        private void Sell(int row)
        {
            if (!market || ShopOpen || StorageOpen) return;
            int index = page * rows.Length + row;
            if (row >= 0 && index >= catches.Count) return;
            if (profile.OnlineSell != null)
            {
                if (row < 0) profile.OnlineSell(-1, -1);
                else
                {
                    var entry = catches[index];
                    for (int slot = 0; slot < inventory.Slots.Count; slot++)
                        if (inventory.Slots[slot] == entry.slot) profile.OnlineSell(slot, entry.index);
                }
                return;
            }
            if (row < 0) profile.Sell();
            else
            {
                var entry = catches[index];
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

        private void Refresh()
        {
            if (!market) { RefreshJournal(); return; }
            shownRevision = StorageRevision;
            note.RemoveFromClassList("feedback");
            for (int i = 0; i < tabs.Count; i++)
                tabs[i].EnableInClassList("active", i == (int)section);
            bool preview = ShopOpen && (section == Section.Suits || section == Section.Hull);
            Visible(Find<UI.VisualElement>("preview"), preview);
            Visible(Find<UI.VisualElement>("items"), !preview);
            Visible(Caption("nothing"), false);
            Visible(Find<UI.VisualElement>("pages"), false);
            Caption("right-value").text = StorageOpen ? StorageCount : balance.text;
            if (StorageOpen) RefreshStorage();
            else if (ShopOpen)
            {
                Caption("left-value").text = profile.Level.ToString();
                RefreshGear();
            }
            else RefreshMarket();
        }

        private void ShowPage(int count, string whenEmpty)
        {
            int pages = Mathf.Max(1, (count + listings.Length - 1) / listings.Length);
            page = Mathf.Clamp(page, 0, pages - 1);
            Visible(Find<UI.VisualElement>("pages"), pages > 1);
            Find<UI.Button>("prev").SetEnabled(page > 0);
            Find<UI.Button>("next").SetEnabled(page + 1 < pages);
            Caption("page").text = $"{page + 1} / {pages}";
            Visible(Find<UI.VisualElement>("items"), count > 0);
            Caption("nothing").text = whenEmpty;
            Visible(Caption("nothing"), count == 0);
            for (int i = 0; i < listings.Length; i++)
                Visible(listings[i].root, page * listings.Length + i < count);
        }

        private void RefreshStorage()
        {
            var cargo = profile.Cargo.contents;
            cargoRows.Clear();
            for (int i = 0; i < (deposit ? inventory.Slots.Count : cargo.Count); i++)
                if (!deposit || (!inventory.Slots[i].IsEmpty && inventory.Slots[i].Item.ItemId != "fishing_net")) cargoRows.Add(i);
            Caption("left-value").text = $"{profile.VacuumCount} / {profile.VacuumLimit}";
            ShowPage(cargoRows.Count, deposit ? "No items to store. Your net stays with you." :
                "Your storage is empty. Choose Deposit to store an item.");
            bool full = deposit && profile.CargoCount >= profile.CargoLimit;
            note.text = full ? "Storage full. Withdraw an item to make space." :
                profile.Cargo.legacyCount > 0 ? "Sell older catches at the fish market." :
                deposit ? "Move one item from your backpack into personal storage." : "Take one item back to your backpack.";
            for (int i = 0; i < listings.Length; i++)
            {
                int n = page * listings.Length + i;
                if (n >= cargoRows.Count) break;
                int index = cargoRows[n];
                var slot = deposit ? inventory.Slots[index] : null;
                var item = deposit ? slot.Item : profile.Boat.Resolve(cargo[index].item);
                string info = deposit ? $"Backpack   ×{slot.Quantity}" : cargo[index].vacuum ? "Vacuum catch" : "Personal storage";
                string value = "";
                if (item && item.IsFish)
                {
                    var fish = deposit ? slot.Catches[slot.Catches.Count - 1] : cargo[index].fish;
                    value = $"${fish.price:N0}";
                    info += $"   ·   {fish.Grade(item)}   ·   {fish.length * 100:F0} cm";
                }
                listings[i].Set(item ? item.Icon : null, item ? item.DisplayName : "Unavailable", info, value,
                    deposit ? "Store" : "Take", item && !full);
            }
        }

        private void RefreshMarket()
        {
            catches.Clear();
            int total = 0;
            foreach (var slot in inventory.Slots)
                for (int i = 0; i < slot.Catches.Count; i++)
                {
                    catches.Add((slot, i));
                    total += slot.Catches[i].price;
                }

            int stored = profile.Boat.ChilledValue(profile.CargoValue);
            Caption("left-value").text = $"{catches.Count} / {inventory.FishCapacity}";
            Caption("pack-value").text = $"Backpack   <b>${total:N0}</b>";
            Caption("hold-value").text = $"Boat storage   <b>${stored:N0}</b>";
            var all = Find<UI.Button>("sell-all");
            all.SetEnabled(catches.Count > 0 || stored > 0);
            all.text = $"Sell All    ${total + stored:N0}";
            ShowPage(catches.Count, stored > 0 ? "Your backpack is empty. Sell All includes your stored fish." :
                "No fish to sell yet. Bring your next catch here.");
            note.text = profile.Boat.ChillLevel > 0
                ? $"Storage includes +{profile.Boat.ChillLevel * 5}% refrigeration (${stored - profile.CargoValue:N0}). Backpack fish sell at base value."
                : "Sell All includes fish in your backpack and personal boat storage.";
            for (int i = 0; i < listings.Length; i++)
            {
                int n = page * listings.Length + i;
                if (n >= catches.Count) break;
                var entry = catches[n];
                var item = entry.slot.Item;
                var fish = entry.slot.Catches[entry.index];
                listings[i].Set(item.Icon, item.DisplayName,
                    $"{fish.Grade(item)}   ·   {fish.length * 100:F0} cm   ·   {fish.depth:F1} m deep",
                    $"${fish.price:N0}", "Sell", true);
            }
        }

        private readonly Dictionary<string, int> discoveryOrder = new();
        private int JournalStep() => !market && !showingSites &&
            UnityEngine.InputSystem.Keyboard.current?.shiftKey.isPressed == true ? 10 : 1;

        private void RefreshJournal()
        {
            title.text = showingSites ? "Discovery journal" : "Dive journal";
            sellAll.GetComponentInChildren<Text>(true).text = showingSites ? "Fish" : "Discoveries";
            foreach (var row in rows)
            {
                row.value.rectTransform.anchoredPosition = journalValuePosition + Vector2.right * (showingSites ? 102 : 0);
                row.info.resizeTextForBestFit = showingSites;
            }
            if (showingSites) { RefreshSites(); return; }
            // Put new catches on page one and keep unknown species grouped by depth.
            discoveryOrder.Clear();
            for (int i=0; i<profile.Journal.Count; i++)
                discoveryOrder[profile.Journal[i].speciesId] = i+1;
            species.Sort((a,b) =>
            {
                discoveryOrder.TryGetValue(a.ItemId,out int x);
                discoveryOrder.TryGetValue(b.ItemId,out int y);
                if (x != y) return y.CompareTo(x);
                int order = a.SpeciesNumber.CompareTo(b.SpeciesNumber);
                return order != 0 ? order : string.CompareOrdinal(a.ItemId,b.ItemId);
            });
            int known = 0;
            foreach (var item in species)
                if (discoveryOrder.ContainsKey(item.ItemId)) known++;
            int pages = Mathf.Max(1, Mathf.CeilToInt((float)species.Count / rows.Length));
            page = Mathf.Clamp(page, 0, pages - 1);
            previous.interactable = page > 0;
            next.interactable = page + 1 < pages;
            pageNumber.text = $"{page + 1} / {pages}";
            summary.text = $"{known} / {species.Count} discovered";
            footer.text = "Newest first. Shift-click to skip 10 pages.";
            for (int i = 0; i < rows.Length; i++)
            {
                int n = page * rows.Length + i;
                Row row = rows[i];
                row.icon.transform.parent.gameObject.SetActive(n < species.Count);
                if (n >= species.Count) continue;
                var item = species[n];
                var record = profile.Find(item);
                bool visible = record != null;
                row.icon.sprite = item.Icon;
                row.icon.color = visible ? Color.white : new Color32(9, 26, 44, 255);
                row.name.resizeTextForBestFit = true;
                row.name.resizeTextMinSize = 12;
                row.name.resizeTextMaxSize = row.name.fontSize;
                row.name.text = visible ? item.DisplayName : "Undiscovered";
                row.value.color = Gold;
                row.value.text = visible ? item.Rarity.ToString() : "";
                row.info.text = visible
                    ? $"{record.caught} caught    /    Best {record.longest * 100:F0} cm    /    First at {record.firstDepth:F1} m"
                    : Habitat(item);
            }
        }

        private void RefreshSites()
        {
            var entries = DiscoveryCatalog.Current.entries;
            int pages = Mathf.Max(1,Mathf.CeilToInt((float)entries.Length / rows.Length));
            page = Mathf.Clamp(page,0,pages-1);
            previous.interactable = page > 0;
            next.interactable = page + 1 < pages;
            pageNumber.text = $"{page+1} / {pages}";
            summary.text = $"{profile.Surveys.Count} / {entries.Length} charted";
            footer.text = "Survey glowing chests with E.";
            for (int i=0;i<rows.Length;i++)
            {
                int n = page * rows.Length + i;
                var row = rows[i];
                row.icon.transform.parent.gameObject.SetActive(n < entries.Length);
                if (n >= entries.Length) continue;
                var site = entries[n];
                var record = profile.Surveys.Find(s => s.id == site.id);
                row.info.resizeTextMinSize = 12;
                row.info.resizeTextMaxSize = 18;
                row.icon.sprite = site.icon;
                row.icon.color = record == null ? new Color32(45,75,88,255) : Color.white;
                row.name.text = record == null ? "Uncharted" : site.title;
                row.value.color = Gold;
                row.value.text = record == null ? $"{site.minimumDepth:0} m+" : $"×{record.count}   {record.depth:0} m";
                row.info.text = record == null ? string.Join("  ·  ",site.biomes) :
                    $"{site.journal}   {record.artifact}";
            }
        }

        private string Habitat(ItemDefinition item)
        {
            if (item.SpeciesNumber > 0 && BiomeCatalog.Current)
            {
                int band = (item.SpeciesNumber-1) / PelagicCatalog.PerBand;
                var levels = BiomeCatalog.Current.levels;
                if (band < levels.Length) return $"{levels[band].title}    /    From {levels[band].minDepth:0} m";
            }
            foreach (var zone in school.Zones)
                foreach (var group in zone.populations)
                    if (group.species == item) return $"{zone.name}    /    From {zone.startsAt:0} m";
            return "";
        }
    }
}
