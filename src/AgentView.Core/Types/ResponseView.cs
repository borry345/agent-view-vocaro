using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>State of the response window.</summary>
public enum ResponseState
{
    /// <summary>Waiting for the user.</summary>
    Live,

    /// <summary>The deadline passed; answer in the terminal.</summary>
    Expired,

    /// <summary>The unit is no longer calling.</summary>
    Handled,

    /// <summary>The session went off duty.</summary>
    OffDuty,
}

/// <summary>One button of the response window.</summary>
public sealed record ResponseButton(string Id, bool Enabled);

/// <summary>
/// Content of the response window (F22). Requester is the agent type of a subagent request, null with RequesterNumber for the
/// fallback "subagent n"; both are null for the main unit.
/// </summary>
public sealed record ResponseView(ResponseState State, string Name, bool NameIsNull, string? Folder, long StayMinutes, string SidShort, string Sid,
                                  long SessionTokens, string? Requester, int? RequesterNumber, string Kind, string? Tool, string? Summary,
                                  string? Question, IReadOnlyList<string> Options, IReadOnlyList<ResponseButton> Buttons, string? NoticeKey,
                                  long? DeadlineMs)
{
    /// <summary>The questions after the first one of the same AskUserQuestion call.</summary>
    public IReadOnlyList<AskQuestion> MoreQuestions { get; init; } = System.Array.Empty<AskQuestion>();
}
