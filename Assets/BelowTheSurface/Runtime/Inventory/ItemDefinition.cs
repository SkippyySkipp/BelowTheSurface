using UnityEngine;

namespace BelowTheSurface.Inventory
{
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

        [Header("Inventory")]
        [SerializeField, Min(1)] private int maximumStack = 1;
        [SerializeField] private bool consumable = true;

        [Header("Use Effect")]
        [SerializeField] private ItemUseEffect useEffect;
        [SerializeField, Min(0f)] private float effectAmount;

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
