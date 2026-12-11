using System.Text.Json.Serialization;

namespace AgentView.Hook;

/// <summary>Source generated serializer for HookRecord (AOT friendly, no reflection). Null values keep their keys.</summary>
[JsonSourceGenerationOptions(DefaultIgnoreCondition = JsonIgnoreCondition.Never)]
[JsonSerializable(typeof(HookRecord))]
[JsonSerializable(typeof(AskRecord))]
internal sealed partial class HookJsonContext : JsonSerializerContext
{
}
