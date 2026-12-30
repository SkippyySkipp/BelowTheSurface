using System;
using System.Collections.Generic;
using System.Linq;
using BelowTheSurface.Boats;
using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BelowTheSurface.Multiplayer
{
    [DefaultExecutionOrder(50)]
    public sealed partial class CoopSession : MonoBehaviour
    {
        // Older guests reconstruct different relay gates, hulls and cargo.
        // Reject them before moving a boat or applying an inventory revision.
        internal const ushort SteamProtocol=57;
        private int Version => steam ? SteamProtocol : lanGuest || lan != null ? 51 : 45;
        private bool Race => steam && steam.Mode==SteamDiveLobby.Voyage.Competitive;
        private int Seats => Race ? 1 : Capacity;
        internal const int Capacity = 6;
        private int SessionLimit=>steam ? steam.Limit : Capacity;
        internal const float MovementStep = 1f / 30f;
        private const float SteamInterval = 1f / 20f;
        private float SnapshotInterval => steam ? SteamInterval : .1f;
        private const string SceneName = "OceanTest";
        private IDiveChannel socket;
        private LocalDiveNetwork lan;
        private SteamDiveLobby steam;
        private bool PlayerHost => lan != null || (steam && steam.Hosting);
        private bool lanGuest;
        private FishSchool school;
        private Crew primary, secondary, current;
        private BoatPrefab reserve;
        private BoatPrefab boat => current.boat;
        private Rigidbody hull => current.hull;
        private int rescueTarget { get => current.target; set => current.target = value; }
        private int reservedSeat { get => current.reserved; set => current.reserved = value; }
        private Dictionary<int,Peer> crewPeers => secondary == null ? peers : current.members;
        private int myCrew => current==primary?0:current==secondary?1:current==third?2:current==fourth?3:current==fifth?4:5;
        private Diver local;
        private Transform inactiveRoot;
        private bool server;
        private readonly Dictionary<string, ItemDefinition> items = new();

        private sealed class Diver
        {
            public SpeechPlayer Speech;
            public byte tool,swing,remoteForge;
            public Vector3 tip,aim;
            public float nextSwing,returnAt,remaining;
            public bool counted,due,knifeInFlight;
            internal byte alarm;
            internal bool concealed;
            internal float coverCheck,noiseCheck,flushedUntil;
            internal bool underRock;
            internal float checkBiteAt, biteUntil, nextCry;
            internal float suspicion,hiddenTime,claimTime,grace,unseenFor;
            internal Vector3 lastSeen;
            internal int zone=-1,claim=-1;
            internal int? kelpSeed;
            internal Vector2Int kelpCell;
            internal Vector3 kelpPoint;
            public string Nickname = "Diver";
            public int RemoteLevel = 1;
            public FirstPersonBodyVisuals Visuals { get; }
            public BoatTestPlayer Motor { get; }
            public PlayerInventory Inventory { get; }
            public FishingProfile Profile { get; }
            public PlayerVitals Vitals { get; }
            public PlayerHealth Health { get; }
            public DiveInteraction Interaction { get; }
            public GameObject Root => Motor.gameObject;
            public Transform Body => Motor.transform;

            public Diver(BoatTestPlayer motor)
            {
                Motor = motor;
                Visuals = motor.GetComponent<FirstPersonBodyVisuals>();
                Inventory = motor.GetComponent<PlayerInventory>();
                Profile = motor.GetComponent<FishingProfile>();
                Vitals = motor.GetComponent<PlayerVitals>();
                Health = motor.GetComponent<PlayerHealth>();
                Interaction = motor.GetComponent<DiveInteraction>();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            SceneManager.sceneLoaded -= Install;
            SceneManager.sceneLoaded += Install;
        }

        private static void Install(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != SceneName) return;
            new GameObject("Private Co-op").AddComponent<CoopSession>();
        }

        private void Awake()
        {
            var motor = FindAnyObjectByType<BoatTestPlayer>();
            school = FindAnyObjectByType<FishSchool>();
            var vessel = GameObject.Find("Boat")?.GetComponent<BoatPrefab>();
            if (!motor || !vessel || !school || vessel.PlayerSpawns.Length < 3)
            {
                Debug.LogError("Co-op requires the OceanTest boat, three spawn points, and the fish school.");
                if (SteamDiveLobby.Active && SteamDiveLobby.Active.HasLobby)
                {
                    steam = SteamDiveLobby.Active;
                    Disconnect("OceanTest is missing its boat, player, or fish school.");
                }
                enabled = false;
                return;
            }
            local = new Diver(motor) { Nickname = SteamDiveLobby.CleanName(PlayerPrefs.GetString(SteamDiveLobby.NameKey, "Diver")) };
            DiveAudio.Follow(motor);
            primary = current = new Crew(vessel);
            foreach (var item in local.Inventory.StarterDefinitions.Concat(
                school.Zones.SelectMany(zone => zone.populations).Select(group => group.species)))
                if (item) items[item.ItemId] = item;

            foreach (var species in PelagicCatalog.All) items[species.ItemId] = species;
            boat.Resolve = Resolve;
            if (Ocean.OceanRenderer.Active)
                Ocean.OceanRenderer.Active.Vessel = boat;
            boat.GetComponent<BoatController>().EnableDrift(boat);
            inactiveRoot = new GameObject("Diver setup").transform;
            inactiveRoot.SetParent(transform, false);
            inactiveRoot.gameObject.SetActive(false);
            // Keep the scene-authored hull pristine, before upgrades and procedural fittings.
            reserve = Instantiate(boat, inactiveRoot, true);
            reserve.name = "Boat 2";
            // Play Mode can inherit UNITY_SERVER from the last dedicated-server build.
#if UNITY_SERVER && !UNITY_EDITOR
            server = true;
#else
            server = Environment.GetCommandLineArgs().Contains("-coop-server");
#endif
            if (OceanRenderer.Active && OceanRenderer.Active.HasFloor)
            {
                bool joining=DiveDisplay.GuestConnection!=null || DiveDisplay.PendingBetaCode!=null ||
                    (SteamDiveLobby.Active && SteamDiveLobby.Active.HasLobby && !SteamDiveLobby.Active.Hosting);
                if (!joining)
                    OceanRenderer.Active.FloorSeed=Seafloor.WorldSeed(server ? "BelowTheSurface.server" : DiveDisplay.SlotKey(DiveDisplay.SaveSlot));
            }
            InitializeDives();
            if (!server)
            {
                local.Interaction.FieldGuidance=FieldHint;
                local.Interaction.SetSail=UseHarborPoint;
                local.Interaction.SteeringAction=SteeringAction;
            }
            if (!server) boat.gameObject.AddComponent<BoatLighting>().Setup(boat, motor.View);
            if (server) StartServer();
            else if (SteamDiveLobby.Active && SteamDiveLobby.Active.HasLobby)
            {
                steam = SteamDiveLobby.Active;
                if(Race && OceanRenderer.Active)OceanRenderer.Active.CompetitionWeather(steam.Rules.storms);
                if (steam.Hosting)
                {
                    if (!SteamLobbyManager.Listen(steam))
                    {
                        Disconnect("Could not start the Steam relay listener. Check Steam and try again.");
                        return;
                    }
                    local.Nickname = steam.DisplayName;
                    string account="coop.steam."+steam.Account;
                    string root=DiveDisplay.SlotKey(DiveDisplay.SaveSlot)+".profile.";
                    if (SteamDiveLobby.HostConflict(DiveDisplay.SaveSlot,steam.Account) is string conflict)
                    {
                        Disconnect(conflict);
                        return;
                    }
                    if(!PlayerPrefs.HasKey(root+"owner")) PlayerPrefs.SetString(root+"owner",steam.Account);
                    local.Profile.Load(account);
                    PlayerPrefs.SetInt(InventoryKey + ".used", 1);
                    PlayerPrefs.Save();
                    boat.LoadHold(InventoryKey);
                    RestoreInventory(local, InventoryKey + ".steam.host");
                    RegisterLocalHost("steam."+steam.Account);
                    authority = SteamLobbyManager.StartSession(this);
                    if (!authority) { Disconnect("Could not start Steam player synchronization."); return; }
                    if(Race)EnterRace(peers[1]);
                    steam.Archive?.Begin(DiveDisplay.SaveSlot);
                    local.Profile.CheckpointIfNew();
                    if(steam.Archive)local.Profile.Purchased+=steam.Archive.Soon;
                    if(!PlayerPrefs.HasKey(InventoryKey+".steam.host"))SaveInventory(local,InventoryKey+".steam.host");
                }
                else
                {
                    socket = SteamLobbyManager.Connect(steam);
                    if (socket == null)
                    {
                        Disconnect("Could not start the Steam relay connection.");
                        return;
                    }
                    connectDeadline = Time.unscaledTime + 30;
                    status = "Connecting through Steam Datagram Relay…";
                    openPanelNextFrame = true;
                }
            }
            else if (DiveDisplay.PendingBetaCode != null)
            {
                betaSession=true;
                code=DiveDisplay.PendingBetaCode;
                DiveDisplay.PendingBetaCode=null;
                openPanelNextFrame=true;
            }
            else if (DiveDisplay.GuestConnection != null)
            {
                lanGuest=true;
                socket=DiveDisplay.GuestConnection;
                DiveDisplay.GuestConnection=null;
                connectDeadline=Time.unscaledTime+10;
                serverName="LAN";
                openPanelNextFrame=true;
            }
            else if (local.Profile.SaveUnavailable || !FishingProfile.ReadableInventory(InventoryKey) ||
                !ExpeditionArchive.ReadableHold((DiveDisplay.SaveSlot==0 ? DiveDisplay.SlotRoot(0)+".solo.inventory" : InventoryKey)+".cargo"))
            {
                DiveDisplay.SessionError=FishingProfile.DamagedSave;
                enabled=false;
                SceneManager.LoadSceneAsync("LoadingScreen");
            }
            else if (DiveDisplay.SaveSlot == 0)
            {
                // Direct solo and Steam Save 1 share a slot number, never a vessel.
                boat.LoadHold(DiveDisplay.SlotRoot(0)+".solo.inventory");
            }
            else if (DiveDisplay.SaveSlot > 0)
            {
                boat.LoadHold(InventoryKey);
                RestoreLocalInventory();
                try {
                    lan=new LocalDiveNetwork();
                    DiveDisplay.SessionCode=lan.Code;
                    DiveDisplay.SessionError=null;
                    previousBackgroundSetting=Application.runInBackground;
                    Application.runInBackground=true;
                    RegisterLocalHost("host");
                } catch(System.Net.Sockets.SocketException ex) {
                    DiveDisplay.SessionError="Couldn't start LAN host: "+ex.Message;
                    SceneManager.LoadSceneAsync("LoadingScreen");
                }
            }
        }

        private void Start()
        {
            if (primary != null && !local.Motor.Replica)
            {
                primary.Moor();
                if (primary.boat.ResumedRoute) local.Motor.Board(CrewSpawn(primary.boat,0));
            }
            if (!server && !PlayerHost && !steam && !lanGuest && !betaSession && socket==null && DiveDisplay.SaveSlot<=0)
                RestoreLocalInventory();
        }

        private string InventoryKey => DiveDisplay.SlotKey(DiveDisplay.SaveSlot) + ".inventory";

        private void RegisterLocalHost(string identity)
        {
            local.Profile.UseLegacyCargo();
            local.Profile.SuitPurchased=ShareSuit;
            peers.Add(1, new Peer { Diver = local, Seat = 0, Identity = identity });
            observers.Add(local.Motor.View);
            school.OnlineObservers = observers;
        }

        private void RestoreLocalInventory() => RestoreInventory(local, InventoryKey);

        private void RestoreInventory(Diver diver, string key)
        {
            if (PlayerPrefs.HasKey(key))
            {
                var state = FishingProfile.SavedInventory(PlayerPrefs.GetString(key));
                if(state==null || diver.Profile.SaveUnavailable)return;
                diver.Profile.ResumeReefPack(state.slots);
                diver.Inventory.ApplyNetworkSlots(state.slots.Select(s => new InventorySlot(Resolve(s.item),
                    s.count, s.catches ?? Array.Empty<FishCatch>())), state.selected);
            }
            diver.Inventory.RestoreNet();
            diver.Inventory.Changed += () => SaveInventory(diver,key);
            var kit=diver.Profile.Expedition;
            diver.Inventory.ReconcileWeapons(kit.knife,kit.spear,kit.scooter);
            diver.Inventory.ReconcileKits(diver.Profile);
        }

        private static void SaveInventory(Diver diver,string key)
        {
            var state = new CoopState { selected = diver.Inventory.SelectedIndex, slots = diver.Inventory.Slots
                .Select(s => new CoopSlot { item = s.Item ? s.Item.ItemId : null, count = s.Quantity,
                    catches = s.Catches.ToArray() }).ToArray() };
            string json=JsonUtility.ToJson(state);
            if(diver.Profile.StageCargoPack is { } stage)
            {
                stage(key,json);
                return;
            }
            PlayerPrefs.SetString(key,json);
            if(!diver.Profile.StagingExhibit)PlayerPrefs.Save();
        }

        private void LateUpdate()
        {
            if(!server)RefreshHelmChart();
            if (current == null) return;
            primary.Display(local, server, current == primary);
            secondary?.Display(local, server, current == secondary);
            third?.Display(local,server,current==third);
            fourth?.Display(local,server,current==fourth);
            fifth?.Display(local,server,current==fifth);
            sixth?.Display(local,server,current==sixth);
            if(!server) { ObserveOcean(); ObserveSoundings(); CheckShutter(); }
        }

        private void Update()
        {
            if(!server)TickShipwright();
            if(steam && steam.Archive && steam.Archive.Suspended)
            {
                SaveRace();
                Disconnect(steam.Archive.Status);
                return;
            }
            AdvanceSignal();
            StreamDiscoveries();
            if (steam && steam.Hosting)
            {
                UpdatePlayerHost(steam.Guests, steam.ConnectedAt, steam.LobbyId);
                UpdateVoyage();
                UpdateClient();
            }
            else if(lan!=null) { UpdateLanHost(); UpdateClient(); }
            else if (server) UpdateServer();
            else UpdateClient();
            if (server || PlayerHost || (socket == null && !betaSession && !lanGuest && !steam))
            {
                if (!server && peers.Count == 0) peers.Add(1, new Peer { Diver = local });
                UpdateCrewStandings();
                UpdateCrews();
                if (Time.unscaledTime >= nextRouteSave)
                {
                    nextRouteSave = Time.unscaledTime + 15;
                    CheckpointFleet();
                }
                SimulateWeather();
                SimulateTools();
                SimulateLegends();
                SimulateReef();
                SimulateDive();
                StepWren(Time.deltaTime);
                StepPressure(Time.deltaTime);
                ResolveRescues(Time.time);
                AdvancePartners(Time.deltaTime);
                RunWatch();
                SimulateTides();
                SimulatePackIce();
                SimulateMigration();
                SimulateHarbor();
            }
            UpdateTideVault();
            RenderMarket();
            ShowReserves();
            UpdatePropulsion();
            if (!server)
            {
                local.Interaction.AssistHint = CarryPrompt(local);
                UpdatePicker();
                DisplayWeather();
                DisplayTools();
                // During a scene switch the opaque launch panel owns the
                // display. Keep simulation, collision, input and networking
                // live while the first UI and wildlife passes take turns.
                if(!DiveDisplay.BeforeReveal(1))
                {
                    DisplayDive();
                    DisplayMigration();
                    if(!DiveDisplay.BeforeReveal(2))DisplayCetaceans();
                    DisplayHarbor();
                    if(!DiveDisplay.BeforeReveal(3))DisplayLegends();
                    DisplayReef();
                }
                DisplayTide();
                SeeWatch();
                ViewPartners();
                RenderWren();
                RenderPressure();
                UpdateStandings();
            }
            if (enabled && steam)
            {
                UpdateVoice();
                foreach (var peer in peers.Values) peer.Diver.Speech?.Tick();
                foreach (var avatar in avatars.Values) avatar.Speech?.Tick();
            }
        }

        Cetaceans cetaceans;
        void DisplayCetaceans()
        {
            var sea=OceanRenderer.Active;
            if(!sea || !sea.HasFloor || !local.Motor.View ||
                SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var eye=local.Motor.View.position;
            float water=sea.Settings.waterLevel;
            float clear=Mathf.InverseLerp(.72f,.18f,sea.Climate.winter)*
                Mathf.InverseLerp(43,20,water-eye.y);
            if(clear<=0)return;
            cetaceans??=new Cetaceans();
            for(int n=0;n<=LastBoat;n++)
            {
                Vector3 centre=CrewFor(n).hull.position;
                if((eye-centre).sqrMagnitude>172*172) continue;
                // Choose the same interested swimmer on each machine, even when
                // a guest is viewing another boat. No new per-frame messages.
                int selected=int.MaxValue;
                Vector3? visitor=null;
                void Consider(int id,Vector3 p,bool swimming)
                {
                    if(!swimming || id>=selected || water-p.y>14 || (p-centre).sqrMagnitude>38*38) return;
                    visitor=p;
                    selected=id;
                }
                if(school.Replica && world?.divers!=null)
                {
                    foreach(var d in world.divers)
                        if(d.crew==n && d.health>0)Consider(d.id,d.point,d.swimming);
                }
                else foreach(var pair in peers)
                {
                    var d=pair.Value.Diver;
                    if(pair.Value.Seat/Seats==n && !d.Health.IsDead)
                        Consider(pair.Key,d.Motor.PhysicsPoint,d.Motor.IsSwimming);
                }
                cetaceans.Passage(sea,n,centre,eye,visitor,clear);
            }
        }

        private void OnDestroy()
        {
            CloseShipwright();
            if(!server)
            {
                KeelInventory.Close();
                Shader.SetGlobalVector(LanternCourse.Area,Vector4.zero);
            }
            ClearTows();
            CloseSprat();
            PackCamera();
            HideWren();
            HidePressure();
            StopViewing();
            ReleaseHelm();
            ReleaseQuayside();
            if(ghost)Destroy(ghost);
            if(poolWater)Destroy(poolWater);
            if(glass)Destroy(glass);
            foreach(var glow in housingGlow)if(glow)Destroy(glow);
            if(cascadeMaterial)Destroy(cascadeMaterial);
            foreach(var falls in waterfallMeshes.Values)if(falls)Destroy(falls);
            if(lanternGlow)Destroy(lanternGlow);
            StopAuthority();
            SaveRace();
            ClearAtmosphere();
            ClearSoundings();
            soundingSheet?.Dispose();
            helmChart?.Dispose();
            if(school) { school.BiteLure=null; school.Distress=null; }
            DisposeReef();
            DisposeStorms();
            tideArt?.Dispose();
            giant?.Dispose();
            legendArt?.Dispose();
            cetaceans?.Dispose();
            ReleaseContact();
            if (foam) Destroy(foam);
            if (anglerScare) Destroy(anglerScare);
            if (school) school.FoodScattered -= Distract;
            primary?.Dispose();
            secondary?.Dispose();
            third?.Dispose(); fourth?.Dispose(); fifth?.Dispose(); sixth?.Dispose();
            socket?.Dispose();
            if(lan!=null) { lan.Dispose(); Application.runInBackground=previousBackgroundSetting; }
            wakeRequest?.Dispose();
            if (steam) steam.End();
            else if (!server && myId != 0) Application.runInBackground = previousBackgroundSetting;
        }

        private ItemDefinition Resolve(string id) => id != null && items.TryGetValue(id, out var item) ? item : null;

        private Diver SpawnDiver(int seat, bool simulated)
        {
            GameObject root = Instantiate(local.Root, inactiveRoot);
            root.name = $"Diver {seat + 1}";
            var motor = root.GetComponent<BoatTestPlayer>();
            // The template is the live player. Never bake a host camera lean or
            // cinematic offset into the guest's neutral eye when Awake runs.
            if(motor.View && motor.View.IsChildOf(root.transform) && local.Motor.View.parent)
                motor.View.localPosition=local.Motor.View.parent.InverseTransformPoint(local.Motor.StationEye);
            var diver = new Diver(motor);
            motor.ServerControlled = simulated;
            motor.Replica = !simulated;
            motor.RemoteAvatar = !simulated;
            foreach (var camera in root.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
            foreach (var audio in root.GetComponentsInChildren<AudioListener>(true)) audio.enabled = false;
            foreach (var canvas in root.GetComponentsInChildren<Canvas>(true)) canvas.enabled = false;
            foreach (var behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                bool simOnly = behaviour is PlayerDeathController or PlayerVitals or PlayerHealth;
                bool presentationOnly = behaviour is FirstPersonBodyVisuals;
                behaviour.enabled = behaviour == motor || behaviour is FishingProfile ||
                    (simulated && simOnly) || (!simulated && presentationOnly);
            }
            var body = root.GetComponent<FirstPersonBodyVisuals>();
            body.SuppressBody = simulated && !PlayerHost;
            body.ThirdPerson = !simulated || PlayerHost;
            body.enabled = body.ThirdPerson;
            Transform oldBody = root.transform.Find("First Person Body");
            if (oldBody) { oldBody.gameObject.SetActive(false); Destroy(oldBody.gameObject); }
            var assigned = CrewFor(seat / Seats);
            var spawn = CrewSpawn(assigned.boat,seat%Seats);
            diver.Profile.AssignVessel(assigned.boat);
            root.transform.SetPositionAndRotation(spawn.position, Quaternion.Euler(0, spawn.eulerAngles.y, 0));
            root.GetComponent<PlayerDeathController>().SetSpawn(spawn);
            diver.Interaction.SetBoardingPoint(spawn);
            BindOtherDeck(diver);
            root.GetComponent<CharacterController>().enabled = simulated;
            root.SetActive(true);
            root.transform.SetParent(null, true);
            if (simulated) motor.Board(spawn);
            return diver;
        }
    }
}
