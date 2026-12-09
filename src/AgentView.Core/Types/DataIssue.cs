namespace AgentView.Core.Types;

/// <summary>A rejected user data file: file name, first error path (JSON pointer) and the peer file of a cross check.</summary>
public sealed record DataIssue(string FileName, string FirstErrorPath, string? PeerFileName);
