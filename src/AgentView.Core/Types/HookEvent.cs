using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>
/// One R10 hook event line (parsed by Ingest.EventRecordParser). The v2 values are null on v1 lines; AgentType "" (an internal
/// agent) differs from null (no such field). Process and title values are runtime only: never saved or logged (F15).
/// </summary>
public sealed record HookEvent(long Ts, string Ev, string Sid, string? Aid, string? Tool,
                               string? Cwd, string? Pm, string? Kind,
                               int? HostPid = null, IReadOnlyList<AncestorRef>? Ancestors = null,
                               string? AgentType = null, string? SessionTitle = null, int? BgSubagents = null);
