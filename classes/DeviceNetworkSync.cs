using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;

namespace WinFormsApp2.classes
{
    internal sealed record DeviceControlSendResult(bool Sent, string? WarningMessage);

    internal static class DeviceNetworkSync
    {
        private static readonly ConcurrentDictionary<string, int> _pendingRequests = new();
        private static bool _initialized;
        private static readonly object _initLock = new();

        public static event Action<int, bool>? DeviceUpdated;
        public static event Action<string>? CommandFailed;

        public static void EnsureInitialized()
        {
            if (_initialized) return;
            lock (_initLock)
            {
                if (_initialized) return;
                TcpClientService.Instance.StructuredMessageReceived += OnStructuredMessageReceived;
                _initialized = true;
            }
        }

        public static async Task<DeviceControlSendResult> SendDeviceControlAsync(int deviceId, bool isOn)
        {
            EnsureInitialized();

            if (!TcpClientService.Instance.IsConnected)
            {
                return new DeviceControlSendResult(
                    false,
                    "Saved locally, but server is offline (DEVICE_CONTROL not sent).");
            }

            string requestId = Guid.NewGuid().ToString("N");
            string stateText = isOn ? "ON" : "OFF";

            var message = new NetworkMessage
            {
                Type = "DEVICE_CONTROL",
                RequestId = requestId,
                DeviceId = deviceId,
                Action = stateText,
                Status = stateText
            };

            try
            {
                _pendingRequests[requestId] = deviceId;
                await TcpClientService.Instance.SendAsync(message);
                return new DeviceControlSendResult(true, null);
            }
            catch (Exception ex)
            {
                _pendingRequests.TryRemove(requestId, out _);
                return new DeviceControlSendResult(
                    false,
                    $"Saved locally, but failed to send command to server: {ex.Message}");
            }
        }

        private static void OnStructuredMessageReceived(NetworkMessage msg)
        {
            if (msg == null || string.IsNullOrWhiteSpace(msg.Type))
                return;

            string type = msg.Type.Trim().ToUpperInvariant();

            if (!string.IsNullOrWhiteSpace(msg.RequestId))
                _pendingRequests.TryRemove(msg.RequestId, out _);

            if (msg.Success == false && (type == "DEVICE_CONTROL" || type == "DEVICE_UPDATE" || type == "ERROR"))
            {
                string errorText = msg.Message ?? msg.Content ?? "Server rejected the device command.";
                CommandFailed?.Invoke(errorText);
                return;
            }

            if (type != "DEVICE_UPDATE" || msg.DeviceId is not int deviceId || deviceId <= 0)
                return;

            string? rawState = msg.Status ?? msg.Action ?? msg.Content;
            if (!TryParsePowerState(rawState, out bool isOn))
                return;

            try
            {
                if (UserSession.UserID > 0)
                    DeviceRepository.SyncPowerFromNetwork(deviceId, isOn);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Network sync DB error for DeviceID={deviceId}: {ex.Message}");
            }

            DeviceUpdated?.Invoke(deviceId, isOn);
        }

        private static bool TryParsePowerState(string? raw, out bool isOn)
        {
            isOn = false;
            if (string.IsNullOrWhiteSpace(raw))
                return false;

            switch (raw.Trim().ToUpperInvariant())
            {
                case "ON":
                case "TRUE":
                case "1":
                case "TURN_ON":
                    isOn = true;
                    return true;

                case "OFF":
                case "FALSE":
                case "0":
                case "TURN_OFF":
                    isOn = false;
                    return true;

                default:
                    return false;
            }
        }
    }
}
