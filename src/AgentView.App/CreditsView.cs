using System;
using System.Windows;
using System.Windows.Controls;
using AgentView.Core.Types;

namespace AgentView.App;

/// <summary>Fills a panel with credits.json as is (F16): notice (ko, en), every rights holder group text, footer.</summary>
internal static class CreditsView
{
    /// <summary>Replaces panel's children with the credits text blocks.</summary>
    public static void Fill(Panel panel, CreditsData credits)
    {
        ArgumentNullException.ThrowIfNull(panel);
        ArgumentNullException.ThrowIfNull(credits);
        panel.Children.Clear();
        Add(panel, credits.Notice.Ko, FontWeights.SemiBold);
        Add(panel, credits.Notice.En, FontWeights.Normal);
        foreach (CreditGroup group in credits.Groups)
        {
            Add(panel, group.Text, FontWeights.Normal);
        }

        Add(panel, credits.Footer, FontWeights.Normal);
    }

    private static void Add(Panel panel, string text, FontWeight weight)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        panel.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontWeight = weight, Margin = new Thickness(0, 0, 0, 10) });
    }
}
