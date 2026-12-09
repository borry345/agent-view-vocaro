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

    /// <summary>Shows message modally with the notice title and OK text from strings.</summary>
    internal static void ShowModal(App host, string message)
    {
        ArgumentNullException.ThrowIfNull(host);
        new NoticeDialog(host.Text.Get(UiKeys.NoticeTitle), message, host.Text.Get(UiKeys.CommonOk)).ShowDialog();
    }
}
