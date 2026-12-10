using System;
using System.Collections.Generic;
using System.Drawing;
using AgentView.App.Win32;
using WinForms = System.Windows.Forms;

namespace AgentView.App;

/// <summary>
/// Tray icon (F13): WinForms NotifyIcon + ContextMenuStrip (issues when any, shop, dorm, recruit, settings, about,
/// hide/show band, exit).
/// Left click and balloon click bring the band back; the icon switches to a "?"/"!" badge (R20 bubble text) while hidden units
/// wait. Events arrive on the UI thread; WPF windows are reached through the App methods. Balloon behaviour on Windows 11 is M20.
/// </summary>
internal sealed class TrayIcon : IDisposable
{
    private readonly App _host;
    private readonly WinForms.NotifyIcon _icon;
    private readonly WinForms.ToolStripMenuItem _toggleBand;
    private readonly List<WinForms.ToolStripItem> _runningItems = new();
    private readonly Dictionary<string, Icon> _icons = new(StringComparer.Ordinal);
    private readonly List<IntPtr> _handles = new();
    private string? _badge;
    private bool _disposed;

    /// <summary>Creates and shows the tray icon (menu entries that need the engine stay disabled until SetRunning(true)).</summary>
    public TrayIcon(App host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        UiText text = host.Text;
        var menu = new WinForms.ContextMenuStrip();
        var issues = new WinForms.ToolStripMenuItem { Visible = false };
        issues.Click += (_, _) => _host.OpenSettings(true);
        var issuesLine = new WinForms.ToolStripSeparator { Visible = false };
        menu.Items.Add(issues);
        menu.Items.Add(issuesLine);
        AddRunning(menu, text.Get(UiKeys.TrayShop), () => _host.OpenShop(0));
        AddRunning(menu, text.Get(UiKeys.TrayDorm), () => _host.OpenShop(3));
        AddRunning(menu, text.Get(UiKeys.TrayRecruit), () => _host.OpenShop(4));
        AddRunning(menu, text.Get(UiKeys.TraySettings), () => _host.OpenSettings(false));
        AddRunning(menu, text.Get(UiKeys.TrayAbout), () => _host.OpenSettings(true));
        _toggleBand = AddRunning(menu, text.Get(UiKeys.TrayHideBand), () => _host.ToggleBandHidden());
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(text.Get(UiKeys.TrayExit), null, (_, _) => _host.ExitApp(userInitiated: true));
        menu.Opening += (_, _) =>
        {
            string? label = IssueList.TrayLabel(_host.UnresolvedIssues, text);
            issues.Text = label ?? string.Empty;
            issues.Visible = issuesLine.Visible = label is not null;
            _toggleBand.Text = text.Get(_host.IsRunning && _host.Settings.BandHidden ? UiKeys.TrayShowBand : UiKeys.TrayHideBand);
        };

        _icon = new WinForms.NotifyIcon
        {
            ContextMenuStrip = menu,
            Text = Truncate(text.Get(UiKeys.TrayTooltip), 63),
            Icon = IconFor(null),
            Visible = true,
        };
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == WinForms.MouseButtons.Left)
            {
                _host.ShowBandFromTray();
            }
        };
        _icon.BalloonTipClicked += (_, _) => _host.ShowBandFromTray();
        SetRunning(false);
    }

    /// <summary>Enables the entries that need a running engine.</summary>
    public void SetRunning(bool running)
    {
        foreach (WinForms.ToolStripItem item in _runningItems)
        {
            item.Enabled = running;
        }
    }

    /// <summary>Shows a balloon / system notification with text (never a folder name, R12).</summary>
    public void Balloon(string text)
    {
        if (_disposed || string.IsNullOrEmpty(text))
        {
            return;
        }

        _icon.ShowBalloonTip(5000, _host.Text.Get(UiKeys.TrayTooltip), text, WinForms.ToolTipIcon.Info);
    }

    /// <summary>Switches the icon to the badge text ("?", "!") or back to the plain icon (null).</summary>
    public void SetBadge(string? badge)
    {
        if (_disposed || badge == _badge)
        {
            return;
        }

        _badge = badge;
        _icon.Icon = IconFor(badge);
    }

    /// <summary>Hides the icon (no tray ghost, 5c exit order) and frees icon handles.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _icon.Visible = false;
        _icon.Dispose();
        foreach (Icon icon in _icons.Values)
        {
            icon.Dispose();
        }

        foreach (IntPtr handle in _handles)
        {
            NativeMethods.DestroyIcon(handle);
        }
    }

    private WinForms.ToolStripMenuItem AddRunning(WinForms.ContextMenuStrip menu, string label, Action action)
    {
        var item = new WinForms.ToolStripMenuItem(label);
        item.Click += (_, _) => action();
        menu.Items.Add(item);
        _runningItems.Add(item);
        return item;
    }

    private Icon IconFor(string? badge)
    {
        string key = badge ?? string.Empty;
        if (_icons.TryGetValue(key, out Icon? cached))
        {
            return cached;
        }

        Size size = WinForms.SystemInformation.SmallIconSize;
        using var bitmap = new Bitmap(Math.Max(16, size.Width), Math.Max(16, size.Height));
        using (Graphics g = Graphics.FromImage(bitmap))
        {
            g.Clear(Color.Transparent);
            using var room = new SolidBrush(Color.FromArgb(0xB0, 0x86, 0x5A));
            using var wall = new SolidBrush(Color.FromArgb(0xE8, 0xDF, 0xD0));
            g.FillRectangle(wall, 0, 2, bitmap.Width, bitmap.Height - 4);
            g.FillRectangle(room, 0, bitmap.Height - 6, bitmap.Width, 4);
            if (badge is not null)
            {
                using var back = new SolidBrush(badge.Contains('!', StringComparison.Ordinal) ? Color.Firebrick : Color.DarkOrange);
                using var font = new Font(FontFamily.GenericSansSerif, bitmap.Height * 0.55f, FontStyle.Bold, GraphicsUnit.Pixel);
                g.FillEllipse(back, 0, 0, bitmap.Width - 1, bitmap.Height - 1);
                using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString(badge, font, Brushes.White, new RectangleF(0, 0, bitmap.Width, bitmap.Height), format);
            }
        }

        IntPtr handle = bitmap.GetHicon();
        _handles.Add(handle);
        Icon icon = Icon.FromHandle(handle);
        _icons[key] = icon;
        return icon;
    }

    private static string Truncate(string text, int max) => text.Length <= max ? text : text[..max];
}
