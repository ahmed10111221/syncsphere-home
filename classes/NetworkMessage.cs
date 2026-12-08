using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WinFormsApp2.classes
{
    public class NetworkMessage
    {
        [JsonPropertyName("type")]
        public string Type { get; set; } = "MESSAGE";

        [JsonPropertyName("requestId")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? RequestId { get; set; }

        [JsonPropertyName("deviceId")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? DeviceId { get; set; }

        [JsonPropertyName("action")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Action { get; set; }

        [JsonPropertyName("status")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Status { get; set; }

        [JsonPropertyName("success")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? Success { get; set; }

        [JsonPropertyName("message")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Message { get; set; }

        [JsonPropertyName("content")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Content { get; set; }

        public string ToJsonLine()
        {
            return JsonSerializer.Serialize(this) + "\n";
        }

        public static NetworkMessage? FromJson(string jsonLine)
        {
            if (string.IsNullOrWhiteSpace(jsonLine))
                return null;

            try
            {
                return JsonSerializer.Deserialize<NetworkMessage>(jsonLine.Trim());
            }
            catch
            {
                return new NetworkMessage { Type = "RAW", Content = jsonLine.Trim() };
            }
        }
    }
}
