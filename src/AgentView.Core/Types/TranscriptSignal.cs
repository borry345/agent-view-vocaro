namespace AgentView.Core.Types;

/// <summary>A transcript signal. Ref is the tool_use id for AskOpen/AskClose; Interrupted/Denied carry no value (K7).</summary>
public sealed record TranscriptSignal(string Sid, string? Aid, long Ts, SignalKind Kind, string? Ref);
