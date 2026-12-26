using Steamworks;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    // Guest-to-guest channels carry only presentation data. The host supplies
    // the admitted roster over its reliable connection. No game commands or
    // NGO batches are ever passed from these channels to the game session.
    internal sealed partial class SteamDiveLobby
    {
        internal sealed class PeerLink
        {
            internal CSteamID account;
            internal int id, seat;
            internal SteamDiveChannel channel;
            internal float retryAt;
            internal readonly DirectView view = new();
            internal void Attach(HSteamNetConnection handle)
            {
                channel = new SteamDiveChannel(handle, account, true);
                channel.NetReceive = view.Receive;
            }
        }

        internal readonly Dictionary<int,PeerLink> Links = new();
        HSteamListenSocket peerListener;
        int self;
        internal void BeginLinks(int player)
        {
            if (Hosting || !HasLobby || !Ready || player <= 1) return;
            self = player;
            peerListener = SteamNetworkingSockets.CreateListenSocketP2P(VirtualPort + 1, RelayOptions.Length, RelayOptions);
        }

        internal void PeerChanged(int id, int seat, string account)
        {
            if (self == 0 || id <= 1 || id == self) return;
            if (Links.Remove(id, out var old)) old.channel?.Dispose();
            if (seat < 0 || seat >= Limit || Links.Count >= Limit - 2 || !ulong.TryParse(account, out var value)) return;
            var user = new CSteamID(value);
            if (!user.IsValid() || user == owner || user == SteamUser.GetSteamID()) return;
            Links.Add(id, new PeerLink { id = id, seat = seat, account = user });
        }

        bool PeerConnection(SteamNetConnectionStatusChangedCallback_t change)
        {
            if (self == 0) return false;
            foreach (var link in Links.Values)
                if (link.channel?.Handle == change.m_hConn)
                {
                    link.channel.OnState(change);
                    return true;
                }
            if (peerListener == HSteamListenSocket.Invalid || change.m_info.m_hListenSocket != peerListener ||
                change.m_info.m_eState != ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connecting)
                return false;
            var user = change.m_info.m_identityRemote.GetSteamID();
            foreach (var link in Links.Values)
            {
                if (link.id <= self || link.account != user || link.channel is { Finished:false } || !IsMember(user)) continue;
                if (SteamNetworkingSockets.AcceptConnection(change.m_hConn) != EResult.k_EResultOK) break;
                link.Attach(change.m_hConn);
                return true;
            }
            SteamNetworkingSockets.CloseConnection(change.m_hConn, 0, "No matching guest", false);
            return true;
        }

        internal void PumpLinks(Action<int,byte[]> audio)
        {
            foreach (var link in Links.Values)
            {
                var channel = link.channel;
                if (channel == null || channel.Finished)
                {
                    // The later admission dials the earlier one. The ordinary
                    // world and voice streams cover startup and relay loss.
                    if (self < link.id || Time.unscaledTime < link.retryAt) continue;
                    link.retryAt = Time.unscaledTime + 5;
                    if (!IsMember(link.account)) continue;
                    var identity = new SteamNetworkingIdentity();
                    identity.SetSteamID(link.account);
                    var handle = SteamNetworkingSockets.ConnectP2P(ref identity, VirtualPort + 1, RelayOptions.Length, RelayOptions);
                    if (handle != HSteamNetConnection.Invalid) link.Attach(handle);
                    continue;
                }
                for (int n=0; n<20 && channel.Read(out string msg); n++)
                {
                    if (msg == null && channel.Motion == null) audio(link.id, channel.VoiceFrame);
                    else if (msg != "") { channel.Dispose(); break; }
                }
            }
        }

        void EndLinks()
        {
            self = 0;
            foreach (var link in Links.Values) link.channel?.Dispose();
            Links.Clear();
            if (peerListener != HSteamListenSocket.Invalid) SteamNetworkingSockets.CloseListenSocket(peerListener);
            peerListener = HSteamListenSocket.Invalid;
        }
    }

    internal sealed class DirectView
    {
        internal const int Size = 33;
        ClientAuthPlayerController.Frame previous, latest;
        float at, interval;

        internal static void Pack(byte[] data, ClientAuthPlayerController.Frame f)
        {
            BitConverter.TryWriteBytes(data.AsSpan(0), f.sequence);
            BitConverter.TryWriteBytes(data.AsSpan(4), f.revision);
            BitConverter.TryWriteBytes(data.AsSpan(8), f.point.x);
            BitConverter.TryWriteBytes(data.AsSpan(12), f.point.y);
            BitConverter.TryWriteBytes(data.AsSpan(16), f.point.z);
            BitConverter.TryWriteBytes(data.AsSpan(20), f.yaw);
            BitConverter.TryWriteBytes(data.AsSpan(24), f.pitch);
            BitConverter.TryWriteBytes(data.AsSpan(28), f.move);
            data[32] = (byte)((f.flags & 15) | (f.visitSlot << 4));
        }

        internal void Receive(ArraySegment<byte> bytes)
        {
            if (bytes.Count != Size) return;
            var data = bytes.Array;
            int p = bytes.Offset;
            var f = new ClientAuthPlayerController.Frame {
                sequence = BitConverter.ToInt32(data,p), revision = BitConverter.ToInt32(data,p+4),
                point = new Vector3(BitConverter.ToSingle(data,p+8),BitConverter.ToSingle(data,p+12),BitConverter.ToSingle(data,p+16)),
                yaw = BitConverter.ToSingle(data,p+20), pitch = BitConverter.ToSingle(data,p+24),
                move = BitConverter.ToSingle(data,p+28), flags = (byte)(data[p+32]&15), visitSlot = (byte)(data[p+32]>>4)
            };
            if (!f.Valid || f.sequence <= latest.sequence) return;
            float gap = Time.unscaledTime - at;
            previous = latest.sequence == 0 || gap > .18f || latest.revision != f.revision || latest.visitSlot != f.visitSlot ||
                latest.Has(ClientAuthPlayerController.Riding) != f.Has(ClientAuthPlayerController.Riding) ||
                (latest.point - f.point).sqrMagnitude > 9 ? f : latest;
            latest = f;
            interval = Mathf.Clamp(gap, .02f, .08f);
            at = Time.unscaledTime;
        }

        internal bool Sample(DiverPose shared, Rigidbody deck, Vector3 reference, out ClientAuthPlayerController.Frame f)
        {
            f = latest;
            float age = Time.unscaledTime - at;
            if (latest.sequence == 0 || age > .18f || latest.revision != shared.boardingRevision ||
                latest.visitSlot != shared.visitSlot || shared.health <= 0 || shared.carried || shared.climb || latest.Has(ClientAuthPlayerController.Climbing)) return false;
            float t = Mathf.Clamp01(age / interval);
            f.point = Vector3.Lerp(previous.point,latest.point,t);
            if (f.Has(ClientAuthPlayerController.Riding)) f.point = deck.position + deck.rotation * f.point;
            f.yaw = Mathf.LerpAngle(previous.yaw,latest.yaw,t);
            f.pitch = Mathf.Lerp(previous.pitch,latest.pitch,t);
            return (f.point - reference).sqrMagnitude < 16;
        }
    }
}
