using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using MenuItem = System.Windows.Controls.MenuItem;

namespace AgentView.App.Cards;

/// <summary>The right-click menu of the band as drawn in the mockup (.menu): dark panel, dim header line, thin separators.</summary>
internal static class DarkMenu
{
    private const string Xaml = """
        <ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                            xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
          <Style x:Key="Menu" TargetType="ContextMenu">
            <Setter Property="OverridesDefaultStyle" Value="True"/>
            <Setter Property="SnapsToDevicePixels" Value="True"/>
            <Setter Property="Foreground" Value="#E6E9EE"/>
            <Setter Property="FontSize" Value="13"/>
            <Setter Property="Template">
              <Setter.Value>
                <ControlTemplate TargetType="ContextMenu">
                  <Border Background="#252B34" BorderBrush="#4A5463" BorderThickness="1" CornerRadius="6" Padding="0,4" MinWidth="200">
                    <StackPanel IsItemsHost="True" KeyboardNavigation.DirectionalNavigation="Cycle"/>
                  </Border>
                </ControlTemplate>
              </Setter.Value>
            </Setter>
          </Style>
          <Style x:Key="Item" TargetType="MenuItem">
            <Setter Property="OverridesDefaultStyle" Value="True"/>
            <Setter Property="Foreground" Value="#E6E9EE"/>
            <Setter Property="Template">
              <Setter.Value>
                <ControlTemplate TargetType="MenuItem">
                  <Border x:Name="row" Background="Transparent" Padding="14,4">
                    <ContentPresenter ContentSource="Header"/>
                  </Border>
                  <ControlTemplate.Triggers>
                    <Trigger Property="IsHighlighted" Value="True">
                      <Setter TargetName="row" Property="Background" Value="#34404F"/>
                    </Trigger>
                    <Trigger Property="IsEnabled" Value="False">
                      <Setter TargetName="row" Property="Opacity" Value="0.45"/>
                    </Trigger>
                  </ControlTemplate.Triggers>
                </ControlTemplate>
              </Setter.Value>
            </Setter>
          </Style>
          <Style x:Key="Sub" TargetType="MenuItem">
            <Setter Property="OverridesDefaultStyle" Value="True"/>
            <Setter Property="Foreground" Value="#E6E9EE"/>
            <Setter Property="Template">
              <Setter.Value>
                <ControlTemplate TargetType="MenuItem">
                  <Grid>
                    <Border x:Name="row" Background="Transparent" Padding="14,4">
                      <DockPanel>
                        <TextBlock DockPanel.Dock="Right" Text="▸" Margin="12,0,0,0"/>
                        <ContentPresenter ContentSource="Header"/>
                      </DockPanel>
                    </Border>
                    <Popup IsOpen="{TemplateBinding IsSubmenuOpen}" Placement="Right" AllowsTransparency="True" Focusable="False">
                      <Border Background="#252B34" BorderBrush="#4A5463" BorderThickness="1" CornerRadius="6" Padding="0,4" MinWidth="170">
                        <ScrollViewer MaxHeight="420" VerticalScrollBarVisibility="Auto" CanContentScroll="True">
                          <ItemsPresenter KeyboardNavigation.DirectionalNavigation="Cycle"/>
                        </ScrollViewer>
                      </Border>
                    </Popup>
                  </Grid>
                  <ControlTemplate.Triggers>
                    <Trigger Property="IsHighlighted" Value="True">
                      <Setter TargetName="row" Property="Background" Value="#34404F"/>
                    </Trigger>
                  </ControlTemplate.Triggers>
                </ControlTemplate>
              </Setter.Value>
            </Setter>
          </Style>
          <Style x:Key="Header" TargetType="MenuItem">
            <Setter Property="OverridesDefaultStyle" Value="True"/>
            <Setter Property="Foreground" Value="#8A93A0"/>
            <Setter Property="FontSize" Value="12"/>
            <Setter Property="Template">
              <Setter.Value>
                <ControlTemplate TargetType="MenuItem">
                  <Border BorderBrush="#3A424E" BorderThickness="0,0,0,1" Padding="14,3,14,5" Margin="0,0,0,2">
                    <ContentPresenter ContentSource="Header"/>
                  </Border>
                </ControlTemplate>
              </Setter.Value>
            </Setter>
          </Style>
          <Style x:Key="Line" TargetType="Separator">
            <Setter Property="OverridesDefaultStyle" Value="True"/>
            <Setter Property="Template">
              <Setter.Value>
                <ControlTemplate TargetType="Separator">
                  <Border Height="1" Background="#4A5463" Margin="0,3"/>
                </ControlTemplate>
              </Setter.Value>
            </Setter>
          </Style>
        </ResourceDictionary>
        """;

    // Parsed once per UI thread (WPF styles belong to the thread that made them; tests start one per test).
    [System.ThreadStatic]
    private static ResourceDictionary? _styles;

    internal static Style MenuStyle => Get("Menu");

    private static Style Get(string key) => (Style)(_styles ??= (ResourceDictionary)XamlReader.Parse(Xaml))[key];

    /// <summary>Styles the menu and everything already in it. An item tagged "header" is the title line.</summary>
    internal static ContextMenu Apply(ContextMenu menu)
    {
        menu.Style = MenuStyle;
        foreach (object entry in menu.Items)
        {
            switch (entry)
            {
                case MenuItem item:
                    item.Style = Get(item.Tag is "header" ? "Header" : item.HasItems ? "Sub" : "Item");
                    foreach (object child in item.Items)
                    {
                        ((MenuItem)child).Style = Get("Item");
                    }

                    break;
                case Separator line:
                    line.Style = Get("Line");
                    break;
            }
        }

        return menu;
    }
}
