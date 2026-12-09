using System;
using System.Runtime.InteropServices;

namespace AgentView.App.Win32;

/// <summary>
/// P/Invoke declarations for the band window (F13): WS_EX_TOOLWINDOW to stay out of Alt+Tab, SetWindowPos in physical pixels,
/// window rectangle reads and icon handle cleanup. The plan 2 WM_NCHITTEST hook and the plan 3 WS_EX_TRANSPARENT toggle are
/// deliberately not implemented before M7 (see BandWindow for the toggle point).
/// </summary>
internal static class NativeMethods
{
    /// <summary>GetWindowLongPtr index of the extended style.</summary>
    public const int GwlExStyle = -20;

    /// <summary>Tool window: no taskbar button, not in Alt+Tab.</summary>
    public const long WsExToolWindow = 0x00000080L;

    /// <summary>Click-through extended style (plan 3, M7).</summary>
    public const long WsExTransparent = 0x00000020L;

    /// <summary>SetWindowPos: keep size.</summary>
    public const uint SwpNoSize = 0x0001;

    /// <summary>SetWindowPos: keep Z order.</summary>
    public const uint SwpNoZOrder = 0x0004;

    /// <summary>SetWindowPos: do not activate.</summary>
    public const uint SwpNoActivate = 0x0010;

    /// <summary>Reads a window long pointer.</summary>
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    public static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    /// <summary>Writes a window long pointer.</summary>
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    public static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    /// <summary>Moves or resizes a window in physical pixels.</summary>
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    /// <summary>Window rectangle in physical pixels.</summary>
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetWindowRect(IntPtr hWnd, out Rect lpRect);

    /// <summary>Destroys an icon created through Bitmap.GetHicon.</summary>
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool DestroyIcon(IntPtr hIcon);

    /// <summary>Adds the extended style bits to a window.</summary>
    public static void AddExStyle(IntPtr hwnd, long bits)
    {
        long style = GetWindowLongPtr(hwnd, GwlExStyle).ToInt64();
        SetWindowLongPtr(hwnd, GwlExStyle, new IntPtr(style | bits));
    }

    /// <summary>Win32 RECT.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct Rect
    {
        /// <summary>Left.</summary>
        public int Left;

        /// <summary>Top.</summary>
        public int Top;

        /// <summary>Right.</summary>
        public int Right;

        /// <summary>Bottom.</summary>
        public int Bottom;
    }
}
