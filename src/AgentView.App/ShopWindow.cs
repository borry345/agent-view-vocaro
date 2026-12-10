using System;
using System.Windows;
using AgentView.App.Cards;
using AgentView.Core.Types;

namespace AgentView.App;

/// <summary>The shop window (F5, F6, F7); the content is built by ShopContent.</summary>
public sealed class ShopWindow : Window
{
    private readonly App _host;
    private readonly ShopContent _content;

    internal ShopWindow(App host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _content = new ShopContent(host.Data, host.Text, host.Preview, host.RunCommand, host.ResultText);
        Title = host.Text.Get(UiKeys.ShopTitle);
        Width = 560;
        Height = 500;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = CardBandStyle.Window;
        Content = _content.Root;
        Refresh();
    }

    internal void SelectTab(ShopTab tab) => _content.Select(tab);

    /// <summary>Called on the 1 s refresh.</summary>
    internal void Refresh()
    {
        BandModel? model = _host.Snapshot();
        if (model is not null)
        {
            _content.Update(model);
        }
    }
}
