using UnityEngine;

namespace BelowTheSurface.Inventory
{
    public enum FishRarity { Common, Uncommon, Rare, Exceptional }

    public enum ItemUseEffect
    {
        None,
        RestoreHealth,
        RestoreOxygen,
        FishFood
    }

    // Cached equipment and food definitions are recreated on demand when
    // Unity destroys their ScriptableObjects at the end of Play Mode.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    [CreateAssetMenu(menuName = "Below The Surface/Inventory Item", fileName = "NewInventoryItem")]
    public sealed class ItemDefinition : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string itemId = "new_item";
        [SerializeField] private string displayName = "New Item";
        [SerializeField, TextArea] private string description;
        [SerializeField] private Sprite icon;

        [Header("In hand")]
        [SerializeField] private GameObject heldModel;
        [SerializeField] private Vector3 gripOffset;
        [SerializeField] private Vector3 gripAngles;
        [SerializeField, Min(.01f)] private float heldScale = 1f;

        internal const string KnifeId="diving_knife", SpearId="hunting_spear";
        internal byte Weapon => itemId switch { KnifeId=>1, SpearId=>2, _=>0 };
        internal bool IsScooter => itemId=="breakwater_scooter";
        internal bool Permanent => IsNet || Weapon!=0 || IsScooter;
        static ItemDefinition scooter;
        internal static ItemDefinition Scooter
        {
            get
            {
                if(scooter)return scooter;
                var item=CreateInstance<ItemDefinition>();
                item.Configure("breakwater_scooter","Breakwater scooter",
                    "Drag to slots 1–3. Swim forward for thrust. Noise scatters fish. Recharge at home in K.",1,ItemUseEffect.None,0,false);
                var art=Resources.Load<Texture2D>("Haven/BreakwaterIcon");
                if(art)item.icon=Sprite.Create(art,new Rect(0,0,art.width,art.height),Vector2.one*.5f);
                return scooter=item;
            }
        }
        internal static int KitIndex(string id) => System.Array.IndexOf(kitIds,id);
        internal int KitTier => KitIndex(itemId);
        // Field kit stacks mirror the pouch. The separate starter first-aid kit is loose cargo.
        internal bool CanLeavePack => !Permanent && KitTier<0;
        internal bool IsMedical => useEffect==ItemUseEffect.RestoreHealth;
        static readonly ItemDefinition[] pouchItems=new ItemDefinition[4];
        static readonly string[] kitIds={"field_basic","field_improved","field_advanced","field_elite"};

        internal static ItemDefinition FieldKit(int tier,ItemDefinition starter)
        {
            // Copy the authored case and grip. The original 35 HP starter stack
            // stays independent of the four shop tiers on old saves.
            if(pouchItems[tier] && (pouchItems[tier].heldModel || !starter)) return pouchItems[tier];
            var item=starter ? Instantiate(starter) : CreateInstance<ItemDefinition>();
            int amount=FishingProfile.Recovery[tier];
            item.Configure(kitIds[tier],FishingProfile.FieldNames[tier],$"Restores {amount} HP.",2,
                ItemUseEffect.RestoreHealth,amount);
            var art=Resources.Load<Texture2D>("Abyss/Kit"+tier);
            if(art) item.icon=Sprite.Create(art,new Rect(0,0,art.width,art.height),Vector2.one*.5f);
            return pouchItems[tier]=item;
        }
        static readonly ItemDefinition[] weapons=new ItemDefinition[2];

        internal static ItemDefinition FieldWeapon(int index)
        {
            if (weapons[index]) return weapons[index];
            var item=CreateInstance<ItemDefinition>();
            item.Configure(index==0 ? KnifeId : SpearId,FishingProfile.FieldNames[index+4],
                "You keep this. Drag it to slots 1–3 to use it.",1,ItemUseEffect.None,0,false);
            var art=Resources.Load<Texture2D>("Abyss/Kit"+(index+4));
            if (art) item.icon=Sprite.Create(art,new Rect(0,0,art.width,art.height),Vector2.one*.5f);
            return weapons[index]=item;
        }

        internal bool IsNet => itemId == "fishing_net";

        private EquipmentCatalog.Tier Upgrade(int level) =>
            IsNet && level > 0 ? EquipmentCatalog.Get(Gear.Net).At(level) : null;

        internal string NameAt(int netLevel) => Upgrade(netLevel)?.label ?? displayName;
        static readonly Sprite[] forgedIcons=new Sprite[2];
        internal static Sprite ForgedIcon(int recipe)
        {
            if(forgedIcons[recipe]) return forgedIcons[recipe];
            var image=Resources.Load<Texture2D>(recipe==0 ? "Nacre/ShadethornIcon" : "Nacre/AirleafSpearIcon");
            if(!image) return FieldWeapon(recipe).Icon;
            return forgedIcons[recipe]=Sprite.Create(image,new Rect(0,0,image.width,image.height),Vector2.one*.5f);
        }

        internal Sprite IconAt(int netLevel, FishingProfile owner=null)
        {
            if(Weapon!=0 && owner && owner.Crafted(Weapon-1))return ForgedIcon(Weapon-1);
            var sprite = Upgrade(netLevel)?.icon;
            return sprite ? sprite : Icon;
        }

        public GameObject HeldModel => heldModel;
        internal int SpeciesNumber { get; private set; }
        internal bool HasModel => SpeciesNumber > 0 || heldModel;
        internal GameObject SpawnModel(Transform parent, int netLevel = 0)
        {
            if (SpeciesNumber > 0) return Ocean.PelagicBody.Create(SpeciesNumber, parent);
            var model = Upgrade(netLevel)?.model;
            var item=Instantiate(model ? model : heldModel, parent, false);
            // The basic and starter cases already use the original red enamel.
            int tier = KitTier;
            if (tier > 0)
            {
                var paint = Resources.Load<Texture2D>($"Abyss/Kit{tier}Case");
                var glow = Resources.Load<Texture2D>($"Abyss/Kit{tier}Glow");
                var block = new MaterialPropertyBlock();
                foreach (var part in item.GetComponentsInChildren<MeshRenderer>(true))
                {
                    part.GetPropertyBlock(block);
                    block.SetTexture("_BaseMap", paint);
                    block.SetTexture("_MainTex", paint);
                    block.SetTexture("_EmissionMap", glow);
                    part.SetPropertyBlock(block);
                }
            }
            if(IsNet && netLevel>5) Player.PressureTrim.Enhance(item,netLevel);
            return item;
        }

        internal void SetSpecies(int number, FishRarity rank, int price)
        {
            SpeciesNumber = number;
            rarity = rank;
            baseFishPrice = price;
            gripOffset = new Vector3(0,-.085f,-.087f);
            gripAngles = new Vector3(0,-73,0);
            heldScale = .62f;
        }
        public Vector3 GripOffset => gripOffset;
        public Quaternion GripRotation => Quaternion.Euler(gripAngles);
        public float HeldScale => heldScale;

        [Header("Inventory")]
        [SerializeField, Min(1)] private int maximumStack = 1;
        [SerializeField] private bool consumable = true;

        [Header("Use Effect")]
        [SerializeField] private ItemUseEffect useEffect;
        [SerializeField, Min(0f)] private float effectAmount;

        [Header("Fishing")]
        [Tooltip("Price for a 45 cm common specimen at the surface. Zero marks non-fish items.")]
        [SerializeField, Min(0)] private int baseFishPrice;
        [SerializeField] private FishRarity rarity;
        internal int FoodTier { get; private set; }
        public bool IsFood => useEffect == ItemUseEffect.FishFood;
        internal int BaitModel => FoodTier switch { 3 => 1, 4 => 2, 5 => 0, _ => FoodTier };
        internal const int FoodTypes = 6;
        private static readonly ItemDefinition[] foods = new ItemDefinition[FoodTypes];
        internal static float FeedRadius(int tier) => tier switch { 3 => 1.3f, 4 => 1.6f, 5 => 2f, _ => 1f };
        internal static float FeedDuration(int tier) => tier switch { 3 => 1.2f, 4 => 1.5f, 5 => 1.8f, _ => 1f };
        internal static int FeedSuit(int tier) => tier switch { 3 => 3, 4 => 5, 5 => 8, _ => 1 };

        // Stable IDs let saves, boat cargo and network slots share the same definitions.
        internal static ItemDefinition Food(int tier)
        {
            if (foods[tier]) return foods[tier];
            var item = CreateInstance<ItemDefinition>();
            string label = tier switch
            {
                0 => "Flakes", 1 => "Krill pellets", 2 => "Squid chum",
                3 => "Lantern krill mix", 4 => "Premium squid chum", _ => "Abyss expedition bait"
            };
            float speed = tier switch { 0 => 1f, 1 => 1.5f, 2 => 2.5f, 3 => 2.75f, 4 => 3f, _ => 3.5f };
            item.Configure("fish_food_" + tier, label,
                $"{10 * FeedRadius(tier):0} m radius   ·   {10 * FeedDuration(tier):0} s   ·   {speed:0.##}× speed", PlayerInventory.FoodLimit * 4,
                ItemUseEffect.FishFood, speed);
            item.FoodTier = tier;
            var piece = TackleCatalog.Current.food[item.BaitModel];
            item.icon = piece.icon;
            item.heldModel = piece.model;
            item.heldScale = 1f;
            return foods[tier] = item;
        }

        public bool IsFish => baseFishPrice > 0;
        public FishRarity Rarity => rarity;

        public int Price(float lengthMetres, float depthMetres)
        {
            if (!IsFish) return 0;
            float premium = rarity switch
            {
                FishRarity.Uncommon => 1.25f,
                FishRarity.Rare => 1.65f,
                FishRarity.Exceptional => 2.2f,
                _ => 1f
            };
            var catalog = Ocean.BiomeCatalog.Current;
            if (catalog)
            {
                var area = catalog.At(depthMetres);
                if (area.catchValue > 0 && area.fish.Length > 0)
                {
                    var band = area.fish[0];
                    foreach (var zone in area.fish)
                        if (depthMetres >= zone.startsAt) band = zone;
                    // Bound both quality and size. Keep old saved specimens at their recorded price.
                    float size = Mathf.InverseLerp(band.length.x, band.length.y, lengthMetres);
                    float quality = Mathf.InverseLerp(6, 185, baseFishPrice * premium);
                    float end = area.maxDepth > 0 ? area.maxDepth : area.minDepth + 300;
                    float depth = Mathf.InverseLerp(area.minDepth, end, depthMetres);
                    float factor = .80f + .20f * size + .16f * quality + .04f * depth;
                    return Mathf.Max(1, Mathf.RoundToInt(area.catchValue * factor * (1+Mathf.Clamp(depthMetres-500,0,3000)*.00022f)));
                }
            }
            float depthBonus = 1f + Mathf.Min(depthMetres, 300f) * .01f;
            return Mathf.Max(1, Mathf.RoundToInt(baseFishPrice * premium * depthBonus * lengthMetres / .45f));
        }

        public string ItemId => itemId;
        public string DisplayName => displayName;
        public string Description => description;
        public Sprite Icon
        {
            get
            {
                if (!icon && SpeciesNumber > 0) icon = Ocean.PelagicCatalog.Icon(SpeciesNumber-1);
                return icon;
            }
        }
        // Authored and generated fish share definitions, but each catch is a distinct item.
        public int MaximumStack => IsFish ? 1 : maximumStack;
        public bool Consumable => consumable;
        public ItemUseEffect UseEffect => useEffect;
        public float EffectAmount => effectAmount;

        public void Configure(string id, string label, string details, int stackSize,
            ItemUseEffect effect, float amount, bool isConsumable = true)
        {
            itemId = id;
            displayName = label;
            description = details;
            maximumStack = Mathf.Max(1, stackSize);
            useEffect = effect;
            effectAmount = Mathf.Max(0f, amount);
            consumable = isConsumable;
        }
    }
}
