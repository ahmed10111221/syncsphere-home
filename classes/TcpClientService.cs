using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace WinFormsApp2.classes
{
    public class TcpClientService
    {
        private static readonly Lazy<TcpClientService> _instance = new(() => new TcpClientService());
        public static TcpClientService Instance => _instance.Value;

        private TcpClient? _client;
        private NetworkStream? _stream;
        private CancellationTokenSource? _cts;
        private readonly SemaphoreSlim _sendLock = new(1, 1);

        public bool IsConnected => _client != null && _client.Connected;
        public string CurrentServerIP { get; private set; } = "127.0.0.1";
        public int CurrentPort { get; private set; } = 5000;

        public event Action<bool, string>? ConnectionStatusChanged;
        public event Action<NetworkMessage>? StructuredMessageReceived;
        public event Action<string>? MessageReceived;
        public event Action<string>? LogAdded;

        private TcpClientService() { }

        public async Task ConnectAsync(string ipAddress, int port)
        {
            if (IsConnected)
            {
                LogAdded?.Invoke("[Warning] Already connected to the server.");
                return;
            }

            if (string.IsNullOrWhiteSpace(ipAddress) || !IPAddress.TryParse(ipAddress.Trim(), out _))
                throw new ArgumentException("Please enter a valid IPv4 address (e.g., 127.0.0.1).");

            if (port < 1 || port > 65535)
                throw new ArgumentException("Port number must be between 1 and 65535.");

            try
            {
                CleanupResources();

                _client = new TcpClient();
                _cts = new CancellationTokenSource();
                CurrentServerIP = ipAddress.Trim();
                CurrentPort = port;

                LogAdded?.Invoke($"[Connecting] Connecting to {CurrentServerIP}:{CurrentPort}...");
                await _client.ConnectAsync(CurrentServerIP, CurrentPort);

                _stream = _client.GetStream();
                ConnectionStatusChanged?.Invoke(true, "Connected");
                LogAdded?.Invoke($"[Connected] Connected to {CurrentServerIP}:{CurrentPort}");

                // بدء استقبال الرسايل باستمرار في الخلفية
                _ = Task.Run(() => ReceiveLoopAsync(_cts.Token));
            }
            catch (SocketException ex)
            {
                CleanupResources();
                ConnectionStatusChanged?.Invoke(false, "Disconnected");
                LogAdded?.Invoke($"[Connection Failed] Server unreachable: {ex.Message}");
                throw;
            }
            catch (Exception ex)
            {
                CleanupResources();
                ConnectionStatusChanged?.Invoke(false, "Disconnected");
                LogAdded?.Invoke($"[Error] {ex.Message}");
                throw;
            }
        }

        public async Task SendAsync(NetworkMessage message)
        {
            if (message == null) return;
            await SendRawLineAsync(message.ToJsonLine());
        }

        public async Task SendRawLineAsync(string data)
        {
            if (!IsConnected || _stream == null)
                throw new InvalidOperationException("Cannot send data: Client is not connected to the server.");

            if (string.IsNullOrWhiteSpace(data))
                return;

            string framedData = data.EndsWith("\n") ? data : data + "\n";
            byte[] buffer = Encoding.UTF8.GetBytes(framedData);

            await _sendLock.WaitAsync();
            try
            {
                await _stream.WriteAsync(buffer, 0, buffer.Length);
                await _stream.FlushAsync();
                LogAdded?.Invoke($"[Sent] {framedData.Trim()}");
            }
            catch (IOException ex)
            {
                LogAdded?.Invoke($"[Network Error] Lost connection while sending: {ex.Message}");
                await DisconnectAsync("Connection lost");
                throw;
            }
            finally
            {
                _sendLock.Release();
            }
        }

        private async Task ReceiveLoopAsync(CancellationToken token)
        {
            byte[] buffer = new byte[4096];
            StringBuilder messageBuffer = new();

            try
            {
                while (!token.IsCancellationRequested && _stream != null && IsConnected)
                {
                    int bytesRead = await _stream.ReadAsync(buffer, 0, buffer.Length, token);

                    if (bytesRead == 0)
                    {
                        LogAdded?.Invoke("[Disconnected] Server closed the connection.");
                        break;
                    }

                    string chunk = Encoding.UTF8.GetString(buffer, 0, bytesRead);
                    messageBuffer.Append(chunk);

                    string accumulated = messageBuffer.ToString();
                    int newlineIndex;
                    while ((newlineIndex = accumulated.IndexOf('\n')) != -1)
                    {
                        string completeLine = accumulated.Substring(0, newlineIndex).Trim();
                        accumulated = accumulated.Substring(newlineIndex + 1);

                        if (!string.IsNullOrEmpty(completeLine))
                        {
                            await HandleIncomingLineAsync(completeLine);
                        }
                    }

                    messageBuffer.Clear();
                    messageBuffer.Append(accumulated);
                }
            }
            catch (OperationCanceledException)
            {
                // إيقاف طبيعي عند الضغط على Disconnect
            }
            catch (IOException ex)
            {
                LogAdded?.Invoke($"[Network Error] Server disconnected unexpectedly: {ex.Message}");
            }
            catch (Exception ex)
            {
                LogAdded?.Invoke($"[Receive Error] {ex.Message}");
            }
            finally
            {
                if (!token.IsCancellationRequested)
                {
                    CleanupResources();
                    ConnectionStatusChanged?.Invoke(false, "Disconnected");
                }
            }
        }

        private async Task HandleIncomingLineAsync(string rawLine)
        {
            var parsed = NetworkMessage.FromJson(rawLine);
            string msgType = parsed?.Type?.ToUpperInvariant() ?? "RAW";

            switch (msgType)
            {
                case "WELCOME":
                    LogAdded?.Invoke($"[Server Welcome] {parsed?.Message ?? parsed?.Content ?? rawLine}");
                    break;

                case "PING":
                    LogAdded?.Invoke("[Received] PING from server -> Sending PONG...");
                    await SendAsync(new NetworkMessage { Type = "PONG" });
                    break;

                case "BROADCAST":
                    LogAdded?.Invoke($"[Broadcast] {parsed?.Message ?? parsed?.Content ?? rawLine}");
                    break;

                case "ERROR":
                    LogAdded?.Invoke($"[Server Error] {parsed?.Message ?? parsed?.Content ?? rawLine}");
                    break;

                default:
                    LogAdded?.Invoke($"[Received - {msgType}] {rawLine}");
                    break;
            }

            MessageReceived?.Invoke(rawLine);
            if (parsed != null)
                StructuredMessageReceived?.Invoke(parsed);
        }

        public Task DisconnectAsync(string reason = "Disconnected by user")
        {
            try
            {
                _cts?.Cancel();
                CleanupResources();
                ConnectionStatusChanged?.Invoke(false, "Disconnected");
                LogAdded?.Invoke($"[Disconnected] {reason}.");
            }
            catch (Exception ex)
            {
                LogAdded?.Invoke($"[Cleanup Error] {ex.Message}");
            }

            return Task.CompletedTask;
        }

        private void CleanupResources()
        {
            try { _stream?.Close(); } catch { }
            try { _stream?.Dispose(); } catch { }
            try { _client?.Close(); } catch { }
            try { _client?.Dispose(); } catch { }

            _stream = null;
            _client = null;
        }
        public async Task ReconnectAsync()
        {
            LogAdded?.Invoke($"[Reconnecting] Attempting to reconnect to {CurrentServerIP}:{CurrentPort}...");
            await DisconnectAsync("Reconnecting");
            await Task.Delay(500);
            await ConnectAsync(CurrentServerIP, CurrentPort);
        }

    }
}