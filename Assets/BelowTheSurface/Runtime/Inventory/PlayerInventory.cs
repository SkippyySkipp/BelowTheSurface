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
        private BoatTestPlayer motor;
        [SerializeField] private Key toggleKey = Key.I;
        [SerializeField] private Key useSelectedKey = Key.G;
        [SerializeField] private Key dropFishKey = Key.Q;
        [SerializeField] private List<InventorySlot> slots = new();

        public event Action Changed;
        public event Action<ItemDefinition, FishCatch> FishCaught;
        public bool MenuOpen { get; set; }
        public event Action<bool> OpenStateChanged;
        public Action<int> OnlineSelection { get; set; }
        public Action<int, int> OnlineRearrange { get; set; }
        public Action OnlineUse { get; set; }

        public IReadOnlyList<InventorySlot> Slots => slots;
        public Key UseKey => useSelectedKey;
        public Key DropFishKey => dropFishKey;
        public Key ToggleKey => toggleKey;
        [SerializeField, Min(1)] private int startingFishCapacity = 5;
        internal int Electrify(int limit)
        {
            var candidates=new List<(InventorySlot stack,int index)>();
            foreach(var slot in slots)
                if(slot!=null && !slot.IsEmpty && slot.Item.IsFish)
                    for(int i=0;i<slot.Catches.Count;i++)
                        if(!slot.Catches[i].electrified) candidates.Add((slot,i));
            int take=Mathf.Min(limit,candidates.Count);
            for(int i=0;i<take;i++)
            {
                int j=UnityEngine.Random.Range(i,candidates.Count);
                var entry=candidates[j];
                candidates[j]=candidates[i];
                entry.stack.Charge(entry.index);
            }
            if(take>0) Changed?.Invoke();
            return take;
        }

        public int BackpackBonus { get; set; }
        internal bool Reinforced { get; set; }
        internal int WithStoryBonus(int count) => Reinforced ? count+(count+9)/10 : count;
        internal int StandardCapacity => startingFishCapacity+BackpackBonus;
        public int FishCapacity => WithStoryBonus(StandardCapacity);
        internal const int FoodLimit = 3;
        internal int FoodCount
        {
            get
            {
                int count = 0;
                foreach (var slot in slots)
                    if (!slot.IsEmpty && slot.Item.IsFood) count += slot.Quantity;
                return count;
            }
        }

        public int FishCount
        {
            get
            {
                int count = 0;
                foreach (var slot in slots) count += slot.Catches.Count;
                return count;
            }
        }
        internal bool FieldHeld;
        internal byte EquippedWeapon => SelectedSlot is { IsEmpty:false } held ? held.Item.Weapon : (byte)0;
        internal InventoryHUD HUD { get; set; }
        private int ownedWeaponSlots;
        public bool NetEquipped => !FieldHeld && SelectedSlot?.Item?.ItemId == "fishing_net";
        // Each extra catch can be a different species. Keep legacy stacks addressable on downgrade.
        public int SlotCapacity => Mathf.Max(slotCapacity + BackpackBonus + ownedWeaponSlots + FishCapacity - StandardCapacity, slots.Count);
        public int SelectedIndex { get; private set; } = -1;
        public bool IsOpen { get; private set; }
        public InventorySlot SelectedSlot => SelectedIndex >= 0 && SelectedIndex < slots.Count ? slots[SelectedIndex] : null;

        private void Awake()
        {
            if (health == null) health = GetComponent<PlayerHealth>();
            motor = GetComponent<BoatTestPlayer>();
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
            if (MenuOpen) return;
            if (keyboard != null)
            {
                for (int index = 0; index < Mathf.Min(SlotCapacity, 9); index++)
                {
                    if (!keyboard[(Key)((int)Key.Digit1 + index)].wasPressedThisFrame) continue;
                    if (OnlineSelection == null) ToggleSlot(index);
                    else OnlineSelection(index);
                }
                if (keyboard[toggleKey].wasPressedThisFrame) SetOpen(!IsOpen);
            }

            bool healClick = Mouse.current?.leftButton.wasPressedThisFrame == true &&
                !IsOpen && motor && motor.HasGameplayPointer &&
                SelectedSlot?.Item?.UseEffect == ItemUseEffect.RestoreHealth;
            if (!FieldHeld && (healClick || keyboard?[useSelectedKey].wasPressedThisFrame == true))
            {
                if (OnlineUse == null) UseSelectedItem();
                else OnlineUse();
            }
        }

        public IEnumerable<ItemDefinition> StarterDefinitions
        {
            get
            {
                foreach (var starter in starterItems) if (starter.item) yield return starter.item;
                for (int i = 0; i < 3; i++) yield return ItemDefinition.Food(i);
                yield return ItemDefinition.FieldWeapon(0);
                yield return ItemDefinition.FieldWeapon(1);
            }
        }

        public void ApplyNetworkSlots(IEnumerable<InventorySlot> state, int selected)
        {
            slots.Clear();
            foreach (var slot in state)
                slots.Add(IsOxygenItem(slot.Item) ? new InventorySlot(null, 0, Array.Empty<FishCatch>()) : slot);
            SelectedIndex = selected >= 0 && selected < SlotCapacity ? selected : -1;
            Changed?.Invoke();
        }

        public void Rearrange(int from, int to)
        {
            if (!IsOpen || !CanMove(from, to)) return;
            if (OnlineRearrange != null) OnlineRearrange(from, to);
            else SwapSlots(from, to);
        }

        private bool CanMove(int from, int to) => from >= 0 && from < SlotCapacity && from < slots.Count &&
            to >= 0 && to < SlotCapacity && from != to && !slots[from].IsEmpty;

        internal void SwapSlots(int from, int to)
        {
            if (!CanMove(from, to)) return;
            while (slots.Count <= to) slots.Add(new InventorySlot(null, 0, Array.Empty<FishCatch>()));
            (slots[from], slots[to]) = (slots[to], slots[from]);
            if (SelectedIndex == from) SelectedIndex = to;
            else if (SelectedIndex == to) SelectedIndex = from;
            Changed?.Invoke();
        }

        // Ranks are authoritative. Restore only missing items, keeping slot holes
        // and selection stable across death, reconnects, old saves and upgrades.
        internal bool ReconcileWeapons(int knife,int spear)
        {
            int mask=(knife>0?1:0)|(spear>0?2:0);
            int count=(knife>0?1:0)+(spear>0?1:0);
            bool dirty=ownedWeaponSlots!=count;
            ownedWeaponSlots=count;
            for(int i=0;i<slots.Count;i++)
            {
                var stack=slots[i];
                if(stack.IsEmpty || stack.Item.Weapon==0) continue;
                int bit=1<<(stack.Item.Weapon-1);
                if ((mask&bit)==0)
                {
                    slots[i]=new InventorySlot(null,0,Array.Empty<FishCatch>());
                    if (SelectedIndex==i) SelectedIndex=-1;
                    dirty=true;
                    continue;
                }
                mask &= ~bit;
                if(stack.Quantity!=1 || stack.Catches.Count!=0)
                {
                    slots[i]=new InventorySlot(stack.Item,1,Array.Empty<FishCatch>());
                    dirty=true;
                }
            }
            for(int i=0;i<2;i++)
            {
                if((mask&(1<<i))==0) continue;
                int empty=slots.FindIndex(s=>s.IsEmpty);
                var item=new InventorySlot(ItemDefinition.FieldWeapon(i),1,Array.Empty<FishCatch>());
                if(empty>=0) slots[empty]=item;
                else slots.Add(item);
                dirty=true;
            }
            if(dirty) Changed?.Invoke();
            return dirty;
        }

        internal void RestoreNet()
        {
            if (slots.Exists(s => !s.IsEmpty && s.Item.ItemId == "fishing_net")) return;
            foreach (var starter in starterItems)
                if (starter.item && starter.item.ItemId == "fishing_net")
                {
                    // Preserve a full legacy pack when returning a previously lost net.
                    if (slots.Count >= SlotCapacity && !slots.Exists(s => s.IsEmpty)) slotCapacity = slots.Count + 1 - BackpackBonus;
                    AddItem(starter.item);
                    return;
                }
        }

        internal InventorySlot[] TakeCarriedItems()
        {
            var carried = slots.FindAll(slot => !slot.IsEmpty && !slot.Item.Permanent).ToArray();
            for (int i = 0; i < slots.Count; i++)
                if (!slots[i].IsEmpty && !slots[i].Item.Permanent)
                    slots[i] = new InventorySlot(null, 0, Array.Empty<FishCatch>());
            SelectedIndex = -1;
            Changed?.Invoke();
            return carried;
        }

        // The hotbar and the inventory list share one selection, including empty slots.
        public void ToggleSlot(int index)
        {
            if (index < 0 || index >= SlotCapacity) return;
            SelectedIndex = SelectedIndex == index ? -1 : index;
            Changed?.Invoke();
        }

        public void Configure(PlayerHealth playerHealth, params StarterItem[] items)
        {
            health = playerHealth;
            starterItems = items ?? Array.Empty<StarterItem>();
        }

        public int AddItem(ItemDefinition item, int amount = 1) => Add(item, amount, null);

        internal bool CanFitFish(ItemDefinition species)
        {
            if (slots.Count < SlotCapacity) return true;
            foreach (var slot in slots)
                if (slot.IsEmpty || (slot.Item == species && slot.Quantity < species.MaximumStack)) return true;
            return false;
        }

        public bool AddFish(ItemDefinition species, float length, float depth)
        {
            if (!species || !species.IsFish) return false;
            return AddSpecimen(species,new FishCatch(species,length,depth));
        }

        internal bool AddSpecimen(ItemDefinition species,FishCatch caught)
        {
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
            if (slot.IsEmpty)
            {
                int previous=SelectedIndex;
                SelectedIndex=-1;
                // Continue in hotbar order, skipping equipment and consumables.
                for(int step=1;step<slots.Count;step++)
                {
                    int next=(previous+step)%slots.Count;
                    if(slots[next].Catches.Count==0 || slots[next].Item?.IsFish!=true) continue;
                    SelectedIndex=next;
                    break;
                }
            }
            Changed?.Invoke();
        }

        internal void RemoveOne(InventorySlot slot)
        {
            if (slot.IsEmpty || slot.Item.Permanent) return;
            slot.Remove(1);
            if (slot == SelectedSlot && slot.IsEmpty) SelectedIndex = -1;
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

        private static bool IsOxygenItem(ItemDefinition item) => item &&
            (item.UseEffect == ItemUseEffect.RestoreOxygen || item.ItemId == "oxygen_tank");

        private int Add(ItemDefinition item, int amount, FishCatch? specimen)
        {
            if (item == null || item.Weapon!=0 || IsOxygenItem(item) || amount <= 0) return amount;
            int overflow = item.IsFish ? Mathf.Clamp(amount - Mathf.Max(0, FishCapacity - FishCount), 0, amount) : 0;
            if (item.IsFood) overflow = Mathf.Clamp(amount - Mathf.Max(0, FoodLimit - FoodCount), 0, amount);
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
            while (remaining > 0 && slots.Count < SlotCapacity)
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
                _ => false
            };
            if (used && slot.Item.UseEffect == ItemUseEffect.RestoreHealth)
                GetComponent<DiveInteraction>()?.PlayTreatment(slot.Item);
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
            if (open == IsOpen) return;
            IsOpen = open;
            if (motor && !motor.ServerControlled && !MenuOpen) motor.SetMenuOpen(open);
            OpenStateChanged?.Invoke(open);
            Changed?.Invoke();
        }
    }
}
