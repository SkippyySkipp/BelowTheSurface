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
        internal Key JournalKey => journal;
        [SerializeField, Min(.5f)] private float reach = 2.7f;
        [SerializeField, Range(5, 45)] private float aimAngle = 21;
        private PlayerInventory inventory;
        private PlayerVitals vitals;
        private PlayerHealth health;
        private BoatTestPlayer motor;
        private FishingProfile profile;
        [SerializeField, Min(1)] private float suctionReach = 5f;
        [SerializeField, Min(.1f)] private float catchInterval = .35f;
        private float nextCatch, nextFood, nextDrop, nextSend;
        [SerializeField, Min(.05f)] float dropInterval = .2f;
        internal System.Action OnlineSuction;
        // Zero is a miss, positive is a pool slot + 1, negative is a stable drop ID.
        internal int AimedTarget { get; private set; }
        internal int AimedSpecies { get; private set; }
        private int beam, dropping = -1;
        private bool vacuumHeld;
        private string controls;
        internal System.Func<string> FieldGuidance;
        internal Font GuidanceFace => prompt ? prompt.font : null;
        internal FontStyle GuidanceStyle => prompt ? prompt.fontStyle : FontStyle.Normal;
        internal System.Action SoundPing;
        private (ItemDefinition, int, int, bool, bool, bool, bool, bool, bool) hintKey;

        internal void UpdateGuidance()
        {
            if (!inventory.HUD) return;
            if (!isActiveAndEnabled || !motor || !motor.enabled || motor.ServerControlled || motor.RemoteAvatar ||
                motor.MenuOpen || inventory.IsOpen || inventory.MenuOpen || (health && health.IsDead))
            {
                inventory.HUD.Guidance(null,null);
                return;
            }
            var item = inventory.SelectedSlot is { IsEmpty:false } slot ? slot.Item : null;
            int pump=profile.UsingVacuum ? 1 : profile.VacuumInHand && !inventory.NetEquipped ? motor.IsSwimming ? 2 : 3 : 0;
            var key = (item, pump, profile.Optic, RescuePickerOpen, motor.IsSwimming && profile.ActiveWeights>0,
                profile.StoryRewards && motor.IsSwimming && motor.Hooked && !motor.Carrying && !motor.Carried && !motor.HasPanel,
                profile.CanSound && !profile.Jammed && Time.time>=profile.nextPing,profile.Jammed,
                motor.IsSwimming && profile.CatchDrag>0);
            if (key != hintKey)
            {
                hintKey = key;
                controls = item == null ? "" :
                    item.IsNet ? $"[{interact}] Scoop fish" :
                    RescuePickerOpen ? "" :
                    item.IsFish ? $"[{inventory.DropFishKey}] Drop one   ·   Hold for all fish" :
                    item.IsFood ? $"[{inventory.DropFishKey}] Scatter underwater" :
                    item.UseEffect == ItemUseEffect.RestoreHealth ? $"[Left click] or [{inventory.UseKey}] Heal" :
                    item.UseEffect != ItemUseEffect.None ? $"[{inventory.UseKey}] Use" : "";
                if (pump==1) controls += $"     [Hold {interact}] Vacuum";
                if (pump==2) controls += "     Hose limit · Swim closer";
                if (pump==3) controls += $"     [Hold {interact}] Vacuum underwater";
                if (key.Item6) controls += "     [Hold R] Reel in";
                if (key.Item5) controls += "     [Shift] Weights";
                if (key.Item3 != 0) controls += key.Item3 > 0 ? "     [F] Light" : "     [N] Night Vision";
                if(key.Item7) controls+="     [Z] Sonar · Loud";
                if(key.Item8) controls+="     EMP · Instruments offline";
                if(key.Item9 && item?.IsFish!=true) controls+="     Heavy catch · Select fish to drop";
                controls = controls.Trim();
            }
            inventory.HUD.Guidance(Cursor.lockState==CursorLockMode.Locked ? controls : null,FieldGuidance?.Invoke());
        }
        [SerializeField, Min(1)] private float foodCooldown = 20f;
        internal System.Action OnlineFood;
        internal bool RescuePickerOpen { get; set; }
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
            var point = school.ScatterFood(eye, portion.Item.EffectAmount);
            PickUpLocal = transform.InverseTransformPoint(point);
            Cast(portion.Item);
            inventory.RemoveOne(portion);
            return "Fish food scattered";
        }
        public int ActionSequence { get; private set; }
        public enum Motion { Grab, Climb, Scoop, Vacuum, Pearl, Treat, Cast }

        internal void PlayTreatment(ItemDefinition kit)
        {
            Intake = kit;
            LastMotion = Motion.Treat;
            ActionSequence++;
        }

        private float nextSwing;
        private void SwingEmptyNet()
        {
            if (!inventory.NetEquipped || profile.UsingVacuum || Time.time < nextSwing) return;
            nextSwing = Time.time + .63f;
            PlayDiveAction(true);
        }

        private void Cast(ItemDefinition food = null)
        {
            Intake = food;
            LastMotion = Motion.Cast;
            ActionSequence++;
        }
        internal ItemDefinition Intake { get; private set; }
        public Motion LastMotion { get; private set; }
        private float CatchReach => profile.UsingVacuum ? suctionReach : reach;
        private float feedbackUntil;
        private FishingHUD hud;
        private ItemDefinition targetItem;
        private bool aimingAtFish;
        private string feedback, boardHint, stepHint, catchHint, marketHint, pickupHint;
        public System.Action<bool> OnlineAction { get; set; }

        private void Awake()
        {
            inventory = GetComponent<PlayerInventory>();
            vitals = GetComponent<PlayerVitals>();
            health = GetComponent<PlayerHealth>();
            motor = GetComponent<BoatTestPlayer>();
            profile = GetComponent<FishingProfile>();
            // Keep the scene HUD's original bold face for all actions, including Catch.
            var hudFont = prompt.font;
            InteractionText.Apply(prompt, 30, 780, 1.65f);
            prompt.font = hudFont ? hudFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            prompt.fontStyle = FontStyle.Bold;
            prompt.horizontalOverflow = HorizontalWrapMode.Wrap;
            prompt.resizeTextMinSize = 14;
            boardHint = $"[{interact}] Board boat";
            stepHint = $"[{interact}] Climb aboard";
            hud = GetComponent<FishingHUD>();
            marketHint = $"[ {interact} ]   Fish market";
            pickupHint = $"[ {interact} ]   Pick up";
        }

        [SerializeField] private FirstDive firstDive = new();
        private void OnDestroy() => firstDive.Dispose();

        private void OnGUI()
        {
            firstDive.Draw();
            if (Event.current.type != EventType.Repaint || !motor || !motor.enabled || motor.ServerControlled ||
                motor.RemoteAvatar || motor.MenuOpen || inventory.IsOpen || Cursor.lockState != CursorLockMode.Locked ||
                (health && health.IsDead)) return;

            if (inventory.HUD && inventory.HUD.ViewingStandings) return;
            int x = Screen.width / 2, y = Screen.height / 2;
            Color previous = GUI.color;
            GUI.color = aimingAtFish ? Color.red : Color.white;
            GUI.DrawTexture(new Rect(x - 6, y - 1, 12, 2), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x - 1, y - 6, 2, 12), Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private void LateUpdate()
        {
            firstDive.Tick(motor.HasGameplayPointer && !inventory.IsOpen && !inventory.MenuOpen &&
                !RescuePickerOpen && (!health || !health.IsDead),profile,inventory,vitals,school,eye,interact,journal);
            aimingAtFish = false;
            // A hold must begin in its own context. Never inherit a menu, rescue or pickup press.
            bool active = motor.HasGameplayPointer && !inventory.IsOpen && !inventory.MenuOpen &&
                !motor.Climbing && !RescuePickerOpen && (!health || !health.IsDead) && Keyboard.current != null;
            bool repeatVacuum = active && vacuumHeld && Keyboard.current[interact].isPressed;
            vacuumHeld = false;
            if (!active || !Keyboard.current[inventory.DropFishKey].isPressed) dropping=-1;
            else if (dropping>=0 && dropping!=inventory.SelectedIndex)
            {
                // Only follow an automatic selection after the last fish in a stack.
                dropping=dropping<inventory.Slots.Count && inventory.Slots[dropping].IsEmpty ?
                    inventory.SelectedIndex : -1;
            }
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
            if (motor.enabled && !motor.ServerControlled && !motor.RemoteAvatar && !motor.MenuOpen &&
                !inventory.IsOpen && !health.IsDead && keyboard != null)
            {
                if (keyboard.zKey.wasPressedThisFrame && profile.CanSound) SoundPing?.Invoke();
                bool lamp = keyboard.fKey.wasPressedThisFrame;
                if (lamp || keyboard.nKey.wasPressedThisFrame)
                {
                    if (lamp ? profile.Optic > 0 : profile.Optic < 0)
                        profile.RequestEquipment("powerOptic", profile.OpticOn ? 0 : profile.Optic);
                    else ReceiveFeedback(lamp ? "Equip a lamp at Dive gear" : "Equip goggles at Dive gear");
                }
            }
            bool dropPressed = active && keyboard[inventory.DropFishKey].wasPressedThisFrame;
            if (dropPressed && CanFeed)
            {
                if (OnlineFood != null) OnlineFood();
                else ReceiveFeedback(Feed());
                Show(feedback);
                return;
            }
            if (inventory.SelectedSlot is not { IsEmpty:false } || inventory.SelectedSlot.Item?.IsFish != true) dropping = -1;
            else if (dropPressed) dropping = inventory.SelectedIndex;
            if (dropping >= 0 && school && Time.time >= nextDrop)
            {
                if (OnlineAction != null) OnlineAction(true);
                else if (school.Drop(inventory, eye, motor.IsSwimming)) Cast();
                nextDrop = Time.time + dropInterval;
                feedbackUntil = 0;
                Show(null);
                return;
            }
            if (!motor.enabled || inventory.IsOpen)
            {
                Show(null);
                return;
            }
            if (AssistHint != null) { Show(AssistHint); return; }
            // One fresh interact press at a grip owns this frame. Space remains swim-up/jump.
            if (motor.IsSwimming && CanBoard())
            {
                if (active && pressed)
                {
                    if (OnlineBoard != null) OnlineBoard();
                    else Climb();
                }
                Show(motor.Climbing ? null : profile.Boat && profile.Boat.HasWorkDeck ? stepHint : boardHint);
                return;
            }
            if (profile && profile.Boat && profile.Boat.HasBell && (profile.Boat.Condition.Worst>0 || profile.Boat.Bell.Wreck))
            {
                var boat = profile.Boat;
                var repair=boat.Bell.ServiceHint(boat,motor);
                if (repair!=null) { Show(repair); return; }
                if (boat.Bell.AtPanel(boat,motor) && boat.Bell.Wreck)
                {
                    if (pressed) profile.RequestEquipment("panel",0);
                    Show(motor.HasPanel ? "Panel secured  ·  Swim to broken window" :
                        boat.Condition.stage==1 && boat.Condition.stock[2]>0 ? "[E] Carry replacement panel" :
                        $"Window {boat.Condition.breach+1}   ·   {boat.Condition.Job} underwater");
                    return;
                }
            }
            if (profile && profile.Boat && profile.Boat.HasBell && profile.Boat.Bell.AtPanel(profile.Boat,motor))
            {
                var lift = profile.Boat.Bell;
                if (lift.Direction != 0)
                {
                    if (pressed) profile.RequestEquipment("bellPanel",0);
                    Show($"{lift.Status(profile.Boat)} to {lift.Target:0} m    [{interact}] Stop");
                }
                else if (profile.Boat.AnchorDown < 1) Show("Drop the anchor at the winch first");
                else if (lift.Blocked || lift.Lock.Busy) Show(lift.Status(profile.Boat));
                else
                {
                    if (pressed) profile.RequestEquipment("bellPanel",0);
                    else if (keyboard?.upArrowKey.wasPressedThisFrame == true) profile.RequestEquipment("bellDial",-1);
                    else if (keyboard?.downArrowKey.wasPressedThisFrame == true) profile.RequestEquipment("bellDial",1);
                    else if (keyboard?.rKey.wasPressedThisFrame == true) profile.RequestEquipment("bellHome",0);
                    Show(lift.shallow && !lift.Out ? "Sail to deeper water to lower the cabin" :
                        $"[{interact}] {lift.ActionHint}\n[Down] Deeper   [Up] Shallower" + (lift.Out ? "   [R] Bring home" : ""));
                }
                return;
            }
            if (profile && profile.AtSocket(false))
            {
                if (pressed && profile.HasVacuum) profile.RequestEquipment("habitatHose",profile.ChamberHose ? 0 : 1);
                Show(!profile.HasVacuum ? "Requires fish vacuum" : profile.ChamberHose ? "[E] Disconnect vacuum" : "[E] Connect habitat vacuum");
                return;
            }
            if (profile && profile.AtSocket(true))
            {
                if (pressed) profile.RequestEquipment("habitatRope",motor.ChamberLine ? 0 : 1);
                Show(motor.ChamberLine ? "[E] Disconnect rescue line" : "[E] Clip habitat rescue line");
                return;
            }
            if (profile && profile.Boat && profile.Boat.HasBell && profile.Boat.Bell.Ready)
            {
                var bell = profile.Boat.Bell;
                var prompt = bell.Lock.Hint(motor.CabinSeat, bell.Local(profile.Boat, motor.transform.position));
                if (prompt != null) { Show(prompt); return; }
            }
            string special = motor.IsSwimming && vitals.HeadUnderwater ? DiveAction?.Invoke(pressed) : null;
            if (special != null)
            {
                Show(special);
                return;
            }
            float minDot = Mathf.Cos(aimAngle * Mathf.Deg2Rad);
            if (school && school.FindDrop(eye, reach, minDot, out int drop, profile) is ItemDefinition dropped)
            {
                aimingAtFish = dropped.IsFish;
                if (pressed && OnlineAction != null)
                {
                    AimedTarget = -school.DropId(drop);
                    AimedSpecies = 0;
                    OnlineAction(false);
                    return;
                }
                Show(!pressed ? $"{pickupHint} {dropped.DisplayName}" : PickUp(drop));
                return;
            }
            if (!motor.IsSwimming)
            {
                if (profile.AtLights)
                {
                    int tier=profile.Boat.UnderLevel;
                    var lights=profile.Boat.Bell.Lights;
                    if (pressed) profile.RequestEquipment("relay",0);
                    else if (tier>0 && keyboard?.uKey.wasPressedThisFrame==true) profile.RequestEquipment("relay",1);
                    else if (tier==3 && keyboard!=null)
                    {
                        if (keyboard.bKey.wasPressedThisFrame) beam=(beam+1)%4;
                        else if (keyboard.pKey.wasPressedThisFrame) profile.RequestEquipment("relay",2+beam);
                        else
                        {
                            int dir=keyboard.leftArrowKey.wasPressedThisFrame ? 0 : keyboard.rightArrowKey.wasPressedThisFrame ? 1 :
                                keyboard.upArrowKey.wasPressedThisFrame ? 2 : keyboard.downArrowKey.wasPressedThisFrame ? 3 : -1;
                            if(dir>=0) profile.RequestEquipment("relay",10+4*beam+dir);
                        }
                    }
                    string location=beam switch {0=>"Front right",1=>"Rear right",2=>"Rear left",_=>"Front left"};
                    string mode=lights.beam[beam]==0 ? "Off" : lights.beam[beam]==1 ? "Wide" : "Spot";
                    Show($"[{interact}] Cabin lights" + (tier>0 ? "    [U] Underglow" : "") +
                        (tier==3 ? $"\n[B] {location}    [P] {mode}    [Arrows] Aim" : ""));
                    return;
                }
                if (profile.AtBerth)
                {
                    if (pressed) profile.RequestEquipment("treat",1);
                    float delay = health.NextTreatment - Time.time;
                    Show(delay > 0 ? $"Treatment available in {delay:0} s" : "[E] Medical berth   +50 HP and oxygen");
                    return;
                }
                var focus = profile.Focus;
                if (motor.OnDeck && focus == FishingProfile.Station.Storage && health.CurrentHealth < health.MaximumHealth)
                {
                    if (keyboard?.rKey.wasPressedThisFrame == true) profile.RequestEquipment("treat",0);
                    if (!pressed) { Show("[E] Boat storage   [R] First aid   +20 HP"); return; }
                }
                if (focus is FishingProfile.Station.DeckLight or FishingProfile.Station.Floodlight)
                {
                    bool flood = focus == FishingProfile.Station.Floodlight;
                    bool on = flood ? profile.Boat.Storage.floodLit : profile.Boat.Storage.deckLit;
                    if (pressed) profile.RequestEquipment(flood ? "floodlight" : "deckLight", on ? 0 : 1);
                    Show(flood ? on ? "[E] Turn off floodlights" : "[E] Turn on floodlights" :
                        on ? "[E] Turn off deck lights" : "[E] Turn on deck lights");
                    return;
                }
                if (focus == FishingProfile.Station.Vacuum)
                {
                    if (pressed && profile.HasVacuum)
                    {
                        if (OnlineVacuum != null) OnlineVacuum();
                        else ToggleVacuum();
                    }
                    Show(!profile.HasVacuum ? "Upgrades  /  Dive gear  /  Fish vacuum" : profile.VacuumTaken ? "[E] Return vacuum" : "[E] Take vacuum");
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
                ? school.FindTarget(eye, CatchReach, minDot, profile) : -1;
            AimedTarget = target + 1;
            AimedSpecies = target >= 0 ? school.TargetSpecies(target) : 0;
            aimingAtFish = target >= 0;
            if (target >= 0 && targetItem != school.SpeciesAt(target))
            {
                targetItem = school.SpeciesAt(target);
                catchHint = $"[ {interact} ]   Catch {targetItem.DisplayName}";
            }
            if (target >= 0 && !inventory.NetEquipped && !profile.UsingVacuum)
            {
                Show(Time.time < feedbackUntil ? feedback : profile.VacuumInHand ?
                    "Hose limit reached · Swim closer to the outlet" : "Equip fishing net to catch");
                return;
            }
            if (active && profile.UsingVacuum && vitals.HeadUnderwater && (pressed || repeatVacuum))
            {
                if (profile.CargoCount >= profile.CargoLimit || profile.VacuumCount >= profile.VacuumLimit)
                {
                    Show(profile.CargoCount >= profile.CargoLimit ? "Boat storage full" : "Vacuum full");
                    return;
                }
                vacuumHeld = true;
                if (target>=0 && Time.time>=nextCatch && Time.time>=nextSend)
                {
                    if (OnlineSuction != null)
                    {
                        OnlineSuction();
                        nextSend=Time.time+catchInterval/profile.VacuumSpeed;
                    }
                    else ReceiveFeedback(TakeFish(target));
                }
            }
            else if (target >= 0 && pressed && !profile.UsingVacuum)
            {
                if (OnlineAction != null) OnlineAction(false);
                else ReceiveFeedback(TakeFish(target));
            }

            if (target < 0 && pressed && inventory.NetEquipped && !profile.UsingVacuum)
            {
                if (OnlineAction != null) OnlineAction(false);
                else SwingEmptyNet();
            }
            Show(Time.time < feedbackUntil ? feedback : target >= 0 ? (profile.UsingVacuum ? $"[Hold {interact}] Vacuum to boat" : catchHint) : null);
        }

        public void SetBoardingPoint(Transform point) => entry = point;

        internal void DropCarriedItems()
        {
            profile.ChamberHose = profile.VacuumTaken = false;
            if (school) school.DropCarried(inventory, motor.IsSwimming);
        }

        public void ReceiveFeedback(string message)
        {
            feedback = message;
            feedbackUntil = Time.time + 1.15f;
        }

        public string ExecuteNetworkAction(bool drop, bool suction=false, int? aimed=null, int species=0)
        {
            if (!motor.enabled || motor.Climbing || !school || health.IsDead) return null;
            if (drop)
            {
                if (Time.time >= nextDrop && inventory.SelectedSlot?.Item?.IsFish == true &&
                    school.Drop(inventory, eye, motor.IsSwimming))
                {
                    nextDrop = Time.time + dropInterval;
                    Cast();
                }
                return null;
            }
            float minDot = Mathf.Cos(aimAngle * Mathf.Deg2Rad);
            if (suction && (!profile.UsingVacuum || Time.time<nextCatch ||
                profile.CargoCount>=profile.CargoLimit || profile.VacuumCount>=profile.VacuumLimit)) return null;
            if (!suction && (!aimed.HasValue || aimed < 0) && school.FindDrop(eye, reach, minDot, out int loose, profile, -aimed.GetValueOrDefault()))
                return PickUp(loose);
            if (!motor.IsSwimming) return null;
            int fish = vitals.HeadUnderwater && (!aimed.HasValue || aimed > 0)
                ? school.FindTarget(eye, CatchReach, minDot, profile, aimed.GetValueOrDefault() - 1) : -1;
            if (fish >= 0 && aimed.HasValue && school.TargetSpecies(fish) != species) return null;
            if (fish >= 0 && !inventory.NetEquipped && !profile.UsingVacuum) return "Equip fishing net to catch";
            if (fish >= 0) return TakeFish(fish);
            SwingEmptyNet();

            return null;
        }

        internal Vector3 PickUpLocal { get; private set; }

        private string PickUp(int index)
        {
            if (!school.PickUp(index, inventory, out var point, out var lifted)) return "Inventory full";
            PickUpLocal = transform.InverseTransformPoint(point);
            Intake = lifted;
            LastMotion = Motion.Grab;
            ActionSequence++;
            return "Items recovered";
        }

        private string TakeFish(int index)
        {
            if (Time.time < nextCatch) return null;
            bool vacuum = profile.UsingVacuum;
            var resistance=school.Resistance(index,profile,vacuum,true);
            if(resistance!=null)
            {
                nextCatch=Time.time+catchInterval;
                Intake=null;
                LastMotion=vacuum?Motion.Vacuum:Motion.Scoop;
                return resistance;
            }
            if (!school.Catch(index, inventory, vacuum ? profile : null))
                return school.LureSprung ? "False lure!   Dodge sideways!" : !vacuum ? "Inventory full" : profile.CargoCount >= profile.CargoLimit
                    ? "Boat storage full" : "Vacuum full - withdraw or sell fish";
            nextCatch = Time.time + catchInterval / (vacuum ? profile.VacuumSpeed : 1);
            var landed=school.SpeciesAt(index);
            Intake = vacuum || (int)landed.Rarity>=(int)FishRarity.Rare ? landed : null;
            if (Intake) PickUpLocal = transform.InverseTransformPoint(profile.CatchPoint);
            LastMotion = vacuum ? Motion.Vacuum : Motion.Scoop;
            ActionSequence++;
            if (!vacuum && profile.NetLevel > 0)
            {
                int extra = school.SweepNet(eye, inventory, profile);
                if (extra > 0) return $"+{extra + 1} fish   ·   Net sweep";
            }
            return (vacuum ? "Boat hold +1   " : "+1   ") + school.SpeciesAt(index).DisplayName;
        }

        internal System.Action OnlineBoard, OnlineVacuum;
        internal void ToggleVacuum()
        {
            if (!profile.HasVacuum || profile.Focus != FishingProfile.Station.Vacuum) return;
            profile.ChamberHose = false;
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
            if (!entry) return false;
            bool steps = profile.Boat && profile.Boat.HasWorkDeck;
            if (!steps && vitals.HeadUnderwater) return false;
            return motor.FindBoardingGrip(entry.root, out _, out _);
        }

        internal string AssistHint { get; set; }
        internal string RescueHint { get; set; }
        private void Show(string label)
        {
            if (!motor.MenuOpen && !motor.Climbing && motor.enabled && !inventory.IsOpen && Time.time >= feedbackUntil)
                label ??= RescueHint;
            var panel = prompt.transform.parent.gameObject;
            if (panel.activeSelf != (label != null)) panel.SetActive(label != null);
            if (label == null) return;
            if (prompt.text != label) prompt.text = label;
            var canvas = prompt.canvas;
            if (!canvas) return;
            float width = Mathf.Min(780, Screen.safeArea.width / Mathf.Max(.01f,canvas.scaleFactor) * .95f);
            var rect = prompt.rectTransform;
            if (Mathf.Abs(rect.rect.width-width)>.5f) rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,width);
        }
    }
}
