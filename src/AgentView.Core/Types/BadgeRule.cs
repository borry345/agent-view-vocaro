namespace AgentView.Core.Types;

/// <summary>One badge rule: the first matching rule gives the icon key and its placeholder glyph.</summary>
public sealed record BadgeRule(BadgeWhen When, string Icon, string Placeholder);
