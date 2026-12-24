namespace AgentView.Core.Types;

/// <summary>All 21 content data files after schema and cross validation.</summary>
public sealed record GameData(CharactersData Characters, StringTable Strings, DialogueData Dialogue,
                              ChatterConfig Chatter, ChronicleConfig Chronicle, EconomyConfig Economy,
                              DormConfig Dorm, FurnitureData Furniture, ItemsData Items, MoodConfig Mood,
                              AffectionConfig Affection, InteractionsConfig Interactions, TimingConfig Timing,
                              HookMappingConfig HookMapping, PosesConfig Poses, UiConfig Ui, CreditsData Credits, BadgesConfig Badges, DesktopConfig Desktop,
                              BehaviorsConfig Behaviors, EmotesConfig Emotes);
