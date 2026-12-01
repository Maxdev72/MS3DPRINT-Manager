using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using MS3DPRINT.Manager.Core.ModelSearch;

namespace MS3DPRINT.Manager.Windows.Blazor;

/// <summary>
/// The 3D-model search browser (ModelBrowserView): one tab per site, back, forward, reload, an address box and « open outside ».
/// It keeps the browser profile of the current version (logins stay), and what it downloads goes to the buffer folder, where
/// the application offers the finished 3D files.
/// </summary>
internal sealed class ModelBrowserWindow : Window
{
    private static readonly string WebDataFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify), "MS3DPRINT Manager", "webview");
    private static Task<CoreWebView2Environment>? _environment;

    private readonly TabControl _tabs = new();
    private readonly string _downloads;

    public ModelBrowserWindow(string downloadFolder)
    {
        _downloads = downloadFolder;
        Title = "Modèles 3D · MS3DPRINT Manager";
        Width = 1280; Height = 860; MinWidth = 640; MinHeight = 480;
        Content = _tabs;
    }

    /// <summary>Opens each address in a tab (a site already open in a tab is reused) and shows the first one.</summary>
    public void Open(IReadOnlyList<(string Title, string Url)> pages)
    {
        TabItem? first = null;
        foreach (var (title, url) in pages)
        {
            var tab = _tabs.Items.OfType<TabItem>().FirstOrDefault(t => (string?)t.Tag == title) ?? AddTab(title);
            if (tab.Content is DockPanel { Children: [_, WebView2 view] }) Navigate(view, url, tab);
            first ??= tab;
        }
        if (first is not null) _tabs.SelectedItem = first;
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }

    private TabItem AddTab(string title)
    {
        var view = new WebView2();
        var back = Tool("◀", "Page précédente", () => { if (view.CanGoBack) view.GoBack(); });
        var forward = Tool("▶", "Page suivante", () => { if (view.CanGoForward) view.GoForward(); });
        var reload = Tool("⟳", "Actualiser", () => view.Reload());
        var address = new TextBox { VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 6, 0), MinHeight = 30 };
        address.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            if (ModelSearchUrlBuilder.FromAddressBar(address.Text) is { } uri) view.Source = uri;
        };
        var outside = Tool("Ouvrir dans le navigateur", "Ouvrir cette page dans le navigateur de Windows", () =>
        {
            if (view.Source is { Scheme: "https" or "http" } page) System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(page.AbsoluteUri) { UseShellExecute = true })?.Dispose();
        });
        var bar = new DockPanel { Margin = new Thickness(6), LastChildFill = true };
        foreach (var button in new[] { back, forward, reload }) { DockPanel.SetDock(button, Dock.Left); bar.Children.Add(button); }
        DockPanel.SetDock(outside, Dock.Right); bar.Children.Add(outside);
        bar.Children.Add(address);
        var page = new DockPanel();
        DockPanel.SetDock(bar, Dock.Top);
        page.Children.Add(bar);
        page.Children.Add(view);

        var close = new Button { Content = "✕", Padding = new Thickness(4, 0, 4, 0), Margin = new Thickness(6, 0, 0, 0), BorderThickness = new Thickness(0), Background = null, ToolTip = "Fermer l’onglet" };
        var header = new StackPanel { Orientation = Orientation.Horizontal, Children = { new TextBlock { Text = title, VerticalAlignment = VerticalAlignment.Center }, close } };
        var tab = new TabItem { Header = header, Content = page, Tag = title };
        close.Click += (_, _) => { _tabs.Items.Remove(tab); view.Dispose(); if (_tabs.Items.Count == 0) Close(); };
        _tabs.Items.Add(tab);
        view.SourceChanged += (_, _) => address.Text = view.Source?.AbsoluteUri ?? "";
        _ = Prepare(view, tab);
        return tab;
    }

    private static Button Tool(string text, string tip, Action click)
    {
        var button = new Button { Content = text, ToolTip = tip, MinWidth = 34, MinHeight = 30, Margin = new Thickness(2, 0, 2, 0), Padding = new Thickness(8, 0, 8, 0) };
        button.Click += (_, _) => click();
        return button;
    }

    private async Task Prepare(WebView2 view, TabItem tab)
    {
        try
        {
            _environment ??= CoreWebView2Environment.CreateAsync(null, WebDataFolder);
            await view.EnsureCoreWebView2Async(await _environment);
            var core = view.CoreWebView2;
            // Downloads go to the buffer, without the browser's own download bubble.
            core.DownloadStarting += (_, e) =>
            {
                Directory.CreateDirectory(_downloads);
                e.ResultFilePath = Path.Combine(_downloads, Path.GetFileName(e.ResultFilePath));
                e.Handled = true;
            };
            // A link that opens a new window opens a tab here instead.
            core.NewWindowRequested += (_, e) =>
            {
                e.Handled = true;
                var added = AddTab(new Uri(e.Uri).Host);
                if (added.Content is DockPanel { Children: [_, WebView2 other] }) Navigate(other, e.Uri, added);
                _tabs.SelectedItem = added;
            };
            core.DocumentTitleChanged += (_, _) => { if (tab.Header is StackPanel { Children: [TextBlock label, ..] }) label.ToolTip = core.DocumentTitle; };
            if (view.Tag is string pending) { view.Tag = null; core.Navigate(pending); }
        }
        catch (Exception exception) when (exception is WebView2RuntimeNotFoundException or InvalidOperationException or ArgumentException or System.Runtime.InteropServices.COMException)
        {
            MS3DPRINT.Manager.Desktop.ErrorLog.Write(exception);
        }
    }

    /// <summary>A tab whose browser is still starting keeps the address and loads it once ready.</summary>
    private static void Navigate(WebView2 view, string url, TabItem tab)
    {
        if (view.CoreWebView2 is { } core) core.Navigate(url);
        else view.Tag = url;
    }
}
