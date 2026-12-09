namespace AgentView.Core.Types;

/// <summary>Pet becomes special from the SpecialAt-th action in a window.</summary>
public sealed record PetRule(int SpecialAt);
