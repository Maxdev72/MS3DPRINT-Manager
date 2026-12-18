using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.AspNetCore.Components.WebView.Wpf;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Web.WebView2.Core;
using MS3DPRINT.Manager.Core.Storage;
using MS3DPRINT.Manager.Desktop;
using MS3DPRINT.Manager.Ui.Platform;

namespace MS3DPRINT.Manager.Windows.Blazor;

/// <summary>
/// A window of the application: it only hosts Blazor pages; everything visible is HTML/CSS from MS3DPRINT.Manager.Ui.
/// The main window starts on the home page; other windows (Surveillance, more full windows for a second screen) start on
/// their own page and share the services: one mail link, one printer link, one camera stream whatever the number of windows.
/// </summary>
internal sealed class MainWindow : Window
{
    private readonly WpfDesktop _desktop;
    private readonly WindowDesktop _window;
    private readonly UiPreferences _preferences;
    private readonly WindowPlacementFile? _placement;
    private readonly bool _main;

    /// <param name="main">The first window: closing it closes the application; the others close alone.</param>
    /// <param name="placement">Where the window was; the main window always uses window.json.</param>
    public MainWindow(IServiceProvider services, string startPath = "/", string title = "MS3DPRINT Manager", bool main = true, WindowPlacementFile? placement = null)
    {
        _desktop = (WpfDesktop)services.GetRequiredService<IDesktop>();
        _preferences = services.GetRequiredService<UiPreferences>();
        _main = main;
        _window = new WindowDesktop(_desktop, this, main);
        if (main) _desktop.Main = _window;
        Closed += (_, _) => _window.Dispose();
        services = new WindowServices(services, _window);
        Title = title;
        Width = main ? 1440 : 1200;
        Height = main ? 920 : 800;
        MinWidth = 640;
        MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        // Same colour as the page background, so nothing flashes white while WebView2 starts.
        Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x0B, 0x0D));

        Content = NewView(services, startPath);
        StateChanged += (_, _) => Fit();
        IsVisibleChanged += (_, _) => Fit();
        // After sleep WebView2 rebuilds its Direct3D surface; for a window hidden in the notification area or minimised it
        // fails, and the page stays blank for good. Such a window gets a new view the next time it is shown or clicked.
        Action lost = () => _redraw = true;
        DisplayLost += lost;
        Closed += (_, _) => DisplayLost -= lost;
        Activated += (_, _) => Redraw(services, startPath);
        _redrawView = () => Redraw(services, startPath);

        // Size and place kept between launches, in the files of the current version.
        placement = _placement = main ? new WindowPlacementFile("window.json") : placement;
        placement?.Restore(this);
        Closing += (_, e) =>
        {
            if (main && !_desktop.Quitting)
            {
                // The close button reduces to the notification area or quits, as the user chose; the first time it asks.
                var action = placement!.CloseAction;
                if (action == "tray") { e.Cancel = true; _desktop.MinimizeToTray(this); return; }
                if (action is null) { e.Cancel = true; _desktop.RaiseCloseRequested(); return; }
            }
            // The application ends with the main window: the other windows keep their page and place for the next start.
            if (main) _desktop.EndSession();
            SavePlacement();
        };
        Microsoft.Win32.SystemEvents.PowerModeChanged += OnPowerModeChanged;
        Closed += (_, _) => Microsoft.Win32.SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        SourceInitialized += (_, _) => UseDarkTitleBar(new WindowInteropHelper(this).Handle);
        if (main) Activated += (_, _) => _desktop.RaiseActivated();

        // Mouse side buttons, and the Back/Forward keys some mice and keyboards send instead: WebView2 in composition mode
        // does not reliably pass them to the page, so the window takes them and plays the header's arrows (ms3d.back).
        PreviewMouseDown += (_, e) => { if (e.ChangedButton is MouseButton.XButton1 or MouseButton.XButton2) { e.Handled = true; Side(e.ChangedButton == MouseButton.XButton2); } };
        PreviewMouseUp += (_, e) => { if (e.ChangedButton is MouseButton.XButton1 or MouseButton.XButton2) e.Handled = true; };
        CommandBindings.Add(new CommandBinding(NavigationCommands.BrowseBack, (_, _) => Side(false)));
        CommandBindings.Add(new CommandBinding(NavigationCommands.BrowseForward, (_, _) => Side(true)));
    }

    private DateTime _lastSide;

    // One press can arrive twice (the button, then the Back command Windows makes of it): the second is ignored.
    private void Side(bool forward)
    {
        var now = DateTime.UtcNow;
        if (now - _lastSide < TimeSpan.FromMilliseconds(400) || _web is not { } web) return;
        _lastSide = now;
        try { _ = web.ExecuteScriptAsync(forward ? "history.forward()" : "window.ms3d?.back()"); }
        catch (Exception exception) when (exception is COMException or InvalidOperationException) { ErrorLog.Write(exception); }
    }

    private BlazorWebView? _view;
    private CoreWebView2? _web;
    private bool _redraw;
    private Action? _redrawView;
    private static event Action? DisplayLost;

    /// <summary>WebView2 could not rebuild its drawing surface after a display change (see Program).</summary>
    internal static void OnDisplayLost() => DisplayLost?.Invoke();

    private void Redraw(IServiceProvider services, string startPath)
    {
        if (!_redraw || !IsVisible || WindowState == WindowState.Minimized || _view is not { } view) return;
        _redraw = false;
        ErrorLog.Write(new InvalidOperationException("WebView2 : surface perdue après une mise en veille, vue reconstruite."));
        Dispatcher.BeginInvoke(() => Recreate(view, services, startPath));
    }
    private readonly Queue<DateTime> _recreations = new();

    // Out of sight (minimised or in the notification area), the pages give memory back; they keep running.
    // The page is told it is hidden too (document.hidden): cameras and animations stop until it shows again.
    private void Fit()
    {
        if (_view is not { } view || _web is not { } web) return;
        try
        {
            var hidden = WindowState == WindowState.Minimized || !IsVisible;
            if (!hidden) { _redrawView?.Invoke(); _window.OnShown(); }
            view.Visibility = hidden ? Visibility.Hidden : Visibility.Visible;
            web.MemoryUsageTargetLevel = hidden ? CoreWebView2MemoryUsageTargetLevel.Low : CoreWebView2MemoryUsageTargetLevel.Normal;
        }
        catch (Exception exception) when (exception is COMException or InvalidOperationException or ObjectDisposedException) { ErrorLog.Write(exception); }
    }

    // The old view is detached then disposed; the new one has the same page, services and profile folder.
    private void Recreate(BlazorWebView old, IServiceProvider services, string startPath)
    {
        if (_view != old) return; // already replaced
        var now = DateTime.UtcNow;
        while (_recreations.Count > 0 && now - _recreations.Peek() > TimeSpan.FromSeconds(60)) _recreations.Dequeue();
        if (_recreations.Count >= 3) { ErrorLog.Write(new InvalidOperationException("WebView2 : vue reconstruite 3 fois en 60 s, abandon.")); return; }
        _recreations.Enqueue(now);
        _web = null;
        Content = NewView(services, startPath);
        try { ((IDisposable)old).Dispose(); } catch (Exception exception) when (exception is COMException or InvalidOperationException or ObjectDisposedException) { ErrorLog.Write(exception); }
    }

    private BlazorWebView NewView(IServiceProvider services, string startPath)
    {
        var view = _view = new BlazorWebView { HostPage = @"wwwroot\index.html", Services = services, StartPath = startPath };
        view.RootComponents.Add(new RootComponent { Selector = "#app", ComponentType = typeof(Ui.App) });
        AcceptFileDrops(view);
        // WebView2 profile with the user's data, not next to the executable that Velopack replaces at each update.
        // A test run (MS3DPRINT_WINDOW_FILE) gets its own profile, so it never joins the browser of the installed application.
        view.BlazorWebViewInitializing += (_, e) => e.UserDataFolder = Environment.GetEnvironmentVariable("MS3DPRINT_WINDOW_FILE") is { } test
            ? Path.Combine(Path.GetDirectoryName(test)!, "WebView2") : Path.Combine(ApplicationPaths.DataDirectory, "WebView2");
        view.BlazorWebViewInitialized += (_, e) =>
        {
            e.WebView.DefaultBackgroundColor = System.Drawing.Color.FromArgb(0x0B, 0x0B, 0x0D);
            ServeLocalResources(e.WebView.CoreWebView2);
            e.WebView.CoreWebView2.WebMessageReceived += (_, message) => OnMessage(message);
            // An element shown full screen (Surveillance): the window fills the screen while it lasts.
            e.WebView.CoreWebView2.ContainsFullScreenElementChanged += (_, _) => FillScreen(e.WebView.CoreWebView2.ContainsFullScreenElement);
            var web = _web = e.WebView.CoreWebView2;
            // Ctrl+click, middle click or Maj+click on a link of the menu: that page in one more window (second screen).
            // Any other address is left to WebView2, as before.
            web.NewWindowRequested += (_, request) =>
            {
                if (PageOf(request.Uri) is not { } page) return;
                request.Handled = true;
                Dispatcher.BeginInvoke(() => _desktop.NewWindow(page));
            };
            // BlazorWebView turns the engine's menus off, and then the right click raises nothing: on again, drawn below.
            web.Settings.AreDefaultContextMenusEnabled = true;
            web.ContextMenuRequested += OnContextMenuRequested;
            web.ProcessFailed += (_, failure) =>
            {
                if (_view != view) return; // a view already replaced
                var action = WebViewRecovery.Decide((int)failure.ProcessFailedKind);
                var done = action switch { WebViewRecovery.RecoveryAction.Reload => "page rechargée", WebViewRecovery.RecoveryAction.Recreate => "vue reconstruite", _ => "rien à faire" };
                ErrorLog.Write(new InvalidOperationException("WebView2 : processus arrêté (" + failure.ProcessFailedKind + "), " + done + "."));
                switch (action)
                {
                    case WebViewRecovery.RecoveryAction.Reload: Dispatcher.BeginInvoke(() => web.Reload()); break;
                    case WebViewRecovery.RecoveryAction.Recreate: Dispatcher.BeginInvoke(() => Recreate(view, services, startPath)); break;
                }
            };
        };
        return view;
    }

    /// <summary>
    /// Right click in a text field: corrections of the word underlined, « Ajouter au dictionnaire », then cut, copy, paste.
    /// WebView2 hosted in composition mode draws no menu of its own, the window has to; elsewhere nothing, as before.
    /// </summary>
    private void OnContextMenuRequested(object? sender, CoreWebView2ContextMenuRequestedEventArgs e)
    {
        e.Handled = true;
        if (!e.ContextMenuTarget.IsEditable || sender is not CoreWebView2 web) return;
        var deferral = e.GetDeferral();
        var menu = new System.Windows.Controls.ContextMenu();
        ThemedMenu.Apply(menu, _preferences.Dark);
        // Chromium selects the word right-clicked; its spelling items come without labels here, Windows gives them.
        var word = e.ContextMenuTarget.HasSelection ? e.ContextMenuTarget.SelectionText.Trim() : "";
        var corrections = WindowsSpelling.Suggest(word);
        foreach (var correction in corrections)
        {
            var entry = new System.Windows.Controls.MenuItem { Header = correction.Replace("_", "__"), Style = (Style)menu.FindResource("Correction") };
            entry.Click += (_, _) => _ = web.ExecuteScriptAsync("document.execCommand('insertText', false, " + JsonSerializer.Serialize(correction) + ")");
            menu.Items.Add(entry);
        }
        if (corrections.Count > 0)
        {
            var add = new System.Windows.Controls.MenuItem { Header = "Ajouter « " + word.Replace("_", "__") + " » au dictionnaire" };
            // Windows' dictionary is the one WebView2 reads: the underline goes at the next check of the field.
            add.Click += (_, _) => WindowsSpelling.Add(word);
            menu.Items.Add(add);
            menu.Items.Add(new System.Windows.Controls.Separator());
        }
        foreach (var item in e.MenuItems)
        {
            // Kept: the editing commands (annuler, couper, copier, coller…); not the empty spelling items, the submenus
            // (Outils supplémentaires) nor « Inspecter ».
            if (item.Kind == CoreWebView2ContextMenuItemKind.Separator)
            {
                if (menu.Items.Count > 0 && menu.Items[^1] is not System.Windows.Controls.Separator) menu.Items.Add(new System.Windows.Controls.Separator());
                continue;
            }
            if (item.Kind == CoreWebView2ContextMenuItemKind.Submenu || item.Name is "spellCheck" or "inspectElement" || item.Label.Trim().Length == 0) continue;
            var id = item.CommandId;
            var command = new System.Windows.Controls.MenuItem
            {
                // WebView2 marks the access key with &, WPF with _.
                Header = item.Label.Replace("_", "__").Replace('&', '_'),
                IsEnabled = item.IsEnabled,
                InputGestureText = item.ShortcutKeyDescription
            };
            command.Click += (_, _) => e.SelectedCommandId = id;
            menu.Items.Add(command);
        }
        while (menu.Items.Count > 0 && menu.Items[^1] is System.Windows.Controls.Separator) menu.Items.RemoveAt(menu.Items.Count - 1);
        if (menu.Items.Count == 0) { deferral.Complete(); return; }
        // A command chosen is run by WebView2 once the menu is closed (Microsoft's sample does the same).
        menu.Closed += (_, _) => deferral.Complete();
        menu.IsOpen = true;
    }

    // After sleep the renderer may hang without a failure event: ask the page for a sign of life.
    private async void OnPowerModeChanged(object? sender, Microsoft.Win32.PowerModeChangedEventArgs change)
    {
        if (change.Mode != Microsoft.Win32.PowerModes.Resume) return;
        await Task.Delay(TimeSpan.FromSeconds(5));
        try
        {
            await Dispatcher.InvokeAsync(async () =>
            {
                if (_web is not { } web) return;
                var alive = web.ExecuteScriptAsync("1");
                _ = alive.ContinueWith(x => _ = x.Exception, TaskContinuationOptions.OnlyOnFaulted); // observed even after the timeout
                if (await Task.WhenAny(alive, Task.Delay(TimeSpan.FromSeconds(5))) != alive) web.Reload();
            }).Task.Unwrap();
        }
        catch (Exception exception) when (exception is COMException or InvalidOperationException or ObjectDisposedException) { ErrorLog.Write(exception); }
    }

    public static IServiceProvider BuildServices()
    {
        var services = new ServiceCollection();
        services.AddWpfBlazorWebView();
#if DEBUG
        services.AddBlazorWebViewDeveloperTools();
#endif
        services.AddSingleton<IDesktop, WpfDesktop>();
        services.AddSingleton(_ =>
        {
            var root = new MS3DPRINT.Manager.Core.Storage.WorkspaceLocation().Resolve();
            return new MS3DPRINT.Manager.Services.QuoteInbox(Path.Combine(root, "data", "quote-inbox"),
                MS3DPRINT.Manager.Windows.Remote.WindowsDataProtection.Protect,
                MS3DPRINT.Manager.Windows.Remote.WindowsDataProtection.Unprotect, root);
        });
        // Mailboxes stay on this PC (never in the synced workshop): copy and passwords encrypted for the Windows user.
        services.AddSingleton(provider =>
        {
            var mail = new MS3DPRINT.Manager.Services.MailCenter(Path.Combine(MS3DPRINT.Manager.Core.Storage.ApplicationPaths.DataDirectory, "messagerie"),
                MS3DPRINT.Manager.Windows.Remote.WindowsDataProtection.Protect, MS3DPRINT.Manager.Windows.Remote.WindowsDataProtection.Unprotect);
            // A mail carrying the review page's link marks its client « avis demandé » (docs/plans/2026-12-15-suivi-avis-google.md).
            mail.Sent += (to, body) =>
            {
                try { new MS3DPRINT.Manager.Desktop.Dashboard.WorkspaceProfileEditor().MarkReviewAsked(new MS3DPRINT.Manager.Core.Storage.WorkspaceLocation().Resolve(), to, body, mail.ReadWriting().ReviewLink, DateTimeOffset.Now); }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or System.Text.Json.JsonException) { }
            };
            // A mail to the client of a request waiting on them is its reminder (docs: specs/demandes-refonte.spec.md, R4).
            var requests = provider.GetRequiredService<MS3DPRINT.Manager.Services.QuoteInbox>();
            mail.Sent += (to, body) => _ = requests.MailSentAsync(to);
            return mail;
        });
        services.AddSingleton<MailAlerts>();
        services.AddSingleton<UiPreferences>();
        services.AddSingleton<Notifications>();
        services.AddSingleton(provider => new MobilePublisher(provider.GetRequiredService<Notifications>()));
        // The printers' live links and cameras are shared by every window.
        services.AddSingleton<MS3DPRINT.Manager.Desktop.Printers.PrinterMonitor>();
        services.AddSingleton<MS3DPRINT.Manager.Desktop.Printers.CameraHub>();
        services.AddSingleton<MS3DPRINT.Manager.Desktop.Agenda.GoogleAgenda>();
        // One per window: each window asks its own questions.
        services.AddScoped<Dialogs>();
        services.AddScoped<FileOpener>();
        services.AddScoped<ComposeState>();
        var provider = services.BuildServiceProvider();
        ((WpfDesktop)provider.GetRequiredService<IDesktop>()).Services = provider;
        provider.GetRequiredService<MS3DPRINT.Manager.Desktop.Agenda.GoogleAgenda>().StartAutoSync(() => new MS3DPRINT.Manager.Core.Storage.WorkspaceLocation().Resolve());
        var quotes = provider.GetRequiredService<MS3DPRINT.Manager.Services.QuoteInbox>();
        var mail = provider.GetRequiredService<MS3DPRINT.Manager.Services.MailCenter>();
        // Demandes writes and reads its e-mails through the boxes of Discussions.
        quotes.Mailbox = mail;
        // Clients and requests: their automatic mails count among the main ones everywhere (menu, home, Email).
        mail.KnownAddresses = () => new MS3DPRINT.Manager.Desktop.Dashboard.WorkspaceClientReader().Load(new MS3DPRINT.Manager.Core.Storage.WorkspaceLocation().Resolve())
            .Select(c => c.Profile?.PrimaryContact?.Email ?? "").Concat(quotes.Current.Items.Values.Select(q => q.Data.Email ?? ""));
        mail.Arrived += arrived => _ = quotes.SyncMailAsync();
        // Off the start-up thread: reading a year of mail and matching it to the requests took seconds before the window showed.
        _ = Task.Run(quotes.RunAsync);
        provider.GetRequiredService<MailAlerts>();
        _ = Task.Run(async () =>
        {
            // The IONOS box already set up for the requests becomes the first one of Discussions.
            try { if (quotes.ReadMailSettings() is { } ionos) mail.Adopt("ionos", ionos.Address, ionos.Password); }
            catch (Exception exception) when (exception is IOException or System.Text.Json.JsonException or System.Security.Cryptography.CryptographicException or UnauthorizedAccessException) { ErrorLog.Write(exception); }
            await mail.RunAsync();
        });
        return provider;
    }

    /// <summary>Answers https://local.ms3dprint/{key} (camera images, 3D meshes…) from <see cref="WebResources"/>; 204 while there is nothing yet.</summary>
    private static void ServeLocalResources(CoreWebView2 web)
    {
        web.AddWebResourceRequestedFilter($"https://{WebResources.Host}/*", CoreWebView2WebResourceContext.All);
        web.WebResourceRequested += async (_, e) =>
        {
            var uri = new Uri(e.Request.Uri);
            if (uri.Host != WebResources.Host) return;
            var deferral = e.GetDeferral();
            try
            {
                var resource = await WebResources.Get(uri);
                e.Response = resource is null
                    ? web.Environment.CreateWebResourceResponse(null, 204, "No Content", "Cache-Control: no-store")
                    : web.Environment.CreateWebResourceResponse(new MemoryStream(resource.Data), 200, "OK", $"Content-Type: {resource.ContentType}\r\nCache-Control: no-store\r\n" +
                        // The pages come from https://0.0.0.1: fetch() of another address needs this header.
                        "Access-Control-Allow-Origin: https://0.0.0.1");
            }
            catch (InvalidOperationException exception) when (exception.InnerException is COMException) { } // window closed while the request waited
            catch (Exception exception) { ErrorLog.Write(exception); } // a damaged resource is skipped, the page asks again
            finally { deferral.Complete(); }
        };
    }

    /// <summary>
    /// Files dragged from Explorer. The WPF BlazorWebView hosts WebView2 in composition mode, where a drop from outside never
    /// reaches the page: the window takes it, and drop.js says which zone (data-drop) is under the cursor.
    /// </summary>
    private void AcceptFileDrops(BlazorWebView view)
    {
        var zone = "";
        view.AllowDrop = true;
        async Task<string> ZoneAt(Point at) => _web is { } web
            ? JsonSerializer.Deserialize<string>(await web.ExecuteScriptAsync(FormattableString.Invariant($"window.ms3dprintDropZone?.({at.X}, {at.Y}) ?? ''"))) ?? ""
            : "";
        view.PreviewDragOver += async (_, e) =>
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            e.Effects = zone.Length > 0 ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
            try { zone = await ZoneAt(e.GetPosition(view)); } catch (Exception exception) when (exception is COMException or InvalidOperationException or JsonException) { zone = ""; }
        };
        view.PreviewDragLeave += async (_, _) =>
        {
            zone = "";
            try { if (_web is { } web) await web.ExecuteScriptAsync("window.ms3dprintDropZone?.(null)"); } catch (Exception exception) when (exception is COMException or InvalidOperationException) { }
        };
        view.PreviewDrop += async (_, e) =>
        {
            if (e.Data.GetData(DataFormats.FileDrop) is not string[] paths) return;
            e.Handled = true;
            try
            {
                var target = await ZoneAt(e.GetPosition(view));
                if (_web is { } web) await web.ExecuteScriptAsync("window.ms3dprintDropZone?.(null)");
                if (target.Length > 0 && paths.Length > 0) _window.Dropped(target, paths);
            }
            catch (Exception exception) when (exception is COMException or InvalidOperationException or JsonException) { ErrorLog.Write(exception); }
            zone = "";
        };
    }

    /// <summary>Messages of drop.js: files dropped on a zone (with their real paths) and files dragged out to Explorer.</summary>
    private void OnMessage(CoreWebView2WebMessageReceivedEventArgs message)
    {
        string? json;
        try { json = message.TryGetWebMessageAsString(); } catch (ArgumentException) { return; } // Blazor's own messages
        if (json is null || !json.StartsWith("{\"ms3dprint\"", StringComparison.Ordinal)) return;
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            switch (root.GetProperty("ms3dprint").GetString())
            {
                case "drop":
                    var paths = message.AdditionalObjects?.OfType<CoreWebView2File>().Select(file => file.Path).ToArray() ?? [];
                    if (paths.Length > 0) _window.Dropped(root.GetProperty("zone").GetString() ?? "", paths);
                    break;
                case "drag-out":
                    var files = root.GetProperty("paths").EnumerateArray().Select(p => p.GetString()).OfType<string>()
                        .Where(File.Exists).ToArray(); // only existing files: the page never names anything else
                    // After the WebView2 event returns; the mouse button is still down, so Windows' own drag takes over.
                    if (files.Length > 0)
                        Dispatcher.BeginInvoke(() => DragDrop.DoDragDrop(this, new DataObject(DataFormats.FileDrop, files), DragDropEffects.Copy));
                    break;
            }
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException or COMException)
        { ErrorLog.Write(exception); }
    }

    /// <summary>A page of the application (« projets?statut=… »), or null for any other address.</summary>
    internal static string? PageOf(string address) =>
        Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && uri.Host == "0.0.0.1"
            ? uri.PathAndQuery.TrimStart('/') : null;

    /// <summary>Place and size, and for another full window the page it shows, for the next start.</summary>
    internal void SavePlacement()
    {
        if (_placement is null) return;
        _placement.Save(this);
        try { if (!_main && _web is { } web && PageOf(web.Source) is { } page && !page.StartsWith("fenetre/", StringComparison.Ordinal)) _placement.Page = page; }
        catch (Exception exception) when (exception is COMException or InvalidOperationException) { }
    }

    private WindowState _beforeFullScreen;

    private void FillScreen(bool full)
    {
        if (full)
        {
            _beforeFullScreen = WindowState;
            WindowStyle = WindowStyle.None;
            // Normal first: a window already maximised does not cover the taskbar otherwise.
            WindowState = WindowState.Normal;
            WindowState = WindowState.Maximized;
        }
        else
        {
            WindowStyle = WindowStyle.SingleBorderWindow;
            WindowState = _beforeFullScreen;
        }
    }

    private static void UseDarkTitleBar(IntPtr window)
    {
        const int DwmwaUseImmersiveDarkMode = 20;
        var enabled = 1;
        _ = DwmSetWindowAttribute(window, DwmwaUseImmersiveDarkMode, ref enabled, sizeof(int));
    }

    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}
