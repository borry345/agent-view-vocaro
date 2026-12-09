using System.Text.Json.Serialization;

namespace AgentView.Hook;

/// <summary>
/// R10 event line written by the hook exe. Intentionally duplicates Core.Types.HookEvent because the hook project has no
/// references (R10); HookRecordContractTests keeps the two shapes identical.
/// </summary>
internal sealed record HookRecord(
    [property: JsonPropertyName("v")] int V,
    [property: JsonPropertyName("ts")] long Ts,
    [property: JsonPropertyName("ev")] string Ev,
    [property: JsonPropertyName("sid")] string Sid,
    [property: JsonPropertyName("aid")] string? Aid,
    [property: JsonPropertyName("tool")] string? Tool,
    [property: JsonPropertyName("cwd")] string? Cwd,
    [property: JsonPropertyName("pm")] string? Pm,
    [property: JsonPropertyName("kind")] string? Kind,
    [property: JsonPropertyName("host_pid")] int? HostPid,
    [property: JsonPropertyName("ancestors")] long?[][]? Ancestors,
    [property: JsonPropertyName("agent_type")] string? AgentType,
    [property: JsonPropertyName("session_title")] string? SessionTitle,
    [property: JsonPropertyName("bg_subagents")] int? BgSubagents);
