using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BelowTheSurface.Inventory
{
    public sealed class InventoryHUD : MonoBehaviour
    {
        [SerializeField] private PlayerInventory inventory;
        [SerializeField] private GameObject inventoryPanel;
        [SerializeField] private Text inventoryText;
        [SerializeField] private Text selectedText;
        [System.Serializable]
        public struct Cell
        {
            public Image background, icon;
            public Text key, label, quantity;
        }
        [SerializeField] private Cell[] cells;
        [SerializeField] private Text capacity, description, actions;
        [SerializeField] private Color active = new Color32(20, 118, 127, 255);
        [SerializeField] private Color occupied = new Color32(34, 65, 88, 255);
        [SerializeField] private Color vacant = new Color32(19, 42, 61, 255);
        private readonly StringBuilder builder = new();
        private int dragFrom = -1;
        private Image dragIcon;

        private void Start()
        {
            if (!inventory || cells == null || cells.Length == 0) return;
            var canvas = cells[0].background.GetComponentInParent<Canvas>().rootCanvas;
            dragIcon = new GameObject("Dragged item", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            dragIcon.transform.SetParent(canvas.transform, false);
            dragIcon.rectTransform.sizeDelta = new Vector2(52, 52);
            dragIcon.raycastTarget = false;
            dragIcon.gameObject.SetActive(false);
            for (int i = 0; i < cells.Length; i++)
            {
                int slot = i;
                var target = cells[i].background;
                target.raycastTarget = true;
                var events = target.gameObject.AddComponent<EventTrigger>();
                Bind(events, EventTriggerType.BeginDrag, pointer => BeginDrag(slot, pointer));
                Bind(events, EventTriggerType.Drag, MoveDragIcon);
                Bind(events, EventTriggerType.Drop, _ =>
                {
                    if (dragFrom >= 0) inventory.Rearrange(dragFrom, slot);
                });
                Bind(events, EventTriggerType.EndDrag, _ => EndDrag());
            }
        }

        private static void Bind(EventTrigger events, EventTriggerType type, System.Action<PointerEventData> handler)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(data => handler((PointerEventData)data));
            events.triggers.Add(entry);
        }

        private void BeginDrag(int slot, PointerEventData pointer)
        {
            if (!inventory.IsOpen || pointer.button != PointerEventData.InputButton.Left ||
                slot >= inventory.Slots.Count || inventory.Slots[slot].IsEmpty) return;
            dragFrom = slot;
            dragIcon.sprite = inventory.Slots[slot].Item.Icon;
            dragIcon.transform.SetAsLastSibling();
            dragIcon.gameObject.SetActive(dragIcon.sprite != null);
            MoveDragIcon(pointer);
        }

        private void MoveDragIcon(PointerEventData pointer)
        {
            if (dragFrom >= 0 && RectTransformUtility.ScreenPointToWorldPointInRectangle(
                    (RectTransform)dragIcon.transform.parent, pointer.position, pointer.pressEventCamera, out var point))
                dragIcon.transform.position = point;
        }

        private void EndDrag()
        {
            dragFrom = -1;
            if (dragIcon) dragIcon.gameObject.SetActive(false);
        }

        public void Configure(PlayerInventory playerInventory, GameObject panel, Text listText, Text selectionText)
        {
            inventory = playerInventory;
            inventoryPanel = panel;
            inventoryText = listText;
            selectedText = selectionText;
        }

        private void OnEnable()
        {
            if (inventory == null) return;
            inventory.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            EndDrag();
            if (inventory != null) inventory.Changed -= Refresh;
        }

        private void OnDestroy()
        {
            if (dragIcon) Destroy(dragIcon.gameObject);
        }

        private void Refresh()
        {
            EndDrag();
            if (inventoryPanel != null) inventoryPanel.SetActive(inventory.IsOpen);
            InventorySlot selected = inventory.SelectedSlot;
            if (selectedText != null)
                selectedText.text = selected == null || selected.IsEmpty
                    ? "" : selected.Item.IsFood ? $"[{inventory.DropFishKey}]  Scatter {selected.Item.DisplayName} underwater"
                    : selected.Item.IsFish ? $"[{inventory.DropFishKey}]  Drop {selected.Item.DisplayName}"
                    : $"[{inventory.UseKey}]  Use {selected.Item.DisplayName}";

            if (!inventory.IsOpen || inventoryText == null) return;
            if (cells != null && cells.Length >= inventory.SlotCapacity)
            {
                DrawGrid(selected);
                return;
            }
            // The original text-only HUD is still used by the content builder.
            builder.Clear();
            for (int i = 0; i < inventory.SlotCapacity; i++)
            {
                InventorySlot slot = i < inventory.Slots.Count ? inventory.Slots[i] : null;
                bool highlight = i == inventory.SelectedIndex;
                if (highlight) builder.Append("<color=#FFD576>");
                builder.Append(i + 1).Append("     ");
                if (slot == null || slot.IsEmpty)
                    builder.Append(highlight ? "Empty" : "<color=#849EAF>Empty</color>");
                else
                    builder.Append(slot.Item.DisplayName).Append("   ×").Append(slot.Quantity);
                if (highlight) builder.Append("</color>");
                builder.AppendLine();
            }
            builder.Append($"\n<size=21>1–{inventory.SlotCapacity}  Select      {inventory.UseKey}  Use      {inventory.ToggleKey}  Close</size>");
            inventoryText.text = builder.ToString();
        }

        private void DrawGrid(InventorySlot selected)
        {
            for (int i = 0; i < cells.Length; i++)
            {
                var cell = cells[i];
                var slot = i < inventory.Slots.Count ? inventory.Slots[i] : null;
                bool hasItem = slot != null && !slot.IsEmpty;
                bool chosen = inventory.SelectedIndex == i;
                cell.background.gameObject.SetActive(i < inventory.SlotCapacity);
                cell.background.color = chosen ? active : hasItem ? occupied : vacant;
                cell.icon.sprite = hasItem ? slot.Item.Icon : null;
                cell.icon.enabled = cell.icon.sprite != null;
                cell.label.text = hasItem ? slot.Item.DisplayName : chosen ? "Empty" : "";
                cell.quantity.text = hasItem ? "×" + slot.Quantity : "";
                cell.key.color = chosen ? new Color32(255, 213, 125, 255) : new Color32(141, 187, 201, 255);
            }
            capacity.text = $"{inventory.FishCount} / {inventory.FishCapacity}   FISH";
            bool equipped = selected != null && !selected.IsEmpty;
            inventoryText.text = equipped ? selected.Item.DisplayName : "Select a slot";
            description.text = equipped ? selected.Item.Description : "Drag items to rearrange. Number keys equip items.";
            if (equipped && selected.Catches.Count > 0)
            {
                int total = 0;
                foreach (var fish in selected.Catches) total += fish.price;
                var grade = selected.Catches.Count > 0 ? selected.Catches[0].Grade(selected.Item) : selected.Item.Rarity.ToString();
                foreach (var fish in selected.Catches)
                    if (fish.gale != selected.Catches[0].gale) { grade = "Mixed grades"; break; }
                description.text = $"{grade}    /    ${total:N0} for this stack    /    Sell at the boat";
            }
            string use = equipped && selected.Item.UseEffect != ItemUseEffect.None ? $"[ {inventory.UseKey} ]   Use        " : "";
            if (equipped && selected.Item.IsFood) use = $"[ {inventory.DropFishKey} ]   Scatter underwater        ";
            if (equipped && selected.Item.IsFish) use = $"[ {inventory.DropFishKey} ]   Drop one        ";
            actions.text = $"{use}[ {inventory.ToggleKey} ]   Close";
        }
    }
}
