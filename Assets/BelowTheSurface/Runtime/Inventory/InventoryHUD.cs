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

        private void Update()
        {
            if (inventory == null) return;
            if (inventoryPanel != null) inventoryPanel.SetActive(inventory.IsOpen);
            InventorySlot selected = inventory.SelectedSlot;
            if (selectedText != null)
                selectedText.text = selected == null ? "INVENTORY EMPTY" : $"SELECTED: {selected.Item.DisplayName} x{selected.Quantity}";
            if (inventoryText == null) return;
            builder.Clear();
            builder.AppendLine("INVENTORY");
            for (int i = 0; i < inventory.Slots.Count; i++)
                builder.AppendLine($"{i + 1}. {inventory.Slots[i].Item.DisplayName} x{inventory.Slots[i].Quantity}");
            inventoryText.text = builder.ToString();
        }
    }
}
