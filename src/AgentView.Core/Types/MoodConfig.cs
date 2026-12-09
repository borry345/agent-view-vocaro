using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>mood.json: boredom gauge numbers (F8).</summary>
public sealed record MoodConfig(int SchemaVersion, double Initial, IReadOnlyList<double> Range, MoodBands Bands,
                                double RisePerSimHour, double FallPerSimHour, double ComfortEffect,
                                double OffDutyBonus, double SnackGain, MoodMultipliers AffectionMultiplier);
