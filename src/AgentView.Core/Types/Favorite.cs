namespace AgentView.Core.Types;

/// <summary>Save favorites entry, most recent first (R18).</summary>
public sealed record Favorite(string CharId, long AtMs);
