using System.Collections.Generic;
using System.Windows.Media;
using AgentView.App.Win32;
using AgentView.Core.Desktop;
using WinForms = System.Windows.Forms;

namespace AgentView.App.Desktop;

/// <summary>The real primary monitor (F23 uses only that one).</summary>
internal sealed class SystemDesktop : IDesktopEnvironment
{
    public DesktopBounds Bounds()
    {
        System.Drawing.Rectangle wa = (WinForms.Screen.PrimaryScreen ?? WinForms.Screen.AllScreens[0]).WorkingArea;
        return new DesktopBounds(wa.Left, wa.Top, wa.Right, wa.Bottom);
    }

    public double Dpr()
    {
        DesktopBounds b = Bounds();
        return MonitorDpi.ScaleAt(b.Left, b.Top);
    }

    public IReadOnlyList<WindowRect> Windows() => WindowTops.Read();

    public bool Fullscreen() => FullscreenProbe.IsFullscreenInFront();
}
