namespace AgentView.Core.Types;

/// <summary>Sizes of the vertical summary bar in DIU (F13).</summary>
public sealed record BandLayoutConfig(double CardWidth, double CardHeight, double RowHeight, double HudRowHeight, double AvatarSize,
                                      double BadgeSize, double OffDutyAlpha, double GaugeWidth, string GaugeColor);
