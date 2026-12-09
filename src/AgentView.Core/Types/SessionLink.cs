namespace AgentView.Core.Types;

/// <summary>Save session_links value (R18).</summary>
public sealed record SessionLink(string CharId, int AssignSeq, long AssignedAt, long? CutAt,
                                 bool StartRecorded, bool FirstWaitRecorded, string CwdKey);
