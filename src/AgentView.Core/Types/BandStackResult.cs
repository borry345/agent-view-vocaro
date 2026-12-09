using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>Vertical stacking of the band (R55); coordinates are DIU inside the band window, top edge = 0.</summary>
public sealed record BandStackResult(int VisibleCount, IReadOnlyList<double> CardTops, IReadOnlyList<double> RowTops, double HudTop,
                                     int HudRows, double Height);
