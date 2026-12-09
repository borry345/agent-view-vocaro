namespace AgentView.Core.Types;

/// <summary>
/// One body placed on the band; OverflowCount greater than 0 marks the +N badge. Zone: 0 = the +N badge,
/// 1..N = floor zones, N+1 = the door (BodyLayout.DoorZone).
/// </summary>
public sealed record BodyPlacement(string? CharId, string? Sid, string? Aid, int UnitNumber, int Zone,
                                   string PoseKey, UnitState? State, int OverflowCount);
