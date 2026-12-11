using System;
using System.Collections.Generic;
using System.Drawing;
using AgentView.App.Cards;
using AgentView.App.Win32;
using WinForms = System.Windows.Forms;

namespace AgentView.App;

/// <summary>
/// Tray icon (F13): WinForms NotifyIcon + ContextMenuStrip (issues when any, shop, dorm, recruit, settings, about,
/// hide/show band, exit).
/// Left click brings the band back; while hidden the icon carries a warning/"!"/"?" badge (TrayNotices). Events arrive on the UI
/// thread; WPF windows are reached through the App methods. No OS notification is shown (R13-46).
/// </summary>
internal sealed class TrayIcon : IDisposable
{
    private readonly App _host;
    private readonly WinForms.NotifyIcon _icon;
    private readonly WinForms.ToolStripMenuItem _toggleBand;
    private readonly WinForms.ToolStripMenuItem _desktop;
    private readonly WinForms.ToolStripMenuItem _sound;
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
        AddRunning(menu, text.Get(UiKeys.TrayShop), () => _host.OpenShop(ShopTab.Recruit));
        if (host.DormShown)
        {
            AddRunning(menu, text.Get(UiKeys.TrayDorm), () => _host.OpenShop(ShopTab.Dorm));
        }

        AddRunning(menu, text.Get(UiKeys.TrayRecruit), () => _host.OpenShop(ShopTab.Recruit));
        AddRunning(menu, text.Get(UiKeys.TraySettings), () => _host.OpenSettings(false));
        AddRunning(menu, text.Get(UiKeys.TrayAbout), () => _host.OpenSettings(true));
        _toggleBand = AddRunning(menu, text.Get(UiKeys.TrayHideBand), () => _host.ToggleBandHidden());
        _desktop = AddRunning(menu, text.Get(UiKeys.TrayExportDesktop), () => _host.ToggleDesktop());
        _sound = AddRunning(menu, text.Get(UiKeys.TraySound), () => _host.ToggleSound());
        var size = new WinForms.ToolStripMenuItem(text.Get(UiKeys.TraySize));
        foreach (int percent in host.DesktopSizes)
        {
            var option = new WinForms.ToolStripMenuItem(percent + "%") { Tag = percent };
            option.Click += (_, _) => _host.SetDesktopSize(percent);
            size.DropDownItems.Add(option);
        }

        menu.Items.Add(size);
        _runningItems.Add(size);
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(text.Get(UiKeys.TrayExit), null, (_, _) => _host.ExitApp(userInitiated: true));
        menu.Opening += (_, _) =>
        {
            string? label = IssueList.TrayLabel(_host.UnresolvedIssues, text);
            issues.Text = label ?? string.Empty;
            issues.Visible = issuesLine.Visible = label is not null;
            _toggleBand.Text = text.Get(_host.IsRunning && _host.Settings.BandHidden ? UiKeys.TrayShowBand : UiKeys.TrayHideBand);
            _desktop.Checked = _host.IsRunning && _host.Settings.ExportDesktop;
            _sound.Checked = _host.IsRunning && _host.Settings.Sound;
            foreach (WinForms.ToolStripMenuItem option in size.DropDownItems)
            {
                option.Checked = _host.IsRunning && (int)option.Tag! == _host.Settings.DesktopSize;
            }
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

    /// <summary>Switches the icon to the badge ("?", "!", TrayNotices.Warning) or back to the plain icon (null).</summary>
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

        using Bitmap bitmap = Draw(badge, WinForms.SystemInformation.SmallIconSize);
        IntPtr handle = bitmap.GetHicon();
        _handles.Add(handle);
        Icon icon = Icon.FromHandle(handle);
        _icons[key] = icon;
        return icon;
    }

    /// <summary>The code-drawn icon picture for a badge (null = plain), at least 16×16.</summary>
    internal static Bitmap Draw(string? badge, Size size)
    {
        var bitmap = new Bitmap(Math.Max(16, size.Width), Math.Max(16, size.Height));
        using (Graphics g = Graphics.FromImage(bitmap))
        {
            g.Clear(Color.Transparent);
            using var room = new SolidBrush(Color.FromArgb(0xB0, 0x86, 0x5A));
            using var wall = new SolidBrush(Color.FromArgb(0xE8, 0xDF, 0xD0));
            g.FillRectangle(wall, 0, 2, bitmap.Width, bitmap.Height - 4);
            g.FillRectangle(room, 0, bitmap.Height - 6, bitmap.Width, 4);
            if (badge == TrayNotices.Warning)
            {
                // A triangle, so an app problem reads differently from the round "!" of a waiting permission.
                float w = bitmap.Width, h = bitmap.Height;
                g.FillPolygon(Brushes.Gold, new[] { new PointF(w / 2, 0), new PointF(w - 1, h - 1), new PointF(0, h - 1) });
                using var font = new Font(FontFamily.GenericSansSerif, h * 0.55f, FontStyle.Bold, GraphicsUnit.Pixel);
                using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Far };
                g.DrawString("!", font, Brushes.Black, new RectangleF(0, 0, w, h), format);
            }
            else if (badge is not null)
            {
                using var back = new SolidBrush(badge.Contains('!', StringComparison.Ordinal) ? Color.Firebrick : Color.DarkOrange);
                using var font = new Font(FontFamily.GenericSansSerif, bitmap.Height * 0.55f, FontStyle.Bold, GraphicsUnit.Pixel);
                g.FillEllipse(back, 0, 0, bitmap.Width - 1, bitmap.Height - 1);
                using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString(badge, font, Brushes.White, new RectangleF(0, 0, bitmap.Width, bitmap.Height), format);
            }
        }

        return bitmap;
    }

    private static string Truncate(string text, int max) => text.Length <= max ? text : text[..max];
}
