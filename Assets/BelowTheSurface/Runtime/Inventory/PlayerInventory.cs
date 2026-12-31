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
        internal bool HelmInput => motor && motor.HelmInput;
        [SerializeField] private Key toggleKey = Key.I;
        [SerializeField] private Key useSelectedKey = Key.G;
        [SerializeField] private Key dropFishKey = Key.Q;
        [SerializeField] private List<InventorySlot> slots = new();

        public event Action Changed;
        public event Action<ItemDefinition, FishCatch> FishCaught;
        public bool MenuOpen { get; set; }
        public event Action<bool> OpenStateChanged;
        public Action<int> OnlineSelection { get; set; }
        internal Action<int> OnlineCycle { get; set; }
        internal const int QuickSlots=3;
        private int kitSlots;
        public Action<int, int> OnlineRearrange { get; set; }
        public Action OnlineUse { get; set; }

        public IReadOnlyList<InventorySlot> Slots => slots;
        public Key UseKey => DiveBindings.Resolve(DiveBindings.Binding.UseItem,useSelectedKey);
        public Key DropFishKey => dropFishKey;
        public Key ToggleKey => DiveBindings.Resolve(DiveBindings.Binding.Inventory,toggleKey);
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
        internal int FishCapacityAt(int bonus) => WithStoryBonus(startingFishCapacity+bonus);
        public int FishCapacity => FishCapacityAt(BackpackBonus);
        internal const int FoodLimit = 3;
        internal int FoodCapacity { get; set; } = FoodLimit;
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
        // Keep every individual catch addressable, even after a pack downgrade.
        public int SlotCapacity => Mathf.Max(slotCapacity + BackpackBonus + ownedWeaponSlots + kitSlots + FishCapacity - StandardCapacity, slots.Count);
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
            if (MenuOpen || HelmInput) return;
            if (keyboard != null)
            {
                for (int index = 0; index < Mathf.Min(SlotCapacity, 9); index++)
                {
                    if (!keyboard[(Key)((int)Key.Digit1 + index)].wasPressedThisFrame) continue;
                    if (OnlineSelection == null) ToggleSlot(index);
                    else OnlineSelection(index);
                }
                if (keyboard[ToggleKey].wasPressedThisFrame) SetOpen(!IsOpen);
            }

            if (!IsOpen && motor && motor.HasGameplayPointer && Mouse.current!=null)
            {
                float wheel=Mouse.current.scroll.ReadValue().y;
                if(wheel!=0)
                {
                    int step=wheel>0 ? -1 : 1;
                    if(OnlineCycle!=null) OnlineCycle(step);
                    else CycleHotbar(step);
                }
            }

            bool healClick = Mouse.current?.leftButton.wasPressedThisFrame == true &&
                !IsOpen && motor && motor.HasGameplayPointer &&
                SelectedSlot?.Item?.UseEffect == ItemUseEffect.RestoreHealth;
            if (!FieldHeld && (healClick || keyboard?[UseKey].wasPressedThisFrame == true))
            {
                if (OnlineUse == null) UseSelectedItem();
                else OnlineUse();
            }
        }

        internal void CycleHotbar(int step)
        {
            if(step!=1 && step!=-1)return;
            int count=Mathf.Min(QuickSlots,SlotCapacity);
            if(count<=0)return;
            int start=SelectedIndex>=0 && SelectedIndex<count ? SelectedIndex : step>0 ? -1 : 0;
            int next=(start+step+count)%count;
            if(next!=SelectedIndex)ToggleSlot(next);
        }

        internal ItemDefinition KitDefinition(int tier)
        {
            foreach(var starter in starterItems)
                if(starter.item && starter.item.ItemId=="first_aid_kit")
                    return ItemDefinition.FieldKit(tier,starter.item);
            return ItemDefinition.FieldKit(tier,null);
        }

        public IEnumerable<ItemDefinition> StarterDefinitions
        {
            get
            {
                foreach (var starter in starterItems) if (starter.item) yield return starter.item;
                for (int i = 0; i < ItemDefinition.FoodTypes; i++) yield return ItemDefinition.Food(i);
                for(int i=0;i<4;i++)yield return KitDefinition(i);
                yield return ItemDefinition.FieldWeapon(0);
                yield return ItemDefinition.FieldWeapon(1);
                yield return ItemDefinition.Scooter;
            }
        }

        public void ApplyNetworkSlots(IEnumerable<InventorySlot> state, int selected)
        {
            slots.Clear();
            foreach (var slot in state)
                slots.Add(IsOxygenItem(slot.Item) ? new InventorySlot(null, 0, Array.Empty<FishCatch>()) : slot);
            // Older saves grouped fish by species. Leave the previously held fish and all
            // other hotkeys in place. Restore the rest without awarding new catch credit.
            int empty = 0, originalCount = slots.Count;
            for (int i = 0; i < originalCount; i++)
            {
                var stack = slots[i];
                if (stack.Catches.Count <= 1 || !stack.Item || !stack.Item.IsFish) continue;
                slots[i] = new InventorySlot(stack.Item, 1, stack.HeldCatch);
                for (int j = 0; j < stack.Catches.Count - 1; j++)
                {
                    var single = new InventorySlot(stack.Item, 1, stack.Catches[j]);
                    while (empty < originalCount && (!slots[empty].IsEmpty || empty == selected)) empty++;
                    if (empty < originalCount) slots[empty++] = single;
                    else slots.Add(single);
                }
            }
            // Legacy saves stored bait in separate stacks of three. Keep the selected
            // matching stack (otherwise the earliest slot), and preserve every portion.
            var baitSlots=new Dictionary<string,int>();
            if(selected>=0 && selected<slots.Count && !slots[selected].IsEmpty && slots[selected].Item.IsFood)
                baitSlots[slots[selected].Item.ItemId]=selected;
            for(int i=0;i<slots.Count;i++)
            {
                var stack=slots[i];
                if(stack.IsEmpty || !stack.Item.IsFood)continue;
                if(!baitSlots.TryGetValue(stack.Item.ItemId,out int target))
                    baitSlots[stack.Item.ItemId]=i;
                else if(target!=i)
                {
                    var kept=slots[target];
                    slots[target]=new InventorySlot(kept.Item,kept.Quantity+stack.Quantity,Array.Empty<FishCatch>());
                    slots[i]=new InventorySlot(null,0,Array.Empty<FishCatch>());
                }
            }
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
        internal bool ReconcileWeapons(int knife,int spear,bool scooter)
        {
            int mask=(knife>0?1:0)|(spear>0?2:0)|(scooter?4:0);
            int count=(knife>0?1:0)+(spear>0?1:0)+(scooter?1:0);
            bool dirty=ownedWeaponSlots!=count;
            ownedWeaponSlots=count;
            for(int i=0;i<slots.Count;i++)
            {
                var stack=slots[i];
                if(stack.IsEmpty || stack.Item.Weapon==0 && !stack.Item.IsScooter) continue;
                int bit=stack.Item.IsScooter?4:1<<(stack.Item.Weapon-1);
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
            for(int i=0;i<3;i++)
            {
                if((mask&(1<<i))==0) continue;
                int empty=slots.FindIndex(s=>s.IsEmpty);
                var item=new InventorySlot(i==2?ItemDefinition.Scooter:ItemDefinition.FieldWeapon(i),1,Array.Empty<FishCatch>());
                if(empty>=0) slots[empty]=item;
                else slots.Add(item);
                dirty=true;
            }
            if(dirty) Changed?.Invoke();
            return dirty;
        }

        // The pouch is authoritative. Its stacks occupy inventory positions,
        // but never consume a fish slot or become a second lootable copy.
        internal void ReconcileKits(FishingProfile profile,int purchased=-1)
        {
            int seen=0,count=0;
            bool dirty=false;
            for(int i=0;i<slots.Count;i++)
            {
                var stack=slots[i];
                int tier=stack.Item ? stack.Item.KitTier : -1;
                if(tier<0)continue;
                int qty=profile.FieldRank(tier);
                if(qty==0 || (seen&(1<<tier))!=0)
                {
                    slots[i]=new InventorySlot(null,0,Array.Empty<FishCatch>());
                    if(SelectedIndex==i)SelectedIndex=-1;
                    dirty=true;
                    continue;
                }
                seen|=1<<tier;
                if(stack.Quantity==qty && stack.Catches.Count==0)continue;
                slots[i]=new InventorySlot(KitDefinition(tier),qty);
                dirty=true;
            }
            for(int tier=0;tier<4;tier++)
            {
                int qty=profile.FieldRank(tier);
                if(qty<=0)continue;
                count++;
                bool missing=(seen&(1<<tier))==0;
                if(!missing && purchased!=tier)continue;
                int pos;
                if(missing)
                {
                    var stack=new InventorySlot(KitDefinition(tier),qty);
                    pos=slots.FindIndex(s=>s.IsEmpty);
                    if(pos<0){pos=slots.Count;slots.Add(stack);}
                    else slots[pos]=stack;
                    dirty=true;
                }
                else pos=slots.FindIndex(s=>s.Item && s.Item.KitTier==tier);
                if(pos<QuickSlots)continue;
                // Prefer a vacancy, then spare consumables or fish. Never delete
                // the displaced item, and follow it if it was equipped.
                int dest=-1,lowest=int.MaxValue;
                for(int i=0;i<QuickSlots;i++)
                {
                    var item=slots[i].Item;
                    if(slots[i].IsEmpty){dest=i;break;}
                    if(item.KitTier>=0 || item.IsNet)continue;
                    int cost=(i==SelectedIndex?4:0)+(item.Weapon!=0?2:0);
                    if(cost<lowest){dest=i;lowest=cost;}
                }
                if(dest<0)continue;
                (slots[pos],slots[dest])=(slots[dest],slots[pos]);
                if(SelectedIndex==dest)SelectedIndex=pos;
                else if(SelectedIndex==pos)SelectedIndex=dest;
                dirty=true;
            }
            if(kitSlots!=count)dirty=true;
            kitSlots=count;
            if(dirty)Changed?.Invoke();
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

        internal InventorySlot[] TakeCarriedItems(int limit=int.MaxValue)
        {
            var carried = new List<InventorySlot>();
            for (int i = 0; i < slots.Count && carried.Count < limit; i++)
            {
                var slot = slots[i];
                if (slot.IsEmpty || !slot.Item.CanLeavePack) continue;
                carried.Add(slot);
                slots[i] = new InventorySlot(null, 0, Array.Empty<FishCatch>());
            }
            SelectedIndex = -1;
            Changed?.Invoke();
            return carried.ToArray();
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

        internal bool CanFitFish => FishCount < FishCapacity &&
            (slots.Count < SlotCapacity || slots.Exists(slot => slot.IsEmpty));

        public bool AddFish(ItemDefinition species, float length, float depth)
        {
            if (!species || !species.IsFish) return false;
            return AddSpecimen(species,new FishCatch(species,length,depth));
        }

        internal bool AddSpecimen(ItemDefinition species,FishCatch caught)
        {
            if (TryGetComponent<FishingProfile>(out var owner)) caught.reefTag = owner.ReefTag;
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

        internal bool RemoveOne(InventorySlot slot)
        {
            if (slot.IsEmpty || !slot.Item.CanLeavePack) return false;
            slot.Remove(1);
            if (slot == SelectedSlot && slot.IsEmpty) SelectedIndex = -1;
            Changed?.Invoke();
            return true;
        }

        internal void MoveToCollection(IEnumerable<(InventorySlot pack,int index)> catches)
        {
            bool changed=false;
            foreach(var (pack,index) in catches)
            {
                if(pack.Sell(index)<=0)throw new InvalidOperationException("Catch changed during transfer.");
                changed=true;
            }
            if(!changed)return;
            if(SelectedSlot!=null && SelectedSlot.IsEmpty)SelectedIndex=-1;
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
            if (item == null || item.Weapon!=0 || item.IsScooter || item.KitTier>=0 || IsOxygenItem(item) || amount <= 0) return amount;
            int overflow = item.IsFish ? Mathf.Clamp(amount - Mathf.Max(0, FishCapacity - FishCount), 0, amount) : 0;
            if (item.IsFood) overflow = Mathf.Clamp(amount - Mathf.Max(0, FoodCapacity - FoodCount), 0, amount);
            int remaining = amount - overflow;
            if (item.MaximumStack > 1)
            {
                foreach (InventorySlot slot in slots)
                {
                    if (remaining == 0) break;
                    if (slot.Item == item && slot.Quantity < item.MaximumStack)
                        remaining = slot.Add(remaining, specimen);
                }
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
            if(slot.Item.KitTier>=0)
            {
                var profile=GetComponent<FishingProfile>();
                return profile && health && profile.HealKit(health,slot.Item.KitTier);
            }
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
    // Ordinary movement, main helm and inventory shortcuts share local preferences.
    // Specialized voyage puzzles, secondary craft and their context keys stay fixed.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    internal static class DiveBindings
    {
        internal enum Binding { Inventory, UseItem, Forward, Left, Back, Right, Jump }
        internal const string InventoryPreference="BTS.Binding.Inventory", UsePreference="BTS.Binding.UseItem";
        internal const string HoldBoardPreference="BTS.HoldToBoard";
        static readonly Binding[] Bindings=(Binding[])Enum.GetValues(typeof(Binding));
        static readonly Key[] FreeKeys = {
            Key.Numpad0,Key.Numpad1,Key.Numpad2,Key.Numpad3,Key.Numpad4,
            Key.Numpad5,Key.Numpad6,Key.Numpad7,Key.Numpad8,Key.Numpad9,
            Key.F5, Key.F6, Key.F7, Key.F8, Key.F9, Key.Home, Key.End,
            Key.Insert, Key.Delete, Key.Minus, Key.Equals, Key.Semicolon, Key.Quote, Key.Slash, Key.F12, Key.Backquote, Key.UpArrow, Key.DownArrow, Key.LeftArrow, Key.RightArrow, Key.NumpadPlus, Key.NumpadMinus, Key.NumpadMultiply, Key.NumpadDivide
        };
        static readonly Key?[] mapped=new Key?[Bindings.Length];
        internal static int Revision { get; private set; }
        internal static bool HoldToBoard {get;private set;}=true;
        internal static Key Default(Binding binding) => binding switch {
            Binding.Inventory=>Key.I,Binding.UseItem=>Key.G,Binding.Forward=>Key.W,
            Binding.Left=>Key.A,Binding.Back=>Key.S,Binding.Right=>Key.D,Binding.Jump=>Key.Space,
            _=>Key.None
        };
        internal static string Preference(Binding binding) => "BTS.Binding."+binding;
        internal static bool Allowed(Binding binding,Key key) =>
            Array.Exists(Bindings,other=>Default(other)==key) || Array.IndexOf(FreeKeys,key)>=0;
        internal static Key Resolve(Binding binding,Key original) => mapped[(int)binding]??original;
        internal static Key Current(Binding binding) => Resolve(binding,Default(binding));
        internal static List<string> Choices(Binding binding)
        {
            var list = new List<string>{Default(binding).ToString()};
            foreach(var key in FreeKeys)list.Add(key.ToString());
            return list;
        }
        static Key? Saved(Binding binding)
        {
            if(!PlayerPrefs.HasKey(Preference(binding)))return null;
            var key=(Key)PlayerPrefs.GetInt(Preference(binding));
            return Allowed(binding,key)?key:null;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Load()
        {
            foreach(var binding in Bindings)mapped[(int)binding]=Saved(binding);
            // Resolve invalid saved collisions without rejecting legal reassignment of a former default.
            bool changed;
            do
            {
                changed=false;
                foreach(var binding in Bindings)
                {
                    if(!mapped[(int)binding].HasValue || Current(binding)==Default(binding))continue;
                    foreach(var other in Bindings)
                        if(other!=binding && Current(other)==Current(binding))
                        {mapped[(int)binding]=null;changed=true;break;}
                }
            }while(changed);
            HoldToBoard=PlayerPrefs.GetInt(HoldBoardPreference,1)!=0;
            Revision++;
        }
        internal static bool TrySet(Binding binding,Key key)
        {
            if(!Allowed(binding,key))return false;
            foreach(var other in Bindings)
                if(other!=binding && Current(other)==key)return false;
            mapped[(int)binding]=key;
            PlayerPrefs.SetInt(Preference(binding),(int)key);
            PlayerPrefs.Save();Revision++;
            return true;
        }
        internal static void Reset()
        {
            Array.Clear(mapped,0,mapped.Length);
            foreach(var binding in Bindings)PlayerPrefs.DeleteKey(Preference(binding));
            PlayerPrefs.Save();Revision++;
        }
        internal static void SetHoldToBoard(bool value)
        {
            HoldToBoard=value;
            PlayerPrefs.SetInt(HoldBoardPreference,value?1:0);
            PlayerPrefs.Save();
        }
        internal static bool Held(Keyboard keyboard,Binding binding) =>
            keyboard?[Current(binding)].isPressed==true;
        internal static bool Pressed(Keyboard keyboard,Binding binding) =>
            keyboard?[Current(binding)].wasPressedThisFrame==true;
        internal static Vector2 Movement(Keyboard keyboard) => new(
            (Held(keyboard,Binding.Right)?1f:0f)-(Held(keyboard,Binding.Left)?1f:0f),
            (Held(keyboard,Binding.Forward)?1f:0f)-(Held(keyboard,Binding.Back)?1f:0f));
        internal static string MovementHint =>
            $"{Current(Binding.Forward)}/{Current(Binding.Left)}/{Current(Binding.Back)}/{Current(Binding.Right)}";
        internal static string BoardHint(Key interact) =>
            HoldToBoard?$"Press or hold [{interact}] to board":$"Press [{interact}] to board";
    }
}
