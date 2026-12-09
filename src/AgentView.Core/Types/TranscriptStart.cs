namespace AgentView.Core.Types;

/// <summary>First timestamped record of a main transcript read from its beginning (R46 handshake).</summary>
public sealed record TranscriptStart(string Sid, long FirstRecordTs);
