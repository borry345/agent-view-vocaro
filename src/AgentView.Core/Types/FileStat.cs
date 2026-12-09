namespace AgentView.Core.Types;

/// <summary>File length and last write time in ns since the Unix epoch.</summary>
public sealed record FileStat(long Length, long MtimeNs);
