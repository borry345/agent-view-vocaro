namespace AgentView.Core.Types;

/// <summary>Summary of one catch-up run (provisional shape).</summary>
public sealed record CatchupReport(int EventsReplayed, int SignalsReplayed, long CurrencyCredited,
                                   int SessionsClosed, int AbsenceSessionCount);
