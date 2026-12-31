using System.Collections.Generic;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.UI;
using UI = UnityEngine.UIElements;

namespace BelowTheSurface.Inventory
{
    /// <summary>The field journal and boat stations share inventory and trade actions.</summary>
    public sealed partial class FishingHUD : MonoBehaviour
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
        private readonly List<(int slot, int index, ItemDefinition item, FishCatch fish)> catches = new();
        private float marketNoticeUntil;
        private string marketNotice,bulkQuote;
        readonly Dictionary<int,string> visibleQuotes=new();
        private Buyer displayedBuyer;
        bool DemandChanged
        {
            get
            {
                var bid=profile.Bid;
                return displayedBuyer.revision!=bid.revision || displayedBuyer.window!=bid.window || displayedBuyer.remaining!=bid.remaining;
            }
        }
        private enum Section { DiveGear, Suits, Vacuum, BoatGear, Hull, Food, Field, Deposit, Withdraw, Brew, Craft, Treasures }
        private Section section;
        private FishingProfile.Station station;
        private bool market;
        private bool StorageOpen => market && station == FishingProfile.Station.Storage;
        private bool ShopOpen => market && station == FishingProfile.Station.Gear;
        private bool deposit => section == Section.Deposit;
        private bool pump => section == Section.Vacuum;
        private bool food => section == Section.Food;
        private int DrivePage => profile.Boat.HasBell ? 5 : 2;
        private bool deck => section == Section.BoatGear;
        private readonly List<int> cargoRows = new();
        private int shownRevision;
        private int StorageRevision => profile.Cargo.revision + profile.Boat.Storage.revision;
        [SerializeField] private RectTransform upgradeMenu;
        private int page;
        private float hideAt;
        private readonly (Text label, float start, Vector3 origin)[] xpLabels = new (Text, float, Vector3)[8];
        private int nextXp;
        public bool Open { get; private set; }
        public bool CanTrade => profile.AtStation;
        private TreasureChart chart;
        private bool showingMap,petrelFirst;
        private bool BothCharts=>ChestChart && profile.PetrelTarget?.Invoke()!=null;
        private void CycleCharts()
        {
            if(!showingMap || !BothCharts)return;
            petrelFirst=!petrelFirst;
            Refresh();
        }
        private bool ChestChart=>OceanRenderer.Active && OceanRenderer.Active.HasFloor && profile.ChartActive(OceanRenderer.Active.FloorSeed);
        private bool HasMap=>ChestChart || profile.PetrelTarget?.Invoke()!=null;
        private bool showingSites, showingGiants, showingHunts, showingClues;
        private readonly List<(string site, string name, string text)> evidence=new();
        private int totalClues;
        private UI.Image exposure;
        private int darkroom=-1;
        const int MineFrame=5, WreckFrame=6, CutFrame=2;
        int LooseFilm=>ArchiveBook.recoveredFilm&3;
        int FrameCount=>ArchiveBook.LostFrames;
        bool CanInspect(int id)=>id switch
        {
            MineFrame=>(LooseFilm&1)!=0, WreckFrame=>(LooseFilm&2)!=0,
            CutFrame=>(CutEvidence&4)!=0, _=>false
        };
        static Texture2D PlateImage(int id)=>Resources.Load<Texture2D>(id switch
        {
            MineFrame=>"Haven/Gannet08", WreckFrame=>"Haven/Petrel12",
            CutFrame=>"Haven/Morrow17", _=>"LastSignal/LetterColor"
        });
        void InspectPlate(int id)
        {
            darkroom=CanInspect(id)?id:-1;
            Refresh();
        }
        int CutEvidence=>(profile.marketReplica??profile.Harbor).morrowRecords&7;
        HarborLog ArchiveBook=>profile.marketReplica??profile.Harbor;
        bool HasRelief=>ArchiveBook.rubbings!=0;
        int CutCount=>HarborLog.Bits(CutEvidence)+HarborLog.Bits(LooseFilm)+(HasRelief?1:0)+(ArchiveBook.sounding==127?1:0);
        int PlateAt(int index)
        {
            if(index<0)return -1;
            // Show the exposures together, in film order even on a reverse dive.
            if(CanInspect(MineFrame) && index--==0)return MineFrame;
            if(CanInspect(WreckFrame) && index--==0)return WreckFrame;
            if(CanInspect(CutFrame) && index--==0)return CutFrame;
            if(ArchiveBook.sounding==127 && index--==0)return 4;
            if(HasRelief && index--==0)return 3;
            for(int n=1;n>=0;n--)if((CutEvidence&(1<<n))!=0 && index--==0)return n;
            return -1;
        }
        private System.Action<int> replayStory;
        private readonly List<int> storyTiers=new();

        internal void SetStoryClues(Multiplayer.CoopSession.SignalScript story, Multiplayer.CoopSession.Journal journal,System.Action<int> replay=null)
        {
            totalClues=0;
            replayStory=replay;
            evidence.Clear();
            storyTiers.Clear();
            foreach(var scene in story.scenes)
            {
                if(scene.clues==null)continue;
                totalClues+=scene.clues.Length;
                int found=journal.Found(scene);
                for(int i=0;i<found;i++)
                    evidence.Add((scene.site,scene.clues[i].name,scene.clues[i].text));
            }
            totalClues++;
            evidence.Add(("Meridian","Practice knot   ·   "+HarborLog.Bits(journal.regatta&7)+"/3",journal.Hint));
            if(journal.recordings!=null)
                foreach(var f in story.fragments)if(journal.recordings.Contains(f.tier))
                {
                    storyTiers.Add(f.tier);
                    evidence.Add(("Tier "+f.tier,"Dad   /   Log",f.text));
                }
            if(Open && !market && showingClues)RefreshJournal();
        }
        private ColossusCatalog giants;
        private bool caughtOnly;
        private readonly List<UI.Button> journalTabs = new();
        internal void HideLegacyWallet() => balance.transform.parent.gameObject.SetActive(false);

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
            panel.SetActive(false);
            if (upgradeMenu) upgradeMenu.gameObject.SetActive(false);
            InteractionText.Apply(region, 23, 650, 1.45f);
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
            internal readonly UI.Button action = new(),keep=new(){text="Keep"};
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
                keep.AddToClassList("action");
                keep.AddToClassList("keep");
                root.Add(keep);
                Visible(keep,false);
                action.AddToClassList("action");
                action.clicked += clicked;
                root.Add(action);
            }

            internal void Set(Sprite sprite, string title, string info, string value, string button, bool enabled,
                int level = 0, int max = 0)
            {
                if(icon.image!=null)icon.image=null;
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
            Find<UI.Button>("rank-next").clicked += () => Visible(Find<UI.VisualElement>("rank-lesson"),false);
            Find<UI.Button>("close").clicked += Close;
            Find<UI.Button>("prev").clicked += () => { page -= JournalStep(); Refresh(); };
            Find<UI.Button>("next").clicked += () => { page += JournalStep(); Refresh(); };
            Find<UI.Button>("keep-all").clicked += () => Keep(-1);
            Find<UI.Button>("sell-all").clicked += () => Sell(-1);
            Find<UI.Button>("hunt-hints").clicked += ToggleHuntHints;
            Find<UI.Button>("purchase").clicked += () =>
            {
                if (!ShopOpen) return;
                if(section==Section.Suits)
                {
                    if(page<=profile.SuitIndex) CargoAction("appearance",page);
                    else if(page==profile.SuitIndex+1 && profile.NextSuit!=null) CargoAction("suit",profile.NextSuit.tier);
                }
                if (section == Section.Hull)
                {
                    int current = profile.Boat.HullTier;
                    if (page == current) CargoAction("hull", page + 1);
                    else if (current > 1 && page + 1 == current) CargoAction("hullStorage", profile.Owned(Gear.Hold));
                }
            };
            var strip = Find<UI.VisualElement>("sections");
            string[] labels = { "Dive gear", "Suits", "Vacuum", "Boat gear", "Boat upgrades", "Food & lures", "Field kit", "Deposit", "Withdraw", "Brew", "Craft", "Treasures" };
            for (int i = 0; i < labels.Length; i++)
            {
                var target = (Section)i;
                var tab = new UI.Button(() => { section = target; page = target==Section.Suits ? profile.SuitIndex+(profile.NextSuit!=null ? 1 : 0) : target == Section.Hull ? Mathf.Min(Boats.BoatPrefab.HullCount - 1, profile.Boat.HullTier) : 0; Refresh(); }) { text = labels[i] };
                tab.AddToClassList("action");
                strip.Add(tab);
                tabs.Add(tab);
            }
            foreach (string label in new[] { "All fish", "Caught", "Discoveries", "Giants", "Hunts", "Clues", "Map" })
            {
                int index = journalTabs.Count;
                var tab = new UI.Button(() =>
                {
                    if(index==6 && showingMap && BothCharts){CycleCharts();return;}
                    showingSites = index == 2;
                    showingGiants = index == 3;
                    showingHunts = index == 4;
                    darkroom=-1;
                    showingClues = index == 5;
                    showingMap = index == 6;
                    caughtOnly = index == 1;
                    page = 0;
                    Refresh();
                }) { text = label };
                tab.AddToClassList("action");
                strip.Add(tab);
                journalTabs.Add(tab);
            }
            var items = Find<UI.VisualElement>("items");
            chart=new TreasureChart();
            items.parent.Add(chart);
            chart.RegisterCallback<UI.ClickEvent>(_=>CycleCharts());
            exposure=new UI.Image{scaleMode=ScaleMode.ScaleToFit};
            exposure.style.height=340;
            exposure.style.marginLeft=12;
            exposure.style.marginRight=12;
            exposure.RegisterCallback<UI.ClickEvent>(_=>InspectPlate(-1));
            items.parent.Add(exposure);
            Visible(exposure,false);
            Visible(chart,false);
            listings = new StationRow[rows.Length];
            for (int i = 0; i < listings.Length; i++)
            {
                int row = i;
                listings[i] = new StationRow(items, () =>
                {
                    if (!market)
                    {
                        int entry=page*listings.Length+row;
                        if(showingClues && CanInspect(PlateAt(entry))){InspectPlate(PlateAt(entry));return;}
                        int log=storyTiers.Count-1-entry+CutCount;
                        if(showingClues && (uint)log<storyTiers.Count)replayStory?.Invoke(storyTiers[log]);
                        return;
                    }
                    if (StorageOpen && section == Section.Brew) CargoAction("brew",row);
                    else if (StorageOpen && section == Section.Craft) CargoAction("craft",page*listings.Length+row);
                    else if (StorageOpen && section != Section.Treasures) Transfer(row);
                    else if (ShopOpen) Buy(row);
                    else Sell(row);
                });
                listings[i].keep.clicked+=()=>Keep(row);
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

        private bool showingHints;
        private void ToggleHuntHints()
        {
            if (!ShopOpen || section != Section.Suits || page != profile.SuitIndex + 1 || !profile.NeedsRelics) return;
            profile.GuideRequest(profile.HuntHints ? FishingProfile.Lesson.HuntOff : FishingProfile.Lesson.HuntOn);
            RefreshSuitRequirement();
        }

        private void RequirementStatus(UI.Label label, bool ready)
        {
            label.text = ready ? "READY" : "MISSING";
            label.EnableInClassList("ready", ready);
            label.EnableInClassList("missing", !ready);
        }

        private void SuitRequirementRow(string id, bool ready, string detail)
        {
            RequirementStatus(Caption(id + "-status"), ready);
            var label = Caption(id);
            label.text = detail;
            label.EnableInClassList("ready", ready);
            label.EnableInClassList("missing", !ready);
        }

        private void RefreshSuitRequirement()
        {
            var panel = Find<UI.VisualElement>("suit-requirements");
            var preview = Find<UI.VisualElement>("preview");
            var card = Find<UI.VisualElement>("suit-relic");
            bool show = ShopOpen && section == Section.Suits && page > profile.SuitIndex &&
                page < profile.Catalog.suits.Length;
            Visible(panel, show);
            preview.EnableInClassList("with-requirements", show);
            preview.parent.EnableInClassList("with-suit-requirements", show);
            showingHints = profile.HuntHints;
            if (!show)
            {
                Visible(card, false);
                return;
            }

            var suit = profile.Catalog.suits[page];
            bool next = page == profile.SuitIndex + 1;
            Visible(Find<UI.VisualElement>("required-previous-row"), !next);
            if (!next)
                SuitRequirementRow("required-previous", false,
                    $"Own {profile.Catalog.suits[page - 1].displayName} first");

            bool levelReady = profile.Level >= suit.requiredLevel;
            int remaining = profile.CatchesToLevel(suit.requiredLevel);
            string level = $"Level {profile.Level} / {suit.requiredLevel}";
            if (!levelReady && remaining > 0)
                level += $"  \u00b7  {remaining} catch{(remaining == 1 ? "" : "es")} left";
            SuitRequirementRow("required-level", levelReady, level);
            SuitRequirementRow("required-funds", profile.Balance >= suit.price,
                $"Cash ${profile.Balance:N0} / ${suit.price:N0}");
            SuitRequirementRow("required-hull", profile.Boat && profile.Boat.HullTier >= suit.requiredBoatTier,
                $"Boat: {Boats.BoatPrefab.HullName(suit.requiredBoatTier)} or better");

            var hunt = LegendHunt.ForTier(suit.tier);
            Visible(card, hunt != null);
            if (hunt == null) return;
            int found = hunt.Count(profile.Relics);
            bool complete = found >= hunt.required;
            var button = Find<UI.Button>("hunt-hints");
            Visible(button, next && !complete);
            button.text = showingHints ? "Hide hints" : "Show hints";
            card.EnableInClassList("tracking", next && showingHints && !complete);
            var icon = Find<UI.Image>("relic-image");
            icon.image = hunt.Specimen.texture;
            icon.scaleMode = ScaleMode.ScaleToFit;
            var reason = Caption("relic-reason");
            RequirementStatus(reason, complete);
            Caption("relic-count").text = $"{hunt.relic}   {found} / {hunt.required}";
            Caption("relic-site").text = complete ? "Relics collected" :
                !next ? "Unlock the previous suit to track" :
                showingHints ? $"Tracking \u00b7 {hunt.Territory}" : hunt.name;
        }

        private void RefreshSuit()
        {
            var active = profile.Suit;
            int last=profile.Catalog.suits.Length-1;
            page=Mathf.Clamp(page,0,last);
            RefreshSuitRequirement();
            Visible(Find<UI.VisualElement>("pages"),true);
            Find<UI.Button>("prev").SetEnabled(page>0);
            Find<UI.Button>("next").SetEnabled(page<last);
            Caption("page").text=$"{page+1} / {last+1}";
            var selected=profile.Catalog.suits[page];
            if(page>profile.SuitIndex+1)
            {
                string depth = selected.pressureBalanced ? "Pressure balanced" : $"Safe to {selected.safeDepth:0} m";
                Preview(selected.icon,$"Preview   ·   Level {selected.tier}   ·   ${selected.price:N0}",selected.displayName,
                    $"{selected.description}\n{depth}   ·   Air lasts {selected.oxygenEfficiency:0.##}×", "Locked",false);
                note.text="Buy suits in order. Your equipped suit stays on.";
                return;
            }
            if(page<=profile.SuitIndex)
            {
                bool equipped=selected==profile.Appearance;
                string depth = active.pressureBalanced ? $"Unlimited depth   \u00b7   Air lasts forever from {active.safeDepth:0} m" :
                    $"Safe to {active.safeDepth:0} m deep";
                Preview(selected.icon,$"Power from {active.displayName}   ·   Level {active.tier}",selected.displayName,
                    $"{selected.description}\n{depth}   ·   Air lasts {active.oxygenEfficiency:0.##}×",
                    equipped?"Equipped":"Equip",!equipped);
                note.text="Only your look changes. You keep your best suit powers.";
                return;
            }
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
                    access = $"Air lasts   {active.oxygenEfficiency:0.##}× → {preview.oxygenEfficiency:0.##}×";
                foreach (var area in catalog.levels)
                {
                    if (area.minDepth >= limit && area.minDepth < nextLimit)
                        access += (access.Length == 0 ? "Unlocks " : " + ") + area.title;
                }
            }
            bool boatReady = profile.Boat && profile.Boat.HullTier >= preview.requiredBoatTier;
            string rating = float.IsPositiveInfinity(limit) ? "Unlimited depth" : $"{limit:0.#} m deep  ·  {active.resistance:0.#} bar";
            string nextRating = float.IsPositiveInfinity(nextLimit) ? $"Unlimited depth   ·   Air lasts forever from {preview.safeDepth:0} m deep" :
                $"{preview.resistance:0.#} bar   ·   Safe to {preview.safeDepth:0.#} m deep   ·   Max {nextLimit:0.#} m deep";
            Preview(preview.icon, $"{active.displayName}  ·  {zone}  ·  {rating}",
                $"Tier {preview.tier}   {preview.displayName}",
                $"{preview.description}\n{nextRating}\n{access}",
                nextSuit == null ? "Equipped" : profile.Boat && profile.Boat.Divers>1 ?
                    $"Upgrade crew   ${preview.price:N0}" : $"Buy and use   ${preview.price:N0}",
                nextSuit != null && !profile.NeedsRelics && boatReady && profile.Level >= preview.requiredLevel && profile.Balance >= preview.price);
            if (nextSuit == null)
            {
                note.text = $"Air lasts   {active.oxygenEfficiency:0.##}×";
                return;
            }
            note.text = !profile.NeedsRelics && boatReady && profile.Level >= preview.requiredLevel && profile.Balance >= preview.price
                ? "All requirements met. Ready to upgrade."
                : "Complete the missing requirements above.";
        }

        private void RefreshHull()
        {
            var boat = profile.Boat;
            int total = Boats.BoatPrefab.HullCount;
            page = Mathf.Clamp(page, 0, total - 1);
            int tier = page + 1;
            Visible(Find<UI.VisualElement>("pages"), true);
            Find<UI.Button>("prev").SetEnabled(page > 0);
            Find<UI.Button>("next").SetEnabled(tier < total);
            Caption("page").text = $"{tier} / {total}";
            string active = $"Aboard {Boats.BoatPrefab.HullName(boat.HullTier)}";
            string name = Boats.BoatPrefab.HullName(tier);
            var portrait = boat.HullPreview(tier);
            string description = Boats.BoatPrefab.HullDescription(tier);
            int capacity = tier == 1 ? boat.TidefinCapacity : boat.HullCapacity(tier,profile.Cargo);
            string details = $"{description}\n{capacity} slots per diver   ·   Propeller limit {boat.SlotsAt(tier)}";
            if (tier < boat.HullTier || tier == 1)
            {
                Preview(portrait,active,name,details,tier == boat.HullTier ? "Equipped" : "Owned",false);
                note.text = $"Select Next to view {Boats.BoatPrefab.HullName(tier+1)}.";
                return;
            }
            if (tier > boat.HullTier)
            {
                int cost = boat.HullCost(tier);
                bool unlocked = tier == boat.HullTier + 1;
                Preview(portrait,active,name,details,unlocked ? $"Upgrade   ${cost:N0}" : $"Locked   ${cost:N0}",
                    unlocked && profile.Balance >= cost);
                note.text = !unlocked ? $"Need {Boats.BoatPrefab.HullName(tier-1)} first." :
                    tier >= 3 ? "Press [E] by the steps to get on. Take the wheel to sail." :
                    "Upgrade the boat for everyone. You keep your stuff.";
                return;
            }
            int price = boat.CrownfinStorageCost(profile.Cargo);
            string gate = price > 0 ? profile.Requirement(Gear.Hold) : null;
            details = $"Your storage   {profile.CargoCount} / {profile.CargoLimit} items\n" +
                (price > 0 ? $"Next tier   {boat.CrownfinNextCapacity(profile.Cargo)} items" : "Fully upgraded");
            Preview(portrait,active,name,details,price <= 0 ? "Max storage" : $"Expand   ${price:N0}",
                gate == null && price > 0 && profile.Balance >= price);
            note.text = gate ?? (tier < total ? $"Select Next to preview {Boats.BoatPrefab.HullName(tier+1)}." :
                "Press [E] by the steps to get on. Take the wheel to sail.");
        }

        readonly Dictionary<string, Sprite> gearIcons = new();
        static readonly string[] supplyPortraits = { "Tape", "Sealant", "Window", "Mechanism" };

        private Sprite GearIcon(string key)
        {
            if (gearIcons.TryGetValue(key, out var icon)) return icon;
            var texture = Resources.Load<Texture2D>("Abyss/Gear" + key);
            if (!texture) return null;
            return gearIcons[key] = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect);
        }

        private void GearRow(int i, string name, string detail, int level, int max, int cost, Sprite icon)
        {
            bool available = (i == 0 || profile.GearAvailable) && (!pump || profile.HasVacuum);
            bool complete = level >= max;
            string requirement = section == Section.DiveGear && page == 1 && (i == 1 || i == 2)
                ? profile.DiveTierRequirement(level) : null;
            if (requirement != null)
            {
                available = false;
                detail = requirement + $"   ·   Current level {Mathf.Min(level, profile.DiveTierLimit)}";
            }
            if (food && i == 3 && !complete && !profile.CanUpgradeAttractor)
            {
                detail = $"Need {Boats.BoatPrefab.HullName(profile.AttractorHull)}   ·   {profile.NextRange:0} m range";
                available = false;
            }
            listings[i].Set(icon,
                $"{name}    <color=#FFC375>{level} / {max}</color>", detail,
                complete ? "Owned" : $"${cost:N0}", requirement != null ? "Locked" : complete ? "Max" : "Buy",
                available && !complete && profile.Balance >= cost, level, max);
        }

        private float nextBellReadout;
        private void RefreshBell()
        {
            var boat = profile.Boat;
            var bell = boat.Bell;
            bool owned = boat.HasBell, moving = bell.Direction != 0;
            bool ready = boat.AtRest && !bell.Blocked && !moving;
            string status = !boat.HasCrownfin ? "Need Crownfin" : !owned ? (bell.Blocked ? "Move out from under the boat" : "Shared underwater cabin") :
                bell.Status(boat);
            listings[1].Set(GearIcon("Bell"), "Nautilus diving bell", status,
                owned ? $"{bell.Depth:0.0} m deep" : $"${boat.BellPrice:N0}",
                !boat.HasCrownfin ? "Locked" : owned ? "Owned" : "Buy",
                boat.HasCrownfin && !owned && !bell.Blocked && profile.Balance >= boat.BellPrice);
            Visible(listings[2].root, owned);
            Visible(listings[3].root, owned);
            if (!owned) return;
            listings[2].Set(GearIcon("Lower"), "Lower cabin", $"Up to {boat.PressureRating:0} m deep if there is room",
                $"{boat.LowerSpeed:0.#} m/s", bell.Direction > 0 ? "Stop" : "Lower",
                bell.Direction > 0 || (ready && bell.Depth < boat.PressureRating));
            listings[3].Set(GearIcon("Raise"), "Raise cabin", "Bring it back to the boat",
                $"{boat.ReturnSpeed:0.#} m/s", bell.Direction < 0 ? "Stop" : "Raise",
                bell.Direction < 0 || (ready && bell.Out));
        }

        private void RefreshGear()
        {
            foreach (var row in listings) row.icon.tintColor = Color.white;
            var kit = TackleCatalog.Current;
            if(section==Section.Field) { RefreshField(); return; }
            if (section == Section.Suits) { RefreshSuit(); Turntable(profile.Catalog.suits[page]); return; }
            if (section == Section.Hull) { RefreshSuitRequirement(); RefreshHull(); return; }
            for (int i = 0; i < listings.Length; i++)
                Visible(listings[i].root, section == Section.DiveGear || food || i < 3);
            if (food)
            {
                ShowPage(3 * listings.Length, "");
                if (page == 2)
                {
                    for (int i = 1; i < listings.Length; i++) Visible(listings[i].root, false);
                    int rank = profile.BaitSpeed, cost = profile.BaitSpeedCost;
                    string detail = cost > 0
                        ? $"Cooldown: {profile.BaitCooldown:0}s to {profile.BaitCooldown - 5f:0}s"
                        : $"Cooldown: {profile.BaitCooldown:0}s (maximum upgrade)";
                    GearRow(0, "Bait disperser", detail, rank, profile.BaitSpeedLimit, cost,
                        ItemDefinition.Food(0).Icon);
                    note.text = "Reduce the wait between dropping fish food.";
                    return;
                }
                int count = inventory.FoodCount;
                bool full = count >= inventory.FoodCapacity;
                for (int i = 0; i < 3; i++)
                {
                    int tier = 3 * page + i;
                    var item = ItemDefinition.Food(tier);
                    int price = profile.FoodCost(tier);
                    int need = ItemDefinition.FeedSuit(tier);
                    bool locked = profile.Suit.tier < need;
                    listings[i].Set(item.Icon, item.DisplayName, item.Description, $"${price:N0}",
                        locked ? $"Suit {need}" : full ? "Full" : "Buy", !locked && !full && profile.Balance >= price);
                }
                note.text = $"Food   {count} / {inventory.FoodCapacity}    ·    Select bait and press {inventory.DropFishKey} underwater.";
                if (page == 1)
                {
                    int cost = profile.FoodPackCost;
                    listings[3].Set(kit.silo.icon, "Bait canister", cost > 0 ?
                        $"Carry {inventory.FoodCapacity} → {inventory.FoodCapacity + PlayerInventory.FoodLimit} portions" : "Carry 12 portions",
                        cost > 0 ? $"${cost:N0}" : "", cost > 0 ? "Upgrade" : "Owned", cost > 0 && profile.Balance >= cost);
                    return;
                }
                string range = profile.AttractorLevel == profile.AttractorLimit ? $"{profile.AttractorRange:0} m range" :
                    $"Next range   {profile.NextRange:0} m";
                GearRow(3, "Fish attractor", $"Works underwater   ·   {range}",
                    profile.AttractorLevel, profile.AttractorLimit, profile.AttractorCost,
                    TackleCatalog.Tier(kit.beacons, profile.AttractorLevel + 1).icon);
                return;
            }
            if (deck)
            {
                int drives = DrivePage;
                ShowPage((drives+1)*listings.Length, "");
                if (page == drives)
                {
                    var ship=profile.Boat;
                    int n=ship.Installed, limit=ship.DriveLimit, cost=ship.DrivePrice;
                    string unlock=ship.NextDriveHull();
                    for(int j=1;j<listings.Length;j++) Visible(listings[j].root,false);
                    string speed=$"Cruise   {ship.SpeedAt(n):0.0} m/s";
                    if(cost>0) speed+=$"   →   {ship.SpeedAt(n+1):0.0} m/s";
                    listings[0].Set(GearIcon("Propeller"), $"Propellers   {n} / {limit}",speed,
                        cost>0 ? "$"+cost.ToString("N0") : "Full",cost>0 ? "Install" : "Max",
                        cost>0 && motor.OnDeck && profile.Balance>=cost,n,limit);
                    note.text=cost>0 ? "Get everyone on board before you sail." :
                        unlock!=null ? $"Upgrade to {unlock} to install more propellers." : "All propellers installed.";
                    return;
                }
                if (page == 4)
                {
                    var ship=profile.Boat;
                    for(int i=0;i<4;i++)
                    {
                        int price=i<ship.supplyCosts.Length ? ship.SupplyPrice(i) : 0;
                        listings[i].Set(GearIcon(supplyPortraits[i]),Boats.DivingBell.SupplyName(i), $"You have {ship.Condition.stock[i]}",
                            $"${price:N0}", motor.OnDeck ? "Buy" : "Deck only",
                            motor.OnDeck && price>0 && profile.Balance>=price && ship.Condition.stock[i]<99);
                    }
                    note.text="Get a panel by the controls. Fixing without one takes longer.";
                    return;
                }
                if (page == 3)
                {
                    var ship = profile.Boat;
                    Visible(listings[2].root,false);
                    Visible(listings[3].root,false);
                    Visible(listings[1].root,false);
                    int level=ship.UnderLevel, cost=ship.LightingPrice();
                    string benefit=level switch {0=>"Lights below",1=>"Wide lights",_=>"Four adjustable searchlights"};
                    listings[0].Set(GearIcon("Lamp"),"Underwater lighting",benefit,cost>0 ? $"${cost:N0}" : "Owned",
                        cost>0 ? "Upgrade" : "Max Level", cost>0 && profile.Balance>=cost, level,3);
                    note.text = "Use the light switches at the back of the cabin.";
                    return;
                }
                if (page == 2)
                {
                    var vessel = profile.Boat;
                    Visible(listings[3].root,false);
                    for (int track=0; track<3; track++)
                    {
                        int current = vessel.HabitatTier(track);
                        var next = vessel.HabitatStep(track,current+1);
                        bool stow = track == 0 && vessel.Bell.Out && current < 4;
                        string product = track == 0 ? "Pressure hull" : track == 1 ? "Lowering motor" : "Retrieval motor";
                        string units = track == 0 ? "m" : "m/s";
                        string line = $"{vessel.CabinValue(track):0.#} {units}";
                        if (current < 4) line += $"   →   {next.value:0.#} {units}";
                        listings[track].Set(GearIcon(track == 0 ? "Bell" : track == 1 ? "Lower" : "Raise"), product, line,
                            current == 4 ? "Owned" : $"${next.price:N0}", current == 4 ? "Max Level" : stow ? "Raise it first" : "Upgrade",
                            !stow && current < 4 && next.price > 0 && profile.Balance >= next.price,current,4);
                    }
                    note.text = "Bring Nautilus back up to get a bigger cabin that dives deeper.";
                    return;
                }
                if (page == 1)
                {
                    var hull = profile.Boat;
                    int chill = hull.ChillLevel, price = hull.ChillPrice;
                    listings[0].Set(GearIcon("Cooler"), $"Refrigeration    {chill} / 3",
                        hull.HasCrownfin ? $"Stored fish +{chill * 5}% at sale" + (chill < 3 ? $"   /   Next +{(chill + 1) * 5}%" : "") : "Need Crownfin",
                        chill == 3 ? "Owned" : $"${price:N0}", !hull.HasCrownfin ? "Locked" : chill == 3 ? "Max Level" : chill == 0 ? "Buy" : "Upgrade",
                        hull.HasCrownfin && price > 0 && profile.Balance >= price, chill, 3);
                    RefreshBell();
                    note.text = hull.HasBell ? "Press [E] by the controls to lower the cabin. Hold [E] at the door." : "Only fish in boat storage get the cold bonus.";
                    return;
                }
                int rope = Boats.RescueLine.Grade(profile.Boat);
                string[] labels = { "Rescue rope", "Anchor drop speed", "Anchor reel speed" };
                for (int i = 0; i < 3; i++)
                {
                    if(i>0 && !Boats.BoatPrefab.AnchorsEnabled)
                    {
                        Visible(listings[i].root,false);
                        continue;
                    }
                    int level = profile.Boat.Level(i + 3);
                    int max = profile.Boat.MaxLevel(i + 3);
                    string info = $"Speed: {Boats.BoatPrefab.Factor(level):0.#}x";
                    if (level < max) info += $"   /   Next: {Boats.BoatPrefab.Factor(level + 1):0.#}x";
                    if (i == 0)
                    {
                        var grades = Boats.RescueLine.Grades;
                        info = $"{grades[rope]}   ·   {Boats.BoatPrefab.Factor(level):0.#}x pull";
                        if (level < max) info += $"   /   {grades[rope+1]}   {Boats.BoatPrefab.Factor(level+1):0.#}x";
                    }
                    GearRow(i, labels[i], info, level, max, profile.Boat.Cost(i + 3),
                        i == 0 ? kit.coils[Mathf.Min(rope+1,max)].icon : GearIcon(i == 1 ? "Anchor" : "Windlass"));
                }
                bool upgraded = profile.Boat.HasCrownfin;
                bool active = upgraded && profile.AutoRescue;
                Visible(listings[3].root, true);
                listings[3].Set(kit.snaps[rope].icon, "Emergency rescue", upgraded ?
                    profile.ChamberRescue ? "Clip on at the orange spot by the door." : "Press T at the winch to clip on." :
                    "Need Crownfin", active ? profile.ChamberRescue ? "Chamber" : "Boat" : "Off",
                    upgraded ? "Change" : "Locked", upgraded);
                note.text = "The rope helps everyone. Emergency rescue is just for you.";
                return;
            }
            if (pump)
            {
                var boat = profile.Boat;
                string[] names = { "Vacuum storage", "Extended hose", "Vacuum power" };
                string[] details = { $"Current limit: {profile.VacuumLimit} fish", $"Current range: {profile.Range:0} m",
                    $"Current power {profile.Cargo.speedLevel}   ·   {profile.VacuumSpeed:0.##}x" };
                for (int i = 0; i < 3; i++)
                {
                    if (i == 0 && boat.HasCrownfin)
                        listings[i].Set(kit.silo.icon, "Your storage", "Expand under Boat upgrades", "", "See boat", false);
                    else
                    {
                        int rank=boat.Level(i,profile.Cargo);
                        if(rank<boat.MaxLevel(i))
                        {
                            float step=boat.NextVacuumStat(i,profile.Cargo);
                            if (i==2)
                                details[i]=$"Vacuum power {rank} → {rank+1}   ·   Speed {profile.VacuumSpeed:0.##}x → {profile.VacuumSpeed+step*profile.MotorBonus:0.##}x";
                            else details[i]+=i==0 ? $" → {step} fish" : $" → {profile.Range+step:0} m";
                        }
                        GearRow(i,names[i],details[i],rank,boat.MaxLevel(i),boat.Cost(i,profile.Cargo),
                            i == 0 ? kit.silo.icon : i == 1 ? kit.spool.icon : kit.intakes[profile.VacuumFinish].icon);
                    }
                }
                int finish = profile.VacuumFinish;
                string next = "   ·   Raise power to catch bigger fish.";
                note.text = profile.HasVacuum ? $"{kit.finishes[finish]}   ·   {profile.VacuumCount} / {profile.VacuumLimit} fish{next}" :
                    "Buy a fish vacuum under Dive gear first.";
                return;
            }
            ShowPage(GogglePage * listings.Length + 2, "");
            if (page >= 3)
            {
                RefreshOptics();
                return;
            }
            if (page == 2)
            {
                EquipmentRow(0, Gear.Sonar);
                EquipmentRow(1, Gear.Drive);
                EquipmentRow(2, Gear.Recovery);
                EquipmentRow(3, Gear.Hold);
                note.text = "At 12 m deep, press [Z] to find rare fish. Hunters can hear you!";
                return;
            }
            if (page == 1)
            {
                Visible(listings[3].root, true);
                EquipmentRow(0, Gear.Net);
                int weights = Mathf.Min(profile.WeightLevel + 1, profile.WeightLimit);
                GearRow(1, "Diving weights", $"Hold [Shift] to swim down {profile.DescentBonus(weights):0%} faster",
                    profile.WeightLevel, profile.WeightLimit, profile.WeightCost, TackleCatalog.Tier(kit.ballast, weights).icon);
                int quiet = Mathf.Min(profile.SilentLevel + 1, profile.SilentLimit);
                GearRow(2, "Silent fins", $"Hunters must get {profile.DetectionReduction(quiet):0%} closer",
                    profile.SilentLevel, profile.SilentLimit, profile.SilentCost, TackleCatalog.Tier(kit.stealth, quiet).icon);
                int rank = profile.Expedition.harness, cost = profile.HarnessPrice;
                int preview = Mathf.Min(3,rank+1);
                string capacity = cost > 0 ? $"{inventory.FishCapacity} → {profile.PackCapacity(profile.PackLevel,preview)}" :
                    inventory.FishCapacity.ToString();
                listings[3].Set(EquipmentCatalog.Get(Gear.Pack).At(preview).icon,$"Lift harness    {rank}/3",
                    $"{capacity} fish carried. Cuts the swim penalty for carrying fish by {20*preview}%.",
                    cost == 0 ? "Owned" : $"{cost} Reef Tokens", cost == 0 ? "Max" : "Buy",
                    cost > 0 && profile.Expedition.marks >= cost,rank,3);
                note.text = $"{profile.Expedition.marks} Reef Tokens   ·   Earn tokens from quests and every 30 fish (1 token) ({profile.Expedition.ordinaryFish}/30).";
                return;
            }
            EquipmentRow(0, Gear.Pack);
            EquipmentRow(1, Gear.Tank);
            GearRow(2, "Fish vacuum", profile.HasVacuum ? $"{kit.finishes[profile.VacuumFinish]}   ·   Upgrade power in Vacuum tab" :
                "Send fish to your boat", profile.HasVacuum ? 1 : 0, 1, profile.VacuumPrice, kit.intakes[profile.VacuumFinish].icon);
            EquipmentRow(3, Gear.Fins);
            note.text = $"Backpack   {inventory.FishCount} / {inventory.FishCapacity} fish    ·    Suit {profile.Suit.tier}    ·    Level {profile.Level}";
        }

        private void EquipmentRow(int row, Gear kind)
        {
            var track = EquipmentCatalog.Get(kind);
            int rank = profile.Owned(kind), mastery = profile.Mastery(kind);
            bool final = rank >= track.Count;
            int cost = profile.Cost(kind);
            var preview = track.At(rank + 1);
            string gate = cost > 0 ? profile.Requirement(kind) : null;
            float current = track.Value(rank, mastery);
            float next = track.Value(rank + 1, mastery + (final ? 1 : 0));
            string Compare(float a, float b, string format = "0.#") =>
                a.ToString(format) + (cost > 0 ? " → " + b.ToString(format) : "");
            string stats = kind switch
            {
                Gear.Pack => Compare(inventory.FishCapacity, profile.PackCapacity(rank+1,profile.Expedition.harness)) + " fish carried",
                Gear.Tank => Compare(current, next) + " oxygen",
                Gear.Fins => Compare(current, next, "+0%") + " swim speed",
                Gear.Net => $"Fish level {rank}" + (final ? "" : $" → {rank+1}") + "   ·   Up to " + Compare(current,next) + " per scoop",
                Gear.Drive => Compare(current * 100, next * 100, "0.##") + "% swim boost",
                Gear.Recovery => Compare(current, next, "0.##") + " m loot reach",
                Gear.Sonar => Compare(current, next, "0.##") + " m chest scan",
                Gear.Hold => Compare(profile.CargoLimit, profile.Boat.CrownfinNextCapacity(profile.Cargo)) + " boat slots",
                _ => Compare(current,next)
            };
            string progress = final && cost > 0 ? $"Level {rank}/{track.Count}   Mastery {mastery}" : $"Level {rank} / {track.Count}";
            string title = kind == Gear.Net ? preview.label : track.title;
            listings[row].Set(preview.icon, $"{title}    <color=#FFC375>{progress}</color>",
                gate == null ? stats : $"{stats}   ·   {gate}", cost > 0 ? $"${cost:N0}" : "Owned",
                gate != null ? "Locked" : cost == 0 ? "Max" : final ? "Train" : "Buy",
                gate == null && cost > 0 && profile.GearAvailable && profile.Balance >= cost, rank, track.Count);
        }

        private int GogglePage => 3 + Mathf.CeilToInt((EquipmentCatalog.Get(Gear.Lamp).Count + 1f) / listings.Length);
        private int OpticSlot(int row) => page == GogglePage ? -row - 1 : (page - 3) * listings.Length + row + 1;

        private void RefreshOptics()
        {
            var track = EquipmentCatalog.Get(Gear.Lamp);
            bool lamps = page != GogglePage;
            int max = lamps ? track.Count + 1 : 2;
            int owned = lamps ? profile.LampLevel : profile.VisionLevel;
            for (int i = 0; i < listings.Length; i++)
            {
                int slot = OpticSlot(i);
                int number = Mathf.Abs(slot);
                Visible(listings[i].root, number <= max);
                if (number > max) continue;
                bool have = profile.OwnsOptic(slot), equipped = profile.Optic == slot;
                int price = FishingProfile.OpticPrice(slot);
                string previous=lamps ? track.At(number-2)?.label ?? "Basic headlamp" : "Green night vision";
                string gate = number > owned + 1 ? $"Need {previous} (gear level {number-1})" :
                    !have && lamps ? profile.Requirement(Gear.Lamp) : null;
                var tier = lamps ? track.At(slot - 1) : null;
                string name = lamps ? tier?.label ?? "Basic headlamp" :
                    slot == -1 ? "Green night vision" : "Natural color night vision";
                string info = lamps ? (have ? $"{track.Value(slot - 1)} m" :
                    $"{track.Value(owned - 1)} → {tier.value} m") +
                    $"   ·   +{(slot == 1 ? 20 : slot == 2 ? 35 : 50)}% detection" :
                    slot == -1 ? "See in green   ·   quiet" : "See in color   ·   quiet";
                listings[i].Set(lamps ? tier?.icon ?? EquipmentCatalog.Current.starterLampIcon : TackleCatalog.Tier(TackleCatalog.Current.optics, -slot).icon, name,
                    gate == null ? info : $"{gate}   ·   {info}",
                    equipped ? "Equipped" : have ? "Owned" : $"${price:N0}",
                    equipped ? "Unequip" : have ? "Equip" : gate == null ? "Buy" : "Locked",
                    have || gate == null && profile.Balance >= price, owned, max);
            }
            note.text = (lamps ? "F   Suit lights" : "N   Night vision") + $"    Gear level {owned} / {max}" +
                (lamps ? "    ·    Turns on at 65 m deep. Press [F] to switch." : "    ·    New gear starts off. Use one at a time.");
        }

        private void OnDestroy()
        {
            EndPreview();
            foreach(var icon in fieldIcons) if(icon) Destroy(icon);
            if (stationMenu) Destroy(stationMenu.gameObject);
            foreach (var icon in gearIcons.Values)
                if (icon) Destroy(icon);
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
            Open = false;
            market = false;
            if (stationMenu) Visible(view, false);
            if (hiddenHud) hiddenHud.enabled = true;
            hiddenHud = null;
        }

        private void OnDisable()
        {
            if (!Open) return;
            if (inventory && motor && panel) Close();
            else HideStation();
        }

        private void ShowXp(int gained)
        {
            if (inventory.NetEquipped && !profile.UsingVacuum) DiveAudio.Play("Flop", .22f);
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
            discovery.text = "New fish   /   " + item.DisplayName;
            discovery.transform.parent.gameObject.SetActive(true);
            hideAt = Time.time + 2.8f;
        }

        private void UpdateBalance()
        {
            balance.text = "$" + profile.Balance.ToString("N0");
            if (market && !StorageOpen) Caption("right-value").text = balance.text;
            if (view!=null) Caption("reef-tokens").text = $"{profile.Expedition.marks:N0} Reef Tokens";
        }

        private void RefreshBalance()
        {
            UpdateBalance();
            if (StorageOpen && section is Section.Brew or Section.Craft or Section.Treasures) Refresh();
            if (ShopOpen) RefreshGear();
        }

        internal void ShowPurchaseFeedback(string message)
        {
            if (!market) return;
            if(!StorageOpen && !ShopOpen)
            {
                marketNotice=message;
                marketNoticeUntil=Time.unscaledTime+4;
            }
            note.text = message;
            note.AddToClassList("feedback");
        }

        private void Buy(int item)
        {
            if (!Open || !ShopOpen || !profile.Near(FishingProfile.Station.Gear)) return;
            if(section==Section.Field)
            {
                int slot=page*listings.Length+item;
                CargoAction("field",slot+10*profile.FieldRank(slot));
                return;
            }
            if (deck && page == DrivePage) { CargoAction("propeller",profile.Boat.Installed); return; }
            if (deck && page == 4) { CargoAction("supply",item); return; }
            if (deck && page == 3)
            {
                CargoAction("bellOptics",profile.Boat.UnderLevel);
                return;
            }
            if (deck && page == 2)
            {
                if (item >= 0 && item < 3) CargoAction("bellUpgrade",item*10 + profile.Boat.HabitatTier(item));
                return;
            }
            if (deck && page == 1)
            {
                var boat = profile.Boat;
                if (item == 0) CargoAction("refrigerate", boat.ChillLevel);
                else if (item == 1) CargoAction("bellBuy", 0);
                else CargoAction("bellMove", boat.Bell.Direction != 0 ? 0 : item == 2 ? 1 : -1);
                return;
            }
            if (section == Section.DiveGear && page == 2)
            {
                var (kind, action) = item switch
                {
                    0 => (Gear.Sonar, "sonar"), 1 => (Gear.Drive, "drive"),
                    2 => (Gear.Recovery, "recovery"), _ => (Gear.Hold, "hullStorage")
                };
                CargoAction(action, profile.Owned(kind) + profile.Mastery(kind));
                return;
            }
            if (section == Section.DiveGear && page >= 3)
            {
                int slot = OpticSlot(item);
                CargoAction(profile.OwnsOptic(slot) ? "equipOptic" : "buyOptic", profile.Optic == slot ? 0 : slot);
                return;
            }
            if (section == Section.DiveGear && page == 1)
            {
                if (item == 0) CargoAction("net", profile.NetLevel);
                if (item == 1) CargoAction("weights", profile.WeightLevel);
                if (item == 2) CargoAction("silentFins", profile.SilentLevel);
                if (item == 3) CargoAction("liftHarness", profile.Expedition.harness);
                return;
            }
            if (food)
            {
                if (page == 2)
                {
                    if (item == 0) CargoAction("baitSpeed", profile.BaitSpeed);
                    return;
                }
                if (item != 3) CargoAction("buyFood", item + 3 * page);
                else if (page == 1) CargoAction("foodPack", profile.FoodPack);
                else CargoAction("attractor", profile.AttractorLevel);
                return;
            }
            if (item == 3)
            {
                if (deck) CargoAction("autoRescue", !profile.AutoRescue ? 1 : profile.Boat.HasBell && !profile.ChamberRescue ? 2 : 0);
                else if (!pump) CargoAction("fins", profile.FinLevel);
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
            else ShowPurchaseFeedback("Can't buy this yet. Check your money and level.");
        }

        private readonly Text[] signs = new Text[7];
        private int lastRevision = -1, anchorPercent = -1;

        private void UpdateAnchorSign(Boats.BoatPrefab vessel)
        {
            string label = vessel.Bell.Out ? "Bell down" :
                vessel.AutoDrop ? "Anchoring" :
                vessel.WinchLock == Boats.BoatPrefab.CrewLock && vessel.WinchDirection <= 0 ? "Wait for crew" :
                vessel.AnchorDown == 1 ? (vessel.WinchLock == null ? "E  Raise" : "Suit locked") :
                vessel.AnchorDown == 0 ? "E  Drop" : null;
            if (label != null)
            {
                anchorPercent = -1;
                signs[4].text = label;
                return;
            }
            int percent = Mathf.Clamp(Mathf.RoundToInt(vessel.AnchorDown * 100),1,99);
            if (anchorPercent == percent) return;
            anchorPercent = percent;
            signs[4].text = $"E   {percent}%";
        }

        private Image dockStripe, dockPointer;
        private int dockTier;
        private void BuildSigns()
        {
            string[] names = { "Market", "Upgrades", "Storage", "Storage count", "E  Anchor", "E  Rope", "Vacuum" };
            for (int i = 0; i < signs.Length; i++)
            {
                var canvas = new GameObject(names[i], typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                var rect = (RectTransform)canvas.transform;
                if(i==4 && !Boats.BoatPrefab.AnchorsEnabled)canvas.gameObject.SetActive(false);
                rect.SetParent(profile.Boat.transform, false);
                rect.sizeDelta = new Vector2(240, 54);
                var target = (FishingProfile.Station)(i < 3 ? i : i - 1);
                float height = i == 3 ? .61f : target == FishingProfile.Station.Storage ? .75f : .46f;
                rect.position = profile.StationPoint(target) + profile.Boat.transform.up * (i == 6 ? (profile.HasVacuum && !profile.VacuumTaken ? .49f : .30f) : height);
                if (i == 6)
                {
                    var plate = canvas.gameObject.AddComponent<Image>();
                    plate.color = new Color32(9,22,32,237);
                    plate.raycastTarget = false;
                    dockStripe = new GameObject("Station stripe",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
                    dockStripe.transform.SetParent(rect,false);
                    dockStripe.raycastTarget = false;
                    Place(dockStripe.transform,0,-26,240,5);
                    dockPointer = new GameObject("Outlet pointer",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
                    dockPointer.transform.SetParent(rect,false);
                    dockPointer.raycastTarget = false;
                    Place(dockPointer.transform,0,-28,14,14);
                    dockPointer.transform.localRotation = Quaternion.Euler(0,0,45);
                }
                var label = signs[i] = Label(rect, "Label", names[i], 36, Color.white);
                Place(label.transform, 0, 0, 240, 54);
                InteractionText.Apply(label, i == 3 ? 30 : 36, 240, 1.8f, false);
            }
        }

        private int marketWeather;
        private static int WeatherFlags => (OceanRenderer.Gale ? 1 : 0) | (OceanRenderer.BloodMoon ? 2 : 0) |
            (OceanRenderer.Snowing ? 4 : 0);
        private void UpdateSigns()
        {
            if (!signs[0]) return;
            // The dock has one Set Sail / Join Crew prompt. Keep sea-only
            // station labels off the moored boat until departure.
            bool visible = !motor.HelmInput && !profile.AtHarbor && motor.enabled && !Open && !motor.IsSwimming && !motor.MenuOpen && !inventory.IsOpen;
            var focus = visible ? (int)profile.Focus : -1;
            for (int i = 0; i < signs.Length; i++)
            {
                var sign = signs[i].transform.parent;
                bool show = visible && (i != 4 || Boats.BoatPrefab.AnchorsEnabled && !profile.AtFreeHelm);
                if (sign.gameObject.activeSelf != show) sign.gameObject.SetActive(show);
                if (!show) continue;
                var target = (FishingProfile.Station)(i < 3 ? i : i - 1);
                float height = i == 3 ? .61f : target == FishingProfile.Station.Storage ? .75f : .46f;
                if (sign.parent != profile.Boat.transform) sign.SetParent(profile.Boat.transform, false);
                sign.position = profile.StationPoint(target) + profile.Boat.transform.up * (i == 6 ? (profile.HasVacuum && !profile.VacuumTaken ? .49f : .30f) : height);
                if (i == 6)
                {
                    var vessel = profile.Boat;
                    if (dockTier != vessel.HullTier)
                    {
                        dockStripe.color = dockPointer.color = vessel.DockSignal;
                        dockTier = vessel.HullTier;
                    }
                    sign.position += vessel.transform.forward * .12f;
                    signs[i].text = !profile.HasVacuum || focus != (int)FishingProfile.Station.Vacuum
                        ? "Vacuum" : profile.VacuumTaken ? "E  Return" : "E  Take";
                }
                sign.rotation = motor.View.rotation;
                bool focused = (i < 3 ? i : i - 1) == focus;
                sign.localScale = Vector3.one * (focused ? .00178f : .0016f);
            }
            if (visible)
            {
                if(Boats.BoatPrefab.AnchorsEnabled)UpdateAnchorSign(profile.Boat);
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
            if(stage)
            {
                if(!Open || !ShopOpen || section!=Section.Suits) EndPreview();
                else mannequin.Rotate(Vector3.up,Time.unscaledDeltaTime*32);
            }
            foreach (var popup in xpLabels)
            {
                var xp = popup.label;
                if (!xp || !xp.gameObject.activeSelf) continue;
                float t = Mathf.Clamp01((Time.unscaledTime - popup.start) / 1.65f);
                xp.transform.parent.SetPositionAndRotation(popup.origin + Vector3.up * (.48f * t), motor.View.rotation);
                xp.color = Color.Lerp(Gold, Color.clear, Mathf.InverseLerp(.65f, 1, t));
                if (motor.HelmInput || t >= 1) xp.gameObject.SetActive(false);
            }
            UpdateSigns();
            if (Open && (!motor.enabled || (shipyard ? !profile.CanRefit : market && !profile.Near(station)))) Close();
            if (Open && ShopOpen && deck && page == 1 && Time.unscaledTime >= nextBellReadout)
            {
                nextBellReadout = Time.unscaledTime + .2f;
                RefreshBell();
            }
            // A guest sees the saved choice when the owning profile update arrives.
            if (Open && ShopOpen && section == Section.Suits && showingHints != profile.HuntHints)
                RefreshSuitRequirement();
            if (Open && market && (shownRevision != StorageRevision ||
                !ShopOpen && !StorageOpen && marketNotice!=null && Time.unscaledTime>=marketNoticeUntil ||
                !ShopOpen && !StorageOpen && (marketWeather != WeatherFlags || DemandChanged)))
                Refresh();
            if (Open && !market && marketWeather != WeatherFlags)
            {
                marketWeather = WeatherFlags;
                Refresh();
            }
            if (hideAt > 0 && Time.time > hideAt)
            {
                discovery.transform.parent.gameObject.SetActive(false);
                hideAt = 0;
            }
            bool located = vitals.HeadUnderwater || motor.IsSwimming || motor.Aboard || profile.InCabin;
            var instruments = inventory.HUD ? inventory.HUD.Instruments : null;
            var tag = region.transform.parent.gameObject;
            bool legacy = located && instruments == null;
            if (legacy != tag.activeSelf) tag.SetActive(legacy);
            instruments?.Locate(located);
            if (located && Time.unscaledTime >= nextRegion)
            {
                nextRegion = Time.unscaledTime + .15f;
                Seafloor.Location(profile.transform.position, out string biome, out string province);
                float stress = profile.Stress;
                string info = profile.OverLimit ? "MASK CRACKING! SWIM UP!" : stress > .04f
                    ? (stress > .98f ? "Pressure limit" : "High pressure") + $"  {profile.DepthLimit:0.#} m"
                    : DiveRegion();
                if (instruments != null)
                    instruments.Position(biome, province, info, profile.OverLimit || stress > .04f);
                else
                {
                    region.color = Color.Lerp(Color.white, new Color(1,.39f,.18f), stress);
                    region.text = biome + "   ·   " + info;
                }
            }
        }

        private readonly List<Seafloor.Site> echoes = new();
        private float nextPing;
        private Vector3 cachePosition;
        private string cacheKey;
        private bool pearlEcho;

        private string SonarReading()
        {
            var ocean = OceanRenderer.Active;
            if (profile.Expedition.sonar == 0 || !ocean || !ocean.HasFloor || !DiscoveryCatalog.Current) return null;
            Vector3 eye = profile.transform.position;
            float range = profile.Stat(Gear.Sonar);
            if (Time.unscaledTime >= nextPing)
            {
                nextPing = Time.unscaledTime + 2;
                echoes.Clear();
                cacheKey = null;
                Seafloor.Nearby(ocean, eye, range, echoes, MermaidCourt.Radius);
                float best = range * range;
                foreach (var site in echoes)
                {
                    if (site.tier > profile.Suit.tier || !profile.CanReach(site.position) ||
                        site.depth > profile.DepthLimit || profile.Surveyed(site.Key)) continue;
                    bool sealedCourt=MermaidCourt.IsCastle(site) && !profile.CourtOpen(site.Key);
                    int count=sealedCourt ? MermaidCourt.PearlCount : site.entry.interactions.Length;
                    for (int i = 0; i < count; i++)
                    {
                        string key=sealedCourt ? MermaidCourt.PearlKey(site.Key,i) : site.Key;
                        if(sealedCourt && profile.Surveyed(key))continue;
                        Vector3 point = sealedCourt ? MermaidCourt.Gem(MermaidCourt.Shell(site,i)) : site.Point(i) + Vector3.up * .46f;
                        float distance = (point - eye).sqrMagnitude;
                        if (distance >= best || !profile.CanReach(point)) continue;
                        cachePosition = point;
                        cacheKey = key;
                        pearlEcho = sealedCourt;
                        best = distance;
                    }
                }
            }
            // Share the region label with shelf guidance. Pressure alerts always win.
            if (cacheKey == null || Time.unscaledTime % 6 > 4 || profile.Surveyed(cacheKey) ||
                !profile.CanReach(cachePosition)) return null;
            Vector3 delta = cachePosition - eye;
            if (delta.sqrMagnitude > range * range) return null;
            Vector3 flat = Vector3.ProjectOnPlane(delta, Vector3.up);
            float turn = Vector3.SignedAngle(profile.transform.forward, flat, Vector3.up);
            string direction = Mathf.Abs(turn) > 150 ? "behind" : Mathf.Abs(turn) < 15 ? "ahead" : turn < 0 ? "left" : "right";
            string vertical = Mathf.Abs(delta.y) < 2 ? "" : delta.y > 0 ? " up" : " down";
            return $"{(pearlEcho ? "Siren Pearl" : "Cache")} {delta.magnitude:0}m {direction}{vertical}";
        }

        private float nextRegion;
        private string DiveRegion()
        {
            if (motor.IsSwimming && WinterLead.Guide(motor.View) is string ice)
            {
                if(!profile.Jammed && vitals.HeadUnderwater && WinterLead.Overhead(motor.View.position) &&
                    profile.IceBearing?.Invoke() is string path)return path;
                return ice;
            }
            if (profile.Jammed) return "Gear restarting";
            if (profile.StrangeEcho!=null) return profile.StrangeEcho;
            if (profile.TideReading!=null) return profile.TideReading;
            if(profile.VaultBearing?.Invoke() is string reading)return reading;
            if (motor.Aboard && profile.TryPassage(out var site, out int distance) && distance<=FishingProfile.DropLead)
            {
                float floor = site.y - Seafloor.Height(site);
                return $"Dive site   ·   ~{floor:0} m deep";
            }
            string ping = SonarReading();
            if (ping != null) return ping;
            if (profile.NearbySite != null) return profile.NearbySite + "   ·   Find the glowing chest";
            string heading = Seafloor.Heading(profile.transform);
            if(OceanRenderer.BloodMoon)return (OceanRenderer.Gale?"Blood Moon  ×2.4":"Blood Moon  ×1.85")+"  ·  "+heading;
            return OceanRenderer.Gale ? OceanRenderer.Active.StormTitle + "   ·   " + heading : heading;
        }

        private bool shipyard;
        public void Show(bool sell) => ShowStation(sell,false);
        internal void ShowShipyard() => ShowStation(true,true);
        private void ShowStation(bool sell,bool refit)
        {
            if ((refit ? !profile.CanRefit : sell && !CanTrade) || (!stationMenu && !CreateStationMenu())) return;
            shipyard=refit;
            if (inventory.IsOpen) inventory.SetOpen(false);
            Open = true;
            market = sell;
            darkroom=-1;
            if (!sell) profile.GuideRequest(FishingProfile.Lesson.Journal);
            else if (profile.Focus == FishingProfile.Station.Gear) profile.GuideRequest(FishingProfile.Lesson.Gear);
            inventory.MenuOpen = true;
            motor.SetMenuOpen(true);
            page = 0;
            var hud = panel.GetComponentInParent<Canvas>(true);
            if (hud && hud.enabled)
            {
                hiddenHud = hud;
                hud.enabled = false;
            }
            Visible(view, true);
            bool ranks=sell && profile.Focus==FishingProfile.Station.Gear && profile.ShowRanks;
            Visible(Find<UI.VisualElement>("rank-lesson"),ranks);
            if(ranks) profile.GuideRequest(FishingProfile.Lesson.Ranks);
            view.EnableInClassList("journal", !sell);
            marketNotice=null;
            if(sell)station=refit?FishingProfile.Station.Gear:profile.Focus;
            bool selling=sell && station==FishingProfile.Station.Market;
            view.EnableInClassList("fish-market",selling);
            Visible(Find<UI.Button>("keep-all"),selling);
            view.EnableInClassList("outfitter", ShopOpen);
            if(!HasMap)showingMap=false;
            for(int i=0;i<journalTabs.Count;i++) Visible(journalTabs[i],!sell && (i!=5 || totalClues>0 || CutCount>0) && (i!=6 || HasMap));
            foreach (var row in listings)
            {
                Visible(row.action, sell);
                Visible(row.keep,selling);
                row.icon.tintColor = Color.white;
            }
            if (sell)
            {
                section = refit ? Section.Hull : StorageOpen ? Section.Withdraw : Section.DiveGear;
                if(refit)page=Mathf.Min(Boats.BoatPrefab.HullCount-1,profile.Boat.HullTier);
                Caption("heading").text = ShopOpen ? "UPGRADE <color=#FFC375>SHOP</color>" :
                    StorageOpen ? "BOAT <color=#FFC375>STORAGE</color>" : "FISH <color=#FFC375>MARKET</color>";
                Caption("left-key").text = ShopOpen ? "DIVER LEVEL" : StorageOpen ? "VACUUM" : "FISH IN PACK";
                Caption("right-key").text = StorageOpen ? "STORAGE" : "MONEY";
                Visible(Find<UI.VisualElement>("sections"), ShopOpen || StorageOpen);
                Visible(Find<UI.VisualElement>("totals"), !ShopOpen && !StorageOpen);
                Visible(Find<UI.Button>("sell-all"), !ShopOpen && !StorageOpen);
                for (int i = 0; i < tabs.Count; i++)
                    Visible(tabs[i], refit ? i==(int)Section.Hull : StorageOpen ? i >= (int)Section.Deposit : i < (int)Section.Deposit);
            }
            else
            {
                foreach (var tab in tabs) Visible(tab, false);
                Visible(Find<UI.VisualElement>("sections"), true);
                Visible(Find<UI.VisualElement>("totals"), false);
                Visible(Find<UI.VisualElement>("preview"), false);
                Visible(Find<UI.Button>("sell-all"), false);
                Caption("heading").text = "DIVE <color=#FFC375>JOURNAL</color>";
                Caption("right-key").text = "MONEY";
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

        // Rows include vacuum storage. Recheck the shown specimen before moving
        // anything so a stale click cannot keep or sell the next fish in its place.
        private bool CurrentCatch(int n)
        {
            if(!market || ShopOpen || StorageOpen || (uint)n>=catches.Count || shownRevision!=StorageRevision)return false;
            var entry=catches[n];
            if(entry.slot==FishingProfile.HoldSlot)
            {
                var cargo=profile.Cargo.contents;
                return (uint)entry.index<cargo.Count && cargo[entry.index].item==entry.item.ItemId &&
                    cargo[entry.index].fish.Equals(entry.fish);
            }
            if((uint)entry.slot>=inventory.Slots.Count)return false;
            var slot=inventory.Slots[entry.slot];
            return slot.Item==entry.item && (uint)entry.index<slot.Catches.Count && slot.Catches[entry.index].Equals(entry.fish);
        }

        private void Keep(int row)
        {
            if(!market || ShopOpen || StorageOpen || shownRevision!=StorageRevision)return;
            int n=page*listings.Length+row;
            if(row<0)
            {
                if(catches.Count==0)return;
                for(int j=0;j<catches.Count;j++)if(!CurrentCatch(j)){Refresh();return;}
            }
            else if(!CurrentCatch(n))return;
            int slot=row<0?-1:catches[n].slot;
            int index=row<0?-1:catches[n].index;
            if(profile.OnlineKeep!=null){profile.OnlineKeep(slot,index);return;}
            var message=profile.KeepCatch(slot,index);
            Refresh();
            ShowPurchaseFeedback(message);
        }

        private void Sell(int row)
        {
            if(!market || ShopOpen || StorageOpen)return;
            int n=page*listings.Length+row;
            string expected=row<0?bulkQuote:visibleQuotes.TryGetValue(n,out string one)?one:null;
            bool valid=!DemandChanged && !string.IsNullOrEmpty(expected) && shownRevision==StorageRevision;
            if(row<0)
            {
                for(int j=0;valid && j<catches.Count;j++)valid=CurrentCatch(j);
            }
            else valid&=CurrentCatch(n);
            if(valid)
            {
                int slot=row<0?-1:catches[n].slot;
                int index=row<0?-1:catches[n].index;
                marketNotice=null;
                if(profile.OnlineSell!=null){profile.OnlineSell(slot,index,expected);return;}
                valid=profile.SettleQuote(slot,index,expected)>0;
            }
            if(!valid)ShowPurchaseFeedback("Quote refreshed. Review the catch and price before selling.");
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
            if (!ok) ShowPurchaseFeedback("Check your space, money and gear.");
        }

        private void Transfer(int row)
        {
            int n = page * rows.Length + row;
            if (n < cargoRows.Count && shownRevision == StorageRevision)
                CargoAction(deposit ? "deposit" : "withdraw", cargoRows[n]);
        }

        private void Refresh()
        {
            Find<UI.VisualElement>("preview").parent.EnableInClassList("with-suit-requirements", false);
            Visible(chart,false);
            Visible(exposure,false);
            Visible(Caption("reef-tokens"), ShopOpen);
            Caption("reef-tokens").text = $"{profile.Expedition.marks:N0} Reef Tokens";
            if (!market) { if (Open) RefreshJournal(); return; }
            shownRevision = StorageRevision;
            note.RemoveFromClassList("feedback");
            for (int i = 0; i < tabs.Count; i++)
                tabs[i].EnableInClassList("active", i == (int)section);
            view.EnableInClassList("suits-open", ShopOpen && section == Section.Suits);
            bool preview = ShopOpen && (section == Section.Suits || section == Section.Hull);
            Find<UI.Button>("prev").text=section==Section.Suits?"◀":"Previous";
            Find<UI.Button>("next").text=section==Section.Suits?"▶":"Next";
            Visible(Find<UI.VisualElement>("preview"), preview);
            Visible(Find<UI.VisualElement>("items"), !preview);
            Visible(Caption("nothing"), false);
            Visible(Find<UI.VisualElement>("pages"), false);
            Caption("right-value").text = StorageOpen ? StorageCount : balance.text;
            if (StorageOpen && section == Section.Brew) RefreshBrews();
            else if (StorageOpen && section == Section.Craft) RefreshCraft();
            else if (StorageOpen && section == Section.Treasures) RefreshTreasures();
            else if (StorageOpen) RefreshStorage();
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

        private void RefreshCraft()
        {
            var e=profile.Expedition;
            Caption("left-value").text = $"{profile.VacuumCount} / {profile.VacuumLimit}";
            ShowPage(FishingProfile.Weapons.Length,"");
            note.text = $"Collected   ·   {e.airLeaf} air leaves   ·   {e.shadeBud} shade buds     /     Pick plants by the ruins.";
            for(int i=0;i<listings.Length;i++)
            {
                int slot=page*listings.Length+i;
                if(slot>=FishingProfile.Weapons.Length) break;
                var recipe=FishingProfile.Weapons[slot];
                bool made=profile.Crafted(slot);
                string gate=profile.FieldGate(slot+4);
                string detail=made?"Active":profile.FieldRank(slot+4)>0?"Keeps upgrades":"New weapon";
                string price=made?"Permanent":$"{recipe.leaves} leaves + {recipe.buds} buds";
                var row=listings[i];
                row.Set(ItemDefinition.ForgedIcon(slot),recipe.name,
                    $"{gate??detail}   ·   {recipe.effect}",price,
                    made?"Forged":gate!=null?"Locked":"Craft",profile.CanCraft(slot));
                row.icon.tintColor=Color.white;
            }
        }

        private void RefreshTreasures()
        {
            var e=profile.Expedition;
            Caption("left-value").text = $"{profile.VacuumCount} / {profile.VacuumLimit}";
            var finds=FishingProfile.Treasures;
            ShowPage(finds.Length,"");
            note.text = e.hoards>=finds.Length ? "All rewards earned. More chests still give money and plants." :
                $"Rewards   {e.hoards}/{finds.Length}   ·   " + (ChestChart ? "Follow the gold arrow on the map in [J]." :
                "Defeat the guards and take the map upstairs.");
            for(int i=0;i<listings.Length;i++)
            {
                int slot=page*listings.Length+i;
                if(slot>=finds.Length)break;
                var find=finds[slot];
                bool found=e.hoards>slot;
                var row=listings[i];
                row.Set(null,find.title,find.benefit,$"Chest {slot+1}",found?"Earned":slot==e.hoards?(ChestChart?"Available":"Next"):"Locked",false);
                row.icon.image=Resources.Load<Texture2D>("GuardianLoot/"+find.icon+"Icon");
                row.icon.tintColor=Color.white;
            }
        }

        private void RefreshBrews()
        {
            var e=profile.Expedition;
            Caption("left-value").text = $"{profile.VacuumCount} / {profile.VacuumLimit}";
            ShowPage(2, "");
            note.text = "Pick glowing plants by the ruins. Each drink works once.";
            listings[0].icon.tintColor=listings[1].icon.tintColor=Color.white;
            listings[0].Set(null,"Second wind",$"At 30% air, get {profile.AirRestorePercent}% air back.",$"Air leaves  {e.airLeaf}/2",
                e.airDose ? "Ready" : "Brew",profile.CanBrew(0));
            listings[1].Set(null,"Ink veil","Make a shark stop chasing you.",$"Shade buds  {e.shadeBud}/2",
                e.inkDose ? "Ready" : "Brew",profile.CanBrew(1));
            listings[0].icon.image=Resources.Load<Texture2D>("Nacre/AirleafIcon");
            listings[1].icon.image=Resources.Load<Texture2D>("Nacre/ShadebudIcon");
        }

        private void RefreshStorage()
        {
            var cargo = profile.Cargo.contents;
            cargoRows.Clear();
            for (int i = 0; i < (deposit ? inventory.Slots.Count : cargo.Count); i++)
                if (!deposit || (!inventory.Slots[i].IsEmpty && inventory.Slots[i].Item.CanLeavePack)) cargoRows.Add(i);
            Caption("left-value").text = $"{profile.VacuumCount} / {profile.VacuumLimit}";
            ShowPage(cargoRows.Count, deposit ? "No items to store. Gear and pouch kits stay with you." :
                "Your storage is empty. Choose Deposit to store an item.");
            bool full = deposit && profile.CargoCount >= profile.CargoLimit;
            note.text = full ? "Storage is full. Take something out." :
                profile.Cargo.legacyCount > 0 ? "Sell older catches at the fish market." :
                deposit ? "Put one item in boat storage." : "Take one item back to your backpack.";
            for (int i = 0; i < listings.Length; i++)
            {
                int n = page * listings.Length + i;
                if (n >= cargoRows.Count) break;
                int index = cargoRows[n];
                var slot = deposit ? inventory.Slots[index] : null;
                var item = deposit ? slot.Item : profile.Boat.Resolve(cargo[index].item);
                string info = deposit ? $"Backpack   ×{slot.Quantity}" : cargo[index].vacuum ? "Vacuum catch" : "Personal storage";
                string value = "";
                var portrait = item ? item.Icon : null;
                if (item && item.IsFish)
                {
                    var fish = deposit ? slot.HeldCatch : cargo[index].fish;
                    if (deposit) info = "Backpack";
                    portrait = fish.Portrait(item);
                    value = $"${fish.SalePrice:N0}";
                    info += $"   ·   {fish.MarketGrade(item)}   ·   {fish.length * 100:F0} cm long";
                }
                listings[i].Set(portrait, item ? item.DisplayName : "Unavailable", info, value,
                    deposit ? "Store" : "Take", item && !full);
            }
        }

        private void RefreshMarket()
        {
            catches.Clear();
            visibleQuotes.Clear();
            displayedBuyer=profile.Bid;
            var quote=profile.Quote(-1,-1);
            bulkQuote=quote.ticket;
            int chill=profile.Boat.ChillLevel;
            for(int k=0;k<inventory.Slots.Count;k++)
            {
                var slot=inventory.Slots[k];
                for(int j=0;j<slot.Catches.Count;j++)
                {
                    var fish=slot.Catches[j];
                    catches.Add((k,j,slot.Item,fish));

                }
            }
            int packCount=catches.Count;
            var hold=profile.Cargo.contents;
            for(int j=0;j<hold.Count;j++)
            {
                var item=profile.Boat.Resolve(hold[j].item);
                if(item && item.IsFish && hold[j].fish.SalePrice>0)
                    catches.Add((FishingProfile.HoldSlot,j,item,hold[j].fish));
            }
            long stored=quote.Chilled(chill);
            Caption("left-value").text = $"{packCount} / {inventory.FishCapacity}";
            Caption("pack-value").text = $"Backpack   <b>${quote.packValue:N0}</b>";
            Caption("hold-value").text = $"Boat storage   <b>${stored:N0}</b>";
            Find<UI.Button>("keep-all").SetEnabled(catches.Count>0);
            var all = Find<UI.Button>("sell-all");
            all.SetEnabled(bulkQuote!=null);
            all.text = $"Sell All    ${quote.Total(chill):N0}";
            ShowPage(catches.Count, stored > 0 ? "Use Sell All to sell older, unlisted catches." :
                "No fish for sale. Kept fish are safe in your collection.");
            marketWeather = WeatherFlags;
            if(Time.unscaledTime>=marketNoticeUntil)marketNotice=null;
            string extras=quote.bonus>0?$"   /   Bulk bonus +${quote.bonus:N0}":"";
            note.text=marketNotice??(quote.invalid?"Repeated specimen ID. Sale paused to protect your collection.":
                displayedBuyer.Notice+extras+(profile.ShowOrders?"\n"+profile.OrderNote:""));
            note.EnableInClassList("feedback",marketNotice!=null);
            for(int j=0;j<listings.Length;j++)
            {
                int n=page*listings.Length+j;
                if(n>=catches.Count)break;
                var (slot,index,item,fish)=catches[n];
                bool cargo=slot==FishingProfile.HoldSlot;
                var one=profile.Quote(slot,index);
                visibleQuotes[n]=one.ticket;
                string source=cargo?(chill>0?$"Boat +{chill*5}%":"Boat"):"Pack";
                int ordinary=item.Price(fish.length,fish.depth);
                long effect=fish.SalePrice-(long)ordinary;
                string change=effect==0?"":effect>0?$" +${effect:N0}":$" −${-effect:N0}";
                string demand=one.bonus>0?$"   ·   Bid +{displayedBuyer.Bonus}%":"";
                listings[j].Set(fish.Portrait(item),item.DisplayName+$"   ·   {fish.length*100:0} cm   ·   {fish.depth:0.#} m",
                    $"{source}   ·   ${ordinary:N0}{change}   ·   {fish.MarketGrade(item)}{demand}",
                    $"${one.Total(chill):N0}","Sell",one.ticket!=null);
            }
        }

        private readonly Dictionary<string, int> discoveryOrder = new();
        private int JournalStep() => !market && !showingSites && !showingGiants && !showingHunts && !showingClues &&
            UnityEngine.InputSystem.Keyboard.current?.shiftKey.isPressed == true ? 10 : 1;

        private void RefreshJournal()
        {
            note.RemoveFromClassList("feedback");
            foreach(var item in listings)Visible(item.action,false);
            int tab = showingMap && HasMap ? 6 : showingClues ? 5 : showingHunts ? 4 : showingGiants ? 3 : showingSites ? 2 : caughtOnly ? 1 : 0;
            for (int i = 0; i < journalTabs.Count; i++) journalTabs[i].EnableInClassList("active", i == tab);
            Caption("right-value").text = balance.text;
            Caption("left-key").text = showingSites ? "PLACES FOUND" : "FISH FOUND";
            if(tab==6)
            {
                ShowPage(0,"");
                Visible(Caption("nothing"),false);
                Visible(chart,true);
                Vector3? entry=profile.PetrelTarget?.Invoke();
                bool chest=ChestChart && !(petrelFirst && entry.HasValue);
                var target=chest?profile.Expedition.chartPoint:entry.Value;
                chart.Plot(profile.transform,target,chest?"Royal chest":"Petrel entrance");
                Caption("left-key").text="RANGE";
                Caption("left-value").text=$"{Vector3.Distance(profile.transform.position,target):0} m";
                note.text=(chest?"Follow the gold arrow. Press [E] to open the chest.":"Swim north under the arch. Turn back south to leave.")+
                    (BothCharts?(chest?"\nSelect Map again for the Petrel.":"\nSelect Map again for the royal chest."):"");
                return;
            }
            if (showingClues)
            {
                int cut=CutCount;
                Caption("left-key").text="CLUES FOUND";
                int archiveTotal=(CutEvidence!=0 || LooseFilm!=0?5:0)+(HasRelief?1:0)+(ArchiveBook.sounding==127?1:0);
                Caption("left-value").text=$"{evidence.Count-storyTiers.Count+cut} / {totalClues+archiveTotal}";
                if(CanInspect(darkroom))
                {
                    ShowPage(0,"");
                    Visible(Caption("nothing"),false);
                    exposure.image=PlateImage(darkroom);
                    Visible(exposure,true);
                    note.text=(darkroom switch
                    {
                        MineFrame=>"Gannet   /   08   ·   Follow the diamond lamps to the last cart.",
                        WreckFrame=>"Petrel   /   12   ·   What drew the diver’s gaze above the wheel?",
                        _=>"Morrow   /   17   ·   Count the eyes inside the first arch."
                    })+" Press the image to return.";
                    return;
                }
                ShowPage(evidence.Count+cut,"Stop the boat. Use the radio. Dive to the signal.");
                note.text=FrameCount==3?"Three cameras. One suit. Who moved it from the safe to the cave?":
                    FrameCount!=0?$"The last photograph   ·   {FrameCount} of 3   ·   Check Exploration for the next lens.":
                    HasRelief?"Oriel   ·   Read in rising pearl order.":CutEvidence!=0?"Morrow Cut   ·   "+HarborLog.Bits(CutEvidence)+" of 3 recovered":"Follow the signal. Find both clues.";
                for(int i=0;i<listings.Length;i++)
                {
                    int index=evidence.Count-1-page*listings.Length-i+cut;
                    if(index<0)break;
                    var row=listings[i];
                    if(index>=evidence.Count)
                    {
                        int plate=PlateAt(page*listings.Length+i);
                        if(plate is 3 or 4)
                        {
                            if(plate==4)row.Set(null,"Sun glass","A star set in the seabed. Six valves still hum.","Pit","",false);
                            else row.Set(null,"Tide rubbings",ArchiveBook.OrielPage,"Oriel","",false);
                            Visible(row.action,false);
                            row.icon.tintColor=Color.white;
                            row.icon.image=Resources.Load<Texture2D>("LastSignal/LetterColor");
                            continue;
                        }
                        var (title,text,site)=plate switch
                        {
                            MineFrame=>("Frame 08","The cart was still loaded when the flash went off.","Gannet"),
                            WreckFrame=>("Frame 12","Someone sat beside the locked hatch.","Petrel"),
                            CutFrame=>("Frame 17","A final exposure from inside the cut.","Morrow"),
                            1=>("Shared pulse","Three eyes closed at once. A flash came from the far rib.","Morrow"),
                            _=>("Cuff label","Inspection complete. No air line fitted.","Morrow")
                        };
                        bool inspect=CanInspect(plate);
                        row.Set(null,title,text,site,inspect?"Inspect":"",inspect);
                        Visible(row.action,inspect);
                        row.icon.tintColor=Color.white;
                        row.icon.image=PlateImage(plate);
                        continue;
                    }
                    var clue=evidence[index];
                    row.icon.tintColor=Color.white;
                    bool canPlay=index>=evidence.Count-storyTiers.Count;
                    row.Set(null,clue.name,clue.text,clue.site,canPlay?"Replay":"",canPlay);
                    Visible(row.action,canPlay);
                    row.icon.image=Resources.Load<Texture2D>("LastSignal/"+(index%2==0?"ChartColor":"LetterColor"));
                }
                return;
            }
            if (showingHunts) { RefreshHunts(); return; }
            if (showingGiants) { RefreshGiants(); return; }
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
            int count = caughtOnly ? known : species.Count;
            ShowPage(count, "Catch a fish to start your collection.");
            Caption("left-value").text = $"{known} / {species.Count}";
            marketWeather = WeatherFlags;
            note.text = profile.ShowOrders ? profile.OrderNote : $"Reef Tokens   {profile.Expedition.marks}";
            for (int i = 0; i < listings.Length && page * listings.Length + i < count; i++)
            {
                var item = species[page * listings.Length + i];
                var record = profile.Find(item);
                bool seen = record != null;
                var row = listings[i];
                row.icon.tintColor = seen ? Color.white : new Color32(113, 147, 160, 210);
                row.Set(item.Icon, seen ? item.DisplayName : "Undiscovered",
                    seen ? $"{record.caught} caught    /    Longest {record.longest * 100:F0} cm    /    First catch {record.firstDepth:F1} m deep"
                         : Habitat(item), seen ? item.Rarity.ToString() : "", "", false);
            }
        }

        private void RefreshHunts()
        {
            var hunts = LegendHunt.All;
            ShowPage(hunts.Length, "No hunts yet.");
            int completed = 0;
            foreach (var h in hunts)
                if (h.Count(profile.Relics) >= h.required) completed++;
            Caption("left-key").text = "HUNTS COMPLETE";
            Caption("left-value").text = $"{completed} / {hunts.Length}";
            note.text = "Swim close to pick it up. Hide in blue kelp. Turn on hints in Suits.";
            for (int i = 0; i < listings.Length && page * listings.Length + i < hunts.Length; i++)
            {
                var h = hunts[page * listings.Length + i];
                int recovered = h.Count(profile.Relics);
                string status = recovered >= h.required ? "Complete" :
                    h == profile.RelicHunt ? (profile.HuntHints ? "Tracking" : $"For {profile.NextSuit.displayName}") :
                    profile.CanHunt(h) ? "Optional" : $"Suit {h.tier-1} needed";
                var row = listings[i];
                row.icon.tintColor = Color.white;
                row.Set(h.Specimen, $"{h.name}  ·  {status}",
                    $"{h.relic}  ·  {h.Territory}  ·  about {h.depth:0} m deep",
                    $"{recovered} / {h.required}", "", false, recovered, h.required);
            }
        }

        private void RefreshGiants()
        {
            if (!giants) giants = ColossusCatalog.Load();
            ShowPage(giants.Journal.Length,"No giants yet.");
            Caption("left-key").text = "GIANTS SEEN";
            Caption("left-value").text = $"{profile.Giants.Count} / {giants.Journal.Length}";
            note.text = "Swim next to a giant. Watch it to add it here.";
            for (int i=0; i<listings.Length && page*listings.Length+i<giants.Journal.Length; i++)
            {
                var species = giants.Journal[page*listings.Length+i];
                bool seen = profile.HasSeen(species.id);
                var row = listings[i];
                row.icon.tintColor = seen ? (species.pattern>0 ? Color.Lerp(Color.white,species.crest,.42f) : Color.white) : new Color32(33,65,82,215);
                row.Set(species.Portrait,seen ? species.title : "Not found yet",
                    seen ? species.fieldNote : string.Join("  ·  ",species.biomes),
                    seen ? "Recorded" : $"${species.reward:N0}", "", false);
            }
        }

        private void RefreshSites()
        {
            var entries = DiscoveryCatalog.Current.entries;
            ShowPage(entries.Length, "No places yet.");
            Caption("left-value").text = $"{profile.Surveys.Count} / {entries.Length}";
            note.text = "Beat two guards on each floor. Swim up through the gold rings.";
            if(OceanRenderer.Active && profile.ChartActive(OceanRenderer.Active.FloorSeed))
            {
                var point=profile.Expedition.chartPoint;
                var delta=point-profile.transform.position;
                note.text=$"Treasure map   ×   {Mathf.Abs(delta.x):0} m {(delta.x<0?"west":"east")}   ·   {Mathf.Abs(delta.z):0} m {(delta.z<0?"south":"north")}   ·   {OceanRenderer.Active.Settings.waterLevel-point.y:0} m deep";
            }
            for (int i = 0; i < listings.Length && page * listings.Length + i < entries.Length; i++)
            {
                var site = entries[page * listings.Length + i];
                var record = profile.Surveys.Find(s => s.id == site.id);
                var row = listings[i];
                row.icon.tintColor = record == null ? new Color32(113, 147, 160, 210) : Color.white;
                row.Set(site.icon, record == null ? "Uncharted" : site.title,
                    record == null ? string.Join("  ·  ",site.biomes) : $"{site.journal}   {record.artifact}",
                    record == null ? $"{site.minimumDepth:0} m deep" : $"×{record.count}   {record.depth:0} m deep", "", false);
            }
        }

        private string Habitat(ItemDefinition item)
        {
            if (item.SpeciesNumber > 0 && BiomeCatalog.Current)
            {
                int band = PelagicCatalog.Band(item.SpeciesNumber-1);
                var levels = BiomeCatalog.Current.levels;
                if (band < levels.Length) return $"{levels[band].title}    /    From {levels[band].minDepth:0} m deep";
            }
            foreach (var zone in school.Zones)
                foreach (var group in zone.populations)
                    if (group.species == item) return $"{zone.name}    /    From {zone.startsAt:0} m deep";
            return "";
        }
    }
}
