namespace AgentView.Core.Types;

/// <summary>One furniture row (F7).</summary>
public sealed record FurnitureDef(string Id, string NameKey, string Kind, string Slot, long Price, int Comfort,
                                  string? Pose, string Use, string Sprite);
