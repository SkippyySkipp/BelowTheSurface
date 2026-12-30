using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.UIElements;
using Text = UnityEngine.UI.Text;

namespace BelowTheSurface.Inventory
{
    [DefaultExecutionOrder(60)] // Resolve local helm ownership before showing any HUD.
    public sealed class InventoryHUD : MonoBehaviour
    {
        [SerializeField] private PlayerInventory inventory;
        [SerializeField] private GameObject inventoryPanel;
        [SerializeField] private Text selectedText;
        private FishingProfile profile;
        private int NetLevel => profile ? profile.NetLevel : 0;
        internal DiveInstruments Instruments { get; private set; }
        private Multiplayer.RaceStandings standings;
        internal bool ViewingStandings { get; private set; }

        internal void ShowStandings(string text, bool visible, bool held)
        {
            standings ??= new Multiplayer.RaceStandings(hud);
            visible &= !inventory.HelmInput && !inventory.IsOpen && !inventory.MenuOpen;
            ViewingStandings = visible && held;
            standings.Show(text,visible,held);
        }

        private VisualElement hunt, threat;
        private Label huntTitle,huntGuide;
        internal void ShowHunt(string title,string tip,byte alarm)
        {
            if(hud==null)return;
            if(hunt==null)
            {
                hunt=hud.Q("hunt");
                huntTitle=hunt.Q<Label>("hunt-title");
                huntGuide=hunt.Q<Label>("hunt-guide");
                threat=hunt.Q("suspicion");
            }
            bool visible=title!=null && !ViewingStandings && !inventory.IsOpen && !inventory.MenuOpen;
            hunt.EnableInClassList("hidden",!visible);
            if(!visible)return;
            huntTitle.text=title;
            huntGuide.text=tip;
            bool covered=alarm is 253 or 254;
            hunt.EnableInClassList("covered",covered);
            hunt.EnableInClassList("pursuit",alarm==255);
            threat.style.width=Length.Percent(covered?0:100f*alarm/255);
        }

        private Canvas canvas;
        private bool hidingCanvas;
        private LanternWatchMenu menu;
        private VisualElement view, hud, pack, bar, strip, guides;
        private Label controls, field;
        private DiveInteraction interaction;
        [SerializeField,Range(8,14)] float guideGap=10.5f;
        private Vector4 lastArea;
        private Vector2 lastPanel, lastBar;
        private Rect lastSafe;
        private Slot[] cells, quick;
        private Image ghost;
        private int pressed = -1;
        private Vector2 origin;
        private bool dragging;
        private long displayedBalance = -1;

        public void Configure(PlayerInventory playerInventory, GameObject panel, Text listText, Text selectionText)
        {
            inventory = playerInventory;
            inventoryPanel = panel;
            if (listText) listText.gameObject.SetActive(false);
            selectedText = selectionText;
        }

        private sealed class Slot
        {
            internal readonly VisualElement root = new();
            internal readonly Image icon = new() { scaleMode = ScaleMode.ScaleToFit };
            internal readonly Label name, detail, stack = new();

            internal Slot(VisualElement parent, int index, bool compact)
            {
                parent.Add(root);
                root.AddToClassList("slot");
                var key = new Label((index + 1).ToString());
                key.AddToClassList("slot-key");
                root.Add(key);
                icon.AddToClassList("icon");
                root.Add(icon);
                if (!compact)
                {
                    root.AddToClassList("line");
                    var copy = new VisualElement();
                    copy.AddToClassList("item-copy");
                    root.Add(copy);
                    name = new Label();
                    name.AddToClassList("item-name");
                    copy.Add(name);
                    detail = new Label();
                    detail.AddToClassList("detail");
                    copy.Add(detail);
                }
                stack.AddToClassList("stack");
                root.Add(stack);
            }

            internal void Draw(InventorySlot slot, bool chosen, int netLevel, FishingProfile owner)
            {
                bool empty = slot == null || slot.IsEmpty;
                root.EnableInClassList("chosen", chosen);
                root.EnableInClassList("vacant", empty);
                icon.sprite = empty ? null : slot.Portrait(netLevel,owner);
                float length = empty ? 0 : slot.HeldLength;
                if (name == null) root.EnableInClassList("measured", length > 0);
                stack.text = empty ? "" : length > 0 ? $"{length * 100:0} cm" :
                    slot.Quantity > 1 ? $"×{slot.Quantity}" : "";
                if (name == null) return;
                name.text = empty ? "Empty slot" : owner && owner.Crafted(slot.Item.Weapon-1)
                    ? FishingProfile.Weapons[slot.Item.Weapon-1].name : slot.Item.NameAt(netLevel);
                detail.text = empty ? "" : slot.Item.IsFish ? slot.HeldCatch.Grade(slot.Item) :
                    slot.Item.IsFood ? "Fish food" : slot.Item.UseEffect != ItemUseEffect.None ? "Consumable" : "Equipment";
            }
        }

        private void Start()
        {
            if (!inventory) return;
            canvas = GetComponentInParent<Canvas>();
            menu = LanternWatchMenu.Create(gameObject.scene, "DiverPack", 70, true, out view);
            if (!menu) return;
            inventoryPanel.SetActive(false);
            // The scene keeps the old quick-slot artwork under this component.
            // The content builder instead attaches it directly to the canvas.
            if (canvas && canvas.gameObject != gameObject)
            {
                foreach (Transform child in transform) child.gameObject.SetActive(false);
                var selector = canvas.GetComponentInChildren<InventorySlotSelector>(true);
                if (selector) selector.gameObject.SetActive(false);
            }
            if (selectedText) selectedText.gameObject.SetActive(false);
            if (inventory.TryGetComponent<FishingHUD>(out var fishing)) fishing.HideLegacyWallet();
            hud = view.Q("dive-hud");
            Instruments = new DiveInstruments(hud);
            if (canvas)
                foreach (var meters in canvas.GetComponentsInChildren<PlayerVitalsHUD>())
                    meters.Bind(Instruments);
            pack = view.Q("backpack");
            ghost = view.Q<Image>("drag");
            interaction = inventory.GetComponent<DiveInteraction>();
            inventory.HUD=this;
            hud.Q<Label>("journal-key").text = interaction ? interaction.JournalKey.ToString() : "J";
            hud.Q<Label>("pack-key").text = inventory.ToggleKey.ToString();
            strip=pack.Q<Label>("selection").parent;
            var close = pack.Q<Button>("close");
            close.text = $"Close    [{inventory.ToggleKey}]";
            close.clicked += () => inventory.SetOpen(false);
            bar = hud.Q("quick");
            quick = new Slot[Mathf.Min(PlayerInventory.QuickSlots, inventory.SlotCapacity)];
            for (int i = 0; i < quick.Length; i++)
            {
                if (i > 0)
                {
                    var divider = new VisualElement();
                    divider.AddToClassList("separator");
                    bar.Add(divider);
                }
                quick[i] = new Slot(bar, i, true);
            }
            guides=new VisualElement {name="hotbar-guides", pickingMode=PickingMode.Ignore};
            bar.Add(guides);
            field=new Label {name="field-controls"};
            controls=new Label {name="item-controls"};
            guides.Add(field);
            guides.Add(controls);
            var face=Resources.Load<Font>("FredokaOne-Regular");
            if(face) field.style.unityFontDefinition=FontDefinition.FromFont(face);
            if(interaction && interaction.GuidanceFace)
            {
                controls.style.unityFontDefinition=FontDefinition.FromFont(interaction.GuidanceFace);
                controls.style.unityFontStyleAndWeight=interaction.GuidanceStyle;
            }
            // Only the open pack accepts input. The wallet and hotbar sit over the game.
            view.pickingMode = PickingMode.Ignore;
            hud.Query().ForEach(element => element.pickingMode = PickingMode.Ignore);
            Refresh();
        }

        private void BuildGrid()
        {
            Cancel();
            var grid = pack.Q("grid");
            grid.Clear();
            cells = new Slot[inventory.SlotCapacity];
            for (int i = 0; i < cells.Length; i++)
            {
                int index = i;
                var cell = cells[i] = new Slot(grid, i, false);
                cell.root.style.height = 89;
                cell.root.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (e.button != 0 || pressed >= 0) return;
                    pressed = index;
                    origin = e.position;
                    cell.root.CapturePointer(e.pointerId);
                });
                cell.root.RegisterCallback<PointerMoveEvent>(Move);
                cell.root.RegisterCallback<PointerUpEvent>(Release);
                cell.root.RegisterCallback<PointerCaptureOutEvent>(_ => Cancel());
            }
        }

        private void Move(PointerMoveEvent e)
        {
            if (pressed < 0 || pressed >= inventory.Slots.Count || inventory.Slots[pressed].IsEmpty) return;
            Vector2 point = e.position;
            if (!dragging && (point - origin).sqrMagnitude < 25) return;
            dragging = true;
            ghost.sprite = inventory.Slots[pressed].Portrait(NetLevel,profile);
            point = pack.WorldToLocal(point);
            ghost.style.left = point.x - 29;
            ghost.style.top = point.y - 29;
            ghost.style.display = DisplayStyle.Flex;
        }

        private void Release(PointerUpEvent e)
        {
            if (pressed < 0 || e.button != 0) return;
            int from = pressed;
            bool moved = dragging;
            cells[from].root.ReleasePointer(e.pointerId);
            Cancel();
            if (!inventory.IsOpen) return;
            if (moved)
                for(int i=0;i<quick.Length;i++)
                    if(quick[i].root.worldBound.Contains(e.position))
                    {
                        if(from!=i) inventory.Rearrange(from,i);
                        return;
                    }
            if (!pack.Q("pockets").worldBound.Contains(e.position)) return;
            if (moved)
            {
                for (int i = 0; i < cells.Length; i++)
                    if (i != from && cells[i].root.worldBound.Contains(e.position))
                    {
                        inventory.Rearrange(from, i);
                        break;
                    }
            }
            else if (cells[from].root.worldBound.Contains(e.position))
            {
                if (inventory.OnlineSelection != null) inventory.OnlineSelection(from);
                else inventory.ToggleSlot(from);
            }
        }

        private void Cancel()
        {
            pressed = -1;
            dragging = false;
            if (ghost != null) ghost.style.display = DisplayStyle.None;
        }

        private void OnEnable()
        {
            if (!inventory) return;
            profile = inventory.GetComponent<FishingProfile>();
            if (profile) profile.NetChanged += Refresh;
            inventory.Changed += Refresh;
            if (menu && view != null && pack != null) Refresh();
        }

        private void OnDisable()
        {
            if (inventory) inventory.Changed -= Refresh;
            if (profile) profile.NetChanged -= Refresh;
            Cancel();
            if (view != null) view.style.display = DisplayStyle.None;
            RestoreCanvas();
        }

        private void HideCanvas()
        {
            if (!canvas || !canvas.enabled) return;
            canvas.enabled = false;
            hidingCanvas = true;
        }

        private void RestoreCanvas()
        {
            if (hidingCanvas && canvas) canvas.enabled = true;
            hidingCanvas = false;
        }

        private void OnDestroy()
        {
            if(inventory && inventory.HUD==this) inventory.HUD=null;
            if (menu) Destroy(menu.gameObject);
        }

        // The quick bar owns both rows. UI Toolkit lays them out upwards
        // from the bar's upper edge, including wrapped text and selection borders.
        internal void Guidance(string items,string weapon)
        {
            if (guides==null) return;
            Set(controls,items);
            Set(field,weapon);
            static void Set(Label label,string text)
            {
                text??="";
                if (label.text==text && label.style.display.keyword!=StyleKeyword.Null) return;
                label.text=text;
                label.style.display=text.Length==0 ? DisplayStyle.None : DisplayStyle.Flex;
            }
        }

        internal static Vector4 Insets(Rect safe,Vector2 pixels,Vector2 panel)
        {
            return new Vector4(safe.xMin*panel.x/pixels.x,(pixels.x-safe.xMax)*panel.x/pixels.x,
                safe.yMin*panel.y/pixels.y,safe.width*panel.x/pixels.x);
        }

        void LayoutGuides()
        {
            Vector2 panel=view.panel.visualTree.layout.size, size=bar.layout.size;
            Rect safe=Screen.safeArea;
            if (!float.IsFinite(panel.x+panel.y+size.x+size.y) || panel.x<=0 || panel.y<=0 ||
                safe.width<=0 || safe.height<=0 || Screen.width<1 || Screen.height<1) return;
            var inset=Insets(safe,new Vector2(Screen.width,Screen.height),panel);
            if (lastPanel==panel && lastBar==size && lastSafe==safe && lastArea==inset) return;
            lastArea=inset;
            lastPanel=panel;
            lastBar=size;
            lastSafe=safe;
            hud.style.top=(Screen.height-safe.yMax)*panel.y/Screen.height;
            hud.style.left=inset.x;
            hud.style.right=inset.y;
            hud.style.bottom=inset.z;
            hud.EnableInClassList("narrow",inset.w<1200);
            hud.EnableInClassList("stacked",inset.w<960);
            float width=inset.w*.94f;
            guides.style.width=width;
            // Absolute children start inside the hotbar border. Match the outer slot bounds.
            guides.style.left=(size.x-width)*.5f-bar.resolvedStyle.borderLeftWidth;
            guides.style.bottom=size.y+guideGap-bar.resolvedStyle.borderBottomWidth;
        }

        private int bindingRevision=-1;
        private void LateUpdate()
        {
            if (!menu || !inventory || hud == null || pack == null) return;
            if(bindingRevision!=DiveBindings.Revision)
            {
                bindingRevision=DiveBindings.Revision;
                hud.Q<Label>("pack-key").text=inventory.ToggleKey.ToString();
                pack.Q<Button>("close").text=$"Close    [{inventory.ToggleKey}]";
                Refresh();
            }
            if (inventory.HelmInput) HideCanvas();
            else if (!inventory.IsOpen) RestoreCanvas();
            bool show = !inventory.HelmInput && !inventory.IsOpen && !inventory.MenuOpen && (!canvas || canvas.enabled);
            hud.EnableInClassList("hidden", !show);
            if(show)
            {
                LayoutGuides();
                if (interaction) interaction.UpdateGuidance();
            }
            long money = profile ? profile.Balance : 0;
            if (displayedBalance == money) return;
            displayedBalance = money;
            hud.Q<Label>("funds").text = pack.Q<Label>("money").text = "$" + money.ToString("N0");
        }

        private void Refresh()
        {
            if (!menu || !inventory || view == null || pack == null) return;
            if (cells == null || cells.Length != inventory.SlotCapacity) BuildGrid();
            view.style.display = DisplayStyle.Flex;
            bool open = inventory.IsOpen;
            pack.EnableInClassList("hidden", !open);
            var parent=open ? strip : hud;
            if (bar.parent!=parent) parent.Add(bar);
            guides.style.display=open ? DisplayStyle.None : DisplayStyle.Flex;
            if (!open) Cancel();
            if (open || inventory.HelmInput) HideCanvas();
            else RestoreCanvas();
            int used = 0;
            for (int i = 0; i < cells.Length; i++)
            {
                var slot = i < inventory.Slots.Count ? inventory.Slots[i] : null;
                bool chosen = i == inventory.SelectedIndex;
                if (i < quick.Length) quick[i].Draw(slot, chosen, NetLevel, profile);
                if (open) cells[i].Draw(slot, chosen, NetLevel, profile);
                if (slot != null && !slot.IsEmpty) used++;
            }
            if (!open) return;
            pack.Q<Label>("capacity").text = $"{inventory.FishCount} / {inventory.FishCapacity}";
            pack.Q<Label>("slots-used").text = $"{used} / {cells.Length} slots in use";
            int index = inventory.SelectedIndex;
            pack.Q<Label>("selection").text = index < 0 ? $"Select with 1–{Mathf.Min(9, cells.Length)} or click" : $"Slot {index + 1} selected";
            var selected = inventory.SelectedSlot;
            var item = selected == null || selected.IsEmpty ? null : selected.Item;
            pack.Q<Label>("item-title").text = item ? item.NameAt(NetLevel) : "Drag to move";
            string action = "", info = item ? item.Description : "Slots 1–3 appear on your quick bar.";
            if (item)
            {
                if (profile && profile.Crafted(item.Weapon-1))
                {
                    var recipe=FishingProfile.Weapons[item.Weapon-1];
                    pack.Q<Label>("item-title").text=recipe.name;
                    info=recipe.effect+"   ·   "+info;
                }
                if (item.IsNet) action = $"Up to {(profile ? profile.NetCatchLimit : 1)} fish per scoop"+
                    (profile && profile.Study.uses>0?$"  ·  Reinforced mesh ×{profile.Study.uses}":"");
                else if (item.Weapon==1) action="[Left click] Swing";
                else if (item.Weapon==2) action="[Left click] Stab  [Right click] Throw";
                else if (item.IsFood) action = $"[{inventory.DropFishKey}] Scatter underwater";
                else if (item.IsFish) action = $"[{inventory.DropFishKey}] Drop one · Hold to repeat";
                else if (item.UseEffect == ItemUseEffect.RestoreHealth) action = $"Left click or [{inventory.UseKey}] to heal";
                else if (item.UseEffect != ItemUseEffect.None) action = $"[{inventory.UseKey}] Use";
                if (selected.Catches.Count > 0)
                {
                    var fish = selected.HeldCatch;
                    info = $"{fish.MarketGrade(item)}   ·   {fish.length * 100:0} cm   ·   {fish.depth:F1} m deep   ·   ${fish.SalePrice:N0}" +
                        (fish.Heavy(item) ? "   ·   Heavy" : "   ·   Sell at the boat");
                }
            }
            pack.Q<Label>("item-action").text = action;
            pack.Q<Label>("note").text = info;
        }
    }
}
