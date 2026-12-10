using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using AgentView.Core.Desktop;

namespace AgentView.App.Win32;

internal sealed record WindowFacts(bool Visible, bool Minimized, bool Cloaked, bool ToolWindow, bool ClickThrough, uint ProcessId, string ClassName,
                                   int Width, int Height);

/// <summary>The windows desktop characters can stand on (F23). Read only: no window is moved, sized or messaged.</summary>
internal static class WindowTops
{
    private const int DwmaExtendedFrameBounds = 9;
    private const int DwmaCloaked = 14;
    private const long WsExNoRedirectionBitmap = 0x00200000L;
    private const long WsExLayered = 0x00080000L;

    internal static bool Counts(WindowFacts f, uint ownProcessId) =>
        f.Visible && !f.Minimized && !f.Cloaked && !f.ToolWindow && !f.ClickThrough && f.ProcessId != ownProcessId
        && f.Width > 0 && f.Height > 0 && f.ClassName is not ("Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd");

    /// <summary>Front to back, in physical pixels, without the invisible resize border.</summary>
    internal static IReadOnlyList<WindowRect> Read()
    {
        var windows = new List<WindowRect>();
        uint own = (uint)Environment.ProcessId;
        var cls = new StringBuilder(64);
        EnumWindows(
            (hwnd, _) =>
            {
                if (!IsWindowVisible(hwnd))
                {
                    return true;
                }

                GetWindowThreadProcessId(hwnd, out uint pid);
                cls.Clear();
                GetClassName(hwnd, cls, cls.Capacity);
                long ex = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GwlExStyle).ToInt64();
                _ = DwmGetWindowAttribute(hwnd, DwmaCloaked, out int cloaked, sizeof(int));
                if (DwmGetWindowAttribute(hwnd, DwmaExtendedFrameBounds, out NativeMethods.Rect r, Marshal.SizeOf<NativeMethods.Rect>()) != 0
                    && !NativeMethods.GetWindowRect(hwnd, out r))
                {
                    return true;
                }

                // Overlays draw over the screen without taking clicks: nothing to stand on and they hide nothing.
                bool clickThrough = (ex & NativeMethods.WsExTransparent) != 0 && (ex & (WsExLayered | WsExNoRedirectionBitmap)) != 0;
                var facts = new WindowFacts(true, IsIconic(hwnd), cloaked != 0, (ex & NativeMethods.WsExToolWindow) != 0, clickThrough, pid,
                    cls.ToString(), r.Right - r.Left, r.Bottom - r.Top);
                if (Counts(facts, own))
                {
                    windows.Add(new WindowRect(hwnd.ToInt64(), r.Left, r.Top, r.Right, r.Bottom));
                }

                return true;
            },
            IntPtr.Zero);
        return windows;
    }

    private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder text, int max);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out int value, int size);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out NativeMethods.Rect value, int size);
}
