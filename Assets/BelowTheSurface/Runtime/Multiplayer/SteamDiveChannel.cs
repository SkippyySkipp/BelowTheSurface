using System;
using System.Runtime.InteropServices;
using System.Text;
using Steamworks;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    internal sealed class SteamDiveChannel : IDiveChannel
    {
        internal static readonly UTF8Encoding Utf8 = new(false, true);
        private readonly byte[] incoming;
        private readonly IntPtr[] packet = new IntPtr[1];
        private readonly bool serverSide;
        private float rateWindow;
        private int received, voiceCount;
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
            incoming = new byte[serverSide ? 2048 : 128 * 1024];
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
                if (data.m_cbSize <= 0 || data.m_cbSize > incoming.Length || (serverSide && ++received > 90))
                {
                    Close("Invalid Steam packet size or rate.");
                    return false;
                }
                Marshal.Copy(data.m_pData, incoming, 0, data.m_cbSize);
                Snapshot = null;
                if (!serverSide && incoming[0] == SteamWorld.Tag)
                {
                    Snapshot = SteamWorld.Decode(incoming, data.m_cbSize);
                    return true;
                }
                if (incoming[0] == 0xff)
                {
                    if (data.m_cbSize != VoiceFrame.Length || ++voiceCount > (serverSide ? 42 : 126))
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

        internal void SendVoice(byte[] packet)
        {
            if (!Connected || Finished) return;
            var pinned = GCHandle.Alloc(packet, GCHandleType.Pinned);
            try
            {
                SteamNetworkingSockets.SendMessageToConnection(Handle, pinned.AddrOfPinnedObject(),
                    (uint)packet.Length, Constants.k_nSteamNetworkingSend_UnreliableNoDelay, out _);
            }
            finally { pinned.Free(); }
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
            var pinned = GCHandle.Alloc(data, GCHandleType.Pinned);
            try
            {
                var result = SteamNetworkingSockets.SendMessageToConnection(Handle, pinned.AddrOfPinnedObject(),
                    (uint)data.Length, snapshot && data.Length <= 12 * 1024
                        ? Constants.k_nSteamNetworkingSend_UnreliableNoNagle
                        : Constants.k_nSteamNetworkingSend_ReliableNoNagle, out _);
                if (snapshot && result == EResult.k_EResultLimitExceeded) return;
                if (result != EResult.k_EResultOK) Close("Steam could not send game data. The connection may be too slow.");
            }
            finally { pinned.Free(); }
        }

        internal int Ping()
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
