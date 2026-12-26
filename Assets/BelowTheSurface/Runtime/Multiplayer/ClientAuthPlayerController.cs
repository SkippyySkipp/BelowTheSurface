using Unity.Netcode;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    // Network identity for the existing diver. The scene owns the camera, body,
    // input bindings and CharacterController, never a second copy on this prefab.
    [RequireComponent(typeof(NetworkObject))]
    public sealed class ClientAuthPlayerController : NetworkBehaviour
    {
        [SerializeField,Range(15,40)] int updatesPerSecond=30;
        SteamLobbyManager link;
        float next;
        int sequence;
        byte prior;

        internal const byte Riding=1, Swimming=2, Grounded=4, Climbing=8,
            Rescue=16, Winch=32, Airlock=64, Release=128;
        internal struct Frame : INetworkSerializable
        {
            internal int sequence,revision,rescue;
            internal Vector3 point,velocity,grip;
            internal float yaw,pitch,move,fall,phase;
            internal byte flags;
            internal byte visitSlot;
            internal bool Has(byte mask)=>(flags & mask)!=0;
            internal bool Valid => sequence>0 && WorldState.ValidPoint(point) &&
                velocity.sqrMagnitude<=250*250 && Mathf.Abs(yaw)<=361 && Mathf.Abs(pitch)<=90 &&
                Mathf.Abs(fall)<=250 && move is >=0 and <=1.5f &&
                (visitSlot==0 || visitSlot<=CoopSession.Capacity && Has(Riding|Climbing)) && !(Has(Riding) && Has(Swimming)) &&
                (!Has(Climbing) || (phase is >=0 and <=1 && grip.sqrMagnitude<32*32 && !Has(Riding|Swimming)));

            public void NetworkSerialize<T>(BufferSerializer<T> io) where T:IReaderWriter
            {
                io.SerializeValue(ref sequence); io.SerializeValue(ref revision); io.SerializeValue(ref flags);
                io.SerializeValue(ref point); io.SerializeValue(ref velocity); io.SerializeValue(ref fall);
                io.SerializeValue(ref yaw); io.SerializeValue(ref pitch); io.SerializeValue(ref move);
                if(Has(Riding|Climbing))io.SerializeValue(ref visitSlot);
                if(Has(Rescue))io.SerializeValue(ref rescue);
                if(Has(Climbing)) { io.SerializeValue(ref grip); io.SerializeValue(ref phase); }
            }
        }

        public override void OnNetworkSpawn()
        {
            link=NetworkManager.GetComponent<SteamLobbyManager>();
            if(IsLocalPlayer)link.Player=this;
        }

        public override void OnNetworkDespawn()
        {
            if(link && link.Player==this)link.Player=null;
        }

        internal void SendPose(Frame frame)
        {
            if(!IsLocalPlayer || !IsOwner || IsServer || !IsSpawned)return;
            float now=Time.unscaledTime;
            if(now<next && prior==frame.flags)return;
            prior=frame.flags;
            float interval=1f/Mathf.Clamp(updatesPerSecond,15,40);
            next=Mathf.Clamp(next+interval,now+interval*.5f,now+interval);
            frame.sequence=++sequence;
            if (!frame.Valid) return;
            SubmitRpc(frame);
            if (link.Session) link.Session.SendDirect(frame);
        }

        [Rpc(SendTo.Server,Delivery=RpcDelivery.Unreliable,InvokePermission=RpcInvokePermission.Owner)]
        void SubmitRpc(Frame frame,RpcParams rpc=default)
        {
            if(!IsServer || !link || !link.Session || !NetworkObject.IsPlayerObject || rpc.Receive.SenderClientId!=OwnerClientId)return;
            link.Session.AcceptOwnerPose(link.PeerId(OwnerClientId),frame);
        }
    }
}
