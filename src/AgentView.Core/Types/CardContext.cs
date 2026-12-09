using System;
using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>
/// Settings and runtime facts <c>SessionCards.Build</c> needs beyond the model. Decision deadlines are keyed
/// <c>sid|aid</c> (aid empty for the main unit). <c>Text</c> looks up display strings; without it keys come back as they are.
/// </summary>
public sealed record CardContext(BarScope Scope, LabelSource Label, IReadOnlySet<string> TuckedKeys, bool OnboardingCard,
                                 int UnresolvedIssues, BadgesConfig Badges, IReadOnlyDictionary<string, long>? DecisionDeadlines,
                                 double AvailableHeight = double.PositiveInfinity, IReadOnlySet<string>? ExpandedSids = null,
                                 bool Locked = false, Func<string, string>? Text = null);
