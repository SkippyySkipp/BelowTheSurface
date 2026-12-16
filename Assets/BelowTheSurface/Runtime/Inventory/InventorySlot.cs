using System;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    [Serializable]
    public sealed class InventorySlot
    {
        [SerializeField] private ItemDefinition item;
        [SerializeField, Min(1)] private int quantity = 1;

        public ItemDefinition Item => item;
        public int Quantity => quantity;
        public bool IsEmpty => item == null || quantity <= 0;

        public InventorySlot(ItemDefinition definition, int amount)
        {
            item = definition;
            quantity = Mathf.Max(1, amount);
        }

        public int Add(int amount)
        {
            int accepted = Mathf.Min(amount, item.MaximumStack - quantity);
            quantity += accepted;
            return amount - accepted;
        }

        public void Remove(int amount)
        {
            quantity = Mathf.Max(0, quantity - amount);
        }
    }
}
