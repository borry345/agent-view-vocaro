using System;
using AgentView.Save;

namespace AgentView.App;

/// <summary>F13 (TA13-33): the one question the app asks before ending.</summary>
internal static class ExitFlow
{
    /// <summary>True when the app may end. Only an exit the user chose, with a save that still fails, asks.</summary>
    public static bool MayExit(bool userInitiated, SaveScheduler? scheduler, Func<bool> confirm)
    {
        ArgumentNullException.ThrowIfNull(confirm);
        if (!userInitiated || scheduler is null)
        {
            return true;
        }

        scheduler.FlushNow();
        return !scheduler.LastSaveFailed || confirm();
    }
}
