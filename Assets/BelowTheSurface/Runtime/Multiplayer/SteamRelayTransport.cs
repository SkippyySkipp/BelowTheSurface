using System;
using System.Buffers;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    internal interface IRelayPipe
    {
        Action<ArraySegment<byte>> NetReceive { get; set; }
        void SendNet(ArraySegment<byte> payload, bool unreliable);
        void Dispose();
        int Ping();
    }

    // Only SteamDiveChannel pumps the native connection. Lobby admission, voice,
    // inventory and NGO all share the same authenticated, relay-only stream.
    public sealed class SteamRelayTransport : NetworkTransport
    {
        internal const byte Tag = 0xfb;
        internal const int MaxPacket = 16384;
        readonly Dictionary<ulong,IRelayPipe> links = new();
        readonly Queue<(NetworkEvent kind,ulong id,ArraySegment<byte> bytes,float time)> events = new();
        byte[] borrowed;
        bool running;
        public override ulong ServerClientId => 0;
        public override void Initialize(NetworkManager networkManager = null) { }
        public override bool StartServer() => running=true;
        public override bool StartClient() => running=true;

        internal void Attach(ulong id, IRelayPipe link)
        {
            if(!running || links.ContainsKey(id))throw new InvalidOperationException("Unexpected Steam peer");
            links.Add(id,link);
            events.Enqueue((NetworkEvent.Connect,id,default,Time.realtimeSinceStartup));
            link.NetReceive=segment=>
            {
                if(!running || segment.Count<1 || segment.Count>MaxPacket || events.Count>=256)
                { link.Dispose(); return; }
                var bytes=ArrayPool<byte>.Shared.Rent(segment.Count);
                Buffer.BlockCopy(segment.Array,segment.Offset,bytes,0,segment.Count);
                events.Enqueue((NetworkEvent.Data,id,new ArraySegment<byte>(bytes,0,segment.Count),Time.realtimeSinceStartup));
            };
        }

        internal void Depart(ulong id)
        {
            if(!links.Remove(id,out var pipe))return;
            pipe.NetReceive=null;
            events.Enqueue((NetworkEvent.Disconnect,id,default,Time.realtimeSinceStartup));
        }

        public override NetworkEvent PollEvent(out ulong clientId,out ArraySegment<byte> payload,out float receiveTime)
        {
            // NGO consumes each batch synchronously before it polls again.
            if(borrowed!=null)ArrayPool<byte>.Shared.Return(borrowed);
            borrowed=null;
            if(!events.TryDequeue(out var e))
            {
                clientId=0; payload=default; receiveTime=0;
                return NetworkEvent.Nothing;
            }
            clientId=e.id; payload=e.bytes; receiveTime=e.time;
            borrowed=payload.Array;
            return e.kind;
        }

        public override void Send(ulong clientId,ArraySegment<byte> payload,NetworkDelivery delivery)
        {
            if(links.TryGetValue(clientId,out var link))
                link.SendNet(payload,delivery is NetworkDelivery.Unreliable or NetworkDelivery.UnreliableSequenced);
        }

        public override ulong GetCurrentRtt(ulong clientId) =>
            links.TryGetValue(clientId,out var link) ? (ulong)Math.Max(0,link.Ping()) : 0;

        public override void DisconnectLocalClient()=>DisconnectRemoteClient(0);
        public override void DisconnectRemoteClient(ulong clientId)
        {
            if(!links.Remove(clientId,out var pipe))return;
            pipe.NetReceive=null;
            pipe.Dispose();
        }

        public override void Shutdown()
        {
            running=false;
            foreach(var pipe in links.Values)pipe.NetReceive=null;
            links.Clear();
            if(borrowed!=null)ArrayPool<byte>.Shared.Return(borrowed);
            borrowed=null;
            while(events.TryDequeue(out var e))
                if(e.bytes.Array!=null)ArrayPool<byte>.Shared.Return(e.bytes.Array);
        }
    }
}
