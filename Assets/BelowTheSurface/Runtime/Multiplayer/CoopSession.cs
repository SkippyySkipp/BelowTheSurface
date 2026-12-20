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
        private const int Version = 3;
        private const int Capacity = 4;
        internal const float MovementStep = 1f / 30f;
        private const float SnapshotInterval = .1f;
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
            local = new Diver(motor);
            DiveAudio.Follow(motor);
            hull = boat.GetComponent<Rigidbody>();
            foreach (var item in local.Inventory.StarterDefinitions.Concat(
                school.Zones.SelectMany(zone => zone.populations).Select(group => group.species)))
                if (item) items[item.ItemId] = item;

            boat.Resolve = Resolve;
            inactiveRoot = new GameObject("Diver setup").transform;
            inactiveRoot.SetParent(transform, false);
            inactiveRoot.gameObject.SetActive(false);
            // Play Mode can inherit UNITY_SERVER from the last dedicated-server build.
#if UNITY_SERVER && !UNITY_EDITOR
            server = true;
#else
            server = Environment.GetCommandLineArgs().Contains("-coop-server");
#endif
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

        private void Update()
        {
            if (steam && steam.Hosting)
            {
                UpdatePlayerHost(steam.Guests, steam.ConnectedAt, steam.LobbyId);
                UpdateClient();
            }
            else if(lan!=null) { UpdateLanHost(); UpdateClient(); }
            else if (server) UpdateServer();
            else UpdateClient();
            if (server || PlayerHost) UpdateRescue();
            if (enabled && steam)
            {
                UpdateVoice();
                foreach (var peer in peers.Values) peer.Diver.Speech?.Tick();
                foreach (var avatar in avatars.Values) avatar.Speech?.Tick();
            }
        }

        private void OnDestroy()
        {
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
