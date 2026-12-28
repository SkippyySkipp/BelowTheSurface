using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace BelowTheSurface.Multiplayer
{
    internal interface IDiveChannel : IDisposable
    {
        bool Connected { get; }
        bool Finished { get; }
        string Error { get; }
        bool Read(out string message);
        void Send(string message);
    }

    // Length-prefixed UTF-8. Only consume complete frames on the Unity thread.
    internal sealed class DiveStream : IDiveChannel
    {
        private readonly TcpClient client;
        private readonly byte[] buffer = new byte[131076];
        private int buffered;
        private readonly LinkedList<byte[]> writes = new();
        private LinkedListNode<byte[]> waitingWorld;
        private Task pending;
        public bool Finished { get; private set; }
        public bool Connected => !Finished;
        public string Error { get; private set; }
        public DiveStream(TcpClient connected) { client = connected; client.NoDelay = true; }
        public void Send(string message)=>Enqueue(message,false);
        internal void SendWorld(string message)=>Enqueue(message,true);
        void Enqueue(string message,bool snapshot)
        {
            if (Finished) return;
            int length=Encoding.UTF8.GetByteCount(message);
            // World samples are self-contained. Only the newest unsent sample
            // matters. Never modify the in-flight frame or reorder two actions.
            if(snapshot && waitingWorld!=null)
            {
                writes.Remove(waitingWorld);
                waitingWorld=null;
            }
            int reliable=writes.Count-(waitingWorld==null?0:1);
            if ((!snapshot && reliable>=128) || length>buffer.Length-4 || length==0)
            {
                Error=length>buffer.Length-4 || length==0?"Invalid LAN update size.":"The LAN connection stalled.";
                Dispose();return;
            }
            var packet=new byte[4+length];
            BitConverter.GetBytes(IPAddress.HostToNetworkOrder(length)).CopyTo(packet,0);
            Encoding.UTF8.GetBytes(message,0,message.Length,packet,4);
            var node=writes.AddLast(packet);
            if(snapshot)waitingWorld=node;
            Flush();
        }
        private void Flush()
        {
            try {
                // Drain all immediately completed writes on this pump. Stop at
                // the first asynchronous write and return to the Unity loop.
                while (!Finished && (pending==null || pending.IsCompleted))
                {
                    pending?.GetAwaiter().GetResult();
                    pending=null;
                    if(writes.First==null)return;
                    if(writes.First==waitingWorld)waitingWorld=null;
                    var packet=writes.First.Value;
                    writes.RemoveFirst();
                    pending=client.GetStream().WriteAsync(packet,0,packet.Length);
                }
            } catch (Exception e) { Error=e.Message; Dispose(); }
        }
        public bool Read(out string message)
        {
            message=null;
            Flush();
            if (Finished) return false;
            try {
                int available=client.Available;
                if (available>0 && buffered<buffer.Length)
                    buffered+=client.GetStream().Read(buffer,buffered,Math.Min(available,buffer.Length-buffered));
                if (buffered>=4) {
                    int size=IPAddress.NetworkToHostOrder(BitConverter.ToInt32(buffer,0));
                    if(size<=0 || size>buffer.Length-4) throw new InvalidDataException("Invalid game packet.");
                    if(buffered>=size+4) {
                        message=Encoding.UTF8.GetString(buffer,4,size);
                        buffered-=size+4;
                        Buffer.BlockCopy(buffer,size+4,buffer,0,buffered);
                        return true;
                    }
                }
                // Readable can mean either EOF or the next packet. Bytes can
                // arrive after the first Available sample, even on loopback.
                if(available==0 && client.Client.Poll(0,SelectMode.SelectRead) && client.Available==0)
                    Dispose();
            } catch(Exception e) { Error=e.Message; Dispose(); }
            return false;
        }
        public void Dispose() { Finished=true; waitingWorld=null; writes.Clear(); client.Close(); }
    }

    internal sealed class LocalDiveNetwork : IDisposable
    {
        private const int Port=39837;
        private const string Query="BelowTheSurface/discover/1";
        private readonly TcpListener listener=new(IPAddress.Any,0);
        private readonly UdpClient discovery;
        internal readonly string Code;
        internal readonly Dictionary<int,DiveStream> Guests=new();
        internal readonly Dictionary<int,float> ConnectedAt=new();
        private int nextId=2;
        internal LocalDiveNetwork()
        {
            string candidate;
            do { candidate=Guid.NewGuid().ToString("N").Substring(0,6).ToUpperInvariant(); }
            while(!System.Text.RegularExpressions.Regex.IsMatch(candidate,"[A-F]") ||
                  !System.Text.RegularExpressions.Regex.IsMatch(candidate,"[0-9]"));
            Code=candidate;
            try { discovery=new UdpClient(Port); listener.Start(CoopSession.Capacity); }
            catch { Dispose(); throw; }
        }
        internal void Poll(float now)
        {
            for(int i=0;i<8 && discovery.Available>0;i++) {
                IPEndPoint source=null;
                var query=discovery.Receive(ref source);
                if(Encoding.ASCII.GetString(query)!=Query+Code) continue;
                var reply=Encoding.ASCII.GetBytes(Query+Code+"/"+((IPEndPoint)listener.LocalEndpoint).Port);
                discovery.Send(reply,reply.Length,source);
            }
            if(listener.Pending()) {
                var client=listener.AcceptTcpClient();
                if(Guests.Count>=6) client.Close();
                else { ConnectedAt[nextId]=now; Guests[nextId++]=new DiveStream(client); }
            }
        }
        internal static async Task<DiveStream> Find(string code)
        {
            using var udp=new UdpClient(0) { EnableBroadcast=true };
            var request=Encoding.ASCII.GetBytes(Query+code);
            var receive=udp.ReceiveAsync();
            for(int i=0;i<8;i++) {
                await udp.SendAsync(request,request.Length,new IPEndPoint(IPAddress.Broadcast,Port));
                await udp.SendAsync(request,request.Length,new IPEndPoint(IPAddress.Loopback,Port));
                if(await Task.WhenAny(receive,Task.Delay(500))!=receive) continue;
                var reply=await receive;
                string prefix=Query+code+"/";
                string value=Encoding.ASCII.GetString(reply.Buffer);
                if(value.StartsWith(prefix,StringComparison.Ordinal) && ushort.TryParse(value.Substring(prefix.Length),out var port) && port>0) {
                    var tcp=new TcpClient();
                    try {
                        var connect=tcp.ConnectAsync(reply.RemoteEndPoint.Address,port);
                        if(await Task.WhenAny(connect,Task.Delay(3500))!=connect) throw new TimeoutException();
                        await connect;
                        return new DiveStream(tcp);
                    } catch { tcp.Dispose(); throw; }
                }
                receive=udp.ReceiveAsync();
            }
            throw new IOException("No host found. Check the code and connect to the same LAN.");
        }
        public void Dispose() { discovery?.Close(); listener.Stop(); foreach(var guest in Guests.Values) guest.Dispose(); }
    }
}
