using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BelowTheSurface.Multiplayer
{
    internal sealed class CoopSocket : IDiveChannel
    {
        private const int MaxMessageBytes = 128 * 1024;
        internal const string WorldPrefix = "btsw:";
        private string latestWorld;
        private byte[] latestOutgoingWorld;
        private readonly ConcurrentQueue<string> incoming = new();
        private readonly ConcurrentQueue<byte[]> outgoing = new();
        private readonly SemaphoreSlim available = new(0);
        private readonly CancellationTokenSource stop = new();
        public volatile bool Connected;
        public volatile bool Finished;
        public volatile string Error;
        bool IDiveChannel.Connected => Connected;
        bool IDiveChannel.Finished => Finished;
        string IDiveChannel.Error => Error;

        public CoopSocket(Uri endpoint, string joinCode = null) => _ = Run(endpoint, joinCode);

        public bool Read(out string message)
        {
            if (incoming.TryDequeue(out message)) return true;
            message = Interlocked.Exchange(ref latestWorld, null);
            return message != null;
        }

        public void Send(string message)
        {
            if (Finished || stop.IsCancellationRequested) return;
            if (outgoing.Count >= 128) { Error = "Network connection is too slow."; Dispose(); return; }
            outgoing.Enqueue(Encoding.UTF8.GetBytes(message));
            available.Release();
        }

        internal void SendWorld(string message)
        {
            if (Finished || stop.IsCancellationRequested) return;
            if (Interlocked.Exchange(ref latestOutgoingWorld, Encoding.UTF8.GetBytes(message)) == null)
                available.Release();
        }

        private async Task Run(Uri endpoint, string joinCode)
        {
            using var socket = new ClientWebSocket();
            try
            {
                if (joinCode != null) socket.Options.SetRequestHeader("Authorization", "Bearer " + joinCode);
                using (var connect = CancellationTokenSource.CreateLinkedTokenSource(stop.Token))
                {
                    connect.CancelAfter(TimeSpan.FromSeconds(95));
                    await socket.ConnectAsync(endpoint, connect.Token).ConfigureAwait(false);
                }
                Connected = true;
                Task receive = Receive(socket);
                Task send = Send(socket);
                try { await (await Task.WhenAny(receive, send).ConfigureAwait(false)).ConfigureAwait(false); }
                finally
                {
                    stop.Cancel();
                    try { await Task.WhenAll(receive, send).ConfigureAwait(false); }
                    catch (Exception) when (stop.IsCancellationRequested) { }
                }
            }
            catch (Exception exception)
            {
                if (!stop.IsCancellationRequested || exception is not OperationCanceledException)
                {
                    string detail = exception.GetBaseException().Message;
                    if (!string.IsNullOrEmpty(joinCode)) detail = detail.Replace(joinCode, "[redacted]");
                    Error ??= exception is OperationCanceledException ? "The server took too long to respond." : detail;
                }
            }
            finally { Connected = false; Finished = true; }
        }

        private async Task Receive(ClientWebSocket socket)
        {
            var buffer = new byte[8192];
            using var message = new MemoryStream();
            while (!stop.IsCancellationRequested)
            {
                var result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), stop.Token).ConfigureAwait(false);
                if (result.MessageType == WebSocketMessageType.Close) { Error = result.CloseStatusDescription; return; }
                if (result.MessageType != WebSocketMessageType.Text || message.Length + result.Count > MaxMessageBytes || incoming.Count >= 256)
                    throw new InvalidDataException("Invalid multiplayer message size or type.");
                message.Write(buffer, 0, result.Count);
                if (!result.EndOfMessage) continue;
                string received = Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length);
                if (received.StartsWith(WorldPrefix, StringComparison.Ordinal))
                    Interlocked.Exchange(ref latestWorld, received);
                else
                    incoming.Enqueue(received);
                message.SetLength(0);
            }
        }

        private async Task Send(ClientWebSocket socket)
        {
            while (!stop.IsCancellationRequested)
            {
                await available.WaitAsync(stop.Token).ConfigureAwait(false);
                if (!outgoing.TryDequeue(out var bytes))
                    bytes = Interlocked.Exchange(ref latestOutgoingWorld, null);
                if (bytes != null)
                    await socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, stop.Token).ConfigureAwait(false);
            }
        }

        public void Dispose() => stop.Cancel();
    }
}
