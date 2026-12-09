using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>One rights holder group and the characters it covers.</summary>
public sealed record CreditGroup(string Id, IReadOnlyList<string> Characters, string Text);
