using System.Linq;
using System.Collections.Generic;
using BelowTheSurface.Inventory;
using UnityEngine;

namespace BelowTheSurface.Boats
{
    [DisallowMultipleComponent]
    public sealed partial class BoatPrefab : MonoBehaviour
    {
        // Fleet-wide switch. Keep the authored rig, upgrade levels and network
        // fields intact so the anchor can return without a save migration.
        internal static bool AnchorsEnabled => false;
        internal bool AtRest => AnchorsEnabled ? AnchorDown >= 1 : !Underway && !Berthing;

        void Awake()
        {
            if (!AnchorsEnabled && transform.Find("Port anchor") is Transform rig)
                rig.gameObject.SetActive(false);
        }

        [SerializeField] private BoatProfile profile;
        [SerializeField] private Transform[] playerSpawns;
        [SerializeField] private BoatAttachmentPoint[] attachmentPoints;

        public BoatProfile Profile => profile;
        public Transform[] PlayerSpawns => playerSpawns;
        public BoatAttachmentPoint[] AttachmentPoints => attachmentPoints;


        [System.Serializable]
        internal struct Cargo
        {
            public string item;
            public FishCatch fish;
            public bool vacuum;
        }

        [System.Serializable]
        internal sealed class Hold
        {
            public List<Cargo> contents = new();
            internal void RemovePouchCopies()
            {
                // Earlier builds wrote these rows even though RemoveOne always
                // kept the kits in the pouch. Never grant a second consumable.
                contents ??= new();
                if (contents.RemoveAll(c => ItemDefinition.KitIndex(c.item) >= 0) > 0) revision++;
            }
            public bool crownfin, divingBell;
            // Older checkpoints only recorded a northbound distance. Keep it
            // readable and opt into the second coordinate on manual voyages.
            public float routeZ, routeX;
            public bool charted;
            public PressureHull pressureHull;
            public int bellPressure, bellLowering, bellRetrieval, bellGlow, propellers;
            public bool windward, undertow; // Read pre-flotilla saves.
            public int fleetTier;
            // Older fleet saves can carry a hull tier instead of the ownership flag.
            public int hullTier;
            public bool deckLit, floodLit;
            public int chillLevel;
            public int legacyCount, legacyValue, revision;
            public int capacityLevel, crownfinStorageLevel, lengthLevel, speedLevel, rescueLevel, dropLevel, reelLevel;
        }

        [Header("Work boat lighting")]
        [SerializeField] internal Ocean.BeamSettings flood = new(19,76,36,new Color(.43f,.85f,1));
        [Header("Crownfin upgrade")]
        [SerializeField] private Transform hullVisuals;
        internal MeshRenderer RiggingSource => hullVisuals
            ? hullVisuals.Find("Tidefin_LOD0")?.GetComponent<MeshRenderer>() : null;
        [SerializeField] private GameObject crownfinModel;
        [SerializeField] private Texture2D crownfinPreview;
        [SerializeField] private BoxCollider canopy;
        [SerializeField, Min(1)] private int crownfinPrice = 8000;
        internal Texture2D TidefinPreview => Resources.Load<Texture2D>("Fleet/Hull01View");
        internal Texture2D CrownfinPreview => crownfinPreview;
        internal int TidefinCapacity => holdCapacity;
        internal int Divers { get; set; } = 1;
        internal int SharedPrice(int cost) => (int)(((long)cost * (100 + 15 * (Divers - 1)) + 99) / 100);
        internal int BellPrice => SharedPrice(bellPrice);
        internal int SupplyPrice(int slot) => SharedPrice(supplyCosts[slot]);
        internal int CrownfinPrice => SharedPrice(crownfinPrice);
        internal int HullTier => Storage.fleetTier >= 3 && Storage.fleetTier <= HullCount
            ? ShopTier(Storage.fleetTier) : Storage.crownfin ? 2 : 1;
        internal bool HasCrownfin => HullTier >= 2;
        internal int ChillLevel => HasCrownfin ? Mathf.Clamp(Storage.chillLevel, 0, 3) : 0;
        internal int ChillPrice => SharedPrice(ChillLevel switch { 0 => 750, 1 => 1800, 2 => 3500, _ => 0 });
        internal int ChilledValue(int value) => value + (int)((long)value * ChillLevel / 20);
        internal Vector3 SwitchPoint(bool flood) => transform.TransformPoint(BoatLighting.Switch(this, flood));
        internal int CrownfinStorageLevel(Hold hold) => Mathf.Clamp(hold.crownfinStorageLevel, 0, CrownfinStorageMax);
        internal int CrownfinStorageMax => EquipmentCatalog.Get(Gear.Hold).Count;
        private int CrownfinCapacityAt(int tier) => Mathf.RoundToInt(EquipmentCatalog.Get(Gear.Hold).Value(tier));
        internal int CrownfinStartingCapacity => CrownfinCapacityAt(0);
        internal int CrownfinNextCapacity(Hold hold) => CrownfinCapacityAt(Mathf.Min(CrownfinStorageLevel(hold) + 1, CrownfinStorageMax)) + HoldBonus;
        internal int CrownfinStorageCost(Hold hold) => HasCrownfin ?
            EquipmentCatalog.Current.Cost(Gear.Hold, CrownfinStorageLevel(hold)) : 0;


        // Refit in place to preserve the LOD group, crew references and the live rigidbody.
        private readonly List<(MeshFilter filter, Mesh original, Material[] materials, Mesh upgrade, Material[] crown)> hullParts = new();
        private Vector3 oldCanopyPosition, oldCanopySize;
        private int displayedHull = 1;
        private bool headlessHullReady;
        private static bool HeadlessHull => SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null;

        private bool PrepareHull()
        {
            if (HeadlessHull)
            {
                if (!headlessHullReady && canopy)
                {
                    oldCanopyPosition = canopy.transform.localPosition;
                    oldCanopySize = canopy.size;
                }
                headlessHullReady = true;
                return true;
            }
            if (hullParts.Count == 3) return true;
            if (!crownfinModel || !hullVisuals) return false;
            hullParts.Clear();
            for (int i = 0; i < 3; i++)
            {
                var original = hullVisuals.Find($"Tidefin_LOD{i}");
                var upgrade = crownfinModel.transform.Find($"Crownfin_LOD{i}");
                if (!original || !upgrade || !original.TryGetComponent<MeshFilter>(out var dest) || !dest.sharedMesh ||
                    !upgrade.TryGetComponent<MeshFilter>(out var source) || !source.sharedMesh ||
                    !original.TryGetComponent<MeshRenderer>(out var starter) ||
                    !upgrade.TryGetComponent<MeshRenderer>(out var royal)) return false;
                var tidefin = HullSkin(starter,1);
                var crownfin = HullSkin(royal,2);
                if (tidefin == null || crownfin == null) return false;
                hullParts.Add((dest, dest.sharedMesh, tidefin, source.sharedMesh, crownfin));
            }
            if (canopy)
            {
                oldCanopyPosition = canopy.transform.localPosition;
                oldCanopySize = canopy.size;
            }
            return true;
        }

        internal void TintLanternGlass(MaterialPropertyBlock tint)
        {
            if (!PrepareHull()) return;
            if (HasWorkDeck && livery != null)
            {
                livery.SetFloat("_Power",Storage.deckLit ? 1 : 0);
            }
            foreach (var part in hullParts)
            {
                var renderer = part.filter.GetComponent<MeshRenderer>();
                if (HasWorkDeck && livery != null)
                {
                    renderer.SetPropertyBlock(livery);
                    continue;
                }
                var materials = renderer.sharedMaterials;
                for (int i=0; i<materials.Length; i++)
                    if (materials[i] && materials[i].name == "Tidefin_Lantern") renderer.SetPropertyBlock(tint,i);
            }
        }

        private void ApplyHull()
        {
            // Keep the entire hold, even if its contents exceed Crownfin's capacity.
            if (Storage.fleetTier == 0)
                Storage.fleetTier = Storage.undertow ? 4 : Storage.windward ? 3 : 0;
            Storage.undertow = Storage.windward = false;
            if (Storage.hullTier >= 2 || HasWorkDeck) Storage.crownfin = true;
            if (!HasWorkDeck) Storage.floodLit = false;
            Storage.hullTier = HullTier;
            if (rigReady && displayedHull == HullTier && wideRig == Expanded || !PrepareHull()) return;
            if (smallHull == null && !BindDeck()) return;
            var refit = Expanded && !HeadlessHull ? Resources.Load<GameObject>("Fleet/" + HullName(HullTier) + "Expanded") : null;
            if (Expanded && !HeadlessHull && !refit)
            {
                Debug.LogError($"{HullName(HullTier)} expanded model is missing.", this);
                return;
            }
            if (HasWorkDeck && !PrepareWorkDeck(HullTier))
            {
                Debug.LogError($"{HullName(HullTier)} model or deck bindings are missing.", this);
                return;
            }
            FitDeck();
            if (smallMask)
                smallMask.GetComponent<MeshFilter>().sharedMesh = refit
                    ? refit.transform.Find("WaterSeal").GetComponent<MeshFilter>().sharedMesh : standardSeal;
            int lod = 0;
            foreach (var part in hullParts)
            {
                var materials = HasWorkDeck ? prepared[lod].materials : HasCrownfin ? part.crown : part.materials;
                part.filter.sharedMesh = refit
                    ? refit.transform.Find($"{HullName(HullTier)}Expanded_LOD{lod}").GetComponent<MeshFilter>().sharedMesh
                    : HasWorkDeck ? prepared[lod].mesh : HasCrownfin ? part.upgrade : part.original;
                lod++;
                var renderer = part.filter.GetComponent<MeshRenderer>();
                renderer.sharedMaterials = materials;
                for (int i=0; i<materials.Length; i++) renderer.SetPropertyBlock(null,i);
                renderer.SetPropertyBlock(livery);
            }
            if (canopy)
            {
                canopy.transform.localPosition = HasCrownfin ? new Vector3(0, 2.13f, -1.67f) : oldCanopyPosition;
                canopy.size = HasCrownfin ? new Vector3(1.65f, .064f, 1.75f) : oldCanopySize;
            }
            if (!HeadlessHull && hullVisuals.TryGetComponent<LODGroup>(out var group)) group.RecalculateBounds();
            displayedHull = HullTier;
            RefreshHelm();
            if(inlay>0)RefreshFinish();
        }

        internal bool TryUpgradeHull(int target)
        {
            if (target != HullTier + 1 || target > HullCount || !PrepareHull()) return false;
            if (target >= 3 && !PrepareWorkDeck(target)) return false;
            Storage.fleetTier = target >= 3 ? SaveId(target) : 0;
            Storage.crownfin = true;
            ApplyHull();
            SaveHold();
            return true;
        }

        [Header("Crownfin • Nautilus diving bell")]
        [SerializeField, Min(1)] internal int bellPrice = 6000;
        [SerializeField, Range(1, 12)] internal float pumpSeconds = 5;
        [SerializeField, Range(.4f, 5)] internal float unzipSeconds = 1.55f/1.5f;
        [SerializeField, Min(12)] internal float bellDepth = 100;
        [SerializeField, Min(.1f)] internal float bellDropSpeed = 3, bellReelSpeed = 2;
        [System.Serializable]
        internal struct HabitatLevel
        {
            [Min(1)] public int price;
            [Min(.1f)] public float value;
            internal HabitatLevel(int cost,float benefit) { price=cost; value=benefit; }
        }
        [SerializeField] private HabitatLevel[] pressureLevels = { new(8000,150), new(10000,200), new(16000,250) };
        [SerializeField] private HabitatLevel[] loweringLevels = { new(1500,5), new(3500,8), new(7500,12) };
        [SerializeField] private HabitatLevel[] retrievalLevels = { new(1500,4), new(3500,6), new(7500,10) };
        internal int HabitatTier(int track) => !HasBell ? 0 : 1 + Mathf.Clamp(track switch {
            0 => Storage.bellPressure, 1 => Storage.bellLowering, _ => Storage.bellRetrieval }, 0, 3);
        internal HabitatLevel HabitatStep(int track, int tier)
        {
            var rows = track switch { 0 => pressureLevels, 1 => loweringLevels, _ => retrievalLevels };
            if (tier == 1) return new(track == 0 ? BellPrice : 0, track switch {
                0 => bellDepth, 1 => bellDropSpeed, _ => bellReelSpeed });
            if (rows == null || tier < 2 || tier > 4 || tier-2 >= rows.Length) return default;
            var level = rows[tier-2];
            return new HabitatLevel(SharedPrice(level.price),level.value);
        }
        internal float CabinValue(int track) => HabitatStep(track,Mathf.Max(1,HabitatTier(track))).value;
        internal float PressureRating => CabinValue(0);
        internal float LowerSpeed => CabinValue(1);
        internal float ReturnSpeed => CabinValue(2);
        [SerializeField, Min(0)] internal float cabinIntensity = 2.8f, searchIntensity = 7;
        [SerializeField] private int[] glowCosts = {1500,2200,3800};
        internal int UnderLevel => Mathf.Clamp(Storage.bellGlow,0,3);
        internal int LightingPrice()
        {
            int i=UnderLevel;
            var list=glowCosts;
            return list != null && i < 3 && i < list.Length ? SharedPrice(list[i]) : 0;
        }
        [SerializeField, Range(1,100)] internal int impactDamage=27;
        [SerializeField, Min(1)] internal float repairSeconds=4;
        [SerializeField] internal int[] supplyCosts={120,350,950,650};
        internal PressureHull Condition => Storage.pressureHull ??= new PressureHull();
        internal readonly DivingBell Bell = new();
        internal bool HasBell => HasCrownfin && Storage.divingBell;

        [Header("Shared boat storage")]
        [SerializeField, Min(1)] private int holdCapacity = 35;
        [SerializeField] private int[] vacuumCapacities = { 18, 25, 30 };
        [SerializeField] private int[] storagePrices = { 3500, 8500 };
        [SerializeField] private int[] lengthPrices = { 2000, 5000 };
        [SerializeField] private int[] speedPrices = { 2500, 6000 };
        [SerializeField] private int[] rescuePrices = { 800, 2200, 5000 };
        [SerializeField] private int[] dropPrices = { 600, 1500, 3500 };
        [SerializeField] private int[] reelPrices = { 750, 1800, 4000 };
        [SerializeField] private Vector3 ropePoint = new(.46f, .53f, 1.94f);
        [SerializeField] private Vector3 anchorPoint = new(-.46f, .53f, 1.94f);
        [SerializeField, Min(.5f)] private float bowReach = 1.65f;
        internal Vector3 Bow(bool rope) => transform.TransformPoint(HasWorkDeck ? WorkTarget(rope) : (rope ? ropePoint : anchorPoint) + WinchOffset(rope));
        internal bool AtBow(Player.BoatTestPlayer motor, bool rope)
        {
            if (!rope && !AnchorsEnabled) return false;
            var origin = motor.transform.position;
            if (HasWorkDeck) origin += transform.up * .97f;
            float reach = HasWorkDeck && !rope ? Mathf.Max(bowReach,2.12f) : bowReach;
            return motor.OnDeck && (origin - Bow(rope)).sqrMagnitude <= reach * reach;
        }
        [SerializeField, Min(.25f)] internal float dropSeconds = 4, reelSeconds = 6;
        // Model-space centre of the wooden knob on the rotating drum.
        internal Transform Windlass { get; private set; }
        internal Vector3 HandleLocal { get; private set; }
        internal void BindWindlass(Transform drum, Vector3 grip)
        {
            Windlass = drum;
            HandleLocal = grip;
        }

        internal float AnchorDown = AnchorsEnabled ? 1 : 0;
        // The host awards the stop only after the hull has finished coasting.
        internal Vector3? FirstDiveSite;
        internal bool FirstDiveMoored;
        Rigidbody diveHull;
        internal const float DiveRadius=8;
        internal float FirstDiveDistance
        {
            get
            {
                if (FirstDiveSite is not Vector3 site) return float.PositiveInfinity;
                // The interpolated transform can be a physics step behind.
                // Validate the stop at the same position used by the winch.
                if(!diveHull)diveHull=GetComponent<Rigidbody>();
                var offset=diveHull.position-site;
                return new Vector2(offset.x,offset.z).magnitude;
            }
        }
        internal bool InDiveZone => FirstDiveDistance<=DiveRadius;

        // Keep the crew attached throughout the lift too. Underway stays false
        // until the last link clears, but one lost footing reverses a powered lift.
        internal bool TransitGuard => !AtRest || WinchDirection < 0;

        // Constrain the capsule in moving deck space, including the open boarding notches.
        // Use the same contour on the host and on a predicting client.
        internal Vector3 SafeDeckPoint(Vector3 local, float radius)
        {
            float pad = Mathf.Max(.19f,radius*.72f);
            float width;
            if (!HasWorkDeck)
            {
                local.z = Mathf.Clamp(local.z,-1.94f+pad,1.98f-pad);
                width = SkiffWidth - .245f;
            }
            else
            {
                local.z = Mathf.Clamp(local.z,-SternLength+pad,BowLength-.72f);
                float bow = Mathf.Clamp01((local.z-2.12f)/(BowLength-2.12f));
                width = HalfBeam - (HalfBeam-.098f)*Mathf.Pow(bow,MetalHull ? 1.55f : 2.05f);
                if (local.z < -2.8f) width -= .16f;
            }
            float side = Mathf.Max(0,width-pad);
            local.x = Mathf.Clamp(local.x,-side,side);
            return local;
        }
        internal bool Underway, AllAboard, AutoDrop;
        // Zero means nobody has the controls. The host owns propulsion, clients
        // receive the same signed oar / wheel input and stroke phase for display.
        internal int Driver;
        internal bool Manual, Berthing;
        internal float Throttle, Rudder, Stroke;
        internal System.Func<BoatPrefab, Vector3, Quaternion, HullContact> ClearCourse;
        internal const string SuitLock="The player with the weakest suit needs a better one";
        internal const string CrewLock="Everyone get on this boat";
        internal string WinchLock;
        internal bool Uncrewed;
        internal int WinchDirection;
        internal static float Factor(int level) => level switch { 0 => 1, 1 => 1.2f, 2 => 1.5f, _ => 2 };
        [SerializeField, Min(1)] private float extraMetres = 50;
        [SerializeField, Min(.1f)] private float speedBonus = .5f;
        internal Hold Storage { get; private set; } = new();
        internal System.Func<string, ItemDefinition> Resolve;
        internal int Capacity(Hold hold) => HasCrownfin ? CrownfinCapacityAt(CrownfinStorageLevel(hold)) + HoldBonus : holdCapacity;
        internal int VacuumCapacity(Hold hold) => HasCrownfin ? Capacity(hold) : vacuumCapacities.Length == 0 ? 0 :
            Mathf.Min(holdCapacity, vacuumCapacities[Mathf.Clamp(hold.capacityLevel, 0, vacuumCapacities.Length - 1)]);
        internal float NextVacuumStat(int row,Hold hold) => row switch
        {
            0 => Mathf.Min(holdCapacity,vacuumCapacities[hold.capacityLevel+1]),
            1 => HoseMetres(hold.lengthLevel+1)-HoseMetres(hold.lengthLevel),
            _ => speedBonus
        };
        // Preserve earlier reel lengths. Telescopic sections reach the final marked shelf.
        private float HoseMetres(int level)
        {
            int newSections=Mathf.Max(0,level-lengthPrices.Length);
            return extraMetres*(Mathf.Min(level,lengthPrices.Length)+newSections*(newSections+1));
        }
        internal float ExtraLength(Hold hold) => HoseMetres(hold.lengthLevel);
        internal float Speed(Hold hold) => 1 + speedBonus * hold.speedLevel;
        internal static int HoldCount(Hold hold) => hold.legacyCount + hold.contents.Count;
        internal static int HoldValue(Hold hold) => hold.legacyValue + hold.contents.Sum(c => c.fish.SalePrice);
        internal int VacuumCount(Hold hold) => HasCrownfin ? HoldCount(hold) : hold.legacyCount + hold.contents.Count(c => c.vacuum);
        internal int Level(int row, Hold personal = null)
        {
            Hold hold = row < 3 && personal != null ? personal : Storage;
            return row switch { 0 => hold.capacityLevel, 1 => hold.lengthLevel,
                2 => hold.speedLevel, 3 => hold.rescueLevel, 4 => hold.dropLevel, _ => hold.reelLevel };
        }
        private int[] Prices(int row) => row switch { 0 => storagePrices, 1 => lengthPrices, 2 => speedPrices,
            3 => rescuePrices, 4 => dropPrices, _ => reelPrices };
        internal int MaxLevel(int row) => row is 1 or 2 ? Prices(row).Length+8 : Mathf.Min(Prices(row).Length, row == 0 ? vacuumCapacities.Length - 1 : 3);
        internal int Cost(int row, Hold personal = null)
        {
            if (!AnchorsEnabled && row is 4 or 5) return 0;
            if (row < 0 || row > 5 || Level(row,personal) >= MaxLevel(row)) return 0;
            int rank=Level(row,personal);
            int[] costs=Prices(row);
            int price=rank<costs.Length ? costs[rank] : 9000+4200*(rank-costs.Length)+(row==2?1200:0);
            return row >= 3 ? SharedPrice(price) : price;
        }
        internal void Upgrade(int row, Hold personal)
        {
            if (!AnchorsEnabled && row is 4 or 5) return;
            if (row == 0) personal.capacityLevel++;
            else if (row == 1) personal.lengthLevel++;
            else if (row == 2) personal.speedLevel++;
            else if (row == 3) Storage.rescueLevel++;
            else if (row == 4) Storage.dropLevel++;
            else Storage.reelLevel++;
            if (row >= 3) SaveHold();
        }

        private string holdKey;
        internal bool ResumedRoute { get; private set; }
        // The pier is a temporary berth, never a new ocean checkpoint.
        internal Vector3? PassagePoint { get; set; }
        static bool ValidRoute(float z) => z > 0 && z < Ocean.ReturnCurrent.ChartExtent;
        static bool ValidCourse(float x,float z)=>Mathf.Abs(x)<Ocean.ReturnCurrent.ChartExtent && Mathf.Abs(z)<Ocean.ReturnCurrent.ChartExtent;
        internal bool RecordCourse;
        float CourseX=>PassagePoint?.x??GetComponent<Rigidbody>().position.x;

        internal void LoadHold(string key, float? launchZ=null)
        {
            PassagePoint = null;
            Driver=0;
            Manual=Berthing=false;
            Throttle=Rudder=Stroke=0;
            ClearCourse=null;
            holdKey = key + ".cargo";
            // Older saves have sale totals but no species or specimen records.
            Storage = PlayerPrefs.HasKey(holdKey) ? JsonUtility.FromJson<Hold>(PlayerPrefs.GetString(holdKey)) :
                new Hold { legacyCount = PlayerPrefs.GetInt(key + ".count"), legacyValue = PlayerPrefs.GetInt(key + ".value") };
            for(int index=0;index<Storage.contents.Count;index++)
            {
                var old=Storage.contents[index];
                if(old.fish.length<=0)continue;
                old.fish.Identify();
                Storage.contents[index]=old;
            }
            Storage.contents.RemoveAll(c => c.item is "fishing_net" or ItemDefinition.KnifeId or ItemDefinition.SpearId);
            Storage.RemovePouchCopies();
            RecordCourse = !launchZ.HasValue && Storage.charted && ValidCourse(Storage.routeX,Storage.routeZ);
            ResumedRoute = RecordCourse || ValidRoute(Storage.routeZ);
            if (ResumedRoute || launchZ.HasValue)
            {
                var p = transform.position;
                p.z = ResumedRoute ? Storage.routeZ : launchZ.Value;
                if (RecordCourse) p.x=Storage.routeX;
                if (ResumedRoute && !launchZ.HasValue && TryGetComponent<BoatController>(out var pilot))
                    p=pilot.ResumeOffshore(p,transform.rotation);
                transform.position = p;
                GetComponent<Rigidbody>().position = p;
            }
            ApplyHull();
            Bell.Resume(this);
        }

        internal void ReceiveHold(Hold state)
        {
            holdKey = null;
            ResumedRoute = false;
            Storage = state;
            ApplyHull();
        }

        internal void SaveHold()
        {
            Storage.revision++;
            if (holdKey == null) return;
            WriteHold(PassagePoint?.z ?? GetComponent<Rigidbody>().position.z);
        }

        // A passage checkpoint is local persistence, not a cargo revision.
        internal void CheckpointRoute(float z)
        {
            z = PassagePoint?.z ?? z;
            if(holdKey==null || !(RecordCourse?ValidCourse(CourseX,z):ValidRoute(z)))return;
            if(Mathf.Abs(Storage.routeZ-z)<.01f && (!RecordCourse ||
                Storage.charted && Mathf.Abs(Storage.routeX-CourseX)<.01f))return;
            WriteHold(z);
        }

        void WriteHold(float z)
        {
            if(RecordCourse && ValidCourse(CourseX,z))
            {
                Storage.charted=true;
                Storage.routeX=CourseX;
                Storage.routeZ=z;
            }
            else if(!RecordCourse && ValidRoute(z))
            {
                Storage.routeZ=z;
                Storage.charted=false;
            }
            PlayerPrefs.SetString(holdKey, JsonUtility.ToJson(Storage));
            PlayerPrefs.Save();
        }

        internal bool Store(Hold hold, ItemDefinition species, FishCatch specimen)
        {
            if (HoldCount(hold) >= Capacity(hold) || VacuumCount(hold) >= VacuumCapacity(hold)) return false;
            hold.contents.Add(new Cargo { item = species.ItemId, fish = specimen, vacuum = true });
            return true;
        }

        internal bool Transfer(Hold hold, PlayerInventory pack, int index, bool deposit)
        {
            if (index < 0) return false;
            if (deposit)
            {
                if (index >= pack.Slots.Count || HoldCount(hold) >= Capacity(hold)) return false;
                var slot = pack.Slots[index];
                if (slot.IsEmpty || !slot.Item.CanLeavePack || !Resolve(slot.Item.ItemId)) return false;
                var cargo = new Cargo { item = slot.Item.ItemId, fish = slot.HeldCatch };
                if (!pack.RemoveOne(slot)) return false;
                hold.contents.Add(cargo);
            }
            else
            {
                if (index >= hold.contents.Count) return false;
                var cargo = hold.contents[index];
                var item = Resolve(cargo.item);
                if (!item || (item.IsFish ? !pack.RecoverFish(item, cargo.fish) : pack.AddItem(item) != 0)) return false;
                hold.contents.RemoveAt(index);
            }
            return true;
        }

        internal int Unload(Hold hold)
        {
            int value = HoldValue(hold);
            if (value <= 0) return 0;
            hold.contents.RemoveAll(c => c.fish.SalePrice > 0);
            hold.legacyCount = hold.legacyValue = 0;
            return value;
        }

                public void Configure(BoatProfile newProfile)
        {
            profile = newProfile;
            RefreshPoints();
        }

        [ContextMenu("Refresh Attachment Points")]
        public void RefreshPoints()
        {
            attachmentPoints = GetComponentsInChildren<BoatAttachmentPoint>(true);
            playerSpawns = attachmentPoints
                .Where(point => point.AttachmentType == BoatAttachmentType.PlayerSpawn)
                .OrderBy(point => point.AttachmentId)
                .Select(point => point.transform)
                .ToArray();
        }
    }
}
