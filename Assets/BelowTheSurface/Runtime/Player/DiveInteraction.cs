using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BelowTheSurface.Player
{
    public sealed partial class DiveInteraction : MonoBehaviour
    {
        [SerializeField] private Transform eye;
        [SerializeField] private Transform entry;
        [SerializeField] private FishSchool school;
        [SerializeField] private Text prompt;
        [SerializeField] private Key interact = Key.E;
        internal Key InteractKey=>interact;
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
        private int hintBindingsRevision=-1;
        internal System.Func<string> FieldGuidance;
        internal Font GuidanceFace => prompt ? prompt.font : null;
        internal FontStyle GuidanceStyle => prompt ? prompt.fontStyle : FontStyle.Normal;
        internal System.Action SoundPing;
        internal System.Action SetSail;
        internal string MarineHint;
        internal System.Action MarineAction;
        internal System.Func<bool,string> SteeringAction;
        internal string PierAction;
        internal Transform DeparturePier;
        internal Vector3 BoardingPoint;
        internal string DepartureAction;
        private (ItemDefinition, int, int, bool, bool, bool, bool, bool, int, string) hintKey;
        private string VacuumStatus => profile.VacuumCount >= profile.VacuumLimit ? "Vacuum full" :
            profile.CargoCount >= profile.CargoLimit ? "Boat storage full" : null;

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
            // Keep the equipment selected. Only advertise actions that can work here.
            if (item && ((item.IsFood || item.IsNet) && !(motor.IsSwimming && vitals.HeadUnderwater) ||
                item.UseEffect == ItemUseEffect.RestoreHealth && health && health.CurrentHealth >= health.MaximumHealth))
                item = null;
            int pump=profile.UsingVacuum ? 1 : profile.VacuumInHand && !inventory.NetEquipped ? motor.IsSwimming ? 2 : 3 : 0;
            string full=pump!=0 ? VacuumStatus : null;
            var key = (item, pump, profile.Optic, RescuePickerOpen, motor.IsSwimming && profile.ActiveWeights>0,
                profile.StoryRewards && motor.IsSwimming && motor.Hooked && !motor.Carrying && !motor.Carried && !motor.HasPanel,
                profile.CanSound && !profile.Jammed && Time.time>=profile.nextPing,profile.Jammed,
                motor.IsSwimming ? profile.AscentPenalty : 0,full);
            if (key != hintKey || hintBindingsRevision!=DiveBindings.Revision)
            {
                hintKey = key;
                hintBindingsRevision=DiveBindings.Revision;
                controls = item == null ? "" :
                    item.IsNet ? $"[{interact}] Scoop fish" :
                    RescuePickerOpen ? "" :
                    item.IsFish ? $"[{inventory.DropFishKey}] Drop one   ·   Hold for all fish" :
                    item.IsFood ? $"[{inventory.DropFishKey}] Scatter food" :
                    item.UseEffect == ItemUseEffect.RestoreHealth ? $"[Left click] or [{inventory.UseKey}] Heal" :
                    item.UseEffect != ItemUseEffect.None ? $"[{inventory.UseKey}] Use" : "";
                // Underwater the interaction prompt owns the full message.
                if (full!=null)
                {
                    if (pump==3) controls += "     " + full;
                }
                else if (pump==1) controls += $"     [Hold {interact}] Vacuum";
                else if (pump==2) controls += "     Hose limit · Swim closer";
                else if (pump==3) controls += $"     [Hold {interact}] Vacuum underwater";
                if (key.Item6) controls += "     [Hold R] Reel in";
                if (key.Item5) controls += "     [Shift] Weights";
                if (key.Item3 != 0) controls += key.Item3 > 0 ? "     [F] Light" : "     [N] Night Vision";
                if(key.Item7) controls+="     [Z] Sonar · Loud";
                if(key.Item8) controls+="     Tools stopped working";
                if(key.Item9>0) controls += $"     Swim up {key.Item9}% slower" +
                    (item?.IsFish == true ? "" : " · Select fish to drop");
                controls = controls.Trim();
            }
            inventory.HUD.Guidance(Cursor.lockState==CursorLockMode.Locked ? controls : null,FieldGuidance?.Invoke());
        }
        [SerializeField, Min(1)] private float foodCooldown = 20f;
        internal System.Action OnlineFood;
        internal bool RescuePickerOpen { get; set; }
        internal System.Func<bool, string> DiveAction,PortAction;
        private void StartMotion(Motion motion, ItemDefinition item = null, FishCatch specimen = default)
        {
            LastMotion = motion;
            Intake = item;
            IntakeLength = FishSchool.ValidLength(specimen.length) ? specimen.length : 0;
            IntakeAppearance = specimen.Appearance;
            ActionSequence++;
        }
        internal void PlayDiveAction(bool scoop) => StartMotion(scoop ? Motion.Scoop : Motion.Pearl);
        private bool CanFeed => motor.enabled && motor.IsSwimming && vitals.HeadUnderwater &&
            !motor.Climbing && school && inventory.SelectedSlot?.Item?.IsFood == true && !inventory.SelectedSlot.IsEmpty;

        internal string Feed()
        {
            if (!CanFeed) return null;
            if (Time.time < nextFood) return $"Fish food ready in {Mathf.CeilToInt(nextFood - Time.time)}s";
            nextFood = Time.time + (profile ? Mathf.Max(1f, foodCooldown - 5f * profile.BaitSpeed) : foodCooldown);
            var portion = inventory.SelectedSlot;
            var point = school.ScatterFood(eye, portion.Item.EffectAmount, portion.Item.FoodTier);
            PickUpLocal = transform.InverseTransformPoint(point);
            Cast(portion.Item);
            inventory.RemoveOne(portion);
            return "Fish food scattered";
        }
        public int ActionSequence { get; private set; }
        public enum Motion { Grab, Climb, Scoop, Vacuum, Pearl, Treat, Cast }

        internal void PlayTreatment(ItemDefinition kit) => StartMotion(Motion.Treat, kit);

        private float nextSwing;
        private void SwingEmptyNet()
        {
            if (!inventory.NetEquipped || profile.UsingVacuum || Time.time < nextSwing) return;
            nextSwing = Time.time + .63f;
            if(vitals.HeadUnderwater && school)school.NearMiss(eye,profile,CatchReach,Mathf.Cos(aimAngle*Mathf.Deg2Rad));
            PlayDiveAction(true);
        }

        private void Cast(ItemDefinition food = null) => StartMotion(Motion.Cast, food);
        internal ItemDefinition Intake { get; private set; }
        internal float IntakeLength { get; private set; }
        internal ushort IntakeAppearance { get; private set; }
        public Motion LastMotion { get; private set; }
        private float CatchReach => profile.UsingVacuum ? suctionReach : reach*(1+.04f*profile.Research(0));
        private float feedbackUntil;
        private FishingHUD hud;
        private ItemDefinition targetItem;
        private bool aimingAtFish;
        private Camera aimCamera;
        private Vector3 fishCrown;
        private string rankTag, powerHint, stunHint, vacuumHint;
        private int hintRank=-1, hintOwned=-1;
        private bool hintPump, hintTrophy;
        private Color aimInk;
        private string feedback, catchHint, marketHint, pickupHint;
        private BoardPressLatch boardPress;
        public System.Action<bool> OnlineAction { get; set; }

        [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
        static Font readyPrompt;
        // LegacyRuntime creates its dynamic atlas on the first bold glyph.
        // Prepare it while loading the scene, before moving past a deck station.
        internal static void PreparePrompt(Font face,int size,FontStyle style)
        {
            if(!face || !face.dynamic || readyPrompt==face)return;
            face.RequestCharactersInTexture("[ ] 0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz",size,style);
            readyPrompt=face;
        }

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
            PreparePrompt(prompt.font,prompt.fontSize,prompt.fontStyle);

            hud = GetComponent<FishingHUD>();
            marketHint = $"[ {interact} ]   Fish market";
            pickupHint = $"[ {interact} ]   Pick up";
        }

        [SerializeField] private FirstDive firstDive = new();
        private void OnDisable()=>boardPress.Clear();
        private void OnDestroy(){if(thread)Destroy(thread);firstDive.Dispose();}

        private string helmHint;
        internal bool HelmGuideVisible => motor && motor.HelmBoat && !motor.MenuOpen &&
            !inventory.IsOpen && !inventory.MenuOpen && !health.IsDead && firstDive.HelmMarkerVisible;

        private void OnGUI()
        {
            if (motor && motor.HelmInput)
            {
                // The normal chart owns route pins, but explicitly enabled hunt
                // guidance must remain visible while piloting (without its card).
                if (HelmGuideVisible) firstDive.Draw();
                if (motor.HelmBoat && !motor.MenuOpen && !health.IsDead && !string.IsNullOrEmpty(helmHint))
                {
                    var safe=Screen.safeArea;
                    InteractionText.Draw(new Rect(safe.xMin,Screen.height-safe.yMin-72,safe.width,60),helmHint);
                    if(motor.HelmBoat.Bell.Out)
                    {
                        var bell=motor.HelmBoat.Bell;
                        string warning=bell.Direction<0 ? "RAISING DIVING BELL — wait until fully home" :
                            "RAISE THE DIVING BELL BEFORE MOVING";
                        InteractionText.Draw(new Rect(safe.xMin,Screen.height-safe.yMin-100,safe.width,30),warning,false,new Color(1f,.35f,.30f));
                    }
                }
                return;
            }
            firstDive.Draw();
            if (Event.current.type != EventType.Repaint || !motor || !motor.enabled || motor.ServerControlled ||
                motor.RemoteAvatar || motor.MenuOpen || inventory.IsOpen || Cursor.lockState != CursorLockMode.Locked ||
                (health && health.IsDead)) return;

            if (inventory.HUD && inventory.HUD.ViewingStandings) return;
            int x = Screen.width / 2, y = Screen.height / 2;
            Color previous = GUI.color;
            if (rankTag!=null)
            {
                if (!aimCamera) aimCamera=eye.GetComponent<Camera>() ?? Camera.main;
                if (aimCamera)
                {
                    var p=aimCamera.WorldToScreenPoint(fishCrown);
                    if (p.z>0 && p.x>=0 && p.x<=Screen.width)
                    {
                        var safe=Screen.safeArea;
                        float halfWidth=Mathf.Min(safe.width*.5f,Mathf.Max(86,rankTag.Length*6f));
                        float cx=Mathf.Clamp(p.x,safe.xMin+halfWidth,safe.xMax-halfWidth);
                        float cy=Mathf.Clamp(Screen.height-p.y-13,Screen.height-safe.yMax+42,Screen.height-safe.yMin-42);
                        GUI.color=aimInk;
                        InteractionText.Draw(new Rect(cx-halfWidth,cy-17,halfWidth*2,24),rankTag);
                        for (int j=0;j<5;j++)
                            GUI.DrawTexture(new Rect(cx-5+j,cy+8+j,10-j*2,1),Texture2D.whiteTexture);
                    }
                }
            }
            GUI.color = aimingAtFish ? aimInk : Color.white;
            GUI.DrawTexture(new Rect(x - 6, y - 1, 12, 2), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x - 1, y - 6, 2, 12), Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private void LateUpdate()
        {
            if(motor && motor.Pressurized){boardPress.Clear();Show(null);return;}
            bool piloting = motor.HelmBoat && !motor.MenuOpen && !motor.RemoteAvatar && !motor.ServerControlled &&
                !inventory.IsOpen && !inventory.MenuOpen && !RescuePickerOpen && (!health || !health.IsDead);
            firstDive.Tick(!motor.HelmInput && motor.HasGameplayPointer && !inventory.IsOpen && !inventory.MenuOpen &&
                !RescuePickerOpen && (!health || !health.IsDead),profile,inventory,vitals,school,eye,interact,journal,DeparturePier,BoardingPoint,DepartureAction,piloting);
            aimingAtFish = false;
            rankTag=null;
            aimInk=new Color(.44f,1,.8f);
            // A hold must begin in its own context. Never inherit a menu, rescue or pickup press.
            bool active = motor.HasGameplayPointer && !inventory.IsOpen && !inventory.MenuOpen &&
                !motor.Climbing && !RescuePickerOpen && (!health || !health.IsDead) && Keyboard.current != null;
            bool boardInput=active && motor.enabled && motor.IsSwimming && !motor.HelmInput &&
                !motor.InGuardianAttack && !motor.ServerControlled && !motor.RemoteAvatar;
            bool boardDown=boardInput && Keyboard.current[interact].isPressed;
            // Clear inherited holds whenever input is released or gameplay is
            // interrupted. Fresh press arming happens only at the normal boarding branch.
            boardPress.Observe(DiveBindings.HoldToBoard,boardInput,boardDown,false);
            bool repeatVacuum = active && vacuumHeld && Keyboard.current[interact].isPressed;
            vacuumHeld = false;
            if (!active || !Keyboard.current[inventory.DropFishKey].isPressed) dropping=-1;
            else if (dropping>=0 && dropping!=inventory.SelectedIndex)
            {
                // Only follow an automatic selection when the previous fish was dropped.
                dropping=dropping<inventory.Slots.Count && inventory.Slots[dropping].IsEmpty ?
                    inventory.SelectedIndex : -1;
            }
            if (motor.Climbing || motor.InGuardianAttack) { vacuumHeld=false; dropping=-1; Show(null); return; }
            if (inventory.MenuOpen && (!hud || !hud.Open)) return;
            var keyboard = Keyboard.current;
            bool pressed = keyboard != null && keyboard[interact].wasPressedThisFrame;
            helmHint=null;
            if (motor.HelmInput)
            {
                dropping=-1;
                if (motor.HelmBoat) helmHint=SteeringAction?.Invoke(active && pressed);
                Show(null);
                return;
            }
            if (hud && hud.Open)
            {
                if (pressed || keyboard != null && (keyboard[journal].wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame))
                    hud.Close();
                Show(null);
                return;
            }
            // Only the open panel can consume its close press. A menu, a rescue
            // picker or the frame that regains focus cannot also scoop or trade.
            pressed &= active;
            if (active && hud && keyboard[journal].wasPressedThisFrame)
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
            if (SteeringAction?.Invoke(active && pressed) is string helm)
            {
                Show(active && !pressed ? helm : null);
                return;
            }
            if (profile.AtHarbor && PierAction!=null)
            {
                if (active && pressed) SetSail?.Invoke();
                Show(active && !pressed ? $"[{interact}] {PierAction}" : null);
                return;
            }
            if(!profile.AtHarbor && !(motor.IsSwimming && vitals.HeadUnderwater) &&
                PortAction?.Invoke(active && pressed) is string portHint)
            {
                Show(active && !pressed?portHint:null);
                return;
            }
            if(active && MarineHint!=null)
            {
                if(pressed)MarineAction?.Invoke();
                Show(MarineHint);
                return;
            }
            if (AssistHint != null) { Show(AssistHint); return; }
            // A fresh swim-context press may be held into the same validated
            // boarding range, but no hold can send more than one board request.
            // Do not use held input for other interactions.
            boardPress.Observe(DiveBindings.HoldToBoard,boardInput,boardDown,pressed);
            if (motor.IsSwimming && BoardingTarget() is Transform)
            {
                if (boardInput && boardPress.Take(pressed))
                {
                    if (OnlineBoard != null) OnlineBoard();
                    else Climb();
                }
                Show(motor.Climbing ? null : DiveBindings.BoardHint(interact));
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
                    Show(motor.HasPanel ? "Got the panel! Swim to the broken window" :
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
                    Show($"{lift.Status(profile.Boat)} to {lift.Target:0} m deep    [{interact}] Stop");
                }
                else if (!profile.Boat.AtRest) Show(Boats.BoatPrefab.AnchorsEnabled ? "Drop the anchor at the winch first" : "Let go of the helm and wait for the boat to stop");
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
                Show(!profile.HasVacuum ? "You need a fish vacuum" : profile.ChamberHose ? "[E] Disconnect vacuum" : "[E] Connect habitat vacuum");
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
            string special = motor.IsSwimming && vitals.HeadUnderwater ? DiveAction?.Invoke(active && pressed) : null;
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
                var focus = profile.Focus;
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
            if (profile.VacuumInHand && !inventory.NetEquipped && VacuumStatus is string full)
            {
                AimedTarget = AimedSpecies = 0;
                Show(full);
                return;
            }
            int target = school && vitals.HeadUnderwater
                ? school.FindTarget(eye, CatchReach, minDot, profile) : -1;
            if(target<0 && vitals.HeadUnderwater && school && profile.Research(3)>0)
            {
                int rare=school.FindTarget(eye,6f*(1+.25f*profile.Research(3)),.95f,profile);
                if(rare>=0 && (int)school.SpeciesAt(rare).Rarity>=(int)FishRarity.Rare)
                {
                    fishCrown=school.TargetCrown(rare);
                    rankTag="RARE";
                    aimInk=new Color(1,.82f,.25f);
                    aimingAtFish=true;
                }
            }
            AimedTarget = target + 1;
            AimedSpecies = target >= 0 ? school.TargetSpecies(target) : 0;
            aimingAtFish |= target >= 0;
            if (target >= 0 && targetItem != school.SpeciesAt(target))
            {
                targetItem = school.SpeciesAt(target);
                hintRank=-1;
                catchHint = $"[ {interact} ]   Catch {targetItem.DisplayName}";
            }
            bool bigTarget = target >= 0 && school.BigQuestTarget(target,profile);
            if (bigTarget)
            {
                fishCrown = school.TargetCrown(target);
                rankTag = "BIG";
                aimInk = new Color(1,.82f,.25f);
            }
            if (target >= 0 && !inventory.NetEquipped && !profile.UsingVacuum)
            {
                Show(Time.time < feedbackUntil ? feedback : profile.VacuumInHand ?
                    "Hose too short! Swim back to the hose" : MissingNetHint());
                return;
            }
            // Preview the same gate used by the host. Do not fire repeated
            // suction requests at a fish that this motor cannot take.
            string hint = null;
            if (target >= 0)
            {
                bool pump=profile.UsingVacuum;
                int rank=FishSchool.RequiredNet(AimedSpecies);
                int owned=pump ? profile.Cargo.speedLevel : profile.NetLevel;
                bool blocked=rank>owned+(pump?0:2);
                bool trophy=blocked && school.DeepTrophy(target,profile,pump);
                if (hintRank!=rank || hintOwned!=owned || hintPump!=pump || hintTrophy!=trophy)
                {
                    hintRank=rank;
                    hintOwned=owned;
                    hintPump=pump;
                    hintTrophy=trophy;
                    powerHint=blocked ? FishSchool.UpgradeHint(rank,pump,owned,trophy) : null;
                    stunHint=$"[{interact}] Scoop {targetItem.DisplayName} twice within 3 s";
                    vacuumHint=$"[Hold {interact}] Vacuum {targetItem.DisplayName} to boat";
                }
                if (rank>owned) fishCrown=school.TargetCrown(target);
                if (blocked)
                {
                    aimInk=new Color(1,.42f,.32f);
                    rankTag=FishSchool.UpgradeWarning(pump);
                    Show(powerHint);
                    return;
                }
                if (!pump && school.Resistance(target,profile,false,false)!=null)
                {
                    aimInk=new Color(1,.76f,.31f);
                    fishCrown=school.TargetCrown(target);
                    rankTag=bigTarget ? "BIG" : "TWO SCOOPS";
                    hint=stunHint;
                }
                else if (pump) hint=vacuumHint;
                else if(school.Fold(target,eye,profile))
                {
                    NoteFlank(target);
                    if(!bigTarget)
                    {
                        fishCrown=school.TargetCrown(target);rankTag="CLEAN FOLD";aimInk=new Color(.27f,1,.84f);
                    }
                    hint=catchHint;
                }
                else if (school.BroadbackAt(target))
                {
                    fishCrown = school.TargetCrown(target);
                    rankTag = bigTarget ? "BIG" : "HEAVY";
                    aimInk = new Color(1,.78f,.35f);
                    hint = $"[{interact}] Catch {targetItem.DisplayName} · You swim up slower";
                }
            }
            if(target>=0 && !profile.UsingVacuum && rankTag==null && school.Habit(target,profile) is string mood)
            {
                fishCrown=school.TargetCrown(target);aimInk=new Color(1,.761f,.384f);rankTag=mood;
            }
            if (active && profile.UsingVacuum && vitals.HeadUnderwater && (pressed || repeatVacuum))
            {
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
                if (school && vitals.HeadUnderwater && Time.time >= feedbackUntil)
                {
                    int near = school.FindTarget(eye,CatchReach * 2.4f,.7f,profile);
                    if (near >= 0)
                        ReceiveFeedback(Vector3.Distance(eye.position,school.TargetCrown(near)) > CatchReach+.4f
                            ? "Swim closer before scooping" : "Aim at the body, then scoop");
                }
                if (OnlineAction != null) OnlineAction(false);
                else SwingEmptyNet();
            }
            Show(Time.time < feedbackUntil ? feedback : target >= 0 ? (hint ?? catchHint) : null);
        }

        public void SetBoardingPoint(Transform point) => entry = point;

        internal void DropCarriedItems()
        {
            profile.ChamberHose = profile.VacuumTaken = false;
            if (school) school.DropCarried(inventory, motor.IsSwimming);
        }

        public void ReceiveFeedback(string message)
        {
            // A second scoop during the short recovery has no result. Keep the
            // first hit's instructions visible until the next real response.
            if (string.IsNullOrEmpty(message)) return;
            if(message.StartsWith(Precise,System.StringComparison.Ordinal))Stitch();
            feedback = message;
            feedbackUntil = Time.time + 1.15f;
        }

        private string MissingNetHint() => profile.Learning ? FirstDive.NetHint(inventory) : "Take out your net";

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
            if (suction && (!profile.UsingVacuum || Time.time<nextCatch || VacuumStatus!=null)) return null;
            if (!suction && (!aimed.HasValue || aimed < 0) && school.FindDrop(eye, reach, minDot, out int loose, profile, -aimed.GetValueOrDefault()))
                return PickUp(loose);
            if (!motor.IsSwimming) return null;
            int fish = vitals.HeadUnderwater && (!aimed.HasValue || aimed > 0)
                ? school.FindTarget(eye, CatchReach, minDot, profile, aimed.GetValueOrDefault() - 1) : -1;
            if (fish >= 0 && aimed.HasValue && school.TargetSpecies(fish) != species) return null;
            if (fish >= 0 && !inventory.NetEquipped && !profile.UsingVacuum) return MissingNetHint();
            if (fish >= 0) return TakeFish(fish);
            SwingEmptyNet();

            return null;
        }

        internal Vector3 PickUpLocal { get; private set; }

        private string PickUp(int index)
        {
            if (!school.PickUp(index, inventory, out var point, out var lifted, out var specimen)) return "Inventory full";
            PickUpLocal = transform.InverseTransformPoint(point);
            StartMotion(Motion.Grab, lifted, specimen);
            return "Items recovered";
        }

        private float suctionUntil;
        internal bool SuctionNoise => Time.time < suctionUntil;

        private string TakeFish(int index)
        {
            if (Time.time < nextCatch) return null;
            bool vacuum = profile.UsingVacuum;
            if (vacuum) suctionUntil = Time.time + 1.35f;
            var resistance=school.Resistance(index,profile,vacuum,true);
            if(resistance!=null)
            {
                nextCatch=Time.time+catchInterval;
                // A resisted scoop is still a swing. Advance the same sequence
                // that drives the diver's hands and the other players' view.
                PickUpLocal = transform.InverseTransformPoint(school.PositionAt(index));
                StartMotion(vacuum ? Motion.Vacuum : Motion.Scoop);
                return resistance;
            }
            var species = school.SpeciesAt(index);
            var record = profile.Find(species);
            float length = school.LengthAt(index);
            var origin = school.PositionAt(index);
            int cm = Mathf.RoundToInt(length*100);
            bool best = record != null && cm > Mathf.RoundToInt(record.longest*100);
            bool heavy = !vacuum && school.BroadbackAt(index);
            bool exact=!vacuum && school.Fold(index,eye,profile);
            if(exact)NoteFlank(index);
            if (!school.Catch(index, inventory, vacuum ? profile : null, out var specimen))
                return school.LureSprung ? "False lure!   Dodge sideways!" : !vacuum ? "Inventory full" : VacuumStatus ?? "Vacuum full";
            nextCatch = Time.time + catchInterval / (vacuum ? profile.VacuumSpeed : 1);
            // Capture the primary fish before a sweep can add other specimens.
            PickUpLocal = transform.InverseTransformPoint(origin);
            StartMotion(vacuum ? Motion.Vacuum : Motion.Scoop, species, specimen);
            string visitor="";
            if(!vacuum && school.netTrials && !profile.Learning && !profile.AtHarbor &&
                profile.Harbor.Passenger.Find(profile.NetLevel,exact,Random.Range(0,840)))
            {
                visitor="   ·   Passenger";
                profile.SaveHarbor();
            }
            if(exact)
            {
                if(profile.Study.uses>0)profile.WearMesh();
                return $"{Precise}   ·   {species.DisplayName}   ·   {cm} cm"+(heavy?"   ·   Heavy":"")+visitor;
            }
            if (!vacuum && (profile.NetLevel > 0 || profile.Study.uses>0))
            {
                int extra = school.SweepNet(eye, inventory, profile);
                profile.WearMesh();
                if (extra > 0) return $"+{extra + 1} fish   ·   Net sweep"+visitor;
            }
            string tag = best ? "Longest yet" : vacuum ? "Boat hold +1" : "+1";
            return $"{tag}   ·   {species.DisplayName}   ·   {cm} cm long" + (heavy ? "   ·   Heavy" : "")+visitor;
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
            if (!motor.enabled || !motor.IsSwimming || !motor.BeginClimb(BoardingTarget())) return;
            StartMotion(Motion.Climb);
        }

        private bool Reachable(Boats.BoatPrefab hull) => hull && hull.isActiveAndEnabled &&
            (hull.HasWorkDeck || !vitals.HeadUnderwater) &&
            motor.FindBoardingGrip(hull.transform, out _, out _);

        // The rescue winch pulls toward the assigned boat only.
        internal bool AtHomeRail() => entry && Reachable(profile.Boat);

        private Transform BoardingTarget()
        {
            if (AtHomeRail()) return profile.Boat.transform;
            if(motor.VisitableBoats!=null)
                foreach(var vessel in motor.VisitableBoats)
                    if(vessel!=profile.Boat && BoatTestPlayer.AcceptsVisitors(vessel) && Reachable(vessel))
                        return vessel.transform;
            return null;
        }

        internal string AssistHint { get; set; }
        internal string ReefHint { get; set; }
        internal string RescueHint { get; set; }
        private void Show(string label)
        {
            if (!motor.HelmInput && !motor.MenuOpen && !motor.Climbing && motor.enabled && !inventory.IsOpen && Time.time >= feedbackUntil)
                label ??= RescueHint ?? ReefHint;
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
    // Input-only latch; physical boarding and host validation remain in the
    // existing BoardingTarget/OnlineBoard/Climb path.
    internal struct BoardPressLatch
    {
        bool armed,sent;
        internal void Clear(){armed=sent=false;}
        internal void Observe(bool enabled,bool eligible,bool held,bool fresh)
        {
            if(!enabled || !eligible || !held){Clear();return;}
            if(fresh){armed=true;sent=false;}
        }
        internal bool Take(bool fresh)
        {
            if(sent || (!fresh && !armed))return false;
            sent=true;
            return true;
        }
    }
}
