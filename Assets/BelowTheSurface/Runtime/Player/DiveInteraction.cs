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
        public System.Action<bool> OnlineAction { get; set; }

        private void Awake()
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
            if (inventory.MenuOpen && (!hud || !hud.Open)) return;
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
                (OnlineAction != null || school.Drop(inventory, eye, motor.IsSwimming)))
            {
                OnlineAction?.Invoke(true);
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
                if (pressed && OnlineAction != null) { OnlineAction(false); return; }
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
            if (target >= 0 && !inventory.NetEquipped) { Show("Equip fishing net to catch"); return; }
            if (target >= 0 && pressed)
            {
                if (OnlineAction != null) OnlineAction(false);
                else ReceiveFeedback(school.Catch(target, inventory) ? "+1   " + targetItem.DisplayName : "Inventory full");
            }

            bool board = CanBoard();
            if (board && pressed && target < 0)
            {
                if (OnlineAction != null) OnlineAction(false);
                else motor.Board(entry);
            }
            Show(Time.time < feedbackUntil ? feedback : target >= 0 ? catchHint : board ? boardHint : null);
        }

        public void SetBoardingPoint(Transform point) => entry = point;

        public void ReceiveFeedback(string message)
        {
            feedback = message;
            feedbackUntil = Time.time + 1.15f;
        }

        public string ExecuteNetworkAction(bool drop)
        {
            if (!motor.enabled || !school) return null;
            if (drop)
            {
                school.Drop(inventory, eye, motor.IsSwimming);
                return null;
            }
            float minDot = Mathf.Cos(aimAngle * Mathf.Deg2Rad);
            if (school.FindDrop(eye, reach, minDot, out int loose))
                return school.PickUp(loose, inventory) ? "Fish recovered" : "Inventory full";
            if (!motor.IsSwimming) return null;
            int fish = vitals.HeadUnderwater ? school.FindTarget(eye, reach, minDot) : -1;
            if (fish >= 0 && !inventory.NetEquipped) return "Equip fishing net to catch";
            if (fish >= 0) return school.Catch(fish, inventory) ? "+1   " + school.SpeciesAt(fish).DisplayName : "Inventory full";
            if (CanBoard()) motor.Board(entry);
            return null;
        }

        private bool CanBoard()
        {
            if (!entry || vitals.HeadUnderwater) return false;
            Vector3 p = entry.root.InverseTransformPoint(transform.position);
            float end = Mathf.Clamp(p.z, -2.1f, 2.1f);
            return new Vector2(p.x, p.z - end).sqrMagnitude < 2.1f * 2.1f;
        }

        private void Show(string label)
        {
            var panel = prompt.transform.parent.gameObject;
            if (panel.activeSelf != (label != null)) panel.SetActive(label != null);
            if (label != null && prompt.text != label) prompt.text = label;
        }
    }
}
