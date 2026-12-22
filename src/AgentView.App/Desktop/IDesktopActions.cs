using System.Collections.Generic;
using System.Windows;
using AgentView.Core.Desktop;

namespace AgentView.App.Desktop;

/// <summary>What a click on a desktop character asks the app to do.</summary>
internal interface IDesktopActions
{
    void Talk(string charId);

    void Pet(string charId);

    /// <summary>Gives the basic snack; true when it was eaten.</summary>
    bool Snack(string charId);

    /// <summary>Gives one of a snack item; true when it was eaten.</summary>
    bool Gift(string charId, string itemId);

    /// <summary>Cheers the main unit of a session; true when it counted.</summary>
    bool Cheer(string sid);

    void Favorite(string charId);

    /// <summary>Asks the master for a new name.</summary>
    void Rename(string charId);

    void Reply(string sid, string? aid, Point screenPx);

    void OpenTerminal(int pid);

    void Assign(string sid, string charId);
}

/// <summary>The screen the characters live on, in physical pixels (a fake in tests).</summary>
internal interface IDesktopEnvironment
{
    DesktopBounds Bounds();

    double Dpr();

    IReadOnlyList<WindowRect> Windows();

    bool Fullscreen();
}
