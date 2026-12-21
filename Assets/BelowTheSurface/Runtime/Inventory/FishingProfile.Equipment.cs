using System;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    // Kept separate from the original save fields so old slots need no conversion.
    [Serializable]
    internal struct ExpeditionProgress
    {
        public int sonar, drive, recovery;
        public int sonarMastery, driveMastery, recoveryMastery;
    }

    public sealed partial class FishingProfile
    {
        internal ExpeditionProgress Expedition => data.expedition;
        internal void SetExpedition(ExpeditionProgress progress)
        {
            progress.sonar = Mathf.Clamp(progress.sonar, 0, EquipmentCatalog.Get(Gear.Sonar).Count);
            progress.drive = Mathf.Clamp(progress.drive, 0, EquipmentCatalog.Get(Gear.Drive).Count);
            progress.recovery = Mathf.Clamp(progress.recovery, 0, EquipmentCatalog.Get(Gear.Recovery).Count);
            progress.sonarMastery = Mathf.Max(0, progress.sonarMastery);
            progress.driveMastery = Mathf.Max(0, progress.driveMastery);
            progress.recoveryMastery = Mathf.Max(0, progress.recoveryMastery);
            data.expedition = progress;
            motor.DriveBonus = Stat(Gear.Drive);
        }

        internal int Owned(Gear kind) => kind switch
        {
            Gear.Pack => PackLevel, Gear.Tank => TankLevel, Gear.Fins => FinLevel,
            Gear.Net => NetLevel, Gear.Lamp => LampLevel - 1,
            Gear.Hold => Boat.CrownfinStorageLevel(Cargo),
            Gear.Sonar => Expedition.sonar, Gear.Drive => Expedition.drive, Gear.Recovery => Expedition.recovery,
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };

        internal int Mastery(Gear kind) => kind switch
        {
            Gear.Sonar => Expedition.sonarMastery, Gear.Drive => Expedition.driveMastery,
            Gear.Recovery => Expedition.recoveryMastery, _ => 0
        };

        internal float Stat(Gear kind) => EquipmentCatalog.Get(kind).Value(Owned(kind), Mastery(kind));
        internal int Cost(Gear kind) => EquipmentCatalog.Current.Cost(kind, Owned(kind), Mastery(kind));
        internal int NetCatchLimit => Mathf.RoundToInt(Stat(Gear.Net));

        internal string Requirement(Gear kind)
        {
            var track = EquipmentCatalog.Get(kind);
            int rank = Owned(kind);
            var next = track.At(rank + 1);
            int required = rank < track.Count ? next.suit : Mathf.Max(next.suit, EquipmentCatalog.Current.masterySuit);
            if (!Boat || Boat.HullTier < next.hull) return "Requires " + Boats.BoatPrefab.HullName(next.hull);
            if (Suit.tier < required || Level < next.level) return $"Suit {required} / Lv {next.level}";
            return null;
        }

        // Also used by the host for legacy tank, backpack and optic purchase messages.
        internal bool BuyEquipment(Gear kind, int expected)
        {
            if (OnlineCargo != null || OnlineGearPurchase != null || health.IsDead || !Near(Station.Gear) ||
                kind < Gear.Pack || kind > Gear.Hold || (kind == Gear.Hold && !Boat.HasCrownfin)) return false;
            int rank = Owned(kind);
            int cost = Cost(kind);
            if (expected != rank + Mastery(kind) || cost <= 0 || Balance < cost || Requirement(kind) != null) return false;
            int next = rank + 1;
            if (rank == EquipmentCatalog.Get(kind).Count)
            {
                if (Mastery(kind) == int.MaxValue) return false;
                switch (kind)
                {
                    case Gear.Drive: data.expedition.driveMastery++; break;
                    case Gear.Sonar: data.expedition.sonarMastery++; break;
                    case Gear.Recovery: data.expedition.recoveryMastery++; break;
                    default: return false;
                }
                SetExpedition(Expedition);
            }
            else switch (kind)
            {
                case Gear.Pack: SetPackLevel(next); break;
                case Gear.Tank: SetGear(next, HasVacuum); vitals.RefillOxygen(); break;
                case Gear.Fins: SetFins(next); break;
                case Gear.Net: SetTools(next, WeightLevel); break;
                case Gear.Lamp: SetOptics(next + 1, VisionLevel, next + 1, false); break;
                case Gear.Hold: Cargo.crownfinStorageLevel = next; break;
                case Gear.Sonar: data.expedition.sonar = next; break;
                case Gear.Recovery: data.expedition.recovery = next; break;
                case Gear.Drive: data.expedition.drive = next; motor.DriveBonus = Stat(kind); break;
                default: return false;
            }
            data.balance -= cost;
            if (kind == Gear.Hold) CargoChanged();
            else Save();
            Sold?.Invoke();
            return true;
        }
    }
}
