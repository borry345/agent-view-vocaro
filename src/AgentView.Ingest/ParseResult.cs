using AgentView.Core.Types;

namespace AgentView.Ingest;

/// <summary>Event is null when the line is unusable; SidIfBroken names the session of a line that is JSON but wrong (F1 error flag).</summary>
public sealed record ParseResult(HookEvent? Event, string? SidIfBroken);
