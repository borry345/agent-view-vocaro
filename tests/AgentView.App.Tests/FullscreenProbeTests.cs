using AgentView.App.Win32;
using Xunit;

namespace AgentView.App.Tests;

/// <summary>F13 peek alert / F23 desktop mode: a foreground window that covers its whole monitor counts as fullscreen.</summary>
public sealed class FullscreenProbeTests
{
    private static NativeMethods.Rect R(int l, int t, int r, int b) => new() { Left = l, Top = t, Right = r, Bottom = b };

    [Fact]
    public void Window_covering_the_whole_monitor_is_fullscreen()
    {
        Assert.True(FullscreenProbe.Covers(R(0, 0, 1920, 1080), R(0, 0, 1920, 1080)));
        Assert.True(FullscreenProbe.Covers(R(-8, -8, 1928, 1088), R(0, 0, 1920, 1080)));
    }

    [Fact]
    public void Maximized_window_leaving_the_taskbar_visible_is_not_fullscreen()
    {
        Assert.False(FullscreenProbe.Covers(R(0, 0, 1920, 1040), R(0, 0, 1920, 1080)));
    }

    [Fact]
    public void Window_on_another_monitor_does_not_count()
    {
        Assert.False(FullscreenProbe.Covers(R(0, 0, 1920, 1080), R(1920, 0, 3840, 1080)));
    }
}
