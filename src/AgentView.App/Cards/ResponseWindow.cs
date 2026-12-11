using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using AgentView.Core.Types;

namespace AgentView.App.Cards;

/// <summary>
/// The response window (F22): a normal window with a title bar and a taskbar entry, holding the mockup's .pop content (a dim
/// requester line, the question or permission request, then the buttons). It only draws a <see cref="ResponseView"/>; in
/// release 1 there is no L2, so the only live button brings the terminal forward. It stays open until Esc or its close
/// button. The owner rebuilds the view on every snapshot.
/// </summary>
internal sealed class ResponseWindow : Window
{
    private const double ContentWidth = 340;
    private const int DwmUseImmersiveDarkMode = 20;

    private readonly UiText _text;
    private readonly Action<int> _openTerminal;
    private readonly int? _pid;
    private string? _shown;

    internal ResponseWindow(UiText text, int? hostPid, Action<int> openTerminal)
    {
        _text = text ?? throw new ArgumentNullException(nameof(text));
        _openTerminal = openTerminal ?? throw new ArgumentNullException(nameof(openTerminal));
        _pid = hostPid;
        WindowStyle = WindowStyle.SingleBorderWindow;
        Background = BodyBrush;
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.CanMinimize;
        ShowInTaskbar = true;
        Title = "agentview";
        SourceInitialized += (_, _) =>
        {
            int dark = 1;
            // Cosmetic: an older Windows ignores the attribute and keeps the light title bar.
            _ = DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, DwmUseImmersiveDarkMode, ref dark, sizeof(int));
        };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                Close();
            }
        };
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    /// <summary>Replaces the content with <paramref name="v"/>. Nothing is rebuilt while the text stays the same.</summary>
    internal void Apply(ResponseView v, string label)
    {
        ArgumentNullException.ThrowIfNull(v);
        ArgumentNullException.ThrowIfNull(label);
        string who = v.Requester is { } type ? _text.Get("ui.response.subagent").Replace("{type}", type, StringComparison.Ordinal)
            : v.RequesterNumber is { } n ? _text.Get("ui.card.row.unknown").Replace("{n}", n.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
            : _text.Get("ui.response.main");
        string head = _text.Get("ui.response.requester").Replace("{who}", who, StringComparison.Ordinal).Replace("{label}", label, StringComparison.Ordinal);
        string stay = _text.Get("ui.card.tooltip.stay").Replace("{minutes}", v.StayMinutes.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        string detail = string.Join(" · ", Array.FindAll(new[] { v.Name, v.Folder ?? string.Empty, stay, v.SidShort }, s => s.Length > 0));
        string? body = v.Question
            ?? (v.Kind == "permission" && v.Tool is not null
                ? _text.Get("ui.response.permission_request").Replace("{tool}", v.Tool, StringComparison.Ordinal)
                  + (v.Summary is null ? string.Empty : "\n" + v.Summary)
                : v.Summary);

        string key = string.Join("\u001f", head, detail, body, string.Join("\u001e", v.Options),
                                 string.Join("\u001e", v.MoreQuestions.Select(q => q.Text + "\u001d" + string.Join("\u001d", q.Options))), v.NoticeKey,
                                 string.Join("\u001e", v.Buttons));
        if (key == _shown)
        {
            return;
        }

        _shown = key;
        Title = "agentview — " + label;

        var title = new StackPanel();
        title.Children.Add(Line(head, 12, CardBandStyle.Dim));
        var small = Line(detail, 11, CardBandStyle.Dim);
        small.ToolTip = v.Sid;
        title.Children.Add(small);

        var content = new StackPanel { Margin = new Thickness(12, 10, 12, 12) };
        if (body is not null)
        {
            content.Children.Add(Line(body, 13, CardBandStyle.Text));
        }

        AddOptions(content, v.Options);
        foreach (AskQuestion more in v.MoreQuestions)
        {
            content.Children.Add(Line(more.Text, 13, CardBandStyle.Text, new Thickness(0, 12, 0, 0)));
            AddOptions(content, more.Options);
        }

        if (v.NoticeKey is not null)
        {
            content.Children.Add(Line(_text.Get(v.NoticeKey), 12, CardBandStyle.Warn, new Thickness(0, 8, 0, 0)));
        }

        var row = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
        foreach (ResponseButton b in v.Buttons)
        {
            row.Children.Add(Button(b));
        }

        content.Children.Add(row);

        var all = new StackPanel();
        all.Children.Add(new Border { Background = HeadBrush, Padding = new Thickness(12, 6, 12, 6), Child = title });
        all.Children.Add(content);
        all.Width = ContentWidth;
        Content = all;
    }

    private static void AddOptions(Panel content, IReadOnlyList<string> options)
    {
        foreach (string option in options)
        {
            content.Children.Add(new Border
            {
                BorderBrush = CardBandStyle.Ring,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(10, 3, 10, 3),
                Margin = new Thickness(0, 6, 0, 0),
                Child = Line(option, 13, CardBandStyle.Text),
            });
        }
    }

    private Button Button(ResponseButton b)
    {
        bool terminal = b.Id is "terminal" or "answer_in_terminal";
        var button = new Button
        {
            // Option buttons need L2; until then ResponseModel never emits them.
            Content = _text.Get("ui.response." + b.Id),
            Tag = b.Id,
            IsEnabled = b.Enabled && (!terminal || _pid is not null),
            Padding = new Thickness(12, 3, 12, 3),
            Margin = new Thickness(0, 6, 6, 0),
            Foreground = CardBandStyle.Text,
            Background = b.Id == "allow" ? PrimaryBrush : b.Id == "deny" ? DenyBrush : ButtonBrush,
            BorderBrush = CardBandStyle.Ring,
            Template = ButtonTemplate(),
        };
        if (terminal && _pid is int pid)
        {
            button.Click += (_, _) => _openTerminal(pid);
        }

        return button;
    }

    private static ControlTemplate ButtonTemplate() => (ControlTemplate)XamlReader.Parse("""
        <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                         xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="Button">
          <Border x:Name="face" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}"
                  BorderThickness="1" CornerRadius="5" Padding="{TemplateBinding Padding}">
            <ContentPresenter HorizontalAlignment="Center"/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="face" Property="Opacity" Value="0.85"/></Trigger>
            <Trigger Property="IsEnabled" Value="False"><Setter TargetName="face" Property="Opacity" Value="0.45"/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
        """);

    private static readonly Brush BodyBrush = Of(0x25, 0x2B, 0x34);
    private static readonly Brush HeadBrush = Of(0x2F, 0x37, 0x43);
    private static readonly Brush ButtonBrush = Of(0x39, 0x43, 0x52);
    private static readonly Brush PrimaryBrush = Of(0x2C, 0x6F, 0xB7);
    private static readonly Brush DenyBrush = Of(0x7B, 0x34, 0x34);

    private static SolidColorBrush Of(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private static TextBlock Line(string s, double size, Brush color, Thickness? margin = null) =>
        new() { Text = s, FontSize = size, Foreground = color, TextWrapping = TextWrapping.Wrap, Margin = margin ?? default };
}
