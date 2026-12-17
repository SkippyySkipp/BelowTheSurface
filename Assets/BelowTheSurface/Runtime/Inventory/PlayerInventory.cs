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
        [SerializeField] private Key dropFishKey = Key.Q;
        [SerializeField] private List<InventorySlot> slots = new();

        public event Action Changed;
        public event Action<ItemDefinition, FishCatch> FishCaught;
        public bool MenuOpen { get; set; }
        public event Action<bool> OpenStateChanged;
        public Action<int> OnlineSelection { get; set; }
        public Action OnlineUse { get; set; }

        public IReadOnlyList<InventorySlot> Slots => slots;
        public Key UseKey => useSelectedKey;
        public Key DropFishKey => dropFishKey;
        public Key ToggleKey => toggleKey;
        [SerializeField, Min(1)] private int startingFishCapacity = 5;
        public int BackpackBonus { get; set; }
        public int FishCapacity => startingFishCapacity + BackpackBonus;
        public int FishCount
        {
            get
            {
                int count = 0;
                foreach (var slot in slots) count += slot.Catches.Count;
                return count;
            }
        }
        public bool NetEquipped => SelectedSlot?.Item?.ItemId == "fishing_net";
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
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (health != null && health.IsDead)
            {
                if (IsOpen) SetOpen(false);
                return;
            }
            if (keyboard == null || MenuOpen) return;
            for (int index = 0; index < Mathf.Min(slotCapacity, 9); index++)
            {
                if (keyboard[(Key)((int)Key.Digit1 + index)].wasPressedThisFrame)
                {
                    if (OnlineSelection == null) ToggleSlot(index);
                    else OnlineSelection(index);
                }
            }
            if (keyboard[toggleKey].wasPressedThisFrame) SetOpen(!IsOpen);
            if (keyboard[useSelectedKey].wasPressedThisFrame)
            {
                if (OnlineUse == null) UseSelectedItem();
                else OnlineUse();
            }
        }

        public IEnumerable<ItemDefinition> StarterDefinitions
        {
            get { foreach (var starter in starterItems) if (starter.item) yield return starter.item; }
        }

        public void ApplyNetworkSlots(IEnumerable<InventorySlot> state, int selected)
        {
            slots.Clear();
            slots.AddRange(state);
            SelectedIndex = selected;
            Changed?.Invoke();
        }

        // The hotbar and the inventory list share one selection, including empty slots.
        public void ToggleSlot(int index)
        {
            if (index < 0 || index >= slotCapacity) return;
            SelectedIndex = SelectedIndex == index ? -1 : index;
            Changed?.Invoke();
        }

        public void Configure(PlayerHealth playerHealth, PlayerVitals playerVitals, params StarterItem[] items)
        {
            health = playerHealth;
            vitals = playerVitals;
            starterItems = items ?? Array.Empty<StarterItem>();
        }

        public int AddItem(ItemDefinition item, int amount = 1) => Add(item, amount, null);

        public bool AddFish(ItemDefinition species, float length, float depth)
        {
            if (!species || !species.IsFish) return false;
            var caught = new FishCatch(species, length, depth);
            if (Add(species, 1, caught) != 0) return false;
            FishCaught?.Invoke(species, caught);
            return true;
        }

        // Returning a dropped fish keeps its original price and does not count as a new catch.
        internal bool RecoverFish(ItemDefinition species, FishCatch fish) => Add(species, 1, fish) == 0;

        internal void DropOneFish()
        {
            var slot = SelectedSlot;
            if (slot == null || slot.Catches.Count == 0) return;
            slot.Remove(1);
            if (slot.IsEmpty) SelectedIndex = -1;
            Changed?.Invoke();
        }

        // Only fish records can be sold. Keep the other stacks in their existing hotkeys.
        internal int RemoveCatch(InventorySlot selected, int specimenIndex)
        {
            int proceeds = 0;
            foreach (var slot in slots)
            {
                if (slot.IsEmpty || !slot.Item.IsFish) continue;
                if (selected == null)
                {
                    for (int i = slot.Catches.Count - 1; i >= 0; i--)
                        proceeds += slot.Sell(i);
                }
                else if (selected == slot) proceeds = slot.Sell(specimenIndex);
            }
            if (SelectedSlot != null && SelectedSlot.IsEmpty) SelectedIndex = -1;
            if (proceeds > 0) Changed?.Invoke();
            return proceeds;
        }

        private int Add(ItemDefinition item, int amount, FishCatch? specimen)
        {
            if (item == null || amount <= 0) return amount;
            int overflow = item.IsFish ? Mathf.Clamp(amount - Mathf.Max(0, FishCapacity - FishCount), 0, amount) : 0;
            int remaining = amount - overflow;
            foreach (InventorySlot slot in slots)
            {
                if (slot.Item == item && slot.Quantity < item.MaximumStack)
                    remaining = slot.Add(remaining, specimen);
            }
            // Reuse depleted stacks without moving the other items to different hotkeys.
            for (int i = 0; i < slots.Count && remaining > 0; i++)
            {
                if (!slots[i].IsEmpty) continue;
                int stack = Mathf.Min(remaining, item.MaximumStack);
                slots[i] = new InventorySlot(item, stack, specimen);
                remaining -= stack;
            }
            while (remaining > 0 && slots.Count < slotCapacity)
            {
                int stack = Mathf.Min(remaining, item.MaximumStack);
                slots.Add(new InventorySlot(item, stack, specimen));
                remaining -= stack;
            }
            Changed?.Invoke();
            return remaining + overflow;
        }

        public bool UseSelectedItem()
        {
            InventorySlot slot = SelectedSlot;
            if (slot == null || slot.IsEmpty || (health != null && health.IsDead)) return false;
            bool used = slot.Item.UseEffect switch
            {
                ItemUseEffect.RestoreHealth => health != null && health.RestoreHealth(slot.Item.EffectAmount),
                ItemUseEffect.RestoreOxygen => vitals != null && vitals.RestoreOxygen(slot.Item.EffectAmount),
                _ => false
            };
            if (used && slot.Item.Consumable)
            {
                slot.Remove(1);
                if (slot.IsEmpty) SelectedIndex = -1;
            }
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
