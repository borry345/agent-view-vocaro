using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>Event file cursor: plan 1 {File, Offset} when Offsets is null, plan 2 {Date, Offsets} otherwise.</summary>
public sealed record EventCursor(string? File, long Offset, string? Date, IReadOnlyDictionary<string, long>? Offsets);
