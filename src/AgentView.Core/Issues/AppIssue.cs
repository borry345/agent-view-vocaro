using System.Collections.Generic;

namespace AgentView.Core.Issues;

/// <summary>One entry of the issue ledger. SummaryArgs hold file names only (R12).</summary>
public sealed record AppIssue(string Id, AppIssueKind Kind, long RaisedAtMs, string SummaryKey,
                              IReadOnlyList<KeyValuePair<string, string>> SummaryArgs, IReadOnlyList<IssueAction> Actions,
                              bool Resolved, long? ResolvedAtMs);
