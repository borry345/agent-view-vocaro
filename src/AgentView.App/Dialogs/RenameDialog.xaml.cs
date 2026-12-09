using System;
using AgentView.Core.Game;
using AgentView.Core.Names;
using AgentView.Core.Types;

namespace AgentView.App.Dialogs;

/// <summary>
/// Rename dialog (F9, R7). The live hint uses DisplayNames.Validate (the single R7 implementation); the rename itself is
/// Engine.Command(rename), whose ReasonKey is shown when refused.
/// </summary>
public partial class RenameDialog : System.Windows.Window
{
    private readonly App _host;
    private readonly string _charId;

    internal RenameDialog(App host, string charId, string currentName)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _charId = charId ?? throw new ArgumentNullException(nameof(charId));
        InitializeComponent();
        UiText text = host.Text;
        Title = text.Get(UiKeys.RenameTitle);
        OkButton.Content = text.Get(UiKeys.CommonOk);
        CancelButton.Content = text.Get(UiKeys.CommonCancel);
        NameBox.Text = currentName;
        NameBox.SelectAll();
        NameBox.TextChanged += (_, _) => ShowHint();
        OkButton.Click += (_, _) => Submit();
        Loaded += (_, _) => NameBox.Focus();
    }

    private void ShowHint()
    {
        (string? _, string? error) = DisplayNames.Validate(NameBox.Text, _host.Data.Interactions.Rename.MaxLen);
        ErrorText.Text = error is null ? string.Empty : _host.Text.Get(error);
        OkButton.IsEnabled = error is null;
    }

    private void Submit()
    {
        TxResult result = _host.RunCommand(new Command(CommandKinds.Rename, _charId, Text: NameBox.Text));
        if (result.Ok)
        {
            DialogResult = true;
            return;
        }

        ErrorText.Text = _host.ResultText(result);
    }
}
