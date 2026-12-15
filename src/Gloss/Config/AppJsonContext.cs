using System.Collections.Generic;
using System.Text.Json.Serialization;
using Gloss.Translation;

namespace Gloss.Config;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    WriteIndented = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(AppConfig))]
[JsonSerializable(typeof(List<CacheItem>))]
internal partial class AppJsonContext : JsonSerializerContext
{
}
