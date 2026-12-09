namespace AgentView.Core.Types;

/// <summary>Data defaults written into a migrated or new save (ui.json band.*_default).</summary>
public sealed record SaveDefaults(string BarScope = "sessions_only", string LabelSource = "title", bool Tooltip = true);
