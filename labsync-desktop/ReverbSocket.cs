using System;
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace labsync_desktop
{
    /// <summary>
    /// Minimal Pusher-protocol WebSocket client for Laravel Reverb.
    /// Connects to ws://host:port/app/{key}, subscribes to a channel and
    /// dispatches incoming events to registered handlers.
    /// </summary>
    public class ReverbSocket : IDisposable
    {
        private readonly string _url;
        private ClientWebSocket _socket;
        private CancellationTokenSource _cts;
        private Task _receiveLoop;
        private string _socketId;
        private readonly ConcurrentDictionary<string, Action<JObject>> _handlers = new ConcurrentDictionary<string, Action<JObject>>();

        public event Action Connected;
        public event Action Disconnected;
        public event Action<string> Error;

        public string SocketId => _socketId;

        public bool IsConnected => _socket != null && _socket.State == WebSocketState.Open && !string.IsNullOrEmpty(_socketId);

        public ReverbSocket(string url)
        {
            _url = url;
        }

        public async Task ConnectAsync(string channel, CancellationToken cancellationToken = default)
        {
            await DisconnectAsync();
            _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _socket = new ClientWebSocket();

            try
            {
                await _socket.ConnectAsync(new Uri(_url), _cts.Token);
            }
            catch (Exception ex)
            {
                Error?.Invoke(ex.Message);
                throw;
            }

            _receiveLoop = Task.Run(() => ReceiveLoopAsync(channel, _cts.Token), CancellationToken.None);
        }

        public void On(string eventName, Action<JObject> handler)
        {
            _handlers[eventName] = handler;
        }

        private async Task ReceiveLoopAsync(string channel, CancellationToken token)
        {
            var buffer = new byte[8192];
            var sb = new StringBuilder();

            try
            {
                while (!token.IsCancellationRequested && _socket.State == WebSocketState.Open)
                {
                    sb.Clear();
                    WebSocketReceiveResult result;

                    do
                    {
                        var segment = new ArraySegment<byte>(buffer);
                        result = await _socket.ReceiveAsync(segment, token);
                        if (result.MessageType == WebSocketMessageType.Close)
                        {
                            _socketId = null;
                            Disconnected?.Invoke();
                            return;
                        }
                        if (result.MessageType == WebSocketMessageType.Text)
                        {
                            sb.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
                        }
                    }
                    while (!result.EndOfMessage);

                    HandleMessage(sb.ToString(), channel);
                }
            }
            catch (OperationCanceledException)
            {
                // Expected on shutdown.
            }
            catch (Exception ex)
            {
                _socketId = null;
                Error?.Invoke(ex.Message);
                Disconnected?.Invoke();
            }
        }

        private void HandleMessage(string raw, string channel)
        {
            JObject message;
            try
            {
                message = JObject.Parse(raw);
            }
            catch
            {
                return;
            }

            var eventName = message["event"]?.ToString();
            switch (eventName)
            {
                case "pusher:connection_established":
                    _socketId = GetData(message)["socket_id"]?.ToString();
                    Connected?.Invoke();
                    SendSubscribe(channel);
                    break;

                case "pusher:subscription_succeeded":
                    // Channel subscribed; no further action required for public channels.
                    break;

                case "pusher:ping":
                    Send(new JObject { ["event"] = "pusher:pong" });
                    break;

                default:
                    if (eventName != null && _handlers.TryGetValue(eventName, out var handler))
                    {
                        try
                        {
                            handler(GetData(message));
                        }
                        catch (Exception ex)
                        {
                            Error?.Invoke(ex.Message);
                        }
                    }
                    break;
            }
        }

        // Pusher sends the event payload in the "data" field, which can be either a
        // JSON object or a JSON-encoded string. Normalize both to a JObject.
        private static JObject GetData(JObject message)
        {
            var token = message["data"];
            if (token is JObject obj)
            {
                return obj;
            }

            if (token is JValue value && value.Type == JTokenType.String)
            {
                var raw = value.Value<string>();
                if (!string.IsNullOrEmpty(raw))
                {
                    try
                    {
                        return JObject.Parse(raw);
                    }
                    catch
                    {
                        // Fall through to an empty object.
                    }
                }
            }

            return new JObject();
        }

        private void SendSubscribe(string channel)
        {
            Send(new JObject
            {
                ["event"] = "pusher:subscribe",
                ["data"] = new JObject { ["channel"] = channel },
            });
        }

        private void Send(JObject payload)
        {
            if (_socket == null || _socket.State != WebSocketState.Open)
            {
                return;
            }

            var bytes = Encoding.UTF8.GetBytes(payload.ToString(Formatting.None));
            _socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None).GetAwaiter().GetResult();
        }

        public async Task DisconnectAsync()
        {
            _socketId = null;
            if (_socket != null)
            {
                try
                {
                    if (_socket.State == WebSocketState.Open)
                    {
                        await _socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "closing", CancellationToken.None);
                    }
                }
                catch
                {
                    // Ignore close errors.
                }
                finally
                {
                    _socket.Dispose();
                    _socket = null;
                }
            }

            if (_cts != null)
            {
                _cts.Cancel();
                _cts.Dispose();
                _cts = null;
            }
        }

        public void Dispose()
        {
            DisconnectAsync().GetAwaiter().GetResult();
        }
    }
}