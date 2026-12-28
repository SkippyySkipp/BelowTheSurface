using Unity.Netcode;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    // SteamDiveLobby owns callbacks, invites, membership and SDR connections.
    // This scene-scoped coordinator starts NGO only for admitted Steam players.
    public sealed class SteamLobbyManager : MonoBehaviour
    {
        internal static void CreateLobby(SteamDiveLobby lobby,int postcard=0) => lobby.Host(postcard);
        internal static void JoinLobby(SteamDiveLobby lobby) => lobby.JoinInvitation();
        internal static bool Listen(SteamDiveLobby lobby) => lobby.Hosting && lobby.OpenHost();
        internal static IDiveChannel Connect(SteamDiveLobby lobby) => lobby.OpenGuest();

        internal CoopSession Session { get; private set; }
        internal NetworkManager Net { get; private set; }
        internal SteamRelayTransport Relay { get; private set; }
        internal ClientAuthPlayerController Player;
        internal readonly DynamicOwnershipInteractable[] Vehicles = new DynamicOwnershipInteractable[CoopSession.Capacity];
        GameObject boatPrefab;
        bool closing;
        float started;

        internal static SteamLobbyManager StartSession(CoopSession session, IRelayPipe guest=null)
        {
            GameObject player=Resources.Load<GameObject>("Netcode/DiverAuthority");
            GameObject vessel=Resources.Load<GameObject>("Netcode/VesselAuthority");
            if(!player || !vessel)
            {
                Debug.LogError("Missing Steam authority prefabs in Resources/Netcode.");
                return null;
            }
            var root=new GameObject("Steam / Dive network");
            root.SetActive(false);
            var manager=root.AddComponent<SteamLobbyManager>();
            manager.Session=session;
            manager.boatPrefab=vessel;
            manager.Relay=root.AddComponent<SteamRelayTransport>();
            var net=manager.Net=root.AddComponent<NetworkManager>();
            net.NetworkConfig=new NetworkConfig {
                NetworkTransport=manager.Relay, PlayerPrefab=player,
                ProtocolVersion=CoopSession.SteamProtocol, TickRate=30, EnableSceneManagement=false,
                ConnectionApproval=false, ForceSamePrefabs=true,
                EnableTimeResync=true
            };
            net.NetworkConfig.Prefabs.Add(new NetworkPrefab { Prefab=vessel });
            net.NetworkConfig.Prefabs.Add(new NetworkPrefab { Prefab=player });
            root.SetActive(true);
            manager.started=Time.unscaledTime;
            if(guest==null ? !net.StartHost() : !net.StartClient())
            {
                manager.StopSession();
                return null;
            }
            if(guest!=null)manager.Relay.Attach(0,guest);
            return manager;
        }

        internal int PeerId(ulong clientId)
        {
            if(clientId==NetworkManager.ServerClientId)return 1;
            ulong id=Net.GetTransportIdFromClientId(clientId);
            return id>1 && id<=int.MaxValue ? (int)id : -1;
        }

        internal void AddPeer(int id,IRelayPipe remote)
        {
            Relay.Attach((ulong)id,remote);
        }

        internal void RemovePeer(int id)
        {
            if(closing)return;
            foreach(var vehicle in Vehicles)
                if(vehicle && vehicle.Driver==id)vehicle.Reclaim();
            Relay.Depart((ulong)id);
        }

        internal bool IsReady(int id)
        {
            ulong client=Net.GetClientIdFromTransportId((ulong)id);
            return client!=ulong.MaxValue && Net.ConnectedClients.TryGetValue(client,out var remote) && remote.PlayerObject;
        }

        // Called after validation of membership, proximity and winch state.
        internal void HandOver(int slot,int peer)
        {
            if(!Net.IsServer || closing || (uint)slot>=Vehicles.Length)return;
            var vehicle=Vehicles[slot];
            if(peer==1)
            {
                if(vehicle)vehicle.Reclaim();
                return;
            }
            if(!IsReady(peer))return;
            if(!vehicle)
            {
                vehicle=Instantiate(boatPrefab).GetComponent<DynamicOwnershipInteractable>();
                vehicle.NetworkObject.DontDestroyWithOwner=true;
                vehicle.NetworkObject.Spawn();
                Vehicles[slot]=vehicle;
            }
            vehicle.Assign(slot,peer,Net.GetClientIdFromTransportId((ulong)peer));
        }

        void Update()
        {
            if(closing || !Session || !Net)return;
            if(!Net.IsListening || (!Player && Time.unscaledTime-started>20))
                Session.NetworkFailure("Steam player synchronization stopped. Please rejoin the dive.");
        }

        internal void StopSession()
        {
            if(closing)return;
            closing=true;
            if(Net && Net.IsListening)Net.Shutdown(true);
            Destroy(gameObject);
        }
    }
}
