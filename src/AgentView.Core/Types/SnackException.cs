using System;

namespace AgentView.Core.Types;

/// <summary>A character x item pair that ignores streak and refusal.</summary>
public sealed record SnackException(string CharId, string ItemId);
