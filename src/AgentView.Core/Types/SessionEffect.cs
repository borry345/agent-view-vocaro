namespace AgentView.Core.Types;

/// <summary>A timed effect of one session card, runtime only (F13 complete effect).</summary>
public sealed record SessionEffect(string Sid, CardEffect Effect);
