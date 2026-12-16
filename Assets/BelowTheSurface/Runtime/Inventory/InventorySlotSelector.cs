using UnityEngine;
using UnityEngine.InputSystem;

public class InventorySlotSelector : MonoBehaviour
{
    [SerializeField] private GameObject invSlot1Sel;
    [SerializeField] private GameObject invSlot2Sel;
    [SerializeField] private GameObject invSlot3Sel;

    private int selectedSlot = -1;

    private void Awake()
    {
        // Automatically uses the three named children under InvSlotSel.
        if (invSlot1Sel == null) invSlot1Sel = transform.Find("InvSlot1Sel")?.gameObject;
        if (invSlot2Sel == null) invSlot2Sel = transform.Find("InvSlot2Sel")?.gameObject;
        if (invSlot3Sel == null) invSlot3Sel = transform.Find("InvSlot3Sel")?.gameObject;
    }

    private void Start()
    {
        UpdateVisuals();
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;

        if (keyboard.digit1Key.wasPressedThisFrame) ToggleSlot(0);
        if (keyboard.digit2Key.wasPressedThisFrame) ToggleSlot(1);
        if (keyboard.digit3Key.wasPressedThisFrame) ToggleSlot(2);
    }

    private void ToggleSlot(int slot)
    {
        selectedSlot = selectedSlot == slot ? -1 : slot;
        UpdateVisuals();
    }

    private void UpdateVisuals()
    {
        if (invSlot1Sel != null) invSlot1Sel.SetActive(selectedSlot == 0);
        if (invSlot2Sel != null) invSlot2Sel.SetActive(selectedSlot == 1);
        if (invSlot3Sel != null) invSlot3Sel.SetActive(selectedSlot == 2);
    }
}
