using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace SelectTranslate.Translation;

internal sealed class ChatMessage
{
    public string Role { get; set; } = "";
    public string Content { get; set; } = "";
}

internal sealed class ChatRequest
{
    public string Model { get; set; } = "";
    public List<ChatMessage> Messages { get; set; } = new();
    public bool Stream { get; set; }
    public double Temperature { get; set; } = 0.2;

    [JsonPropertyName("max_tokens")]
    public int? MaxTokens { get; set; }
}

internal sealed class ChatChunk
{
    public List<ChatChoice>? Choices { get; set; }
    public ApiError? Error { get; set; }
}

internal sealed class ChatChoice
{
    public ChatDelta? Delta { get; set; }
    public ChatMessage? Message { get; set; }

    [JsonPropertyName("finish_reason")]
    public string? FinishReason { get; set; }
}

internal sealed class ChatDelta
{
    public string? Role { get; set; }
    public string? Content { get; set; }
}

internal sealed class ApiError
{
    public string? Message { get; set; }
    public string? Type { get; set; }
    public string? Code { get; set; }
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(ChatRequest))]
[JsonSerializable(typeof(ChatChunk))]
[JsonSerializable(typeof(ChatMessage))]
internal partial class TranslationJsonContext : JsonSerializerContext
{
}
