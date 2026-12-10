using System;

namespace AgentView.App.Dialogs;

/// <summary>Modal notice window (save restored/corrupt/too new and other startup notices). Text comes from strings keys.</summary>
public partial class NoticeDialog : System.Windows.Window
{
    private NoticeDialog(string title, string message, string ok)
    {
        InitializeComponent();
        Title = title;
        MessageText.Text = message;
        OkButton.Content = ok;
        OkButton.Click += (_, _) => DialogResult = true;
    }

    /// <summary>Asks a yes/no question. Enter, Escape and closing the window all mean no.</summary>
    internal static bool Confirm(App host, string message, string yes, string no)
    {
        ArgumentNullException.ThrowIfNull(host);
        var dialog = new NoticeDialog(host.Text.Get(UiKeys.NoticeTitle), message, yes);
        dialog.OkButton.IsDefault = false;
        dialog.OkButton.IsCancel = false;
        dialog.CancelButton.Content = no;
        dialog.CancelButton.Visibility = System.Windows.Visibility.Visible;
        dialog.CancelButton.IsDefault = true;
        return dialog.ShowDialog() == true;
    }

    /// <summary>Shows message modally with the notice title and OK text from strings.</summary>
    internal static void ShowModal(App host, string message)
    {
        ArgumentNullException.ThrowIfNull(host);
        new NoticeDialog(host.Text.Get(UiKeys.NoticeTitle), message, host.Text.Get(UiKeys.CommonOk)).ShowDialog();
    }
}
