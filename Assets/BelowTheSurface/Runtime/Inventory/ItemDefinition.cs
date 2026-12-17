using UnityEngine;

namespace BelowTheSurface.Inventory
{
    public enum FishRarity { Common, Uncommon, Rare, Exceptional }

    public enum ItemUseEffect
    {
        None,
        RestoreHealth,
        RestoreOxygen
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

        public GameObject HeldModel => heldModel;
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
            float depthBonus = 1f + Mathf.Min(depthMetres, 300f) * .01f;
            return Mathf.Max(1, Mathf.RoundToInt(baseFishPrice * premium * depthBonus * lengthMetres / .45f));
        }

        public string ItemId => itemId;
        public string DisplayName => displayName;
        public string Description => description;
        public Sprite Icon => icon;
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
