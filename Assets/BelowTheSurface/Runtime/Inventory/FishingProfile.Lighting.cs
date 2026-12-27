using UnityEngine;

namespace BelowTheSurface.Inventory
{
    public sealed partial class FishingProfile
    {
        // One mount. Positive slots are lamps, negative slots are passive optics.
        internal int LampLevel => data.lampLevel;
        internal int VisionLevel => data.visionLevel;
        internal int Optic => data.optic;
        internal bool Blackout;
        internal bool OpticOn => !Jammed && !Blackout && (data.opticOn || automaticLamp);
        private bool inDarkWater, automaticLamp;
        private float nextSwitch, nextDeckSwitch, nextFloodSwitch;

        internal static int OpticPrice(int slot) => slot > 1 ? EquipmentCatalog.Current.Cost(Gear.Lamp, slot - 2) : slot switch
        {
            -1 => 1100, -2 => 6000, _ => 0
        };

        internal bool OwnsOptic(int slot) => slot != 0 && slot >= -VisionLevel && slot <= LampLevel;

        internal void SetOptics(int lamps, int goggles, int slot, bool active)
        {
            data.lampLevel = Mathf.Clamp(lamps, 1, EquipmentCatalog.Get(Gear.Lamp).Count + 1);
            data.visionLevel = Mathf.Clamp(goggles, 0, 2);
            ReceiveOptic(OwnsOptic(slot) ? slot : 0, active);
        }

        // Public appearance from the host can arrive before the private inventory.
        internal void ReceiveOptic(int slot, bool active)
        {
            automaticLamp = false;
            data.optic = slot >= -2 && slot <= EquipmentCatalog.Get(Gear.Lamp).Count + 1 ? slot : 0;
            data.opticOn = active && Optic != 0;
            UpdateLightDetection();
        }

        private void UpdateAutomaticLamp()
        {
            // The host runs this for simulated divers. Clients use the replicated power state.
            if (OnlineCargo != null || motor.RemoteAvatar || !motor.enabled || health.IsDead) return;

            // Separate thresholds prevent flicker. F can override until the next descent.
            bool dark = vitals.HeadUnderwater && vitals.DepthMeters >= (inDarkWater ? 55f : 65f);
            if (dark == inDarkWater) return;
            inDarkWater = dark;
            // Automatic power is temporary. Only manual power is stored in the save.
            automaticLamp = dark && Optic > 0 && OwnsOptic(Optic) && !data.opticOn;
            UpdateLightDetection();
        }

        private void UpdateLightDetection()
        {
            LightDetectionBonus = !OpticOn || health.IsDead ? 0 : Optic switch
            {
                1 => .2f, 2 => .35f, >= 3 => .5f, _ => 0
            };
        }

        private void PowerDown()
        {
            inDarkWater = false;
            if (!OpticOn) return;
            ReceiveOptic(Optic, false);
            if (OnlineCargo == null && !motor.RemoteAvatar) Save();
        }

        internal void RequestEquipment(string action, int slot)
        {
            if (OnlineCargo != null) OnlineCargo(action, slot);
            else EquipmentAction(action, slot);
        }

        // The boat shop and the home stand share one mutually exclusive mount.
        internal bool FitOwnedOptic(int slot)
        {
            if(OnlineCargo!=null || health.IsDead || !motor.enabled || Optic==slot || slot!=0 && !OwnsOptic(slot))return false;
            ReceiveOptic(slot,false);
            Save();
            Sold?.Invoke();
            return true;
        }
        private bool EquipmentAction(string action, int slot)
        {
            if (OnlineCargo != null || health.IsDead || !motor.enabled) return false;
            if (action == "panel")
            {
                if (!Boat || !Boat.HasBell || !Boat.Bell.AtPanel(Boat,motor) || Boat.Condition.stage!=1 ||
                    motor.HasPanel || motor.Carried || motor.Carrying || Boat.Condition.stock[2]<=0) return false;
                Boat.Condition.stock[2]--;
                motor.HasPanel=true;
                Boat.SaveHold();
                return true;
            }
            if (action == "relay") return Boat && AtLights && Boat.Bell.SetLight(Boat,slot);
            if (action == "treat")
            {
                if (slot == 1 && AtBerth) return health.Treat(true);
                return slot == 0 && motor.OnDeck && Focus == Station.Storage && health.Treat(false);
            }
            if (action == "habitatHose")
            {
                if (!AtSocket(false) || !HasVacuum || slot != (ChamberHose ? 0 : 1)) return false;
                ChamberHose = VacuumTaken = slot == 1;
                return true;
            }
            if (action == "habitatRope")
            {
                if (Boats.DivingBell.Sheltered(motor.transform.position+Vector3.up*.8f) || !AtSocket(true) || motor.Pulling || slot != (motor.ChamberLine ? 0 : 1)) return false;
                motor.ChamberLine = motor.Hooked = slot == 1;
                return true;
            }
            if (action == "powerOptic")
            {
                if(Jammed) return false;
                if (Time.time < nextSwitch || !OwnsOptic(Optic) || (slot != 0 && slot != Optic) ||
                    OpticOn == (slot != 0)) return false;
                nextSwitch = Time.time + .15f;
                ReceiveOptic(Optic, slot != 0);
                Save();
                return true;
            }
            if (action is "deckLight" or "floodlight")
            {
                bool flood = action == "floodlight";
                if (Time.time < (flood ? nextFloodSwitch : nextDeckSwitch) || slot is < 0 or > 1 ||
                    Focus != (flood ? Station.Floodlight : Station.DeckLight)) return false;
                var shared = Boat.Storage;
                if ((flood ? shared.floodLit : shared.deckLit) == (slot == 1)) return false;
                if (flood) shared.floodLit = slot == 1;
                else shared.deckLit = slot == 1;
                if (flood) nextFloodSwitch = Time.time + .25f;
                else nextDeckSwitch = Time.time + .25f;
                Boat.SaveHold();
                return true;
            }

            if (action is "bellDial" or "bellPanel" or "bellHome")
            {
                if (!Boat || !Boat.HasBell || !Boat.Bell.AtPanel(Boat,motor)) return false;
                var lift = Boat.Bell;
                if (action == "bellDial") return lift.Dial(Boat,slot);
                if (action == "bellHome")
                {
                    if (lift.Direction != 0 || lift.Blocked) return false;
                    lift.Target = Boats.DivingBell.Dock;
                    return lift.Command(Boat,-1);
                }
                if (!lift.Out) lift.Target = lift.SetPoint;
                return lift.Command(Boat,lift.Direction != 0 ? 0 : lift.Target > lift.Depth || !lift.Out ? 1 : -1);
            }
            if (!Near(Station.Gear)) return false;
            switch (action)
            {
                case "bellMove":
                    return Boat.Bell.Command(Boat, slot);
                case "supply":
                    if (!Boat.HasBell || !motor.OnDeck || slot<0 || slot>=4 || slot>=Boat.supplyCosts.Length ||
                        Boat.Condition.stock[slot]>=99) return false;
                    int supplies=Boat.SupplyPrice(slot);
                    if (supplies<=0 || Balance<supplies) return false;
                    PurchaseGear("supplies",supplies);
                    Boat.Condition.stock[slot]++;
                    Boat.SaveHold();
                    break;
                case "bellOptics":
                    if (!Boat.HasBell || slot!=Boat.UnderLevel) return false;
                    int quote=Boat.LightingPrice();
                    if (quote <= 0 || Balance < quote) return false;
                    PurchaseGear(action+"."+slot,quote);
                    Boat.Storage.bellGlow++;
                    Boat.SaveHold();
                    break;
                case "propeller":
                    if (!Boat || !motor.OnDeck || slot!=Boat.Installed || Boat.DrivePrice<=0 || Balance<Boat.DrivePrice) return false;
                    PurchaseGear("propeller",Boat.DrivePrice);
                    Boat.Storage.propellers=slot+1;
                    Boat.SaveHold();
                    break;
                case "bellUpgrade":
                    if (!Boat.HasBell || slot < 0 || slot > 23) return false;
                    int track = slot / 10, tier = Boat.HabitatTier(track);
                    // Never resize a live lock around another crew member.
                    if (slot % 10 != tier || tier >= 4 || track == 0 && Boat.Bell.Out) return false;
                    var step = Boat.HabitatStep(track,tier+1);
                    if (step.price <= 0 || Balance < step.price || step.value <= Boat.CabinValue(track)) return false;
                    PurchaseGear(action+"."+slot,step.price);
                    if (track == 0) Boat.Storage.bellPressure = tier;
                    else if (track == 1) Boat.Storage.bellLowering = tier;
                    else Boat.Storage.bellRetrieval = tier;
                    Boat.SaveHold();
                    break;
                case "bellBuy":
                    if (!Boat.HasCrownfin || Boat.HasBell || Boat.Bell.Blocked || slot != 0 || Boat.BellPrice <= 0 ||
                        Balance < Boat.BellPrice) return false;
                    PurchaseGear("divingBell",Boat.BellPrice);
                    Boat.Storage.divingBell = true;
                    Boat.SaveHold();
                    break;
                case "refrigerate":
                    int price = Boat.ChillPrice;
                    if (!Boat.HasCrownfin || slot != Boat.ChillLevel || price <= 0 || Balance < price) return false;
                    PurchaseGear(action+"."+slot,price);
                    Boat.Storage.chillLevel = slot + 1;
                    Boat.SaveHold();
                    break;
                case "buyOptic":
                    if (slot > 0) return slot == LampLevel + 1 && BuyEquipment(Gear.Lamp, slot - 2);
                    int cost = OpticPrice(slot);
                    if (cost <= 0 || slot != -VisionLevel - 1 || Balance < cost) return false;
                    PurchaseGear("optics",cost);
                    SetOptics(LampLevel, -slot, slot, false);
                    break;
                case "equipOptic":
                    return FitOwnedOptic(slot);
                default: return false;
            }
            Save();
            Sold?.Invoke();
            return true;
        }
    }
}
