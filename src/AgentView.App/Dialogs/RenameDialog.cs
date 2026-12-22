using System;
using System.Windows;
using System.Windows.Controls;

namespace AgentView.App.Dialogs;

/// <summary>F9 rename: one text box. A name the rule refuses keeps the window open with the reason under the box.</summary>
internal sealed class RenameDialog : Window
{
    private readonly TextBox _name;
    private readonly TextBlock _error;
    private readonly Func<string, string?> _refusal;

    /// <param name="text">strings.</param>
    /// <param name="current">The name shown now.</param>
    /// <param name="refusal">Why a name cannot be used, or null when it can.</param>
    internal RenameDialog(UiText text, string current, Func<string, string?> refusal)
    {
        _refusal = refusal;
        Title = text.Get(UiKeys.RenameTitle);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        Topmost = true;

        _name = new TextBox { Text = current, MinWidth = 240 };
        _error = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0), Visibility = Visibility.Collapsed };
        var ok = new Button { Content = text.Get(UiKeys.CommonOk), MinWidth = 80, Padding = new Thickness(8, 2, 8, 2), IsDefault = true };
        var cancel = new Button
        {
            Content = text.Get(UiKeys.CommonCancel), MinWidth = 80, Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(8, 0, 0, 0), IsCancel = true,
        };
        ok.Click += (_, _) =>
        {
            if (Accept())
            {
                DialogResult = true;
            }
        };

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);
        var root = new StackPanel { Margin = new Thickness(16), MaxWidth = 420 };
        root.Children.Add(_name);
        root.Children.Add(_error);
        root.Children.Add(buttons);
        Content = root;
        Loaded += (_, _) =>
        {
            _name.Focus();
            _name.SelectAll();
        };
    }

    /// <summary>The accepted name; null until <see cref="Accept"/> succeeds.</summary>
    internal string? NewName { get; private set; }

    internal string Input
    {
        get => _name.Text;
        set => _name.Text = value;
    }

    /// <summary>The reason shown under the box, or null when none is shown.</summary>
    internal string? Error => _error.Visibility == Visibility.Visible ? _error.Text : null;

    /// <summary>What the OK button does: takes the name, or shows why not.</summary>
    internal bool Accept()
    {
        string? why = _refusal(_name.Text);
        _error.Text = why ?? string.Empty;
        _error.Visibility = why is null ? Visibility.Collapsed : Visibility.Visible;
        NewName = why is null ? _name.Text : null;
        return why is null;
    }

    /// <summary>Asks for a name; null when the master cancels.</summary>
    internal static string? Ask(UiText text, string current, Func<string, string?> refusal)
    {
        var dialog = new RenameDialog(text, current, refusal);
        return dialog.ShowDialog() == true ? dialog.NewName : null;
    }
}
