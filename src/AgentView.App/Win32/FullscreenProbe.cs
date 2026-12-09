using System;
using System.Runtime.InteropServices;
using System.Text;

namespace AgentView.App.Win32;

/// <summary>Detects a fullscreen app in front (F13 peek skip, F23 desktop mode); the shell and this process never count.</summary>
internal static class FullscreenProbe
{
    /// <summary>True when the window rectangle covers the whole monitor rectangle.</summary>
    public static bool Covers(NativeMethods.Rect window, NativeMethods.Rect monitor) =>
        window.Left <= monitor.Left && window.Top <= monitor.Top && window.Right >= monitor.Right && window.Bottom >= monitor.Bottom;

    /// <summary>True when another process's non-shell window covering its monitor is in the foreground.</summary>
    public static bool IsFullscreenInFront()
    {
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero)
        {
            return false;
        }

        GetWindowThreadProcessId(fg, out uint pid);
        if (pid == (uint)Environment.ProcessId)
        {
            return false;
        }

        var cls = new StringBuilder(64);
        GetClassName(fg, cls, cls.Capacity);
        string name = cls.ToString();
        if (name is "Progman" or "WorkerW" or "Shell_TrayWnd")
        {
            return false;
        }

        IntPtr mon = MonitorFromWindow(fg, 2);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        return GetWindowRect(fg, out NativeMethods.Rect win) && GetMonitorInfo(mon, ref info) && Covers(win, info.Monitor);
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder text, int max);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfo info);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr hWnd, out NativeMethods.Rect rect);

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public NativeMethods.Rect Monitor;
        public NativeMethods.Rect Work;
        public uint Flags;
    }
}
