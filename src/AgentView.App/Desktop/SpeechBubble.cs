using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AgentView.Core.Desktop;

namespace AgentView.App.Desktop;

/// <summary>What is over a character's head: a line of text, or else the call mark.</summary>
internal sealed class SpeechBubble : Border
{
    private readonly TextBlock _text = new()
    {
        TextWrapping = TextWrapping.Wrap,
        TextAlignment = TextAlignment.Center,
        MaxWidth = 220,
        FontSize = 13,
        Foreground = new SolidColorBrush(Color.FromRgb(0x2A, 0x21, 0x18)),
    };

    internal SpeechBubble()
    {
        Background = new SolidColorBrush(Color.FromRgb(0xFF, 0xFB, 0xF2));
        BorderBrush = new SolidColorBrush(Color.FromRgb(0x3A, 0x2E, 0x22));
        BorderThickness = new Thickness(1.5);
        CornerRadius = new CornerRadius(10);
        Padding = new Thickness(9, 4, 9, 5);
        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Bottom;
        Child = _text;
        Visibility = Visibility.Collapsed;
    }

    /// <summary>The text on screen, or null while hidden.</summary>
    internal string? Text => Visibility == Visibility.Visible ? _text.Text : null;

    internal void Show(string? line, CallBubble call)
    {
        string? text = line ?? call switch
        {
            CallBubble.Question => "?",
            CallBubble.Alert => "!",
            _ => null,
        };
        Visibility = text is null ? Visibility.Collapsed : Visibility.Visible;
        if (text is not null && _text.Text != text)
        {
            _text.Text = text;
            _text.FontSize = line is null ? 20 : 13;
            _text.FontWeight = line is null ? FontWeights.Bold : FontWeights.Normal;
        }
    }
}
