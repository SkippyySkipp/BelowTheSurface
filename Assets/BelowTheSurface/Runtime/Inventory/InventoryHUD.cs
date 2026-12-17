using System.Text;
using UnityEngine;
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
            if (inventory != null) inventory.Changed -= Refresh;
        }

        private void Refresh()
        {
            if (inventoryPanel != null) inventoryPanel.SetActive(inventory.IsOpen);
            InventorySlot selected = inventory.SelectedSlot;
            if (selectedText != null)
                selectedText.text = selected == null || selected.IsEmpty
                    ? "" : selected.Item.IsFish ? $"[{inventory.DropFishKey}]  Drop {selected.Item.DisplayName}"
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
            int filled = 0;
            for (int i = 0; i < cells.Length; i++)
            {
                var cell = cells[i];
                var slot = i < inventory.Slots.Count ? inventory.Slots[i] : null;
                bool hasItem = slot != null && !slot.IsEmpty;
                bool chosen = inventory.SelectedIndex == i;
                if (hasItem) filled++;
                cell.background.gameObject.SetActive(i < inventory.SlotCapacity);
                cell.background.color = chosen ? active : hasItem ? occupied : vacant;
                cell.icon.sprite = hasItem ? slot.Item.Icon : null;
                cell.icon.enabled = cell.icon.sprite != null;
                cell.label.text = hasItem ? slot.Item.DisplayName : chosen ? "Empty" : "";
                cell.quantity.text = hasItem ? "×" + slot.Quantity : "";
                cell.key.color = chosen ? new Color32(255, 213, 125, 255) : new Color32(141, 187, 201, 255);
            }
            capacity.text = $"{filled} / {inventory.SlotCapacity}   SLOTS";
            bool equipped = selected != null && !selected.IsEmpty;
            inventoryText.text = equipped ? selected.Item.DisplayName : "Select a slot";
            description.text = equipped ? selected.Item.Description : "Number keys equip items. Press again to put one away.";
            if (equipped && selected.Catches.Count > 0)
            {
                int total = 0;
                foreach (var fish in selected.Catches) total += fish.price;
                description.text = $"{selected.Item.Rarity}    /    ${total:N0} for this stack    /    Sell at the boat";
            }
            string use = equipped && selected.Item.UseEffect != ItemUseEffect.None ? $"[ {inventory.UseKey} ]   Use        " : "";
            if (equipped && selected.Item.IsFish) use = $"[ {inventory.DropFishKey} ]   Drop one        ";
            actions.text = $"{use}[ {inventory.ToggleKey} ]   Close";
        }
    }
}
