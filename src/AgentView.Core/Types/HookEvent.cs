namespace AgentView.Core.Types;

/// <summary>One R10 hook event line (parsed by Ingest.EventRecordParser).</summary>
public sealed record HookEvent(long Ts, string Ev, string Sid, string? Aid, string? Tool,
                               string? Cwd, string? Pm, string? Kind);
