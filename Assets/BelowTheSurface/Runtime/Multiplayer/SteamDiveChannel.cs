using System;
using System.Runtime.InteropServices;
using System.Text;
using Steamworks;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    internal sealed class SteamDiveChannel : IDiveChannel, IRelayPipe
    {
        internal static readonly UTF8Encoding Utf8 = new(false, true);
        private readonly byte[] incoming;
        private const int BlockSize=8192, Header=9;
        private const byte SegmentTag=0xfc;
        private byte[] fragment, assembly;
        private int assembling, mask, assembledSize;
        // Oversize snapshots must never turn into reliable messages. Keep only the latest
        // incomplete frame and accept its blocks out of order. A loss needs no retransmit.
        internal bool Reassemble(byte[] data,int size)
        {
            if(size<=Header) throw new System.IO.InvalidDataException();
            int id=BitConverter.ToInt32(data,1), total=BitConverter.ToUInt16(data,5)+1;
            int index=data[7], count=data[8];
            if(count>8)total+=65536;
            if(count>16 || count!=(total+BlockSize-1)/BlockSize || index>=count ||
                size-Header!=Math.Min(BlockSize,total-index*BlockSize)) throw new System.IO.InvalidDataException();
            if(id<assembling)return false;
            if(id!=assembling) { mask=0; assembling=id; assembledSize=total; }
            if(total!=assembledSize) throw new System.IO.InvalidDataException();
            assembly??=new byte[128*1024];
            Buffer.BlockCopy(data,Header,assembly,index*BlockSize,size-Header);
            mask|=1<<index;
            if(mask!=(1<<count)-1)return false;
            SnapshotBytes=total;
            Snapshot=SteamWorld.Decode(assembly,total);
            return true;
        }
        private readonly IntPtr[] packet = new IntPtr[1];
        private readonly bool serverSide;
        private float rateWindow;
        private int received, voiceCount;
        internal long ReceivedBytes { get; private set; }
        internal long SentBytes { get; private set; }
        internal int SnapshotBytes { get; private set; }
        internal CoopInput Motion { get; private set; }
        internal CoopState Snapshot { get; private set; }
        internal readonly byte[] VoiceFrame = new byte[CoopSession.VoiceBytes];

        internal HSteamNetConnection Handle { get; }
        internal CSteamID Remote { get; }
        public bool Connected { get; private set; }
        public bool Finished { get; private set; }
        public string Error { get; private set; }

        internal SteamDiveChannel(HSteamNetConnection handle, CSteamID remote, bool serverSide)
        {
            Handle = handle;
            Remote = remote;
            this.serverSide = serverSide;
            incoming = new byte[serverSide ? SteamRelayTransport.MaxPacket+1 : 128 * 1024];
        }

        internal void OnState(SteamNetConnectionStatusChangedCallback_t change)
        {
            switch (change.m_info.m_eState)
            {
                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connected:
                    if ((change.m_info.m_nFlags & Constants.k_nSteamNetworkConnectionInfoFlags_Relayed) != 0)
                        Connected = true;
                    else
                        Close("Steam could not establish a relayed connection.");
                    break;
                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ClosedByPeer:
                    Close(serverSide ? "The diver left the lobby." : "The host left the Steam session.");
                    break;
                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ProblemDetectedLocally:
                    Close("The Steam relay connection was lost or timed out.");
                    break;
            }
        }

        public bool Read(out string message)
        {
            message = null;
            if (!Connected || Finished) return false;
            int count = SteamNetworkingSockets.ReceiveMessagesOnConnection(Handle, packet, 1);
            if (count < 0) Close("The Steam connection closed.");
            if (count <= 0) return false;
            try
            {
                var data = Marshal.PtrToStructure<SteamNetworkingMessage_t>(packet[0]);
                float now = Time.unscaledTime;
                if (now >= rateWindow + 1f) { rateWindow = now; received = voiceCount = 0; }
                if (data.m_cbSize <= 0 || data.m_cbSize > incoming.Length || (serverSide && ++received > 128))
                {
                    Close("Invalid Steam packet size or rate.");
                    return false;
                }
                Marshal.Copy(data.m_pData, incoming, 0, data.m_cbSize);
                ReceivedBytes+=data.m_cbSize;
                Motion=null;
                Snapshot = null;
                if(incoming[0]==SteamRelayTransport.Tag)
                {
                    if(NetReceive==null || data.m_cbSize<2 || data.m_cbSize>SteamRelayTransport.MaxPacket+1)
                    { Close("Unexpected authority message."); return false; }
                    NetReceive(new ArraySegment<byte>(incoming,1,data.m_cbSize-1));
                    message="";
                    return true;
                }
                if(serverSide && data.m_cbSize>2048) { Close("Invalid command size."); return false; }
                if (serverSide && incoming[0]==SteamWorld.MoveTag)
                {
                    Motion=SteamWorld.Movement(incoming,data.m_cbSize);
                    return true;
                }
                if (!serverSide && incoming[0]==SegmentTag)
                {
                    if(!Reassemble(incoming,data.m_cbSize)) message="";
                    return true;
                }
                if (!serverSide && (incoming[0] == SteamWorld.Tag || incoming[0] == SteamWorld.Packed))
                {
                    SnapshotBytes=data.m_cbSize;
                    Snapshot = SteamWorld.Decode(incoming, data.m_cbSize);
                    return true;
                }
                if (incoming[0] == 0xff)
                {
                    if (data.m_cbSize != VoiceFrame.Length || ++voiceCount > (serverSide ? 42 : 210))
                    {
                        Close("Invalid voice packet size or rate.");
                        return false;
                    }
                    Buffer.BlockCopy(incoming, 0, VoiceFrame, 0, VoiceFrame.Length);
                    return true;
                }
                message = Utf8.GetString(incoming, 0, data.m_cbSize);
                return true;
            }
            catch (Exception error) when (error is ArgumentException or System.IO.IOException or
                System.IO.InvalidDataException or FormatException)
            {
                Close("Invalid Steam packet encoding.");
                return false;
            }
            finally { SteamNetworkingMessage_t.Release(packet[0]); }
        }

        internal bool SendVoice(byte[] packet)
        {
            if (!Connected || Finished) return false;
            var pinned = GCHandle.Alloc(packet, GCHandleType.Pinned);
            try
            {
                if (SteamNetworkingSockets.SendMessageToConnection(Handle, pinned.AddrOfPinnedObject(),
                    (uint)packet.Length, Constants.k_nSteamNetworkingSend_UnreliableNoDelay, out _) == EResult.k_EResultOK)
                {
                    SentBytes+=packet.Length;
                    return true;
                }
                return false;
            }
            finally { pinned.Free(); }
        }

        public Action<ArraySegment<byte>> NetReceive { get; set; }
        byte[] netBuffer;
        public void SendNet(ArraySegment<byte> payload,bool unreliable)
        {
            if(!Connected || Finished)return;
            if(payload.Count>SteamRelayTransport.MaxPacket) { Close("Authority batch too large."); return; }
            netBuffer??=new byte[SteamRelayTransport.MaxPacket+1];
            netBuffer[0]=SteamRelayTransport.Tag;
            Buffer.BlockCopy(payload.Array,payload.Offset,netBuffer,1,payload.Count);
            Transmit(netBuffer,payload.Count+1,unreliable);
        }

        public void Send(string message) => Send(Utf8.GetBytes(message), false);

        internal void Send(byte[] data, bool snapshot)
        {
            if (!Connected || Finished) return;
            if (snapshot)
            {
                // A newer snapshot replaces a skipped one. Keep reliable actions and inventory ahead of it.
                SteamNetConnectionRealTimeStatus_t status = default;
                SteamNetConnectionRealTimeLaneStatus_t lane = default;
                if (SteamNetworkingSockets.GetConnectionRealTimeStatus(Handle, ref status, 0, ref lane) == EResult.k_EResultOK &&
                    (status.m_cbPendingReliable > 32 * 1024 || status.m_cbPendingUnreliable > data.Length)) return;
            }
            if (data.Length > (serverSide ? 128 * 1024 : 2048))
            {
                Close("Steam game packet exceeded the size limit.");
                return;
            }
            if(snapshot && data.Length>BlockSize)
            {
                fragment??=new byte[BlockSize+Header];
                fragment[0]=SegmentTag;
                Buffer.BlockCopy(data,1,fragment,1,4);
                fragment[5]=(byte)(data.Length-1);
                fragment[6]=(byte)((data.Length-1)>>8);
                fragment[8]=(byte)((data.Length+BlockSize-1)/BlockSize);
                for(int offset=0;offset<data.Length && !Finished;offset+=BlockSize)
                {
                    fragment[7]=(byte)(offset/BlockSize);
                    int bytes=Math.Min(BlockSize,data.Length-offset);
                    Buffer.BlockCopy(data,offset,fragment,Header,bytes);
                    Transmit(fragment,Header+bytes,true);
                }
                return;
            }
            Transmit(data,data.Length,snapshot);
        }

        private void Transmit(byte[] data,int length,bool snapshot)
        {
            var pinned = GCHandle.Alloc(data, GCHandleType.Pinned);
            try
            {
                var result = SteamNetworkingSockets.SendMessageToConnection(Handle, pinned.AddrOfPinnedObject(),
                    (uint)length, snapshot
                        ? Constants.k_nSteamNetworkingSend_UnreliableNoNagle
                        : Constants.k_nSteamNetworkingSend_ReliableNoNagle, out _);
                if(result==EResult.k_EResultOK) SentBytes+=length;
                if (snapshot && result == EResult.k_EResultLimitExceeded) return;
                if (result != EResult.k_EResultOK) Close("Steam could not send game data. The connection may be too slow.");
            }
            finally { pinned.Free(); }
        }

        public int Ping()
        {
            SteamNetConnectionRealTimeStatus_t status = default;
            SteamNetConnectionRealTimeLaneStatus_t lane = default;
            return Connected && SteamNetworkingSockets.GetConnectionRealTimeStatus(Handle, ref status, 0, ref lane)
                == EResult.k_EResultOK ? status.m_nPing : -1;
        }

        private void Close(string error)
        {
            if (Finished) return;
            Error = error;
            Connected = false;
            Finished = true;
            SteamNetworkingSockets.CloseConnection(Handle, 0, error ?? "Leaving dive", false);
        }

        public void Dispose() => Close(null);
    }
}
