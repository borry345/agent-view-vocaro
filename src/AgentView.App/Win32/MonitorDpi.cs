using System;
using System.Runtime.InteropServices;

namespace AgentView.App.Win32;

/// <summary>
/// The scale of the monitor under a point as it is now. The system DPI stays at its sign-in value after the user changes
/// the display scale, while per monitor aware windows follow the new one.
/// </summary>
internal static class MonitorDpi
{
    private const uint DefaultToPrimary = 1;
    private const int EffectiveDpi = 0;

    internal static double ScaleAt(double xPx, double yPx)
    {
        IntPtr monitor = MonitorFromPoint(new PointNative { X = (int)xPx, Y = (int)yPx }, DefaultToPrimary);
        return GetDpiForMonitor(monitor, EffectiveDpi, out uint dpiX, out _) == 0 && dpiX > 0 ? dpiX / 96.0 : 1;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(PointNative point, uint flags);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint dpiX, out uint dpiY);

    [StructLayout(LayoutKind.Sequential)]
    private struct PointNative
    {
        public int X;
        public int Y;
    }
}
