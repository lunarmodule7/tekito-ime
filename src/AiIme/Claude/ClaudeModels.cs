using System.Text.Json.Serialization;

namespace AiIme.Claude;

internal sealed class ClaudeRequest
{
    [JsonPropertyName("model")] public string Model { get; set; } = "";
    [JsonPropertyName("max_tokens")] public int MaxTokens { get; set; } = 1024;
    [JsonPropertyName("system")] public string System { get; set; } = "";
    [JsonPropertyName("messages")] public List<ClaudeApiMessage> Messages { get; set; } = [];
    [JsonPropertyName("stream")] public bool Stream { get; set; }
}

internal sealed class ClaudeApiMessage
{
    [JsonPropertyName("role")] public string Role { get; set; } = "";
    [JsonPropertyName("content")] public string Content { get; set; } = "";
}
