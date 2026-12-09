using System.Collections.Generic;
using System.Linq;

namespace AgentView.App;

/// <summary>
/// Decides whether the 4 fps animation timer runs (F13, TA17-3): it runs only while some visible body plays a pose with
/// more than one frame; otherwise it stays stopped (IsEnabled = false). Subtitles and bubbles change on the 1 s game tick,
/// which redraws on its own, so they never keep the animation timer alive.
/// </summary>
internal static class AnimationGate
{
    /// <summary>True when any visible pose has more than one frame.</summary>
    public static bool ShouldRun(IEnumerable<int> visibleFrameCounts) => visibleFrameCounts.Any(n => n > 1);
}
