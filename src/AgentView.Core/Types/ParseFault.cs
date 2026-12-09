namespace AgentView.Core.Types;

/// <summary>A readable file held a line that could not be parsed (F1 error flag).</summary>
public sealed record ParseFault(string Sid, string? Aid);
