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
                    ? "" : $"[{inventory.UseKey}]  Use {selected.Item.DisplayName}";

            if (!inventory.IsOpen || inventoryText == null) return;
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
    }
}
