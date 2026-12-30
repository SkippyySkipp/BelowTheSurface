using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using BelowTheSurface.Player;
using Steamworks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BelowTheSurface.Multiplayer
{
    // Steam callback teardown and native shutdown are owned by OnDestroy.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    [DefaultExecutionOrder(-100)]
    internal sealed partial class SteamDiveLobby : MonoBehaviour
    {
        internal const int Capacity = CoopSession.Capacity;
        private const string GameMarker = "below-the-surface/2e8c1c49";
        private const string GameKey = "bts_game", ProtocolKey = "bts_protocol", ReadyKey = "bts_host";
        // Bump for incompatible gameplay or Steam message changes. Render keeps its own protocol number.
        private const string Protocol = "64";
        private const int VirtualPort = 21367;
        private static readonly SteamNetworkingConfigValue_t[] RelayOptions =
        {
            IntOption(ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_P2P_Transport_ICE_Enable,
                Constants.k_nSteamNetworkingConfig_P2P_Transport_ICE_Enable_Disable),
            IntOption(ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_SendBufferSize, 256 * 1024),
            IntOption(ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_TimeoutInitial, 25000),
            IntOption(ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_TimeoutConnected, 15000)
        };

        [Serializable] private sealed class Config { public uint appId = 480; public bool privateBackups=false; }
        private Callback<GameLobbyJoinRequested_t> joinRequested;
        private Callback<LobbyInvite_t> invited;
        private Callback<LobbyChatUpdate_t> memberChanged;
        private Callback<SteamNetConnectionStatusChangedCallback_t> connectionChanged;
        private IDisposable pending, expired;
        private CSteamID lobby, owner, invite, joining;
        private HSteamListenSocket listener;
        private SteamDiveChannel client;
        private string oldAppId, oldGameId;
        private bool initialized, environmentSet;
        private bool? previousBackgroundSetting;
        private float deadline;
        private int nextPeer = 2;

        internal static SteamDiveLobby Active { get; private set; }
        internal string Status { get; private set; }
        internal bool Busy => Entering || HasLobby;
        internal bool Entering => pending != null;
        internal string Account => SteamUser.GetSteamID().m_SteamID.ToString();
        internal bool Ready => initialized && SteamUser.BLoggedOn();
        internal bool HasInvite => invite.IsLobby();
        internal bool HasLobby => lobby.IsLobby();
        internal bool Hosting { get; private set; }
        internal string LobbyId => lobby.ToString();
        internal readonly Dictionary<int, SteamDiveChannel> Guests = new();
        internal readonly Dictionary<int, float> ConnectedAt = new();

        internal static SteamDiveLobby Get()
        {
            if (Active) return Active;
            var service = new GameObject("Steam co-op").AddComponent<SteamDiveLobby>();
            DontDestroyOnLoad(service.gameObject);
            Active = service;
            service.Initialize();
            return service;
        }

        internal ExpeditionArchive Archive {get;private set;}
        private bool Initialize()
        {
            if (initialized) return true;
            var asset = Resources.Load<TextAsset>("SteamMultiplayer");
            var config = asset ? JsonUtility.FromJson<Config>(asset.text) : new Config();
            string appId = config.appId.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (!environmentSet)
            {
                oldAppId = Environment.GetEnvironmentVariable("SteamAppId");
                oldGameId = Environment.GetEnvironmentVariable("SteamGameId");
                environmentSet = true;
            }
            Environment.SetEnvironmentVariable("SteamAppId", appId);
            Environment.SetEnvironmentVariable("SteamGameId", appId);
            try
            {
                if (SteamAPI.InitEx(out string error) != ESteamAPIInitResult.k_ESteamAPIInitResult_OK)
                {
                    Debug.LogWarning($"Steam initialization failed: {error}");
                    Status = "Open Steam and sign in, then try again.";
                    return false;
                }
                if (SteamUtils.GetAppID() != new AppId_t(config.appId))
                {
                    SteamAPI.Shutdown();
                    Status = "Steam started with the wrong App ID. Check SteamMultiplayer.json and any steam_appid.txt.";
                    return false;
                }
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or InvalidOperationException)
            {
                Status = "Steamworks is unavailable. Check that the Steam package and desktop native libraries are installed.";
                Debug.LogWarning(ex.Message);
                return false;
            }

            initialized = true;
            Archive=gameObject.AddComponent<ExpeditionArchive>();
            Archive.Connect(this,config.appId,config.privateBackups);
            Status = "";
            joinRequested = Callback<GameLobbyJoinRequested_t>.Create(request => Join(request.m_steamIDLobby));
            invited = Callback<LobbyInvite_t>.Create(request =>
            {
                if (!Busy && InMenu) invite = new CSteamID(request.m_ulSteamIDLobby);
            });
            memberChanged = Callback<LobbyChatUpdate_t>.Create(_ => CheckMembership());
            connectionChanged = Callback<SteamNetConnectionStatusChangedCallback_t>.Create(OnConnection);
            SteamNetworkingUtils.InitRelayNetworkAccess();
            SteamApps.GetLaunchCommandLine(out string commandLine, 1024);
            var launch = Regex.Match(commandLine + " " + Environment.CommandLine, @"(?:^|\s)\+connect_lobby\s+(\d{17,20})(?:\s|$)");
            if (launch.Success && ulong.TryParse(launch.Groups[1].Value, out ulong id))
                Join(new CSteamID(id));
            return true;
        }

        private static bool InMenu => SceneManager.GetActiveScene().name == "LoadingScreen" &&
            DiveDisplay.Active && !DiveDisplay.Active.IsLoading;

        internal enum Voyage { Legacy,Story,Cooperative,Competitive }
        internal Voyage Mode {get;set;}
        internal RaceRules Rules=new();
        internal bool TestWorld=>Application.isEditor && Debug.isDebugBuild && Ready && SteamUtils.GetAppID().m_AppId==480;
        internal int Limit => Capacity;
        internal int SelectedSlot { get; set; }
        internal const string NameKey = "BTS.DiverName";
        internal string DisplayName => CleanName(PlayerPrefs.GetString(NameKey,
            Ready ? SteamFriends.GetPersonaName() : "Diver"));

        internal static string CleanName(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "Diver";
            string name = new string(value.Where(c => char.IsLetterOrDigit(c) || " _-.".Contains(c)).Take(20).ToArray()).Trim();
            return name.Length == 0 ? "Diver" : name;
        }

        internal static string HostConflict(int slot,string account)
        {
            var prefix = DiveDisplay.SlotKey(slot);
            var owner = PlayerPrefs.GetString(prefix+".profile.owner","");
            if(string.IsNullOrWhiteSpace(account) || account=="0")return "Sign in to Steam to host this world.";
            string profile=prefix+".profile.coop.steam."+account;
            if(owner.Length==0)
                return DiveDisplay.HasWorld(slot) || PlayerPrefs.HasKey(profile) ?
                    "Unassigned host. Back up and link this save with the expedition recovery tool before hosting." : null;
            if(owner!=account)return "This world belongs to another Steam account. Sign in as the original host.";
            string bag=prefix+".inventory.steam.host";
            if(!PlayerPrefs.HasKey(profile) || !PlayerPrefs.HasKey(bag) ||
                !Inventory.FishingProfile.ReadableProfile(profile) || !Inventory.FishingProfile.ReadableInventory(bag) ||
                !ExpeditionArchive.ReadableHold(prefix+".inventory.cargo") ||
                !ExpeditionArchive.ReadableHold(prefix+".inventory.second.cargo") ||
                PlayerPrefs.HasKey(prefix+".worldId") && !Guid.TryParseExact(PlayerPrefs.GetString(prefix+".worldId"),"N",out _))
                return Inventory.FishingProfile.DamagedSave;
            return null;
        }

        internal bool AdmissionPending=>Archive && !Archive.MayEnter;
        (string slot,string owner,int stamp,int coast)? requestedBay;
        internal static bool FreshBay(int slot,Voyage mode) =>
            (mode is Voyage.Story or Voyage.Cooperative) && DiveDisplay.SupportsMode(slot,(int)mode) &&
            !DiveDisplay.HasWorld(slot) && !PlayerPrefs.HasKey(DiveDisplay.SlotKey(slot)+".shelfSeed");

        internal void Host(int postcard=0)
        {
            if (!Initialize() || Busy) return;
            if (!Ready) { Status = "Steam is offline. Reconnect and try again."; return; }
            if (AdmissionPending) return;
            if (!DiveDisplay.SupportsMode(SelectedSlot,(int)Mode) ||
                DiveDisplay.HasWorld(SelectedSlot) && DiveDisplay.SavedMode(SelectedSlot)!=(int)Mode)
            { Status="This save belongs to another mode. Use Continue a save."; return; }
            if (HostConflict(SelectedSlot,Account) is string warning) { Status=warning; return; }
            requestedBay=null;
            if(postcard!=0)
            {
                if(!FreshBay(SelectedSlot,Mode) || !FieldAlbum.StartingBay(postcard,out int coast))
                { Status="That postcard or empty slot is unavailable. Choose a fresh start.";return; }
                requestedBay=(DiveDisplay.SlotKey(SelectedSlot),Account,postcard,coast);
            }
            SteamAPICall_t call = SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypePrivate, Limit);
            Begin<LobbyCreated_t>(call, "Creating private Steam lobby…", OnCreated,
                result => result.m_eResult == EResult.k_EResultOK ? result.m_ulSteamIDLobby : 0);
        }

        internal void JoinInvitation()
        {
            if (!Initialize() || Busy) return;
            if (!Ready) { Status = "Steam is offline. Reconnect and try again."; return; }
            if (HasInvite) Join(invite);
            else Status = "Accept a Steam invitation here or from your Steam friends chat.";
        }

        private void Join(CSteamID target)
        {
            if (!InMenu || Busy || !target.IsLobby()) return;
            if (AdmissionPending) { invite=target; return; }
            invite = CSteamID.Nil;
            SteamAPICall_t call = SteamMatchmaking.JoinLobby(target);
            Begin<LobbyEnter_t>(call, "Joining Steam lobby…", OnEntered,
                result => result.m_EChatRoomEnterResponse == (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess
                    ? result.m_ulSteamIDLobby : 0, target);
        }

        private void Begin<T>(SteamAPICall_t call, string status, CallResult<T>.APIDispatchDelegate accept,
            Func<T,ulong> successfulLobby, CSteamID target=default)
        {
            if (call == SteamAPICall_t.Invalid)
            {
                requestedBay=null;
                if (target.IsLobby()) invite=target;
                Status = "Steam is offline or the lobby request could not start.";
                return;
            }
            var request=CallResult<T>.Create();
            pending=request;
            joining=target;
            deadline = Time.unscaledTime + 25;
            Status = status;
            request.Set(call, (result,failed) =>
            {
                request.Dispose();
                // A late callback owns only its old lobby. It must not clear
                // a retry, enter the ocean or consume the new host's postcard.
                if (pending != request)
                {
                    if (expired == request) expired=null;
                    var stale = failed ? CSteamID.Nil : new CSteamID(successfulLobby(result));
                    if (stale.IsLobby() && stale!=lobby && stale!=joining) SteamMatchmaking.LeaveLobby(stale);
                    return;
                }
                pending=null;
                joining=CSteamID.Nil;
                accept(result,failed);
            });
        }

        private void OnCreated(LobbyCreated_t result, bool ioFailure)
        {
            var bay=requestedBay;
            requestedBay=null;
            if (ioFailure || result.m_eResult != EResult.k_EResultOK)
            {
                Status = "Steam could not create a private lobby. Try again.";
                return;
            }
            lobby = new CSteamID(result.m_ulSteamIDLobby);
            if (!InMenu || AdmissionPending) { End(); return; }
            // The active account can change while lobby creation is pending.
            if(HostConflict(SelectedSlot,Ready?Account:null) is string conflict)
            {
                End();
                Status=conflict;
                return;
            }
            if (!SteamMatchmaking.SetLobbyJoinable(lobby, false) ||
                !SteamMatchmaking.SetLobbyData(lobby, GameKey, GameMarker) ||
                !SteamMatchmaking.SetLobbyData(lobby, "bts_mode",Mode.ToString()) ||
                Mode==Voyage.Competitive && !SteamMatchmaking.SetLobbyData(lobby,"bts_rules",JsonUtility.ToJson(Rules)) ||
                !SteamMatchmaking.SetLobbyData(lobby, ProtocolKey, Protocol) ||
                (BetaSaves.Release.Length != 0 && !SteamMatchmaking.SetLobbyData(lobby, "bts_beta", BetaSaves.Release)))
            {
                End();
                Status = "Steam could not set up the private lobby.";
                return;
            }
            if(bay.HasValue)
            {
                var print=bay.Value;
                if(!FreshBay(SelectedSlot,Mode) || print.slot!=DiveDisplay.SlotKey(SelectedSlot) ||
                    print.owner!=Account || !FieldAlbum.StartingBay(print.stamp,out int coast) || print.coast!=coast)
                {
                    End();
                    Status="The postcard or save changed. Choose a starting bay again.";
                    return;
                }
                PlayerPrefs.SetInt(print.slot+".shelfSeed",Ocean.OuterIsles.BayFromPrint(coast,print.stamp,Guid.NewGuid().GetHashCode()));
            }
            PlayerPrefs.SetInt(DiveDisplay.SlotKey(SelectedSlot)+".mode",(int)Mode);
            if(Mode==Voyage.Competitive)
                PlayerPrefs.SetString(DiveDisplay.SlotKey(SelectedSlot)+".rules",JsonUtility.ToJson(Rules));
            Hosting = true;
            owner = SteamUser.GetSteamID();
            EnterDive();
        }

        private void OnEntered(LobbyEnter_t result, bool ioFailure)
        {
            if (ioFailure || result.m_EChatRoomEnterResponse != (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
            {
                Status = result.m_EChatRoomEnterResponse == (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseFull
                    ? "That Steam lobby is full." : "Could not join. Ask the host for a fresh invitation.";
                return;
            }
            lobby = new CSteamID(result.m_ulSteamIDLobby);
            if (!InMenu || AdmissionPending) { End(); return; }
            owner = SteamMatchmaking.GetLobbyOwner(lobby);
            if (SteamMatchmaking.GetLobbyData(lobby, GameKey) != GameMarker)
                Status = "This invitation is for a different game.";
            else if (SteamMatchmaking.GetLobbyData(lobby, ProtocolKey) != Protocol)
                Status = "Update BelowTheSurface on every computer before joining this lobby.";
            else if (SteamMatchmaking.GetLobbyData(lobby, "bts_beta") is string beta &&
                     !string.IsNullOrEmpty(beta) && BetaSaves.Release.Length != 0 && beta != BetaSaves.Release)
                Status = "Different beta builds. Close the game and update both copies in the itch app.";
            else if(!Enum.TryParse<Voyage>(SteamMatchmaking.GetLobbyData(lobby,"bts_mode"),out var mode) ||
                !Enum.IsDefined(typeof(Voyage),mode)) Status="Unrecognized game mode.";
            else if (!owner.IsValid() || owner == SteamUser.GetSteamID() ||
                SteamMatchmaking.GetLobbyData(lobby, ReadyKey) != owner.ToString())
                Status = "The original host is unavailable. Ask for a new invitation.";
            else
            {
                Mode=mode;
                if(mode==Voyage.Competitive)Rules=RaceRules.Read(SteamMatchmaking.GetLobbyData(lobby,"bts_rules"));
                EnterDive();
                return;
            }
            End();
        }

        private void EnterDive()
        {
            Status = "";
            previousBackgroundSetting = Application.runInBackground;
            Application.runInBackground = true;
            DiveDisplay.SaveSlot = Hosting ? SelectedSlot : 0;
            DiveDisplay.SessionError = null;
            DiveDisplay.Active.LoadDive();
        }

        internal bool OpenHost()
        {
            listener = SteamNetworkingSockets.CreateListenSocketP2P(VirtualPort, RelayOptions.Length, RelayOptions);
            return listener != HSteamListenSocket.Invalid &&
                SteamMatchmaking.SetLobbyData(lobby, ReadyKey, owner.ToString()) &&
                SteamMatchmaking.SetLobbyJoinable(lobby, true);
        }

        internal IDiveChannel OpenGuest()
        {
            if (SteamMatchmaking.GetLobbyOwner(lobby) != owner) return null;
            var identity = new SteamNetworkingIdentity();
            identity.SetSteamID(owner);
            var handle = SteamNetworkingSockets.ConnectP2P(ref identity, VirtualPort, RelayOptions.Length, RelayOptions);
            if (handle == HSteamNetConnection.Invalid) return null;
            return client = new SteamDiveChannel(handle, owner, false);
        }

        internal bool IsMember(CSteamID user)
        {
            int count = SteamMatchmaking.GetNumLobbyMembers(lobby);
            for (int i = 0; i < count; i++)
                if (SteamMatchmaking.GetLobbyMemberByIndex(lobby, i) == user) return true;
            return false;
        }

        internal static bool LostOwner(ulong original,ulong current)=>original==0 || current!=original;
        private void CheckMembership()
        {
            if (!HasLobby) return;
            if (!Hosting)
            {
                foreach (var link in Links.Values)
                    if (!IsMember(link.account)) link.channel?.Dispose();
                if (LostOwner(owner.m_SteamID,SteamMatchmaking.GetLobbyOwner(lobby).m_SteamID))
                    client?.Dispose();
                return;
            }
            foreach (var guest in Guests.Values)
                if (!IsMember(guest.Remote)) guest.Dispose();
        }

        private void OnConnection(SteamNetConnectionStatusChangedCallback_t change)
        {
            if (PeerConnection(change)) return;
            if (client?.Handle == change.m_hConn) { client.OnState(change); return; }
            foreach (var guest in Guests.Values)
                if (guest.Handle == change.m_hConn) { guest.OnState(change); return; }
            if (listener == HSteamListenSocket.Invalid || change.m_info.m_hListenSocket != listener ||
                change.m_info.m_eState != ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connecting) return;

            var user = change.m_info.m_identityRemote.GetSteamID();
            if (Guests.Count < Limit - 1 && user.IsValid() && IsMember(user) &&
                !Guests.Values.Any(guest => guest.Remote == user) &&
                SteamNetworkingSockets.AcceptConnection(change.m_hConn) == EResult.k_EResultOK)
            {
                int id = nextPeer++;
                Guests.Add(id, new SteamDiveChannel(change.m_hConn, user, true));
                ConnectedAt.Add(id, Time.unscaledTime);
                return;
            }
            SteamNetworkingSockets.CloseConnection(change.m_hConn, 0, "Private lobby membership required", false);
        }

        internal bool OverlayAvailable => Ready && SteamUtils.IsOverlayEnabled();
        internal void OpenInviteOverlay() => SteamFriends.ActivateGameOverlayInviteDialog(lobby);

        internal List<(CSteamID Id, string Name)> OnlineFriends()
        {
            var friends = new List<(CSteamID, string)>();
            if (!Ready) return friends;
            const EFriendFlags flags = EFriendFlags.k_EFriendFlagImmediate;
            int count = SteamFriends.GetFriendCount(flags);
            for (int i = 0; i < count; i++)
            {
                var id = SteamFriends.GetFriendByIndex(i, flags);
                if (SteamFriends.GetFriendPersonaState(id) != EPersonaState.k_EPersonaStateOffline && !IsMember(id))
                    friends.Add((id, SteamFriends.GetFriendPersonaName(id)));
            }
            return friends;
        }

        internal bool Invite(CSteamID friend) => Ready && HasLobby && !IsMember(friend) &&
            SteamMatchmaking.GetNumLobbyMembers(lobby) < Limit && SteamMatchmaking.InviteUserToLobby(lobby, friend);

        private void Update()
        {
            if (!initialized) return;
            CheckDeadline(Time.unscaledTime);
            SteamAPI.RunCallbacks();
        }

        private void CheckDeadline(float now)
        {
            if (!Entering || now < deadline) return;
            // Keep one cleanup callback in case Steam reports a late success.
            expired?.Dispose();
            expired=pending;
            pending=null;
            requestedBay=null;
            if (joining.IsLobby()) invite=joining;
            joining=CSteamID.Nil;
            Status = "Steam did not answer. Check your connection and try again.";
        }

        internal void End()
        {
            pending?.Dispose();
            pending=null;
            joining=CSteamID.Nil;
            requestedBay=null;
            EndLinks();
            if(Archive) Archive.Flush(true);
            client?.Dispose();
            client = null;
            foreach (var guest in Guests.Values) guest.Dispose();
            Guests.Clear();
            ConnectedAt.Clear();
            if (listener != HSteamListenSocket.Invalid)
            {
                SteamNetworkingSockets.CloseListenSocket(listener);
                listener = HSteamListenSocket.Invalid;
            }
            if (HasLobby)
            {
                if (Hosting)
                {
                    SteamMatchmaking.SetLobbyJoinable(lobby, false);
                    SteamMatchmaking.DeleteLobbyData(lobby, ReadyKey);
                }
                SteamMatchmaking.LeaveLobby(lobby);
            }
            if (previousBackgroundSetting.HasValue)
                Application.runInBackground = previousBackgroundSetting.Value;
            previousBackgroundSetting = null;
            lobby = owner = CSteamID.Nil;
            Hosting = false;
            DiveDisplay.SaveSlot = 0;
        }

        private void OnDestroy()
        {
            End();
            expired?.Dispose();
            joinRequested?.Dispose();
            invited?.Dispose();
            memberChanged?.Dispose();
            connectionChanged?.Dispose();
            if(Archive) Archive.Shutdown();
            if (initialized) SteamAPI.Shutdown();
            if (environmentSet)
            {
                Environment.SetEnvironmentVariable("SteamAppId", oldAppId);
                Environment.SetEnvironmentVariable("SteamGameId", oldGameId);
            }
            Active = null;
        }

        private static SteamNetworkingConfigValue_t IntOption(ESteamNetworkingConfigValue option, int value) => new()
        {
            m_eValue = option,
            m_eDataType = ESteamNetworkingConfigDataType.k_ESteamNetworkingConfig_Int32,
            m_val = new SteamNetworkingConfigValue_t.OptionValue { m_int32 = value }
        };
    }
}
