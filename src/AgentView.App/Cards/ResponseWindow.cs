using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AgentView.Core.Types;

namespace AgentView.App.Cards;

/// <summary>
/// The response window (F22). It only draws a <see cref="ResponseView"/> built by <c>ResponseModel</c>; in release 1 there is no L2,
/// so the only live button is the one that brings the terminal forward. The owner rebuilds the view on every snapshot.
/// </summary>
internal sealed class ResponseWindow : Window
{
    private readonly UiText _text;
    private readonly Action<int> _openTerminal;
    private readonly int? _pid;

    internal ResponseWindow(UiText text, int? hostPid, Action<int> openTerminal)
    {
        _text = text ?? throw new ArgumentNullException(nameof(text));
        _openTerminal = openTerminal ?? throw new ArgumentNullException(nameof(openTerminal));
        _pid = hostPid;
        SizeToContent = SizeToContent.WidthAndHeight;
        MinWidth = 280;
        MaxWidth = 420;
        ResizeMode = ResizeMode.NoResize;
        Topmost = true;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.FromRgb(0x26, 0x24, 0x2c));
        Foreground = Brushes.White;
        Title = "agentview";
    }

    /// <summary>Replaces the content with <paramref name="v"/>.</summary>
    internal void Show(ResponseView v)
    {
        ArgumentNullException.ThrowIfNull(v);
        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(Line(v.NameIsNull ? v.SidShort : v.Name, 15, FontWeights.Bold));
        if (!string.IsNullOrEmpty(v.Folder))
        {
            panel.Children.Add(Line(v.Folder!, 12, FontWeights.Normal));
        }

        string? body = v.Question ?? v.Summary ?? v.Tool;
        if (body is not null)
        {
            panel.Children.Add(Line(body, 13, FontWeights.Normal, new Thickness(0, 10, 0, 0)));
        }

        foreach (string opt in v.Options)
        {
            panel.Children.Add(Line("· " + opt, 12, FontWeights.Normal));
        }

        if (v.NoticeKey is not null)
        {
            panel.Children.Add(Line(_text.Get(v.NoticeKey), 12, FontWeights.Normal, new Thickness(0, 10, 0, 0)));
        }

        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        foreach (ResponseButton b in v.Buttons)
        {
            bool terminal = b.Id is "terminal" or "answer_in_terminal";
            var btn = new Button
            {
                Content = _text.Get("ui.response." + (b.Id.StartsWith("option:", StringComparison.Ordinal) ? "answer_in_terminal" : b.Id)),
                IsEnabled = b.Enabled && (!terminal || _pid is not null),
                Padding = new Thickness(12, 4, 12, 4),
                Margin = new Thickness(6, 0, 0, 0),
            };
            if (terminal && _pid is int pid)
            {
                btn.Click += (_, _) => _openTerminal(pid);
            }

            row.Children.Add(btn);
        }

        panel.Children.Add(row);
        Content = panel;
        if (!IsVisible)
        {
            base.Show();
        }
    }

    private static TextBlock Line(string s, double size, FontWeight w, Thickness? margin = null) =>
        new() { Text = s, FontSize = size, FontWeight = w, TextWrapping = TextWrapping.Wrap, Margin = margin ?? new Thickness(0, 2, 0, 0) };
}
