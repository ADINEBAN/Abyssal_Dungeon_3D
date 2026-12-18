using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace AbyssGame
{
    /// <summary>
    /// Built-in .NET Standard 2.1 WebSocket transport client for Internet Room-Code Co-op (ws:// and wss://).
    /// Uses dedicated async receive and serialized send loops with lock-free main-thread inbox queue.
    /// Zero third-party Unity packages required.
    /// </summary>
    public sealed class OnlineRelayClient : IDisposable
    {
        public readonly ConcurrentQueue<string> Inbox = new ConcurrentQueue<string>();
        public readonly ConcurrentQueue<string> Errors = new ConcurrentQueue<string>();

        private ClientWebSocket _ws;
        private CancellationTokenSource _cts;
        private readonly ConcurrentQueue<byte[]> _outbox = new ConcurrentQueue<byte[]>();
        private readonly SemaphoreSlim _sendSignal = new SemaphoreSlim(0);
        private volatile bool _connected;
        private volatile bool _disposed;

        public bool IsConnected => _connected && !_disposed && _ws != null && _ws.State == WebSocketState.Open;

        public static string NormalizeWsUrl(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return LanRoomBridge.DefaultRelayUrl;
            string s = raw.Trim();
            if (s.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                s = "wss://" + s.Substring(8);
            else if (s.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                s = "ws://" + s.Substring(7);
            else if (!s.StartsWith("ws://", StringComparison.OrdinalIgnoreCase) &&
                     !s.StartsWith("wss://", StringComparison.OrdinalIgnoreCase))
                s = "wss://" + s;
            return s.TrimEnd('/');
        }

        public void ConnectAsync(string rawUrl, string initialJsonMessage, Action onOpened, Action<string> onFailed)
        {
            Close();
            _disposed = false;
            _cts = new CancellationTokenSource();
            var ct = _cts.Token;
            string url = NormalizeWsUrl(rawUrl);

            Task.Run(async () =>
            {
                try
                {
                    var uri = new Uri(url);
                    var ws = new ClientWebSocket();
                    ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);
                    _ws = ws;

                    using (var connectCts = CancellationTokenSource.CreateLinkedTokenSource(ct))
                    {
                        connectCts.CancelAfter(TimeSpan.FromSeconds(8));
                        await ws.ConnectAsync(uri, connectCts.Token).ConfigureAwait(false);
                    }

                    _connected = true;
                    if (!string.IsNullOrEmpty(initialJsonMessage))
                        EnqueueText(initialJsonMessage);

                    onOpened?.Invoke();

                    var sendTask = Task.Run(() => SendLoopAsync(ws, ct), ct);
                    var recvTask = Task.Run(() => ReceiveLoopAsync(ws, ct), ct);
                    await Task.WhenAny(sendTask, recvTask).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    if (!ct.IsCancellationRequested)
                    {
                        string msg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                        Errors.Enqueue(msg);
                        onFailed?.Invoke(msg);
                    }
                }
                finally
                {
                    _connected = false;
                }
            }, ct);
        }

        public void EnqueueText(string json)
        {
            if (_disposed || string.IsNullOrEmpty(json)) return;
            // Prevent latency snowballing if network stalls: drop stale snapshot packets once queue backs up
            if (_outbox.Count >= 12 &&
                (json.IndexOf("\"op\":\"world_snap\"", StringComparison.Ordinal) >= 0 ||
                 json.IndexOf("\"op\":\"hero_state\"", StringComparison.Ordinal) >= 0))
            {
                return;
            }
            _outbox.Enqueue(Encoding.UTF8.GetBytes(json));
            try { _sendSignal.Release(); } catch { }
        }

        private async Task SendLoopAsync(ClientWebSocket ws, CancellationToken ct)
        {
            try
            {
                while (!ct.IsCancellationRequested && ws.State == WebSocketState.Open)
                {
                    await _sendSignal.WaitAsync(ct).ConfigureAwait(false);
                    while (_outbox.TryDequeue(out byte[] payload))
                    {
                        if (ct.IsCancellationRequested || ws.State != WebSocketState.Open) return;
                        await ws.SendAsync(new ArraySegment<byte>(payload), WebSocketMessageType.Text, true, ct).ConfigureAwait(false);
                    }
                }
            }
            catch (Exception ex)
            {
                if (!ct.IsCancellationRequested)
                    Errors.Enqueue("Mất kết nối gửi Relay: " + ex.Message);
            }
        }

        private async Task ReceiveLoopAsync(ClientWebSocket ws, CancellationToken ct)
        {
            byte[] buf = new byte[16384];
            var ms = new MemoryStream(16384);
            try
            {
                while (!ct.IsCancellationRequested && ws.State == WebSocketState.Open)
                {
                    ms.SetLength(0);
                    WebSocketReceiveResult res;
                    do
                    {
                        res = await ws.ReceiveAsync(new ArraySegment<byte>(buf), ct).ConfigureAwait(false);
                        if (res.MessageType == WebSocketMessageType.Close)
                        {
                            Errors.Enqueue("Relay đã đóng kết nối.");
                            return;
                        }
                        if (res.Count > 0)
                            ms.Write(buf, 0, res.Count);
                    }
                    while (!res.EndOfMessage && ms.Length < 262144);

                    if (res.MessageType == WebSocketMessageType.Text && ms.Length > 0)
                    {
                        string text = Encoding.UTF8.GetString(ms.GetBuffer(), 0, (int)ms.Length);
                        Inbox.Enqueue(text);
                    }
                }
            }
            catch (Exception ex)
            {
                if (!ct.IsCancellationRequested)
                    Errors.Enqueue("Mất kết nối Relay: " + ex.Message);
            }
            finally
            {
                ms.Dispose();
            }
        }

        public void Close()
        {
            _connected = false;
            var cts = _cts;
            _cts = null;
            if (cts != null)
            {
                try { cts.Cancel(); } catch { }
            }

            var ws = _ws;
            _ws = null;
            if (ws != null)
            {
                try
                {
                    if (ws.State == WebSocketState.Open)
                    {
                        using (var closeCts = new CancellationTokenSource(300))
                            ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "bye", closeCts.Token).Wait(300);
                    }
                }
                catch { }
                try { ws.Dispose(); } catch { }
            }

            if (cts != null)
            {
                try { cts.Dispose(); } catch { }
            }

            while (_outbox.TryDequeue(out _)) { }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Close();
            try { _sendSignal.Dispose(); } catch { }
        }
    }
}
