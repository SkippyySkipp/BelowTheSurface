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

        [System.Serializable]
        private struct NetUpgrade
        {
            public string label;
            public Sprite icon;
            public GameObject model;
        }

        [Tooltip("Fishing net upgrades in purchase order. Level zero uses the base item.")]
        [SerializeField] private NetUpgrade[] netUpgrades;

        internal bool IsNet => itemId == "fishing_net";

        // The definition is shared by all divers. Resolve visuals per owner without changing the item.
        private NetUpgrade Upgrade(int level) =>
            IsNet && level > 0 && netUpgrades is { Length: > 0 }
                ? netUpgrades[Mathf.Min(level, netUpgrades.Length) - 1] : default;

        internal string NameAt(int netLevel) => Upgrade(netLevel).label ?? displayName;
        internal Sprite IconAt(int netLevel)
        {
            var sprite = Upgrade(netLevel).icon;
            return sprite ? sprite : Icon;
        }

        public GameObject HeldModel => heldModel;
        internal int SpeciesNumber { get; private set; }
        internal bool HasModel => SpeciesNumber > 0 || heldModel;
        internal GameObject SpawnModel(Transform parent, int netLevel = 0)
        {
            if (SpeciesNumber > 0) return Ocean.PelagicBody.Create(SpeciesNumber, parent);
            var model = Upgrade(netLevel).model;
            return Instantiate(model ? model : heldModel, parent, false);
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
        public bool IsFood => useEffect == ItemUseEffect.FishFood;
        private static readonly ItemDefinition[] foods = new ItemDefinition[3];

        // Stable IDs let saves, boat cargo and network slots share the same definitions.
        internal static ItemDefinition Food(int tier)
        {
            if (foods[tier]) return foods[tier];
            var item = CreateInstance<ItemDefinition>();
            string label = tier == 0 ? "Flakes" : tier == 1 ? "Krill pellets" : "Squid chum";
            float speed = tier == 0 ? 1f : tier == 1 ? 1.5f : 2.5f;
            item.Configure("fish_food_" + tier, label, $"Attracts nearby fish at {speed:0.#}x speed", 3,
                ItemUseEffect.FishFood, speed);
            var tint = tier == 0 ? Color.cyan : tier == 1 ? Color.yellow : new Color(1f,.45f,.35f);
            var texture = new Texture2D(9, 9, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var bag = new[] { ".#######.", "..ooooo..", ".#######.", ".##o####.", ".####o##.", ".#o#####.", ".###o###.", ".#######.", ".ooooooo." };
            for (int y = 0; y < 9; y++)
                for (int x = 0; x < 9; x++)
                    texture.SetPixel(x, 8-y, bag[y][x] switch { '#' => tint, 'o' => new Color(.15f,.22f,.3f), _ => Color.clear });
            texture.Apply(false, true);
            item.icon = Sprite.Create(texture, new Rect(0,0,9,9), Vector2.one * .5f, 9);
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
                    return Mathf.Max(1, Mathf.RoundToInt(area.catchValue * factor));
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
        public int MaximumStack => maximumStack;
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
