using System.Collections.Generic;
using System.Windows;
using AgentView.Core.Desktop;

namespace AgentView.App.Desktop;

/// <summary>What a click on a desktop character asks the app to do.</summary>
internal interface IDesktopActions
{
    void Talk(string charId);

    void Pet(string charId);

    void Reply(string sid, string? aid, Point screenPx);

    void OpenTerminal(int pid);
}

/// <summary>The screen the characters live on, in physical pixels (a fake in tests).</summary>
internal interface IDesktopEnvironment
{
    DesktopBounds Bounds();

    double Dpr();

    IReadOnlyList<WindowRect> Windows();

    bool Fullscreen();
}
