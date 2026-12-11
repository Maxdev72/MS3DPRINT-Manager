using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;

namespace MS3DPRINT.Manager.Windows.Blazor;

/// <summary>
/// The look of the page (app.css, .shell[data-theme]) for a menu drawn by the window: panel, line, text, hover, 10 px
/// corners, Segoe UI 14 px. Colours copied from app.css; change both together.
/// </summary>
internal static class ThemedMenu
{
    private static readonly Lazy<ResourceDictionary> Dark = new(() => Styles("#131316", "#26262B", "#F4F4F5", "#A1A1AA", "#1E1E22", "#8CA0FF", "0.45"));
    private static readonly Lazy<ResourceDictionary> Light = new(() => Styles("#FFFFFF", "#E2E2E4", "#18181B", "#52525B", "#F2F2F3", "#3454E6", "0.16"));

    public static void Apply(ContextMenu menu, bool dark) => menu.Resources.MergedDictionaries.Add(dark ? Dark.Value : Light.Value);

    private static ResourceDictionary Styles(string panel, string line, string text, string muted, string hover, string accent, string shadow) =>
        (ResourceDictionary)XamlReader.Parse($$"""
        <ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                            xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
          <Style TargetType="ContextMenu">
            <Setter Property="OverridesDefaultStyle" Value="True" />
            <Setter Property="HasDropShadow" Value="False" />
            <Setter Property="FontFamily" Value="Segoe UI Variable Text, Segoe UI" />
            <Setter Property="FontSize" Value="14" />
            <Setter Property="Foreground" Value="{{text}}" />
            <Setter Property="Template">
              <Setter.Value>
                <ControlTemplate TargetType="ContextMenu">
                  <Border Margin="0,0,14,14" Padding="4" MinWidth="220" Background="{{panel}}" BorderBrush="{{line}}" BorderThickness="1" CornerRadius="10">
                    <Border.Effect><DropShadowEffect BlurRadius="18" ShadowDepth="4" Direction="270" Opacity="{{shadow}}" Color="Black" /></Border.Effect>
                    <StackPanel IsItemsHost="True" KeyboardNavigation.DirectionalNavigation="Cycle" />
                  </Border>
                </ControlTemplate>
              </Setter.Value>
            </Setter>
          </Style>
          <Style TargetType="MenuItem">
            <Setter Property="OverridesDefaultStyle" Value="True" />
            <Setter Property="Foreground" Value="{{text}}" />
            <Setter Property="Template">
              <Setter.Value>
                <ControlTemplate TargetType="MenuItem">
                  <Border x:Name="Row" Padding="10,6" CornerRadius="6" Background="Transparent">
                    <Grid>
                      <Grid.ColumnDefinitions><ColumnDefinition Width="*" /><ColumnDefinition Width="Auto" /></Grid.ColumnDefinitions>
                      <ContentPresenter ContentSource="Header" RecognizesAccessKey="True" VerticalAlignment="Center" />
                      <TextBlock Grid.Column="1" Margin="24,0,0,0" Text="{TemplateBinding InputGestureText}" Foreground="{{muted}}" FontSize="12" VerticalAlignment="Center" />
                    </Grid>
                  </Border>
                  <ControlTemplate.Triggers>
                    <Trigger Property="IsHighlighted" Value="True">
                      <Setter TargetName="Row" Property="Background" Value="{{hover}}" />
                    </Trigger>
                    <Trigger Property="IsEnabled" Value="False">
                      <Setter Property="Opacity" Value="0.45" />
                    </Trigger>
                  </ControlTemplate.Triggers>
                </ControlTemplate>
              </Setter.Value>
            </Setter>
          </Style>
          <Style x:Key="Correction" TargetType="MenuItem" BasedOn="{StaticResource {x:Type MenuItem} }">
            <Setter Property="Foreground" Value="{{accent}}" />
            <Setter Property="FontWeight" Value="SemiBold" />
          </Style>
          <Style x:Key="{x:Static MenuItem.SeparatorStyleKey}" TargetType="Separator">
            <Setter Property="OverridesDefaultStyle" Value="True" />
            <Setter Property="Template">
              <Setter.Value>
                <ControlTemplate TargetType="Separator"><Border Height="1" Margin="8,4" Background="{{line}}" /></ControlTemplate>
              </Setter.Value>
            </Setter>
          </Style>
        </ResourceDictionary>
        """);
}
