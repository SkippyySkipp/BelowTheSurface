using System;
using System.Collections.Generic;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BelowTheSurface.Inventory
{
    [DisallowMultipleComponent]
    public sealed class PlayerInventory : MonoBehaviour
    {
        [Serializable]
        public struct StarterItem
        {
            public ItemDefinition item;
            [Min(1)] public int quantity;

            public StarterItem(ItemDefinition definition, int amount)
            {
                item = definition;
                quantity = Mathf.Max(1, amount);
            }
        }

        [SerializeField, Min(1)] private int slotCapacity = 8;
        [SerializeField] private StarterItem[] starterItems = Array.Empty<StarterItem>();
        [SerializeField] private PlayerHealth health;
        [SerializeField] private PlayerVitals vitals;
        [SerializeField] private Key toggleKey = Key.I;
        [SerializeField] private Key useSelectedKey = Key.F;
        [SerializeField] private List<InventorySlot> slots = new();

        public event Action Changed;
        public event Action<bool> OpenStateChanged;

        public IReadOnlyList<InventorySlot> Slots => slots;
        public int SlotCapacity => slotCapacity;
        public int SelectedIndex { get; private set; } = -1;
        public bool IsOpen { get; private set; }
        public InventorySlot SelectedSlot => SelectedIndex >= 0 && SelectedIndex < slots.Count ? slots[SelectedIndex] : null;

        private void Awake()
        {
            if (health == null) health = GetComponent<PlayerHealth>();
            if (vitals == null) vitals = GetComponent<PlayerVitals>();
            slots.Clear();
            foreach (StarterItem starter in starterItems)
                if (starter.item != null) AddItem(starter.item, starter.quantity);
            SelectedIndex = slots.Count > 0 ? 0 : -1;
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard[toggleKey].wasPressedThisFrame) SetOpen(!IsOpen);
            if (keyboard[useSelectedKey].wasPressedThisFrame) UseSelectedItem();
        }

        public void Configure(PlayerHealth playerHealth, PlayerVitals playerVitals, params StarterItem[] items)
        {
            health = playerHealth;
            vitals = playerVitals;
            starterItems = items ?? Array.Empty<StarterItem>();
        }

        public int AddItem(ItemDefinition item, int amount = 1)
        {
            if (item == null || amount <= 0) return amount;
            int remaining = amount;
            foreach (InventorySlot slot in slots)
            {
                if (slot.Item == item && slot.Quantity < item.MaximumStack)
                    remaining = slot.Add(remaining);
            }
            while (remaining > 0 && slots.Count < slotCapacity)
            {
                int stack = Mathf.Min(remaining, item.MaximumStack);
                slots.Add(new InventorySlot(item, stack));
                remaining -= stack;
            }
            if (SelectedIndex < 0 && slots.Count > 0) SelectedIndex = 0;
            Changed?.Invoke();
            return remaining;
        }

        public bool UseSelectedItem()
        {
            InventorySlot slot = SelectedSlot;
            if (slot == null || slot.IsEmpty) return false;
            bool used = slot.Item.UseEffect switch
            {
                ItemUseEffect.RestoreHealth => health != null && health.RestoreHealth(slot.Item.EffectAmount),
                ItemUseEffect.RestoreOxygen => vitals != null && vitals.RestoreOxygen(slot.Item.EffectAmount),
                _ => false
            };
            if (used && slot.Item.Consumable) slot.Remove(1);
            Changed?.Invoke();
            return used;
        }

        public void SetOpen(bool open)
        {
            IsOpen = open;
            OpenStateChanged?.Invoke(open);
            Changed?.Invoke();
        }
    }
}
