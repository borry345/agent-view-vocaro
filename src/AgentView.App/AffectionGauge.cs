using System;
using AgentView.Core.Types;

namespace AgentView.App;

/// <summary>
/// Display-only affection bar for the unit menu (F13): fraction of the way from the current stage threshold to the next one
/// (or to affection.max on the last stage). Stage and MAX come from CharacterView; nothing here changes game state.
/// </summary>
internal static class AffectionGauge
{
    /// <summary>Bar fill in [0, 1]; 1 when the view is at MAX.</summary>
    public static double Fraction(CharacterView view, AffectionConfig config)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(config);
        if (view.AffectionMax || config.StageThresholds.Count == 0)
        {
            return 1;
        }

        int index = Math.Clamp(view.Stage - 1, 0, config.StageThresholds.Count - 1);
        double lower = config.StageThresholds[index];
        double upper = index + 1 < config.StageThresholds.Count ? config.StageThresholds[index + 1] : config.Max;
        if (upper <= lower)
        {
            return 1;
        }

        return Math.Clamp((view.Affection - lower) / (upper - lower), 0, 1);
    }
}
