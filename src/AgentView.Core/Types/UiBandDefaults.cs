namespace AgentView.Core.Types;

/// <summary>ui.json band section: defaults of the user's band settings, card sizes and the stow handle.</summary>
public sealed record UiBandDefaults(string BarScopeDefault, string LabelSourceDefault, bool TooltipDefault,
                                    double CardWidth = 0, double CardHeight = 0, double RowHeight = 0, double HudRowHeight = 0,
                                    double AvatarSize = 0, double BadgeSize = 0, double OffDutyAlpha = 0, double GaugeWidth = 0,
                                    string GaugeColor = "", double HandleWidth = 0, double HandleHeight = 0, double StowAnimMs = 0);
