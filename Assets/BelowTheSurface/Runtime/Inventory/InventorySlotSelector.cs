using BelowTheSurface.Inventory;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Draws the three quick slots. PlayerInventory owns input and selection.</summary>
public sealed class InventorySlotSelector : MonoBehaviour
{
    [SerializeField] private PlayerInventory inventory;
    [SerializeField] private GameObject invSlot1Sel;
    [SerializeField] private GameObject invSlot2Sel;
    [SerializeField] private GameObject invSlot3Sel;
    [Tooltip("Show items on selection or when the inventory is open. Leave the frames visible at rest.")]
    [SerializeField] private bool hideItemsWhenIdle;
    [SerializeField] private Image[] icons = new Image[3];
    [SerializeField] private Text[] counts = new Text[3];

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
        int index = inventory.SelectedIndex;
        if (invSlot1Sel != null) invSlot1Sel.SetActive(index == 0);
        if (invSlot2Sel != null) invSlot2Sel.SetActive(index == 1);
        if (invSlot3Sel != null) invSlot3Sel.SetActive(index == 2);

        bool showItems = !hideItemsWhenIdle || index >= 0 || inventory.IsOpen;
        for (int i = 0; i < icons.Length; i++)
        {
            InventorySlot slot = i < inventory.Slots.Count ? inventory.Slots[i] : null;
            bool occupied = showItems && slot != null && !slot.IsEmpty;
            if (icons[i] != null)
            {
                icons[i].sprite = occupied ? slot.Item.Icon : null;
                icons[i].enabled = icons[i].sprite != null;
            }
            if (i < counts.Length && counts[i] != null)
                counts[i].text = occupied && slot.Quantity > 1 ? $"×{slot.Quantity}" : "";
        }
    }
}
