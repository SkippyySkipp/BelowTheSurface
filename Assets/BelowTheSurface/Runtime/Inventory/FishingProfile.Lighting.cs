using UnityEngine;

namespace BelowTheSurface.Inventory
{
    public sealed partial class FishingProfile
    {
        // One mount. Positive slots are lamps, negative slots are passive optics.
        internal int LampLevel => data.lampLevel;
        internal int VisionLevel => data.visionLevel;
        internal int Optic => data.optic;
        internal bool OpticOn => data.opticOn || automaticLamp;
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

        private bool EquipmentAction(string action, int slot)
        {
            if (OnlineCargo != null || health.IsDead || !motor.enabled) return false;
            if (action == "powerOptic")
            {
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

            if (!Near(Station.Gear)) return false;
            switch (action)
            {
                case "bellMove":
                    return Boat.Bell.Command(Boat, slot);
                case "bellBuy":
                    if (!Boat.HasCrownfin || Boat.HasBell || Boat.Bell.Blocked || slot != 0 || Boat.bellPrice <= 0 ||
                        Balance < Boat.bellPrice) return false;
                    data.balance -= Boat.bellPrice;
                    Boat.Storage.divingBell = true;
                    Boat.SaveHold();
                    break;
                case "refrigerate":
                    int price = Boat.ChillPrice;
                    if (!Boat.HasCrownfin || slot != Boat.ChillLevel || price <= 0 || Balance < price) return false;
                    data.balance -= price;
                    Boat.Storage.chillLevel = slot + 1;
                    Boat.SaveHold();
                    break;
                case "buyOptic":
                    if (slot > 0) return slot == LampLevel + 1 && BuyEquipment(Gear.Lamp, slot - 2);
                    int cost = OpticPrice(slot);
                    if (cost <= 0 || slot != -VisionLevel - 1 || Balance < cost) return false;
                    data.balance -= cost;
                    SetOptics(LampLevel, -slot, slot, false);
                    break;
                case "equipOptic":
                    if (Optic == slot || slot != 0 && !OwnsOptic(slot)) return false;
                    ReceiveOptic(slot, false);
                    break;
                default: return false;
            }
            Save();
            Sold?.Invoke();
            return true;
        }
    }
}
