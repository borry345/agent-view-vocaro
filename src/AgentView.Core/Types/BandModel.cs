using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>
/// Snapshot the UI (I5) draws. Optional members appended for drawing: Characters = per roster character display state
/// (orphans excluded); Furniture = saved furniture without orphans; Items = snack stock; Subtitles = rendered subtitle lines
/// currently shown; Chat = current chatter line; LastReaction (+ LastReactionCharId) = last interaction reaction;
/// GameDay = displayed game day; RecentlyClosed = sessions still shown with the off-duty overlay;
/// RecruitCandidates = pool characters that can be recruited now (Roster.Candidates); Effects = timed card effects (runtime);
/// OnLeave = characters on leave; AskContents = latest AskUserQuestion content per unit (key sid|aid, runtime);
/// SessionTokens = live token sum per open session (runtime); HookSilence = R46 verdict.
/// </summary>
public sealed record BandModel(long Balance, int DormGrade, int Comfort, IReadOnlyList<RosterEntry> Roster,
                               IReadOnlyList<SessionView> Sessions, IReadOnlyList<Assignment> Assignments,
                               IReadOnlyList<string> FavoriteOrder, string SortKey,
                               int? UpgradeToGrade, long? UpgradeDoneAtMs,
                               IReadOnlyList<CharacterView>? Characters = null, IReadOnlyList<FurnitureView>? Furniture = null,
                               IReadOnlyDictionary<string, long>? Items = null, IReadOnlyList<string>? Subtitles = null,
                               ChatLine? Chat = null, Reaction? LastReaction = null, string? LastReactionCharId = null,
                               long GameDay = 1, IReadOnlyList<ClosedSessionView>? RecentlyClosed = null,
                               IReadOnlyList<string>? RecruitCandidates = null,
                               IReadOnlyList<SessionEffect>? Effects = null, IReadOnlyList<string>? OnLeave = null,
                               IReadOnlyDictionary<string, AskContent>? AskContents = null,
                               IReadOnlyDictionary<string, long>? SessionTokens = null, HookSilenceView? HookSilence = null);
