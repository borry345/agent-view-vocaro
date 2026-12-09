using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>One card of the summary bar (F13).</summary>
public sealed record SessionCard(CardKind Kind, string? Sid, string? CharId, bool IsNull, UnitState? State, long StateSinceMs,
                                 string BadgeKey, string Label, string? FolderLabel, int? HostPid, bool Calling, bool Translucent,
                                 CardEffect? Effect, IReadOnlyList<SubagentRow> Rows, PortraitRef Portrait,
                                 long? DecisionDeadlineMs = null, string? CallAid = null, long? CallSinceMs = null);
