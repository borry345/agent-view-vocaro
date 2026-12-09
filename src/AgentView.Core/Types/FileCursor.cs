namespace AgentView.Core.Types;

/// <summary>Byte cursor of one transcript file (save: offset/size/mtime_ns).</summary>
public sealed record FileCursor(long Offset, long Size, long MtimeNs);
