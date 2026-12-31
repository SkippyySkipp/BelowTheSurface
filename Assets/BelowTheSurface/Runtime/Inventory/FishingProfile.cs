using System;
using System.Collections.Generic;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    /// <summary>Per-player ledger. Creature and inventory assets never hold a player's save data.</summary>
    [RequireComponent(typeof(PlayerInventory), typeof(BoatTestPlayer))]
    public sealed partial class FishingProfile : MonoBehaviour
    {
        [Serializable]
        public class Discovery
        {
            public string speciesId;
            public float firstDepth, longest;
            public int caught;
        }

        [Serializable]
        public class Survey
        {
            public string id, artifact, lastKey;
            public Vector3 location;
            public float depth;
            public int count;
        }

        [Serializable]
        private sealed class Purchase
        {
            public string item;
            public int cost;
            public long after;
        }

        [Serializable]
        private class SaveData
        {
            public long balance,earned,spent;
            public int sales;
            public ReefRun reefRun;
            public DiveOrder dive;
            public List<Purchase> purchases=new();
            public int recordPrice,rarest,returnedDepth,deaths;
            public HarborLog harbor;
            public bool raceStarted;
            public int guide;
            public string guideWorld;
            public string suitId;
            public long relics;
            public int packLevel;
            public ExpeditionProgress expedition;
            public int tankLevel, finLevel, attractorLevel, foodPack, baitSpeed;
            public int netLevel, weightLevel;
            public int silentLevel, levelOffset;
            public bool rescueDisabled, chamberRescue;
            public int lampLevel, visionLevel, optic;
            public bool opticOn;
            public bool vacuum;
            public Boats.BoatPrefab.Hold cargo;
            public List<Discovery> journal = new();
            public List<Survey> surveys = new();
            public List<string> giants = new();
            public List<string> siteReceipts = new();
        }

        [Tooltip("Give each local profile a distinct ID. Leave blank for a transient player.")]
        [SerializeField] private string profileId = "solo";
        [SerializeField] private Transform sellingStation;
        [SerializeField, Min(.5f)] private float stationReach = 1.85f;
        private SaveData data;
        private string saveKey,legacySites;
        internal bool SaveUnavailable { get; private set; }
        internal const string DamagedSave = "Could not read this save. The original was preserved. Check your backups before continuing.";
        private PlayerInventory inventory;
        private BoatTestPlayer motor;
        private PlayerVitals vitals;
        public Boats.BoatPrefab Boat { get; private set; }
        public Transform HoseAnchor { get; private set; }
        internal enum Station { None = -1, Market, Gear, Storage, Anchor, Rope, Vacuum, DeckLight, Floodlight }
        [SerializeField] private Vector3 vacuumMount = new(-.65f, 1.06f, -2.54f);
        // Transient, observer-only impressions. Never saved or used for physics.
        internal float VoidWeight, guardianFear, guardianShock;
        internal string StrangeEcho, TideReading;
        internal bool DepthEcho;
        internal bool VacuumTaken;
        internal bool ChamberHose;
        internal Vector3 DeckOutlet => OutletOn(Boat);
        internal Vector3 OutletOn(Boats.BoatPrefab vessel) => vessel.transform.TransformPoint(vacuumMount);

        internal void AssignVessel(Boats.BoatPrefab vessel)
        {
            Boat = vessel;
            if (motor) motor.AssignVessel(vessel);
            sellingStation = vessel.transform.Find("FishMarket");
            upgradeCrate = vessel.transform.Find("Deck and hull/Stores");
            HoseAnchor = vessel.transform.Find("Deck and hull/Bait barrel");
            if (!HoseAnchor) HoseAnchor = sellingStation;
        }
        internal Vector3 Outlet => ChamberHose && Boat.HasBell && Boat.Bell.Ready ? Boat.Bell.Socket(Boat,false) : DeckOutlet;
        internal bool AtSocket(bool rope)
        {
            if (!Boat || !Boat.HasBell || !Boat.Bell.Ready || !motor.IsSwimming || !motor.enabled || health.IsDead) return false;
            Vector3 p = Boat.Bell.Local(Boat,transform.position);
            if (p.z < 4.51f || Mathf.Abs(p.x) < 1.16f) return false;
            Vector3 d = Boat.Bell.Socket(Boat,rope) - motor.StationEye;
            return d.sqrMagnitude < 3.42f && Vector3.Dot(d.normalized,motor.View.forward) > .82f;
        }
        private Transform upgradeCrate;
        internal Vector3 StationPoint(Station station)
        {
            if ((int)station >= 0 && (int)station <= 2 && InCabin)
            {
                float a = station == Station.Gear ? -.63f : station == Station.Storage ? -1.73f : 1.73f;
                return Boat.Bell.Point(Boat,new Vector3(3.22f*Mathf.Sin(a),-.22f,3.22f*Mathf.Cos(a)));
            }
            if (station is Station.DeckLight or Station.Floodlight) return Boat.SwitchPoint(station == Station.Floodlight);
            if (station == Station.Vacuum) return DeckOutlet;
            if (station == Station.Anchor || station == Station.Rope) return Boat.Bow(station == Station.Rope);
            if (station == Station.Gear && upgradeCrate) return upgradeCrate.position;
            if (station == Station.Storage && HoseAnchor) return HoseAnchor.position;
            return sellingStation.TransformPoint(Vector3.up * .25f);
        }

        internal bool AtLights
        {
            get
            {
                if (!InCabin || !motor.IsGrounded) return false;
                Vector3 target = Boat.Bell.Point(Boat,new(.86f,.245f,-3.43f)) - motor.StationEye;
                return target.sqrMagnitude < 4.3f && Vector3.Dot(target.normalized,motor.View.forward) > .87f;
            }
        }
        internal bool InCabin => Boat && Boat.HasBell && Boat.Bell.Ready &&
            Boats.DivingBell.Room(Boat.Bell.Local(Boat,transform.position));
        internal bool AtFreeHelm => Boat && Boat.Driver==0 && motor.DeckFrame==Boat.transform &&
            Boat.InHelmReach(motor);
        internal Station Focus
        {
            get
            {
                if (motor.HelmInput || AtFreeHelm) return Station.None;
                Station best = Station.None;
                float score = .90f;
                for (int i = 0; i <= (int)Station.Floodlight; i++)
                {
                    var station = (Station)i;
                    if (!Near(station)) continue;
                    Vector3 point = StationPoint(station);
                    float aim = Vector3.Dot(motor.View.forward, (point - motor.StationEye).normalized);
                    if (aim > score) { score = aim; best = station; }
                }
                return best;
            }
        }

        internal Boats.BoatPrefab.Hold Cargo => data.cargo ??= new();
        internal int CargoCount => Boats.BoatPrefab.HoldCount(Cargo);
        internal int CargoValue => Boats.BoatPrefab.HoldValue(Cargo);
        internal int CargoLimit => Boat.Capacity(Cargo);
        internal int VacuumCount => Boat.VacuumCount(Cargo);
        internal int VacuumLimit => Boat.VacuumCapacity(Cargo);
        // Reconstruct the finish from purchased parts, including existing saves.
        internal int VacuumFinish
        {
            get
            {
                int storage = Cargo.capacityLevel;
                if (Boat && Boat.HasCrownfin)
                    storage = Mathf.Max(storage, Mathf.Min(2, Cargo.crownfinStorageLevel));
                return Mathf.Clamp(storage + Cargo.lengthLevel + Cargo.speedLevel, 0, TackleCatalog.Current.intakes.Length - 1);
            }
        }
        internal bool StoryRewards
        {
            get=>inventory.Reinforced;
            set=>inventory.Reinforced=value;
        }
        internal float MotorBonus => StoryRewards?1.1f:1;
        internal float VacuumSpeed => (Boat ? Boat.Speed(Cargo) : 1)*MotorBonus;
        internal void ReceiveCargo(Boats.BoatPrefab.Hold cargo) => data.cargo = cargo;
        internal void UseLegacyCargo()
        {
            if (data.cargo != null || !Boat) return;
            var old = Boat.Storage;
            data.cargo = new Boats.BoatPrefab.Hold
            {
                contents = new List<Boats.BoatPrefab.Cargo>(old.contents),
                legacyCount = old.legacyCount, legacyValue = old.legacyValue,
                capacityLevel = old.capacityLevel, crownfinStorageLevel = old.crownfinStorageLevel,
                lengthLevel = old.lengthLevel, speedLevel = old.speedLevel
            };
            Save();
        }

        private void CargoChanged()
        {
            Cargo.revision++;
            Save();
        }

        public SuitCatalog Catalog { get; private set; }
        public int SuitIndex { get; private set; }
        public SuitCatalog.Suit Suit => Catalog.suits[SuitIndex];
        public SuitCatalog.Suit NextSuit => Catalog.ValidUpgrade(SuitIndex+1) ? Catalog.suits[SuitIndex+1] : null;
        public float DepthLimit => LimitFor(Suit);
        internal static float LimitFor(SuitCatalog.Suit suit)
        {
            var catalog = Ocean.BiomeCatalog.Current;
            if (catalog)
                foreach (var level in catalog.levels)
                    if (level.requiredTier > suit.tier) return Mathf.Min(suit.Limit, level.minDepth);
            return suit.Limit;
        }
        public float SeaLevel => Ocean.OceanRenderer.Active && Ocean.OceanRenderer.Active.Settings
            ? Ocean.OceanRenderer.Active.Settings.waterLevel : 0;
        internal bool InPelican=>motor && motor.Pressurized;
        public float PressureDepth => InPelican || Boats.DivingBell.Dry(transform.position + .8f * Vector3.up) ? 0 : Mathf.Max(0, SeaLevel - transform.position.y);
        internal bool GodMode => vitals && vitals.GodMode;
        public float Stress => GodMode || float.IsPositiveInfinity(DepthLimit) ? 0 : Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Suit.safeDepth, DepthLimit, PressureDepth));
        public bool OverLimit => !GodMode && PressureDepth > DepthLimit;
        // Exploring beyond the suit rating never authorizes a deeper catch or survey.
        public bool CanReach(Vector3 point) => PressureDepth <= DepthLimit && SeaLevel - point.y < DepthLimit;

        internal void SetGodMode(bool enabled)
        {
            if (enabled && health.IsDead) return;
            exposure = 0;
            vitals.SetGodMode(enabled);
            if (enabled) health.RestoreHealth(health.MaximumHealth);
        }

        private PlayerHealth health;
        private float exposure;
        internal float Fracture => Mathf.Clamp01(exposure / Mathf.Max(.1f, Catalog.crackSeconds + Catalog.lethalSeconds));

        private void LateUpdate()
        {
            TrackDive();
            TickPressure(Time.deltaTime);
            SurfaceRecovery(Time.deltaTime);
            UpdateAutomaticLamp();
            if(empUntil>0 && !Jammed) { empUntil=0; UpdateLightDetection(); }
        }

        // One authoritative clock for solo and host-simulated divers, independent
        // of input, snapshots or menu state. The dry diving bell also provides recovery.
        internal void SurfaceRecovery(float seconds)
        {
            if (!(seconds > 0) || !float.IsFinite(seconds) || !health || !health.isActiveAndEnabled ||
                health.IsDead || health.CurrentHealth >= health.MaximumHealth || OnlineCargo != null ||
                !motor || !vitals || motor.IsSwimming || motor.Climbing || motor.Carried || !motor.IsGrounded ||
                vitals.HeadUnderwater || InPelican) return;
            bool dryCabin = InCabin && Boats.DivingBell.Dry(transform.position + .8f * Vector3.up);
            if (!dryCabin && (vitals.DepthMeters > .05f || (!AtHarbor && !motor.OnDeck))) return;
            health.RestoreHealth(5f * seconds);
        }

        // Count elapsed time once per frame, independent of incoming movement packets.
        // Guests predict the visor effect. Only the host and solo diver run PlayerHealth.
        internal void TickPressure(float seconds)
        {
            if (!health || health.IsDead || !OverLimit)
            {
                exposure = 0;
                return;
            }
            float before = exposure;
            exposure += seconds;
            float damaging = exposure - Mathf.Max(before, Catalog.crackSeconds);
            if (damaging > 0 && health.isActiveAndEnabled)
            {
                // Integrate a gradually increasing damage rate across the frame.
                float duration = Mathf.Max(.1f, Catalog.lethalSeconds);
                float midpoint = exposure - Catalog.crackSeconds - damaging * .5f;
                float rate = .5f + Mathf.Clamp01(midpoint / duration);
                health.ApplyDamage(health.MaximumHealth * rate * damaging / duration);
            }
        }

        // The highest purchased ID includes all earlier tiers.
        internal void EquipSuit(string id)
        {
            SuitIndex = Catalog.Index(id);
            data.suitId = Suit.id;
            vitals.ClosedCircuitDepth = Suit.pressureBalanced ? Suit.safeDepth : float.PositiveInfinity;
            vitals.OxygenEfficiency = Mathf.Max(.1f, Suit.oxygenEfficiency);
        }

        internal Action SuitPurchased;
        internal void ReceiveCrewSuit(int tier)
        {
            if(tier<=Suit.tier || OnlineCargo!=null)return;
            var unlocked=System.Array.Find(Catalog.suits,s=>s!=null && s.tier==tier);
            if(unlocked==null)return;
            EquipSuit(unlocked.id);
            ChartPassage(tier);
            Save();
            Sold?.Invoke();
        }

        internal Action<string, int> OnlineCargo;
        internal bool CargoAction(string action, int index)
        {
            if (action == "liftHarness") return FitHarness(index);
            if (action == "brew") return Brew(index);
            if (action == "craft") return CraftWeapon(index);
            if (action is "field" or "appearance") return FieldAction(action,index);
            if (action is "buyOptic" or "equipOptic" or "powerOptic" or "deckLight" or "floodlight" or "refrigerate" or "bellBuy" or "bellMove" or "bellDial" or "bellPanel" or "bellHome" or "propeller" or "bellUpgrade" or "habitatHose" or "habitatRope" or "relay" or "bellOptics" or "supply" or "panel")
                return EquipmentAction(action, index);
            if (action == "suit")
            {
                var next = NextSuit;
                if (OnlineCargo != null || next == null || index != next.tier || NeedsRelics || !Near(Station.Gear) ||
                    !Boat || Boat.HullTier < next.requiredBoatTier || Level < next.requiredLevel || Balance < next.price) return false;
                PurchaseGear(next.id,next.price);
                EquipSuit(next.id);
                data.expedition.costume=0;
                ChartPassage(next.tier);
                Save();
                Sold?.Invoke();
                SuitPurchased?.Invoke();
                return true;
            }
            if (action == "foodPack")
            {
                int cost = FoodPackCost;
                if (OnlineCargo != null || !Near(Station.Gear) || !health || health.IsDead ||
                    index != FoodPack || cost <= 0 || Balance < cost) return false;
                PurchaseGear(action+"."+index, cost);
                SetFoodPack(index + 1);
                Save();
                Sold?.Invoke();
                return true;
            }
            if (action == "baitSpeed")
            {
                int cost = BaitSpeedCost;
                if (OnlineCargo != null || !Near(Station.Gear) || !health || health.IsDead ||
                    index != BaitSpeed || cost <= 0 || Balance < cost) return false;
                PurchaseGear(action+"."+index, cost);
                SetBaitSpeed(index + 1);
                Save();
                Sold?.Invoke();
                return true;
            }
            if (action == "buyFood")
            {
                if (OnlineCargo != null || !health || health.IsDead || index < 0 || index >= ItemDefinition.FoodTypes ||
                    !Near(Station.Gear) || Suit.tier < ItemDefinition.FeedSuit(index) || inventory.FoodCount >= inventory.FoodCapacity)
                    return false;
                int cost = FoodCost(index);
                if (Balance < cost || inventory.AddItem(ItemDefinition.Food(index)) != 0) return false;
                PurchaseGear(action+"."+index,cost);
                Save();
                Sold?.Invoke();
                return true;
            }
            if (action == "attractor")
            {
                int cost = AttractorCost;
                if (OnlineCargo != null || !CanUpgradeAttractor || index != AttractorLevel || !Near(Station.Gear) || cost <= 0 || Balance < cost)
                    return false;
                PurchaseGear(action+"."+index,cost);
                SetAttractor(AttractorLevel + 1);
                Save();
                Sold?.Invoke();
                return true;
            }
            if (action == "autoRescue")
            {
                if (OnlineCargo != null || !Near(Station.Gear) || !Boat.HasCrownfin || index < 0 || index > (Boat.HasBell ? 2 : 1)) return false;
                data.chamberRescue = index == 2;
                data.rescueDisabled = index == 0;
                Save();
                Sold?.Invoke();
                return true;
            }
            if (action == "silentFins")
            {
                int cost = SilentCost;
                if (OnlineCargo != null || !Near(Station.Gear) || index != SilentLevel ||
                    DiveTierRequirement(SilentLevel) != null || cost <= 0 || Balance < cost) return false;
                PurchaseGear(action+"."+index,cost);
                data.silentLevel++;
                Save();
                Sold?.Invoke();
                return true;
            }
            if (action == "net") return BuyEquipment(Gear.Net, index);
            if (action == "fins") return BuyEquipment(Gear.Fins, index);
            if (action == "hullStorage") return BuyEquipment(Gear.Hold, index);
            if (action == "sonar") return BuyEquipment(Gear.Sonar, index);
            if (action == "drive") return BuyEquipment(Gear.Drive, index);
            if (action == "recovery") return BuyEquipment(Gear.Recovery, index);
            if (action == "weights")
            {
                int cost = WeightCost;
                if (DiveTierRequirement(WeightLevel) != null || OnlineCargo != null || !Near(Station.Gear) ||
                    index != WeightLevel || cost <= 0 || Balance < cost) return false;
                PurchaseGear(action+"."+index,cost);
                SetTools(NetLevel, WeightLevel + 1);
                Save();
                Sold?.Invoke();
                return true;
            }
            if (action == "pump" || action == "hull")
            {
                bool hull = action == "hull";
                if ((!Near(Station.Gear) && !(hull && CanRefit)) || (!hull && (index < 3 && !HasVacuum || index == 0 && Boat.HasCrownfin))) return false;
                int price = hull ? Boat.HullCost(index) : Boat.Cost(index, Cargo);
                if (price <= 0 || Balance < price) return false;
                if (hull)
                {
                    if (OnlineCargo != null || health.IsDead || !Boat.TryUpgradeHull(index)) return false;
                }
                else Boat.Upgrade(index, Cargo);
                PurchaseGear(action+"."+index,price);
                if (!hull && index < 3) CargoChanged();
                else Save();
                Sold?.Invoke();
                return true;
            }
            return (action == "deposit" || action == "withdraw") && Near(Station.Storage) &&
                TransferCargo(index,action == "deposit");
        }

        internal float Range => hoseLength + (Boat ? Boat.ExtraLength(Cargo) : 0);

        [SerializeField, Min(1)] private int vacuumPrice = 450;
        [SerializeField, Min(1)] private float hoseLength = 100;
        [SerializeField] private Vector3Int foodPrices = new Vector3Int(10, 25, 50);
        internal int FoodCost(int tier) => tier switch
        {
            0 or 1 or 2 => Mathf.Max(1, foodPrices[tier]), 3 => 180, 4 => 650, 5 => 2000, _ => 0
        };
        private static readonly int[] FoodPackPrices = { 350, 2400, 12000 };
        internal int FoodPack => data.foodPack;
        internal int FoodPackCost => FoodPack < FoodPackPrices.Length ? FoodPackPrices[FoodPack] : 0;
        internal void SetFoodPack(int level)
        {
            data.foodPack = Mathf.Clamp(level, 0, FoodPackPrices.Length);
            inventory.FoodCapacity = PlayerInventory.FoodLimit * (1 + data.foodPack);
        }

        private static readonly int[] BaitSpeedPrices = { 1500, 2500 };
        internal int BaitSpeed => data == null ? 0 : Mathf.Clamp(data.baitSpeed, 0, BaitSpeedPrices.Length);
        internal int BaitSpeedLimit => BaitSpeedPrices.Length;
        internal int BaitSpeedCost => BaitSpeed < BaitSpeedLimit ? BaitSpeedPrices[BaitSpeed] : 0;
        internal float BaitCooldown => 20f - 5f * BaitSpeed;
        internal void SetBaitSpeed(int level) => data.baitSpeed = Mathf.Clamp(level, 0, BaitSpeedLimit);

        [Header("Portable fish attractor")]
        [SerializeField] private int[] attractorPrices = { 1000, 2400, 3800, 6800, 14200 };
        [SerializeField] private float[] attractorRanges = { 10, 15, 20, 30, 40 };
        [Tooltip("Minimum hull tier for each lure upgrade, starting with the first purchase.")]
        [SerializeField] private int[] attractorHullTiers = { 1, 1, 1, 2, 2 };
        internal int AttractorHull => AttractorLevel < attractorHullTiers.Length ? attractorHullTiers[AttractorLevel] : 1;
        internal bool CanUpgradeAttractor => Boat && Boat.HullTier >= AttractorHull;
        internal int AttractorLimit => Mathf.Min(attractorPrices.Length, attractorRanges.Length);
        internal int AttractorLevel => data.attractorLevel;
        internal int AttractorCost => AttractorLevel < AttractorLimit ? attractorPrices[AttractorLevel] : 0;
        internal float AttractorRange => AttractorLevel > 0 ? attractorRanges[AttractorLevel - 1] : 0;
        internal float NextRange => AttractorLevel < AttractorLimit ? attractorRanges[AttractorLevel] : AttractorRange;
        internal int ActiveAttractor => motor && motor.enabled && motor.IsSwimming && vitals && vitals.HeadUnderwater &&
            health && !health.IsDead ? AttractorLevel : 0;
        internal void SetAttractor(int level) => data.attractorLevel = Mathf.Clamp(level, 0, AttractorLimit);

        [Header("Diving weights")]
        [SerializeField] private int[] weightPrices = { 250, 650, 1400 };
        [SerializeField] private float[] descentBonuses = { .3f, .6f, 1f };
        internal event Action NetChanged;
        internal int NetLevel => data?.netLevel ?? 0;
        internal int WeightLevel => data.weightLevel;
        internal int NetLimit => EquipmentCatalog.Get(Gear.Net).Count;
        internal int WeightLimit => Mathf.Min(3, Mathf.Min(weightPrices.Length, descentBonuses.Length));
        internal int WeightCost => WeightLevel < WeightLimit ? weightPrices[WeightLevel] : 0;
        // Weights and silent fins share prerequisites. Keep purchased tiers in older saves.
        internal int DiveTierLimit => SuitIndex < 1 ? 1 : Boat && Boat.HasCrownfin ? 3 : 2;
        internal string DiveTierRequirement(int owned) => owned < DiveTierLimit || DiveTierLimit == 3 ? null :
            DiveTierLimit == 1 ? "Requires " + Catalog.suits[1].displayName : "Requires Crownfin";
        internal int ActiveSilent => Mathf.Min(SilentLevel, DiveTierLimit);
        internal int ActiveWeights => Mathf.Min(WeightLevel, DiveTierLimit);
        internal float DescentBonus(int level) => level > 0 ? Mathf.Clamp01(descentBonuses[level - 1]) : 0;
        internal void SetTools(int net, int weights, bool loading = false)
        {
            int previous = NetLevel;
            data.netLevel = Mathf.Clamp(net, 0, NetLimit);
            data.weightLevel = Mathf.Clamp(weights, 0, WeightLimit);
            if (loading || previous != NetLevel) NetChanged?.Invoke();
        }

        [Header("Silent fins")]
        [SerializeField] private int[] silentPrices = { 200, 750, 1200 };
        [SerializeField] private float[] detectionReductions = { .15f, .30f, .50f };
        internal int SilentLimit => Mathf.Min(3, Mathf.Min(silentPrices.Length, detectionReductions.Length));
        internal int SilentLevel => Mathf.Clamp(data.silentLevel, 0, SilentLimit);
        internal int SilentCost => SilentLevel < SilentLimit ? silentPrices[SilentLevel] : 0;
        internal float DetectionReduction(int level) => level > 0 ? Mathf.Clamp(detectionReductions[level - 1], 0, .8f) : 0;
        // Set from the host's equipped light state when wearable lighting is available.
        internal float LightDetectionBonus { get; set; }
        internal float DetectionFactor => (1 - DetectionReduction(ActiveSilent)) *
            (1 + Mathf.Clamp01(LightDetectionBonus)) * (HasTreasure(Treasure.VeilScale) ? .85f : 1f);
        internal bool ChamberRescue => data.chamberRescue && AutoRescue;
        internal bool AutoRescue => !data.rescueDisabled;
        internal int LevelOffset => data.levelOffset;
        internal void SetDiveOptions(int silent, bool disabled, int offset, bool cabin=false)
        {
            data.silentLevel = Mathf.Clamp(silent, 0, SilentLimit);
            data.rescueDisabled = disabled;
            data.chamberRescue = cabin;
            data.levelOffset = offset;
        }

        internal int FinLevel => data.finLevel;
        internal int FinLimit => EquipmentCatalog.Get(Gear.Fins).Count;
        internal float SwimBonus => Stat(Gear.Fins);
        internal void SetFins(int level)
        {
            data.finLevel = Mathf.Clamp(level, 0, FinLimit);
            motor.FinMultiplier = 1 + SwimBonus;
        }
        public int TankLevel => data.tankLevel;
        public bool HasVacuum => data.vacuum;
        // Stow the handheld model while inside the dry bell without disconnecting
        // either hose or changing ownership. It is available again on the next swim.
        internal bool VacuumInHand => inventory.EquippedWeapon==0 && VacuumTaken && HasVacuum && Boat && sellingStation && !InCabin;
        public bool UsingVacuum => motor.IsSwimming && VacuumInHand && !inventory.NetEquipped &&
            (transform.position - Outlet).sqrMagnitude <= Range * Range;
        internal int VacuumPrice => vacuumPrice;
        public Action<bool> OnlineGearPurchase { get; set; }
        public bool GearAvailable { get; set; } = true;

        internal void SetGear(int tankLevel, bool vacuum)
        {
            data.tankLevel = Mathf.Clamp(tankLevel, 0, MaximumTankLevel);
            data.vacuum = vacuum;
            vitals.SetTankCapacity(TankLevel == 0 ? 0 : Mathf.RoundToInt(Stat(Gear.Tank)));
        }

        public bool BuyGear(bool vacuum)
        {
            if (!vacuum) return BuyEquipment(Gear.Tank, TankLevel);
            if (OnlineCargo != null || !Near(Station.Gear) || HasVacuum || vacuumPrice < 1 || Balance < vacuumPrice) return false;
            PurchaseGear("vacuum",vacuumPrice);
            SetGear(TankLevel, true);
            Save();
            Sold?.Invoke();
            return true;
        }

        internal bool StoreCatch(ItemDefinition species, FishCatch specimen)
        {
            if (!UsingVacuum || !Boat.Store(Cargo, species, specimen)) return false;
            CargoChanged();
            Record(species, specimen);
            Sold?.Invoke();
            return true;
        }

        public int UpgradePrice => Cost(Gear.Pack);
        public bool PackMaxed => PackLevel >= MaximumPackLevel;
        public int PackLevel => data.packLevel;
        public int MaximumPackLevel => EquipmentCatalog.Get(Gear.Pack).Count;
        public int MaximumTankLevel => EquipmentCatalog.Get(Gear.Tank).Count;
        public Action RequestUpgrade { get; set; }

        private static int PackBonus(int level, int harness) =>
            Mathf.RoundToInt(EquipmentCatalog.Get(Gear.Pack).Value(level)) + harness * 2;
        internal int PackCapacity(int level, int harness) => inventory.FishCapacityAt(PackBonus(level,harness));

        public void SetPackLevel(int level)
        {
            data.packLevel = Mathf.Clamp(level, 0, MaximumPackLevel);
            inventory.BackpackBonus = PackBonus(data.packLevel,Expedition.harness);
        }

        public bool BuyBackpack() => BuyEquipment(Gear.Pack, PackLevel);

        public int TotalCaught
        {
            get
            {
                int total = 0;
                foreach (var entry in data.journal) total += entry.caught;
                return total;
            }
        }
        internal const int XpPerLevel = 10;
        internal event Action<int> XpEarned;
        internal Vector3 CatchPoint { get; set; }
        // Bonus experience never contributes to catch counts, standings or story goals.
        internal int FishingExperience=>TotalCaught+Mathf.Clamp(marketReplica?.crewXp??data.harbor?.crewXp??0,0,50000);
        internal bool CrewPoint()
        {
            var h=Harbor;
            int day=(int)(DateTimeOffset.UtcNow.ToUnixTimeSeconds()/86400);
            if(h.crewDay<day){h.crewDay=day;h.crewToday=0;}
            if(h.crewToday>=5 || h.crewXp>=50000)return false;
            h.crewToday++;h.crewXp++;
            XpEarned?.Invoke(1);
            Save();
            return true;
        }
        public int Level => Mathf.Max(1, 1 + FishingExperience / XpPerLevel + data.levelOffset);
        internal int CatchesToLevel(int level) => Mathf.Max(0,(level-1-data.levelOffset)*XpPerLevel-FishingExperience);
        internal void SetDevLevel(int level)
        {
            // Keep real catches, discovery records and partial progress intact.
            data.levelOffset = level - 1 - FishingExperience / XpPerLevel;
            Save();
            Sold?.Invoke();
        }
        public long Balance => data.balance;
        internal long Earnings=>data.earned;
        internal int Sales=>data.sales;
        private void PurchaseGear(string item,int cost)
        {
            data.balance-=cost;
            data.spent+=cost;
            data.purchases??=new List<Purchase>();
            if(data.purchases.Count>=48)data.purchases.RemoveAt(0);
            data.purchases.Add(new Purchase{item=item,cost=cost,after=data.balance});
            Purchased?.Invoke();
        }
        internal event Action Purchased;
        internal int RecordPrice=>data.recordPrice;
        internal int Rarest=>data.rarest;
        internal int SuccessfulDepth=>data.returnedDepth;
        internal int Deaths=>data.deaths;
        private int attemptedDepth;
        internal void EnterCompetition(int startingCash)
        {
            if(!data.raceStarted)
            {
                data.raceStarted=true;
                data.balance=startingCash;
                Save();
            }
            health.Died-=LostDive;
            health.Died+=LostDive;
        }
        void LostDive(){attemptedDepth=0;data.deaths++;Save();}
        internal void CheckSurface()
        {
            if(health.IsDead){attemptedDepth=0;return;}
            if(vitals.HeadUnderwater)attemptedDepth=Math.Max(attemptedDepth,Mathf.FloorToInt(vitals.DepthMeters));
            else if(vitals.DepthMeters<1)
            {
                if(attemptedDepth>data.returnedDepth){data.returnedDepth=attemptedDepth;Save();}
                attemptedDepth=0;
            }
        }
        void Credit(int amount){data.earned+=amount;data.balance+=amount;}
        internal bool SetAdminBalance(int value)
        {
            if (OnlineGearPurchase != null || data == null || value < 0 || value > 1000000) return false;
            data.balance = value;
            Save();
            Sold?.Invoke();
            return true;
        }
        internal bool AdjustDevCash(int amount)
        {
            if (OnlineGearPurchase != null || data == null || amount == 0 ||
                amount < -1000000 || amount > 1000000 || (amount > 0 && data.balance > long.MaxValue - amount)) return false;
            data.balance = Math.Max(0L, data.balance + amount);
            Save();
            Sold?.Invoke();
            return true;
        }
        internal void SetDevUpgrades(bool unlock)
        {
            if (!Application.isPlaying || data == null || OnlineGearPurchase != null) return;
            EquipSuit(unlock ? Catalog.suits[Catalog.suits.Length - 1].id : null);
            SetPackLevel(unlock ? MaximumPackLevel : 0);
            SetFins(unlock ? FinLimit : 0);
            SetTools(unlock ? NetLimit : 0, unlock ? WeightLimit : 0);
            var personal=Expedition;
            personal.sonar=unlock?EquipmentCatalog.Get(Gear.Sonar).Count:0;
            personal.recovery=unlock?EquipmentCatalog.Get(Gear.Recovery).Count:0;
            personal.drive=unlock?EquipmentCatalog.Get(Gear.Drive).Count:0;
            personal.sonarMastery=personal.driveMastery=personal.recoveryMastery=0;
            personal.knife=personal.cast=personal.recall=unlock?3:0;
            personal.spear=unlock?4:0;
            personal.costume=0;
            SetExpedition(personal);
            SetOptics(unlock ? EquipmentCatalog.Get(Gear.Lamp).Count + 1 : 1, unlock ? 2 : 0, unlock ? Optic : 1, unlock && OpticOn);
            data.silentLevel = unlock ? SilentLimit : 0;
            SetAttractor(unlock ? AttractorLimit : 0);
            SetFoodPack(unlock ? FoodPackPrices.Length : 0);
            SetBaitSpeed(unlock ? BaitSpeedLimit : 0);
            SetGear(unlock ? MaximumTankLevel : 0, unlock);
            if (!unlock) VacuumTaken = false;
            Cargo.capacityLevel = unlock ? Boat.MaxLevel(0) : 0;
            Cargo.lengthLevel = unlock ? Boat.MaxLevel(1) : 0;
            Cargo.speedLevel = unlock ? Boat.MaxLevel(2) : 0;
            Cargo.crownfinStorageLevel = unlock ? Boat.CrownfinStorageMax : 0;
            CargoChanged();
            Sold?.Invoke();
        }
#if UNITY_EDITOR
        [ContextMenu("Developer/Reset upgrades")]
        private void ResetUpgrades() => SetDevUpgrades(false);

        [ContextMenu("Developer/Reset currency")]
        private void ResetCurrency()
        {
            if (!Application.isPlaying || data == null || OnlineGearPurchase != null) return;
            data.balance = 0;
            Save();
            Sold?.Invoke();
        }
#endif
        public Action<int, int, string> OnlineSell { get; set; }
        internal Action<int,int> OnlineKeep;
        internal const int HoldSlot=-2;
        public event Action<ItemDefinition> Discovered;
        public event Action Sold;
        internal Func<bool> AtShipyard;
        internal bool CanRefit => Boat && AtShipyard?.Invoke()==true;
        public bool AtStation => Near(Station.Market) || Near(Station.Gear) || Near(Station.Storage);
        internal bool Near(Station station) => Boat && sellingStation && sellingStation.gameObject.activeInHierarchy &&
            motor.enabled && !motor.IsSwimming && motor.IsGrounded &&
            (station != Station.Floodlight || Boat.HasWorkDeck) &&
            (station == Station.Anchor || station == Station.Rope ? Boat.AtBow(motor, station == Station.Rope) :
            motor.NearStation(Boat.transform,StationPoint(station),stationReach));

        private void Awake()
        {
            Catalog = Resources.Load<SuitCatalog>("Pressure/Suits");
            inventory = GetComponent<PlayerInventory>();
            motor = GetComponent<BoatTestPlayer>();
            vitals = GetComponent<PlayerVitals>();
            health = GetComponent<PlayerHealth>();
            if (sellingStation) Boat = sellingStation.GetComponentInParent<Boats.BoatPrefab>();
            upgradeCrate = Boat ? Boat.transform.Find("Deck and hull/Stores") : null;
            HoseAnchor = Boat ? Boat.transform.Find("Deck and hull/Bait barrel") : null;
            if (!HoseAnchor) HoseAnchor = sellingStation;
            Load(profileId);
        }

        public void Load(string id)
        {
            if (GodMode) SetGodMode(false);
            health.Died-=LostDive;
            attemptedDepth=0;
            StoryRewards=false;
            sessionFinds.Clear();
            // Direct solo play shares the original slot number with Steam Save 1.
            string prefix = id == "solo" ? DiveDisplay.SlotRoot(DiveDisplay.SaveSlot) : DiveDisplay.SlotKey(DiveDisplay.SaveSlot);
            saveKey = string.IsNullOrWhiteSpace(id) ? null : prefix + ".profile." + id;
            string world = DiveDisplay.SlotKey(DiveDisplay.SaveSlot);
            if(saveKey!=null && !HarborReceipt.Recover(world))
            {
                Debug.LogWarning("A harbor receipt could not be applied. Kept the previous saves for inspection.",this);
                if(PlayerPrefs.HasKey(HarborReceipt.Key(world)))
                    throw new InvalidOperationException("Unable to recover both divers. Check storage before reopening this voyage.");
            }
            string previousHost=PlayerPrefs.GetString(prefix+".profile.owner","");
            legacySites=previousHost.Length>0 && id=="coop.steam."+previousHost ? prefix+".profile.steam.host.site." : null;
            bool existing=saveKey!=null && PlayerPrefs.HasKey(saveKey);
            data=existing?ReadProfile(PlayerPrefs.GetString(saveKey)):new SaveData();
            SaveUnavailable=data==null;
            if(SaveUnavailable)
            {
                // An Awake on an inactive template may be followed by another
                // Load. Keep it usable, but bind no writer to a damaged record.
                saveKey=legacySites=null;
                data=new SaveData();
                Debug.LogWarning(DamagedSave,this);
            }
            nextSwitch = nextDeckSwitch = nextFloodSwitch = 0;
            exposure = 0;
            data.surveys ??= new List<Survey>();
            data.giants ??= new List<string>();
            data.siteReceipts ??= new List<string>();
            sessionFinds.UnionWith(data.siteReceipts);
            foreach(var survey in data.surveys)RememberSite(survey.lastKey);
            if (data.guideWorld != world){data.guide = 0;data.dive=default;}
            // Returning divers should not replay the onboarding course on every rejoin.
            // Keep the saved milestones; use the same skip flag as the Tutorial settings.
            else if (existing && !SaveUnavailable && Learning) data.guide |= SkipFlag;
            data.guideWorld = world;
            data.cargo?.RemovePouchCopies();
            // Skipping First Dive also starts the regular rotation, even without a sale.
            if ((data.sales > 0 || !Learning) && data.reefRun == ReefRun.None) data.reefRun = ReefRun.Open;
            if (data.reefRun is ReefRun.PaidBroad or ReefRun.PaidPair)
            {
                data.expedition.voyages = 1;
                data.reefRun = ReefRun.Open;
            }
            data.harbor?.Arrange();
            PrepareOrders(saveKey != null && PlayerPrefs.HasKey(saveKey));
            var order=data.dive;
            ResetReefPack();
            receivedQuestLedger = false;
            ReefPayout = MarksEarned = 0;
            BeginDiveStudy();
            walked = 0;
            GuideReady = true;
            CelebrateDive = PredatorNearby = false;
            SetExpedition(data.expedition);
            // Grant the starter mount to fresh and pre-headlamp saves only.
            // Preserve a deliberately empty mount or equipped goggles on existing kits.
            inDarkWater = false;
            bool starter = data.lampLevel == 0 && data.visionLevel == 0;
            SetOptics(data.lampLevel, data.visionLevel, starter ? 1 : data.optic, !starter && data.opticOn);
            EquipSuit(data.suitId);
            SetPackLevel(data.packLevel);
            SetFins(data.finLevel);
            SetTools(data.netLevel, data.weightLevel, loading: true);
            SetAttractor(data.attractorLevel);
            SetFoodPack(data.foodPack);
            SetBaitSpeed(data.baitSpeed);
            SetGear(data.tankLevel, data.vacuum);
            inventory.ReconcileWeapons(Expedition.knife,Expedition.spear,Expedition.scooter);
            kitReadyAt=0;
            inventory.ReconcileKits(this);
            ResumeOrder(order);
        }

        private void OnEnable()
        {
            health.Died += LoseReefPack;
            inventory.Changed += WeighPack;
            WeighPack();
            inventory.FishCaught += Record;
            health.Died += PowerDown;
            UpdateLightDetection();
        }

        private void OnDisable()
        {
            FlushOrder();
            health.Died -= LoseReefPack;
            inventory.Changed -= WeighPack;
            inventory.FishCaught -= Record;
            health.Died -= PowerDown;
            LightDetectionBonus = 0;
        }

        public Discovery Find(ItemDefinition species) => data.journal.Find(d => d.speciesId == species.ItemId);
        public IReadOnlyList<Discovery> Journal => data.journal;

        // The personal ledger travels with the host backup. Keep legacy per-site
        // keys readable and fold them in as the diver revisits those waters.
        private readonly HashSet<string> sessionFinds = new();
        void RememberSite(string key)
        {
            if(string.IsNullOrEmpty(key) || !sessionFinds.Add(key))return;
            if(saveKey!=null)data.siteReceipts.Add(key);
        }
        internal bool HasSeen(string id) => data.giants.Contains(id);
        internal IReadOnlyList<string> Giants => data.giants;
        internal void ReceiveGiants(string[] ids) => data.giants = ids == null ? new() : new(ids);
        internal bool Sight(Ocean.ColossusCatalog.Species animal,float multiplier=1)
        {
            if (OnlineCargo != null || data.giants.Contains(animal.id)) return false;
            data.giants.Add(animal.id);
            Credit(Mathf.RoundToInt(animal.reward*multiplier));
            Save();
            Sold?.Invoke();
            return true;
        }

        internal List<Survey> Surveys => data.surveys;
        internal string NearbySite { get; set; }
        internal void ConfirmSurvey(string key)
        {
            if (saveKey == null && !string.IsNullOrEmpty(key)) sessionFinds.Add(key);
        }
        internal void ReceiveSurveys(Survey[] surveys)
        {
            if (surveys == null) return;
            data.surveys = new List<Survey>(surveys);
            foreach (var survey in surveys) ConfirmSurvey(survey.lastKey);
        }

        internal bool Surveyed(string key)
        {
            if(sessionFinds.Contains(key))return true;
            if(saveKey==null || !(PlayerPrefs.HasKey(saveKey+".site."+key) ||
                legacySites!=null && PlayerPrefs.HasKey(legacySites+key)))return false;
            RememberSite(key);
            return true;
        }

        internal string SurveySite(Ocean.Seafloor.Site site, Vector3? chart=null, FishingProfile sharedLedger=null)
        {
            if (site.entry == null || OnlineCargo != null || !CanReach(site.position) ||
                Suit.tier < site.tier || site.depth > DepthLimit) return null;
            string key = site.Key;
            if (Surveyed(key) || (Ocean.MermaidCourt.IsCastle(site) && !CourtOpen(key))) return null;
            var record = Surveys.Find(s => s.id == site.entry.id);
            var loot = site.entry.Roll(site.loot);
            float factor = loot.saleMultiplier + (record == null ? site.entry.surveyBonus : 0);
            bool royal = Ocean.MermaidCourt.IsCastle(site);
            // The crew shares one cash find. Every diver can still document the site.
            // Royal courts have separate personal locks and treasure maps.
            string claim = "salvage." + key;
            bool claimed = !royal && sharedLedger && (sharedLedger.Surveyed(claim) || sharedLedger.Surveyed(key));
            if (!royal)
                factor = claimed ? 0 : Mathf.Max(.7f, factor) * (site.TreasureGrade == 2 ? 4 : site.TreasureGrade == 1 ? 2 : 1);
            int award = Mathf.Max(0, Mathf.RoundToInt(site.catchValue * factor));
            if (data.balance > long.MaxValue - award) return null;
            if (record == null)
            {
                record = new Survey { id = site.entry.id };
                Surveys.Add(record);
            }
            record.count++;
            FieldFind(3,site.depth);
            record.location = site.position;
            record.depth = site.depth;
            record.lastKey = key;
            record.artifact = loot.artifact;
            Harbor.treasures++;
            if (!royal && sharedLedger && !claimed)
            {
                sharedLedger.RememberSite(claim);
                if(sharedLedger!=this)sharedLedger.Save();
            }
            RememberSite(key);
            string special=Ocean.MermaidCourt.IsCastle(site) ? CastleSpoils(site,chart)+"  ·  " : "";
            Credit(award);
            Save();
            Sold?.Invoke();
            if (!royal && site.TreasureGrade > 0) special = site.CofferName + "   ·   ";
            return special+loot.artifact + (award > 0 ? $"   +${award}" : claimed ? "   ·   Crew paid, survey logged" : "   ·   Logged") + "   [J]";
        }

        public void ApplyNetworkState(long balance, Discovery[] journal, Func<string, ItemDefinition> resolve, bool announce,
            Vector3[] catchPoints = null)
        {
            var previous = data.journal;
            int before = TotalCaught;
            data.journal = new List<Discovery>(journal);
            if (data.balance != balance) { data.balance = balance; Sold?.Invoke(); }
            if (!announce) return;
            int gained = TotalCaught - before;
            if (gained > 1 && catchPoints?.Length == gained)
            {
                foreach (var point in catchPoints)
                {
                    CatchPoint = point;
                    XpEarned?.Invoke(1);
                }
            }
            else if (gained > 0) XpEarned?.Invoke(gained);
            if (journal.Length == previous.Count) return;
            var known = new HashSet<string>();
            foreach (var record in previous) known.Add(record.speciesId);
            foreach (var entry in journal)
                if (!known.Contains(entry.speciesId) && resolve(entry.speciesId) is ItemDefinition item)
                    Discovered?.Invoke(item);
        }

        private void Record(ItemDefinition species, FishCatch fish)
        {
            Discovery entry = Find(species);
            if (entry == null)
            {
                entry = new Discovery { speciesId = species.ItemId, firstDepth = fish.depth };
                data.journal.Add(entry);
                Harbor.Lab.Earn(3);
            }
            entry.caught++;
            NoteSpecimen(fish);
            data.recordPrice=Math.Max(data.recordPrice,fish.SalePrice);
            data.rarest=Math.Max(data.rarest,Math.Min(3,(int)species.Rarity+(fish.gale?1:0)));
            CountCatch(fish.iced);
            StudyEvent("catch");
            LessonDone(Lesson.Fish);
            XpEarned?.Invoke(1);
            entry.longest = Mathf.Max(entry.longest, fish.length);
            Save();
            if (entry.caught == 1) Discovered?.Invoke(species);
        }

        internal void PearlReward(int value)
        {
            if (value <= 0 || OnlineGearPurchase != null) return;
            Credit(value);
            Save();
            Sold?.Invoke();
        }

        private void BookSale(int proceeds,int count)
        {
            CountSales(count, Ocean.OceanRenderer.Gale, Ocean.OceanRenderer.BloodMoon);
            Credit(proceeds);
            data.sales++;
            if (data.sales == 1 && data.reefRun == ReefRun.None)
            {
                data.reefRun = ReefRun.Open;
                ResetReefPack();
            }
            StudyEvent("sale");
            LessonDone(Lesson.Sell);
        }

        static SaveData ReadProfile(string json)
        {
            // Balance and journal date back to the first profile format.
            // JsonUtility accepts {} and silently fills missing fields.
            if(string.IsNullOrEmpty(json) || !json.Contains("\"balance\"") || !json.Contains("\"journal\""))return null;
            SaveData saved;
            try { saved=JsonUtility.FromJson<SaveData>(json); }
            catch(ArgumentException){return null;}
            if(saved==null || saved.balance<0 || saved.journal==null || saved.journal.Count>4096 ||
                saved.journal.Exists(entry=>entry==null || string.IsNullOrEmpty(entry.speciesId) || entry.caught<0) ||
                saved.surveys?.Exists(entry=>entry==null || string.IsNullOrEmpty(entry.id) || entry.count<0)==true ||
                saved.siteReceipts?.Exists(key=>string.IsNullOrEmpty(key) || key.Length>256)==true ||
                saved.packLevel<0 || saved.tankLevel<0 || saved.netLevel<0 || saved.finLevel<0)return null;
            return saved;
        }

        internal static bool ReadableProfile(string key)=>!PlayerPrefs.HasKey(key) || ReadProfile(PlayerPrefs.GetString(key))!=null;

        internal static string RecoveredProfile(string json,string worldKey)
        {
            var saved=ReadProfile(json);
            if(saved==null || string.IsNullOrEmpty(saved.guideWorld))return null;
            saved.guideWorld=worldKey;
            return JsonUtility.ToJson(saved);
        }

        internal static Multiplayer.CoopState SavedInventory(string json)
        {
            if(string.IsNullOrEmpty(json) || !json.Contains("\"slots\""))return null;
            Multiplayer.CoopState bag;
            try { bag=JsonUtility.FromJson<Multiplayer.CoopState>(json); }
            catch(ArgumentException){return null;}
            // The selected hotkey can point to a vacant, unmaterialized slot.
            // PlayerInventory reconciles it with the equipped capacity on load.
            if(bag?.slots==null || bag.slots.Length>2048 || bag.selected < -1 || bag.selected>=2048)return null;
            foreach(var part in bag.slots)
                if(part==null || part.count<0 || part.count>100000 || part.catches?.Length>2048 ||
                    part.count>0 && string.IsNullOrEmpty(part.item))return null;
            return bag;
        }

        internal static bool ReadableInventory(string key)=>!PlayerPrefs.HasKey(key) || SavedInventory(PlayerPrefs.GetString(key))!=null;

        internal void CheckpointIfNew()
        {
            if(saveKey!=null && !PlayerPrefs.HasKey(saveKey))Save();
        }

        private void Save()
        {
            if (saveKey == null || writingSale || StageCargoPack!=null) return;
            PlayerPrefs.SetString(saveKey, JsonUtility.ToJson(data));
            PlayerPrefs.Save();
        }
    }
}
