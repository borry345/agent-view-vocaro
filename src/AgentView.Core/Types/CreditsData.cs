using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>credits.json: unofficial notice, rights holder groups and footer.</summary>
public sealed record CreditsData(int SchemaVersion, CreditNotice Notice, IReadOnlyList<CreditGroup> Groups, string Footer);
