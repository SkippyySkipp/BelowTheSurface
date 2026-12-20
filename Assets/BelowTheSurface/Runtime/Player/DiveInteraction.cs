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
        private FishingProfile profile;
        [SerializeField, Min(1)] private float suctionReach = 5f;
        [SerializeField, Min(.1f)] private float catchInterval = .35f;
        private float nextCatch, nextFood;
        [SerializeField, Min(1)] private float foodCooldown = 20f;
        internal System.Action OnlineFood;
        internal System.Func<bool, string> DiveAction;
        internal void PlayDiveAction(bool scoop)
        {
            LastMotion = scoop ? Motion.Scoop : Motion.Pearl;
            ActionSequence++;
        }
        private bool CanFeed => motor.enabled && motor.IsSwimming && vitals.HeadUnderwater &&
            !motor.Climbing && school && inventory.SelectedSlot?.Item?.IsFood == true && !inventory.SelectedSlot.IsEmpty;

        internal string Feed()
        {
            if (!CanFeed) return null;
            if (Time.time < nextFood) return $"Fish food ready in {Mathf.CeilToInt(nextFood - Time.time)}s";
            nextFood = Time.time + foodCooldown;
            var portion = inventory.SelectedSlot;
            school.ScatterFood(eye, portion.Item.EffectAmount);
            inventory.RemoveOne(portion);
            return "Fish food scattered";
        }
        public int ActionSequence { get; private set; }
        public enum Motion { Grab, Climb, Scoop, Vacuum, Pearl }
        internal ItemDefinition Intake { get; private set; }
        public Motion LastMotion { get; private set; }
        private float CatchReach => profile.UsingVacuum ? suctionReach : reach;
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
            profile = GetComponent<FishingProfile>();
            InteractionText.Apply(prompt, 30, 780, 1.65f);
            boardHint = "Hold Space to climb aboard";
            hud = GetComponent<FishingHUD>();
            marketHint = $"[ {interact} ]   Fish market";
            pickupHint = $"[ {interact} ]   Pick up";
        }

        private void LateUpdate()
        {
            if (motor.Climbing) { Show(null); return; }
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
            if (!inventory.IsOpen && keyboard != null && keyboard[inventory.DropFishKey].wasPressedThisFrame && CanFeed)
            {
                if (OnlineFood != null) OnlineFood();
                else ReceiveFeedback(Feed());
                Show(feedback);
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
            if (motor.IsSwimming && keyboard?.spaceKey.wasPressedThisFrame == true && CanBoard())
            {
                if (OnlineBoard != null) OnlineBoard();
                else Climb();
                return;
            }
            string special = motor.IsSwimming && vitals.HeadUnderwater ? DiveAction?.Invoke(pressed) : null;
            if (special != null)
            {
                Show(special);
                return;
            }
            float minDot = Mathf.Cos(aimAngle * Mathf.Deg2Rad);
            if (school && school.FindDrop(eye, reach, minDot, out int drop) is ItemDefinition dropped)
            {
                if (pressed && OnlineAction != null) { OnlineAction(false); return; }
                Show(!pressed ? $"{pickupHint} {dropped.DisplayName}" : PickUp(drop));
                return;
            }
            if (!motor.IsSwimming)
            {
                var focus = profile.Focus;
                if (focus == FishingProfile.Station.Vacuum)
                {
                    if (pressed && profile.HasVacuum)
                    {
                        if (OnlineVacuum != null) OnlineVacuum();
                        else ToggleVacuum();
                    }
                    Show(!profile.HasVacuum ? "Buy a vacuum at Upgrades" : profile.VacuumTaken ? "[E] Return vacuum" : "[E] Take vacuum");
                    return;
                }
                bool trade = hud && hud.CanTrade && (int)focus >= 0 && (int)focus <= 2;
                if (trade && pressed) hud.Show(true);
                Show(trade && !pressed ? profile.Focus switch {
                    FishingProfile.Station.Gear => "[E] Upgrade shop",
                    FishingProfile.Station.Storage => "[E] Boat storage",
                    _ => marketHint
                } : null);
                return;
            }
            int target = school && vitals.HeadUnderwater
                ? school.FindTarget(eye, CatchReach, minDot) : -1;
            if (target >= 0 && targetItem != school.SpeciesAt(target))
            {
                targetItem = school.SpeciesAt(target);
                catchHint = $"[ {interact} ]   Catch {targetItem.DisplayName}";
            }
            if (target >= 0 && !inventory.NetEquipped && !profile.UsingVacuum) { Show(Time.time < feedbackUntil ? feedback : "Equip fishing net to catch"); return; }
            if (target >= 0 && pressed)
            {
                if (OnlineAction != null) OnlineAction(false);
                else ReceiveFeedback(TakeFish(target));
            }

            bool board = CanBoard();

            Show(Time.time < feedbackUntil ? feedback : target >= 0 ? (profile.UsingVacuum ? "[E] Vacuum to boat" : catchHint) : board ? boardHint : null);
        }

        public void SetBoardingPoint(Transform point) => entry = point;

        internal void DropCarriedItems()
        {
            profile.VacuumTaken = false;
            if (school) school.DropCarried(inventory, motor.IsSwimming);
        }

        public void ReceiveFeedback(string message)
        {
            feedback = message;
            feedbackUntil = Time.time + 1.15f;
        }

        public string ExecuteNetworkAction(bool drop)
        {
            if (!motor.enabled || motor.Climbing || !school) return null;
            if (drop)
            {
                school.Drop(inventory, eye, motor.IsSwimming);
                return null;
            }
            float minDot = Mathf.Cos(aimAngle * Mathf.Deg2Rad);
            if (school.FindDrop(eye, reach, minDot, out int loose))
                return PickUp(loose);
            if (!motor.IsSwimming) return null;
            int fish = vitals.HeadUnderwater ? school.FindTarget(eye, CatchReach, minDot) : -1;
            if (fish >= 0 && !inventory.NetEquipped && !profile.UsingVacuum) return "Equip fishing net to catch";
            if (fish >= 0) return TakeFish(fish);

            return null;
        }

        private string PickUp(int index)
        {
            if (!school.PickUp(index, inventory)) return "Inventory full";
            LastMotion = Motion.Grab;
            ActionSequence++;
            return "Items recovered";
        }

        private string TakeFish(int index)
        {
            if (Time.time < nextCatch) return null;
            bool vacuum = profile.UsingVacuum;
            if (!school.Catch(index, inventory, vacuum ? profile : null))
                return !vacuum ? "Inventory full" : profile.Boat.HoldCount >= profile.Boat.Capacity
                    ? "Boat storage full" : "Vacuum full - withdraw or sell fish";
            nextCatch = Time.time + catchInterval / (vacuum ? profile.Boat.Speed : 1);
            Intake = vacuum ? school.SpeciesAt(index) : null;
            LastMotion = vacuum ? Motion.Vacuum : Motion.Scoop;
            ActionSequence++;
            return (vacuum ? "Boat hold +1   " : "+1   ") + school.SpeciesAt(index).DisplayName;
        }

        internal System.Action OnlineBoard, OnlineVacuum;
        internal void ToggleVacuum()
        {
            if (!profile.HasVacuum || profile.Focus != FishingProfile.Station.Vacuum) return;
            profile.VacuumTaken = !profile.VacuumTaken;
        }

        internal void Climb()
        {
            if (!motor.enabled || !motor.IsSwimming || !CanBoard() || !motor.BeginClimb(entry.root)) return;
            LastMotion = Motion.Climb;
            ActionSequence++;
        }

        internal bool CanBoard()
        {
            if (!entry || vitals.HeadUnderwater) return false;
            Vector3 p = entry.root.InverseTransformPoint(transform.position);
            float end = Mathf.Clamp(p.z, -2.1f, 2.1f);
            return new Vector2(p.x, p.z - end).sqrMagnitude < 2.1f * 2.1f;
        }

        internal string RescueHint { get; set; }
        private void Show(string label)
        {
            if (!motor.MenuOpen && !motor.Climbing && motor.enabled && !inventory.IsOpen && Time.time >= feedbackUntil)
                label = motor.IsSwimming && CanBoard() && label == null ? boardHint : label ?? RescueHint;
            var panel = prompt.transform.parent.gameObject;
            if (panel.activeSelf != (label != null)) panel.SetActive(label != null);
            if (label != null && prompt.text != label) prompt.text = label;
        }
    }
}
