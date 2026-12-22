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
        // Hosts and divers must agree on equipment ranks, movement and inventory space.
        private int Version => steam ? 32 : lanGuest || lan != null ? 31 : 26;
        private const int Capacity = 4;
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
        private BoatPrefab boat;
        private Rigidbody hull;
        private Diver local;
        private Transform inactiveRoot;
        private bool server;
        private readonly Dictionary<string, ItemDefinition> items = new();

        private sealed class Diver
        {
            public SpeechPlayer Speech;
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
            var motor = FindFirstObjectByType<BoatTestPlayer>();
            school = FindFirstObjectByType<FishSchool>();
            boat = GameObject.Find("Boat")?.GetComponent<BoatPrefab>();
            if (!motor || !boat || !school || boat.PlayerSpawns.Length < Capacity)
            {
                Debug.LogError("Co-op requires the OceanTest boat, four spawn points, and the fish school.");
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
            hull = boat.GetComponent<Rigidbody>();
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
            // Play Mode can inherit UNITY_SERVER from the last dedicated-server build.
#if UNITY_SERVER && !UNITY_EDITOR
            server = true;
#else
            server = Environment.GetCommandLineArgs().Contains("-coop-server");
#endif
            InitializeDives();
            if (!server) boat.gameObject.AddComponent<BoatLighting>().Setup(boat, motor.View);
            if (server) StartServer();
            else if (SteamDiveLobby.Active && SteamDiveLobby.Active.HasLobby)
            {
                steam = SteamDiveLobby.Active;
                if (steam.Hosting)
                {
                    if (!steam.OpenHost())
                    {
                        Disconnect("Could not start the Steam relay listener. Check Steam and try again.");
                        return;
                    }
                    local.Nickname = steam.DisplayName;
                    local.Profile.Load("steam.host");
                    PlayerPrefs.SetInt(InventoryKey + ".used", 1);
                    PlayerPrefs.Save();
                    boat.LoadHold(InventoryKey);
                    RestoreInventory(local, InventoryKey + ".steam.host");
                    RegisterLocalHost("steam.host");
                }
                else
                {
                    socket = steam.OpenGuest();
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

        private string InventoryKey => DiveDisplay.SlotKey(DiveDisplay.SaveSlot) + ".inventory";

        private void RegisterLocalHost(string identity)
        {
            local.Profile.UseLegacyCargo();
            peers.Add(1, new Peer { Diver = local, Seat = 0, Identity = identity });
            observers.Add(local.Motor.View);
            school.OnlineObservers = observers;
        }

        private void RestoreLocalInventory() => RestoreInventory(local, InventoryKey);

        private void RestoreInventory(Diver diver, string key)
        {
            if (PlayerPrefs.HasKey(key))
            {
                var state = JsonUtility.FromJson<CoopState>(PlayerPrefs.GetString(key));
                if (state?.slots != null)
                    diver.Inventory.ApplyNetworkSlots(state.slots.Select(s => new InventorySlot(Resolve(s.item),
                        s.count, s.catches ?? Array.Empty<FishCatch>())), state.selected);
            }
            diver.Inventory.RestoreNet();
            diver.Inventory.Changed += () => SaveInventory(diver,key);
        }

        private static void SaveInventory(Diver diver,string key)
        {
            var state = new CoopState { selected = diver.Inventory.SelectedIndex, slots = diver.Inventory.Slots
                .Select(s => new CoopSlot { item = s.Item ? s.Item.ItemId : null, count = s.Quantity,
                    catches = s.Catches.ToArray() }).ToArray() };
            PlayerPrefs.SetString(key, JsonUtility.ToJson(state));
            PlayerPrefs.Save();
        }

        private Transform drum, anchorHead;
        private AnchorRope anchorRope;
        private Vector3 anchorBottom;
        private Material bronze;
        private float anchorVisual;
        private Quaternion drumRest;

        private Transform Fitting(string label, Transform parent, Vector3 position, Vector3 scale, float angle)
        {
            var piece = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            piece.name = label;
            var hit = piece.GetComponent<Collider>();
            hit.enabled = false;
            Destroy(hit);
            piece.GetComponent<Renderer>().sharedMaterial = bronze;
            piece.transform.SetParent(parent, false);
            piece.transform.localPosition = position;
            piece.transform.localScale = scale;
            piece.transform.localRotation = Quaternion.Euler(0, 0, angle);
            return piece.transform;
        }

        private VacuumDock vacuumDock;
        private Transform rescueCoil;
        private RescueLine winchFeed;
        private int ropeGrade = -1, rigTier;

        private void UpdateRescueCoil()
        {
            int grade = RescueLine.Grade(boat);
            if (rescueCoil && ropeGrade == grade && rescueCoil.parent == boat.transform && rigTier == boat.HullTier) return;
            if (rigTier != boat.HullTier && vacuumDock) vacuumDock.Style(boat);
            rigTier = boat.HullTier;
            anchorRope?.Refit(boat.WinchOffset(false));
            if (rescueCoil) Destroy(rescueCoil.gameObject);
            ropeGrade = grade;
            var model = TackleCatalog.Current.coils[grade].model;
            rescueCoil = Instantiate(model, boat.transform, false).transform;
            rescueCoil.position = RescueLine.Mount(boat);
            rescueCoil.localRotation = Quaternion.Euler(0, 96, 0);
            var reel = boat.transform.Find("Starboard rescue winch/Windlass")?.GetComponent<Renderer>();
            winchFeed?.Dispose();
            winchFeed = reel ? new RescueLine(boat.transform) : null;
            winchFeed?.Windlass(boat, reel);
        }

        private void PrepareBowVisuals()
        {
            bronze = new Material(local.Visuals.DeckMaterial);
            bronze.mainTexture = null;
            bronze.color = new Color(.68f, .38f, .14f);
            vacuumDock = new GameObject("Vacuum docking station").AddComponent<VacuumDock>();
            vacuumDock.Fit(boat,local.Profile.Outlet);

            // Animate Tidefin's authored pivots instead of spawning a second winch.
            Transform rig = boat.transform.Find("Port anchor");
            if (rig)
            {
                drum = rig.Find("Windlass");
                anchorHead = rig.Find("Kedge");
                if (!drum || !anchorHead) return;
                drumRest = drum.localRotation;
                boat.BindWindlass(drum, new Vector3(-.306f, .134f, 0));
                anchorRope = new AnchorRope(boat, drum, anchorHead, bronze, true);
                return;
            }
            drumRest = Quaternion.identity;
            drum = new GameObject("Bow winch").transform;
            drum.SetParent(boat.transform, false);
            drum.position = boat.Bow(false);
            Fitting("Spindle", drum, Vector3.zero, new Vector3(.16f,.14f,.16f), 90);
            foreach (int sign in new[] { -1, 1 })
                Fitting("Flange", drum, Vector3.right * (.13f * sign), new Vector3(.26f,.018f,.26f), 90);
            Fitting("Crank arm", drum, new Vector3(.156f,.078f,0), new Vector3(.028f,.166f,.028f), 0);
            var grip = Fitting("Grip", drum, new Vector3(.206f,.151f,0), new Vector3(.039f,.115f,.039f), 90);
            boat.BindWindlass(drum, grip.localPosition);
            anchorHead = new GameObject("Anchor").transform;
            anchorHead.SetParent(boat.transform, false);
            anchorHead.localPosition = new Vector3(-.88f, .48f, 1.94f);
            Fitting("Shank", anchorHead, Vector3.down * .19f, new Vector3(.045f,.21f,.045f), 0);
            Fitting("Stock", anchorHead, Vector3.down * .08f, new Vector3(.04f,.15f,.04f), 90);
            foreach (int sign in new[] { -1, 1 })
                Fitting("Fluke", anchorHead, new Vector3(.1f * sign,-.32f,0), new Vector3(.055f,.14f,.055f), -55 * sign);
            anchorRope = new AnchorRope(boat, drum, anchorHead, bronze, false);
        }

        // Let the hull upgrade and the network snapshot finish before posing the rig.
        private void LateUpdate()
        {
            if (!boat) return;
            boat.Bell.Display(boat);
            if (server) return;
            if (!bronze) PrepareBowVisuals();
            UpdateRescueCoil();
            if (!drum || !anchorHead) return;
            anchorVisual = Mathf.MoveTowards(anchorVisual, boat.AnchorDown, Time.deltaTime * 2);
            drum.localRotation = drumRest * Quaternion.Euler(anchorVisual * 1440, 0, 0);
            anchorRope.Update(anchorVisual, OceanRenderer.Active ? OceanRenderer.Active.WaveTime : Time.time, anchorBottom);
        }

        private void Update()
        {
            StreamDiscoveries();
            if (steam && steam.Hosting)
            {
                UpdatePlayerHost(steam.Guests, steam.ConnectedAt, steam.LobbyId);
                UpdateClient();
            }
            else if(lan!=null) { UpdateLanHost(); UpdateClient(); }
            else if (server) UpdateServer();
            else UpdateClient();
            if (server || PlayerHost || (socket == null && !betaSession && !lanGuest && !steam))
            {
                if (!server && peers.Count == 0) peers.Add(1, new Peer { Diver = local });
                UpdateRescue();
                SimulateDive();
            }
            if (!server)
            {
                UpdatePicker();
                DisplayDive();
            }
            if (enabled && steam)
            {
                UpdateVoice();
                foreach (var peer in peers.Values) peer.Diver.Speech?.Tick();
                foreach (var avatar in avatars.Values) avatar.Speech?.Tick();
            }
        }

        private void OnDestroy()
        {
            ReleaseContact();
            if (foam) Destroy(foam);
            if (anglerScare) Destroy(anglerScare);
            if (school) school.FoodScattered -= Distract;
            anchorRope?.Dispose();
            winchFeed?.Dispose();
            if (rescueCoil) Destroy(rescueCoil.gameObject);
            if (vacuumDock) Destroy(vacuumDock.gameObject);
            if (boat) boat.Bell.Dispose();
            if (bronze) Destroy(bronze);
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
            var spawn = boat.PlayerSpawns[seat];
            root.transform.SetPositionAndRotation(spawn.position, Quaternion.Euler(0, spawn.eulerAngles.y, 0));
            root.GetComponent<PlayerDeathController>().SetSpawn(spawn);
            diver.Interaction.SetBoardingPoint(spawn);
            root.GetComponent<CharacterController>().enabled = simulated;
            root.SetActive(true);
            root.transform.SetParent(null, true);
            if (simulated) motor.Board(spawn);
            return diver;
        }
    }
}
