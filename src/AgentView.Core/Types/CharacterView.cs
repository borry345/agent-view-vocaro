namespace AgentView.Core.Types;

/// <summary>Display state of one roster character for the UI (mood band, affection stage, MAX flag, xp).</summary>
public sealed record CharacterView(string CharId, string DisplayName, string SkinId, double Mood, MoodBand MoodBand,
                                   double Affection, int Stage, bool AffectionMax, double Xp);
