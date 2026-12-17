using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BelowTheSurface.Player
{
    public sealed class DiveInteraction : MonoBehaviour
    {
        [SerializeField] private Transform eye;
        [SerializeField] private Transform entry;
        [SerializeField] private FishSchool school;
        [SerializeField] private Text prompt;
        [SerializeField] private Key interact = Key.E;
        [SerializeField] private Key journal = Key.J;
        [SerializeField, Min(.5f)] private float reach = 2.7f;
        [SerializeField, Range(5, 45)] private float aimAngle = 21;
        private PlayerInventory inventory;
        private PlayerVitals vitals;
        private BoatTestPlayer motor;
        private float feedbackUntil;
        private FishingHUD hud;
        private ItemDefinition targetItem;
        private string feedback, boardHint, catchHint, marketHint, pickupHint;

        private void Start()
        {
            inventory = GetComponent<PlayerInventory>();
            vitals = GetComponent<PlayerVitals>();
            motor = GetComponent<BoatTestPlayer>();
            boardHint = $"[ {interact} ]   Climb aboard";
            hud = GetComponent<FishingHUD>();
            marketHint = $"[ {interact} ]   Fish market";
            pickupHint = $"[ {interact} ]   Pick up fish";
        }

        private void LateUpdate()
        {
            var keyboard = Keyboard.current;
            bool pressed = keyboard != null && keyboard[interact].wasPressedThisFrame;
            if (hud && hud.Open)
            {
                if (pressed || keyboard != null && (keyboard[journal].wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame))
                    hud.Close();
                Show(null);
                return;
            }
            if (hud && motor.enabled && keyboard != null && keyboard[journal].wasPressedThisFrame)
            {
                hud.Show(false);
                Show(null);
                return;
            }
            if (motor.enabled && school && keyboard != null && keyboard[inventory.DropFishKey].wasPressedThisFrame &&
                school.Drop(inventory, eye, motor.IsSwimming))
            {
                feedbackUntil = 0;
                Show(null);
                return;
            }
            if (!motor.enabled || inventory.IsOpen)
            {
                Show(null);
                return;
            }
            float minDot = Mathf.Cos(aimAngle * Mathf.Deg2Rad);
            if (school && school.FindDrop(eye, reach, minDot, out int drop))
            {
                Show(!pressed ? pickupHint : school.PickUp(drop, inventory) ? null : "Inventory full");
                return;
            }
            if (!motor.IsSwimming)
            {
                bool trade = hud && hud.CanTrade;
                if (trade && pressed) hud.Show(true);
                Show(trade && !pressed ? marketHint : null);
                return;
            }
            int target = school && vitals.HeadUnderwater
                ? school.FindTarget(eye, reach, minDot) : -1;
            if (target >= 0 && targetItem != school.SpeciesAt(target))
            {
                targetItem = school.SpeciesAt(target);
                catchHint = $"[ {interact} ]   Catch {targetItem.DisplayName}";
            }
            if (target >= 0 && pressed)
            {
                feedback = school.Catch(target, inventory) ? "+1   " + targetItem.DisplayName : "Inventory full";
                feedbackUntil = Time.time + 1.15f;
            }

            // Distance to the hull, not to the aft spawn. The bow is also a valid boarding point.
            bool board = false;
            if (entry && !vitals.HeadUnderwater)
            {
                Vector3 p = entry.root.InverseTransformPoint(transform.position);
                float end = Mathf.Clamp(p.z, -2.1f, 2.1f);
                board = new Vector2(p.x, p.z - end).sqrMagnitude < 2.1f * 2.1f;
                if (board && pressed) motor.Board(entry);
            }
            Show(Time.time < feedbackUntil ? feedback : target >= 0 ? catchHint : board ? boardHint : null);
        }

        private void Show(string label)
        {
            var panel = prompt.transform.parent.gameObject;
            if (panel.activeSelf != (label != null)) panel.SetActive(label != null);
            if (label != null && prompt.text != label) prompt.text = label;
        }
    }
}
