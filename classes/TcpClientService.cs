using System;
using System.Collections.Generic;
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
        private Task? _receiveLoopTask;

        private readonly HashSet<CancellationTokenSource> _pendingConnectCts = new();
        private readonly SemaphoreSlim _connectionLock = new(1, 1);
        private readonly SemaphoreSlim _sendLock = new(1, 1);
        private readonly object _pendingCtsSync = new();

        public bool IsConnected => _client != null && _client.Connected;
        public string CurrentServerIP { get; private set; } = "127.0.0.1";
        public int CurrentPort { get; private set; } = 5000;

        public event Action<bool, string>? ConnectionStatusChanged;
        public event Action<NetworkMessage>? StructuredMessageReceived;
        public event Action<string>? MessageReceived;
        public event Action<string>? LogAdded;

        private TcpClientService() { }

        public Task ConnectAsync(string ipAddress, int port)
            => ConnectAsync(ipAddress, port, CancellationToken.None);

        public async Task ConnectAsync(string ipAddress, int port, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(ipAddress) || !IPAddress.TryParse(ipAddress.Trim(), out _))
                throw new ArgumentException("Please enter a valid IPv4 address (e.g., 127.0.0.1).");

            if (port < 1 || port > 65535)
                throw new ArgumentException("Port number must be between 1 and 65535.");

            using CancellationTokenSource attemptCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            RegisterPendingConnectCts(attemptCts);

            bool lockAcquired = false;
            TcpClient? ownedClient = null;
            NetworkStream? ownedStream = null;
            CancellationTokenSource? ownedReceiveCts = null;

            try
            {
                await _connectionLock.WaitAsync(attemptCts.Token);
                lockAcquired = true;

                // فحص الإلغاء فور الحصول على القفل وقبل لمس أي موارد
                attemptCts.Token.ThrowIfCancellationRequested();

                if (IsConnected)
                {
                    LogAdded?.Invoke("[Warning] Already connected to the server.");
                    return;
                }

                await CleanupConnectionInternalAsync();

                ownedClient = new TcpClient();
                ownedReceiveCts = new CancellationTokenSource();

                string targetIp = ipAddress.Trim();
                CurrentServerIP = targetIp;
                CurrentPort = port;

                LogAdded?.Invoke($"[Connecting] Connecting to {targetIp}:{port}...");
                await ownedClient.ConnectAsync(targetIp, port, attemptCts.Token);

                attemptCts.Token.ThrowIfCancellationRequested();

                ownedStream = ownedClient.GetStream();

                // نقل ملكية الاتصال للحقول المشتركة فقط بعد نجاح الاتصال بالكامل تحت حماية القفل
                _client = ownedClient;
                _stream = ownedStream;
                _cts = ownedReceiveCts;

                ConnectionStatusChanged?.Invoke(true, "Connected");
                LogAdded?.Invoke($"[Connected] Connected to {targetIp}:{port}");

                TcpClient loopClient = ownedClient;
                NetworkStream loopStream = ownedStream;
                CancellationToken loopToken = ownedReceiveCts.Token;

                // تم نقل الملكية بنجاح فلا يتم التخلص منها في بلوك الفشل المحلي
                ownedClient = null;
                ownedStream = null;
                ownedReceiveCts = null;

                _receiveLoopTask = Task.Run(() => ReceiveLoopAsync(loopClient, loopStream, loopToken));
            }
            catch (OperationCanceledException)
            {
                // تنظيف الموارد المحلية الخاصة بهذه المحاولة فقط بدون لمس أي اتصال آخر
                DisposeLocalAttemptResources(ownedClient, ownedStream, ownedReceiveCts);

                if (lockAcquired)
                {
                    await CleanupConnectionInternalAsync();
                    ConnectionStatusChanged?.Invoke(false, "Disconnected");
                }

                LogAdded?.Invoke("[Cancelled] Connection attempt was cancelled.");
                throw;
            }
            catch (SocketException ex)
            {
                DisposeLocalAttemptResources(ownedClient, ownedStream, ownedReceiveCts);

                if (lockAcquired)
                {
                    await CleanupConnectionInternalAsync();
                    ConnectionStatusChanged?.Invoke(false, "Disconnected");
                }

                LogAdded?.Invoke($"[Connection Failed] Server unreachable: {ex.Message}");
                throw;
            }
            catch (Exception ex)
            {
                DisposeLocalAttemptResources(ownedClient, ownedStream, ownedReceiveCts);

                if (lockAcquired)
                {
                    await CleanupConnectionInternalAsync();
                    ConnectionStatusChanged?.Invoke(false, "Disconnected");
                }

                LogAdded?.Invoke($"[Error] {ex.Message}");
                throw;
            }
            finally
            {
                UnregisterPendingConnectCts(attemptCts);

                if (lockAcquired)
                    _connectionLock.Release();
            }
        }

        public async Task SendAsync(NetworkMessage message)
        {
            if (message == null) return;
            await SendRawLineAsync(message.ToJsonLine());
        }

        public async Task SendRawLineAsync(string data)
        {
            NetworkStream? stream = _stream;
            if (!IsConnected || stream == null)
                throw new InvalidOperationException("Cannot send data: Client is not connected to the server.");

            if (string.IsNullOrWhiteSpace(data))
                return;

            string framedData = data.EndsWith("\n") ? data : data + "\n";
            byte[] buffer = Encoding.UTF8.GetBytes(framedData);

            await _sendLock.WaitAsync();
            try
            {
                stream = _stream;
                if (!IsConnected || stream == null)
                    throw new InvalidOperationException("Cannot send data: Client is not connected to the server.");

                await stream.WriteAsync(buffer, 0, buffer.Length);
                await stream.FlushAsync();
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

        private async Task ReceiveLoopAsync(TcpClient ownedClient, NetworkStream ownedStream, CancellationToken token)
        {
            byte[] buffer = new byte[4096];
            char[] charBuffer = new char[4096];
            Decoder utf8Decoder = Encoding.UTF8.GetDecoder();
            StringBuilder messageBuffer = new();

            try
            {
                while (!token.IsCancellationRequested && ownedClient.Connected)
                {
                    int bytesRead = await ownedStream.ReadAsync(buffer, 0, buffer.Length, token);

                    if (bytesRead == 0)
                    {
                        int trailingChars = utf8Decoder.GetChars(Array.Empty<byte>(), 0, 0, charBuffer, 0, flush: true);
                        if (trailingChars > 0)
                            messageBuffer.Append(charBuffer, 0, trailingChars);

                        LogAdded?.Invoke("[Disconnected] Server closed the connection.");
                        break;
                    }

                    int charsDecoded = utf8Decoder.GetChars(buffer, 0, bytesRead, charBuffer, 0, flush: false);
                    if (charsDecoded > 0)
                    {
                        messageBuffer.Append(charBuffer, 0, charsDecoded);
                    }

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
                // إيقاف طبيعي عند الضغط على Disconnect أو إغلاق التطبيق
            }
            catch (ObjectDisposedException)
            {
                // تم إغلاق الـ Stream أثناء التنظيف
            }
            catch (IOException ex)
            {
                if (!token.IsCancellationRequested)
                    LogAdded?.Invoke($"[Network Error] Server disconnected unexpectedly: {ex.Message}");
            }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested)
                    LogAdded?.Invoke($"[Receive Error] {ex.Message}");
            }
            finally
            {
                if (!token.IsCancellationRequested)
                {
                    await _connectionLock.WaitAsync();
                    try
                    {
                        // تنظيف الحالة المشتركة فقط إذا كان هذا اللوب ما زال يملك الاتصال النشط الحالي
                        if (!token.IsCancellationRequested && ReferenceEquals(_client, ownedClient))
                        {
                            CleanupSocketsOnly();
                            DisposeReceiveCts();
                            _receiveLoopTask = null;
                            ConnectionStatusChanged?.Invoke(false, "Disconnected");
                        }
                    }
                    finally
                    {
                        _connectionLock.Release();
                    }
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

        public async Task DisconnectAsync(string reason = "Disconnected by user")
        {
            CancelAllPendingConnectAttempts();

            await _connectionLock.WaitAsync();
            try
            {
                await CleanupConnectionInternalAsync();
                ConnectionStatusChanged?.Invoke(false, "Disconnected");
                LogAdded?.Invoke($"[Disconnected] {reason}.");
            }
            catch (Exception ex)
            {
                LogAdded?.Invoke($"[Cleanup Error] {ex.Message}");
            }
            finally
            {
                _connectionLock.Release();
            }
        }

        public async Task ReconnectAsync()
        {
            LogAdded?.Invoke($"[Reconnecting] Attempting to reconnect to {CurrentServerIP}:{CurrentPort}...");
            await DisconnectAsync("Reconnecting");
            await Task.Delay(500);
            await ConnectAsync(CurrentServerIP, CurrentPort);
        }

        private void RegisterPendingConnectCts(CancellationTokenSource cts)
        {
            lock (_pendingCtsSync)
            {
                _pendingConnectCts.Add(cts);
            }
        }

        private void UnregisterPendingConnectCts(CancellationTokenSource cts)
        {
            lock (_pendingCtsSync)
            {
                _pendingConnectCts.Remove(cts);
            }
        }

        private void CancelAllPendingConnectAttempts()
        {
            CancellationTokenSource[] pending;
            lock (_pendingCtsSync)
            {
                pending = new CancellationTokenSource[_pendingConnectCts.Count];
                _pendingConnectCts.CopyTo(pending);
            }

            foreach (var cts in pending)
            {
                try { cts.Cancel(); } catch { }
            }
        }

        private static void DisposeLocalAttemptResources(
            TcpClient? client,
            NetworkStream? stream,
            CancellationTokenSource? cts)
        {
            try { stream?.Close(); } catch { }
            try { stream?.Dispose(); } catch { }
            try { client?.Close(); } catch { }
            try { client?.Dispose(); } catch { }
            try { cts?.Dispose(); } catch { }
        }

        private async Task CleanupConnectionInternalAsync()
        {
            try { _cts?.Cancel(); } catch { }

            CleanupSocketsOnly();

            Task? loopTask = _receiveLoopTask;
            _receiveLoopTask = null;

            if (loopTask != null && Task.CurrentId != loopTask.Id)
            {
                try
                {
                    await loopTask.WaitAsync(TimeSpan.FromSeconds(2));
                }
                catch { }
            }

            DisposeReceiveCts();
        }

        private void CleanupSocketsOnly()
        {
            try { _stream?.Close(); } catch { }
            try { _stream?.Dispose(); } catch { }
            try { _client?.Close(); } catch { }
            try { _client?.Dispose(); } catch { }

            _stream = null;
            _client = null;
        }

        private void DisposeReceiveCts()
        {
            try { _cts?.Dispose(); } catch { }
            _cts = null;
        }
    }
}