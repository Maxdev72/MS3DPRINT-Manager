using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Automation;
using MS3DPRINT.Manager.Companion.Pages;
using MS3DPRINT.Manager.Companion.Services;
using MS3DPRINT.Manager.Companion.Ui;
using MS3DPRINT.Manager.Core.Mobile;

namespace MS3DPRINT.Manager.Companion;

/// <summary>
/// Frame of the app: the workshop read straight from Nextcloud (four sections in the bottom bar) and the Réglages screen.
/// Without a connection only Réglages is shown, opened on the connection assistant.
/// </summary>
public sealed class MainView : UserControl
{
    private static readonly string[] Sections = ["Tâches", "Projets", "Calendrier", "Clients", "Documents"];
    private readonly AppServices _app = AppServices.Current;
    private readonly AutonomousWorkshopPage _atelier;
    private readonly NextcloudConnectionPage _connection;
    private bool _settings;
    private readonly List<Button> _tabs = [];
    private readonly List<Border> _pills = [];
    private readonly Grid _nav = new() { Background = Pal.Sidebar };
    private readonly TextBlock _title = new() { FontSize = 20, FontWeight = FontWeight.SemiBold, Foreground = Pal.Text, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _sub = new() { FontSize = 12, Foreground = Pal.Faint };
    private readonly Grid _overlay = new() { IsVisible = false, Background = Pal.Scrim };
    private readonly Button _refresh;
    private readonly Button _gear;
    private readonly StackPanel _update = new() { Spacing = 8, Margin = new Thickness(16, 0, 16, 8), IsVisible = false };
    private (AppRelease Release, Button Install)? _awaitingPermission;
    private readonly Border _status = new() { Width = 10, Height = 10, CornerRadius = new CornerRadius(5), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };

    /// <param name="restart">Rebuilt after a change of appearance: the services are already running.</param>
    /// <param name="inSettings">Reopen on Réglages, where the user just changed the appearance.</param>
    public MainView(bool restart = false, bool inSettings = true)
    {
        Background = Pal.Canvas;
        _atelier = new AutonomousWorkshopPage(() => _app.Workshop, OpenSettings, Confirm, WorkshopDocumentOpener.OpenAsync, WorkshopFilePicker.PickAsync,
            address => OpenAsync(address, "Aucune application du téléphone ne peut ouvrir ce lien."), new PhoneAgenda());
        _connection = new NextcloudConnectionPage(() => _app.WorkshopConnection,
            () => _app.StorageProblem ?? _app.WorkshopConnectionProblem ?? _app.Workshop?.Problem,
            _app.ConnectWorkshopAsync, _app.DisconnectWorkshopAsync, () => Show(settings: false), Confirm, () => _app.Workshop?.PendingCount ?? 0,
            OpenBrowserAsync, synchronize: _app.RefreshWorkshopAsync, describe: Describe, legacyUnsent: () => _app.LegacyUnsent,
            version: () => "Version " + AppUpdater.InstalledName, trials: (() => AppUpdater.Trials, on => { AppUpdater.Trials = on; _update.IsVisible = false; _ = CheckUpdateAsync(); }), report: LastError.Record, lastError: LastError.Read, network: AndroidNetwork.Handler,
            appearance: (Appearance.Read, look => { Appearance.Write(look); (Avalonia.Application.Current as App)?.ApplyAppearance(look); }));
        _atelier.SectionChanged += PaintNavigation;
        AttachedToVisualTree += (_, _) => PaintSystemBar();
        _app.Changed += OnAppChanged;

        _refresh = IconButton(Glyph.Refresh, "Synchroniser l’atelier");
        _refresh.Click += async (_, _) => { _refresh.IsEnabled = false; try { await _app.RefreshWorkshopAsync(); } finally { _refresh.IsEnabled = true; } };
        _gear = IconButton(Glyph.Settings, "Réglages");
        _gear.Click += (_, _) => { if (_settings) Leave(); else OpenSettings(); };
        var subLine = new StackPanel { Orientation = Orientation.Horizontal, Children = { _status, _sub } };
        var titleBlock = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { _title, subLine } };
        var logo = Look.Logo(38); logo.Margin = new Thickness(0, 0, 12, 0); logo.VerticalAlignment = VerticalAlignment.Center;
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Children = { _refresh, _gear } };
        var bar = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Margin = new Thickness(18, 10, 8, 8), Children = { logo, titleBlock, actions } };
        Grid.SetColumn(titleBlock, 1); Grid.SetColumn(actions, 2);

        string[] icons = [Glyph.Check, Glyph.Projects, Glyph.Calendar, Glyph.Users, Glyph.File];
        for (var i = 0; i < Sections.Length; i++)
        {
            _nav.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
            var section = Sections[i];
            var pill = new Border { CornerRadius = new CornerRadius(16), Padding = new Thickness(12, 4), HorizontalAlignment = HorizontalAlignment.Center, Child = Glyph.Icon(icons[i], 24, Pal.Faint) };
            _pills.Add(pill);
            var content = new StackPanel { Spacing = 2, HorizontalAlignment = HorizontalAlignment.Center, Children = { pill, new TextBlock { Text = section, FontSize = 11, Foreground = Pal.Faint, HorizontalAlignment = HorizontalAlignment.Center } } };
            var tab = new Button { Content = content, Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, MinHeight = 62, Padding = new Thickness(0, 6), CornerRadius = new CornerRadius(0) };
            tab.Click += (_, _) => GoSection(section);
            AutomationProperties.SetName(tab, "Onglet " + section);
            Grid.SetColumn(tab, i); _tabs.Add(tab); _nav.Children.Add(tab);
        }

        var host = new Grid { Children = { _atelier, _connection } };
        var root = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto") };
        Grid.SetRow(_update, 1); Grid.SetRow(host, 2); Grid.SetRow(_nav, 3);
        root.Children.Add(bar); root.Children.Add(_update); root.Children.Add(host); root.Children.Add(_nav);
        Content = new Grid { Children = { root, _overlay } };
        _atelier.SelectSection("Tâches");
        Show(settings: true);
        if (restart) { Show(settings: inSettings); return; }
        Loaded += async (_, _) =>
        {
            await _app.InitializeAsync();
            Show(settings: _app.Workshop is null);
            await CheckUpdateAsync();
        };
    }

    private void OnAppChanged() => Avalonia.Threading.Dispatcher.UIThread.Post(() => { _atelier.Refresh(); _connection.Refresh(); UpdateChrome(); });

    /// <summary>Detaches from the shared services before a rebuilt frame replaces this one.</summary>
    public void Retire() => _app.Changed -= OnAppChanged;

    /// <summary>The Android status and navigation bars take the page's ground, so the app reads edge to edge in both themes.</summary>
    private void PaintSystemBar()
    {
        if (TopLevel.GetTopLevel(this)?.InsetsManager is { } insets) insets.SystemBarColor = Pal.Canvas.Color;
    }

    private static Button IconButton(string glyph, string name)
    {
        var button = new Button { Content = Glyph.Icon(glyph, 22, Pal.Muted), Background = Brushes.Transparent, MinWidth = 48, MinHeight = 48, Padding = new Thickness(0) };
        AutomationProperties.SetName(button, name);
        return button;
    }

    /// <summary>The Android back button: closes a sheet, then a form or folder, then Réglages; false lets the app go to the background.</summary>
    public bool HandleBack()
    {
        if (_overlay.IsVisible) { _overlay.IsVisible = false; return true; }
        if (_settings)
        {
            if (_app.Workshop is null) return false;
            Leave(); return true;
        }
        if (_atelier.CanGoBack) { _atelier.RequestBack(); return true; }
        if (_atelier.SelectedSection != "Tâches") { GoSection("Tâches"); return true; }
        return false;
    }

    private static Task OpenBrowserAsync(Uri address) => OpenAsync(address, "Aucun navigateur n’est disponible sur ce téléphone.");

    private static Task OpenAsync(Uri address, string missing)
    {
        var activity = MainActivity.Instance ?? throw new IOException("Le navigateur ne peut pas être ouvert.");
        try
        {
            using var intent = new Android.Content.Intent(Android.Content.Intent.ActionView, Android.Net.Uri.Parse(address.AbsoluteUri));
            activity.StartActivity(intent);
        }
        catch (Java.Lang.Exception exception) { throw new IOException(missing, exception); }
        return Task.CompletedTask;
    }

    public void Resumed()
    {
        _ = _app.RefreshWorkshopAsync();
        // Back from Android's « install unknown apps » screen with the permission granted: carry on without a second tap.
        if (_awaitingPermission is { } waiting && AppUpdater.CanInstall)
        {
            _awaitingPermission = null;
            _ = InstallUpdateAsync(waiting.Release, waiting.Install);
        }
        else _ = CheckUpdateAsync();
    }

    private async Task CheckUpdateAsync()
    {
        if (await AppUpdater.CheckAsync() is { } release) ShowUpdate(release);
    }

    /// <summary>The banner announcing a newer Compagnon on GitHub, with its install button.</summary>
    private void ShowUpdate(AppRelease release, string? problem = null)
    {
        _update.Children.Clear();
        _update.Children.Add(Ui.Ui.Banner(problem ?? $"Nouvelle version {release.Label} disponible", problem is null ? BannerKind.Info : BannerKind.Error));
        var install = Ui.Ui.Primary("Mettre à jour", Glyph.Upload);
        install.Name = "AppUpdateInstall";
        AutomationProperties.SetName(install, "Mettre à jour");
        install.Click += async (_, _) => await InstallUpdateAsync(release, install);
        _update.Children.Add(install);
        _update.IsVisible = true;
    }

    private async Task InstallUpdateAsync(AppRelease release, Button install)
    {
        install.IsEnabled = false;
        while (_update.Children.Count > 2) _update.Children.RemoveAt(2); // the previous attempt's line
        var state = Ui.Ui.Muted("Envoi du travail en attente…", 13);
        _update.Children.Add(state);
        try
        {
            if (_app.Workshop?.PendingCount > 0) await _app.RefreshWorkshopAsync();
            if (_app.Workshop?.PendingCount > 0)
            {
                // Sync failed or was already running: never install over work that Nextcloud has not received yet.
                var problem = _app.Workshop?.Problem ?? _app.WorkshopConnectionProblem;
                ShowUpdate(release, "Travail non envoyé : synchronisez avant de mettre à jour." + (problem is null ? "" : " " + problem));
                return;
            }
            state.Text = "Téléchargement…";
            var allowed = AppUpdater.CanInstall;
            await AppUpdater.InstallAsync(release, new Progress<double>(done => state.Text = $"Téléchargement… {done:P0}"));
            state.Text = "Installation demandée à Android. Suivez ses instructions si elles s’affichent.";
            install.IsEnabled = true; // lets the user try again if they declined Android's question
            if (!allowed) _awaitingPermission = (release, install);
        }
        catch (Exception exception) when (exception is IOException or HttpRequestException or TaskCanceledException or UnauthorizedAccessException)
        {
            ShowUpdate(release, exception is IOException ? exception.Message : "Téléchargement impossible pour le moment. Réessayez plus tard.");
        }
    }

    public void Suspended() { }

    private void OpenSettings() => _atelier.RequestLeave(() => Show(settings: true));

    private void Leave() => _connection.RequestLeave(() => Show(settings: _app.Workshop is null));

    private void GoSection(string section)
    {
        if (_settings) { _connection.RequestLeave(() => { Show(settings: false); _atelier.SelectSection(section); }); return; }
        _atelier.SelectSection(section);
    }

    private void Show(bool settings)
    {
        _settings = settings || _app.Workshop is null;
        _connection.IsVisible = _settings;
        _atelier.IsVisible = !_settings;
        _nav.IsVisible = _refresh.IsVisible = _gear.IsVisible = _app.Workshop is not null;
        if (_settings) _connection.Refresh(); else _atelier.Refresh();
        PaintNavigation();
        UpdateChrome();
    }

    private void PaintNavigation()
    {
        for (var i = 0; i < Sections.Length; i++)
        {
            var on = !_settings && _atelier.SelectedSection == Sections[i];
            var content = (StackPanel)_tabs[i].Content!;
            _pills[i].Background = on ? Pal.AccentSoft : Brushes.Transparent;
            Glyph.Paint(_pills[i].Child!, on ? Pal.Accent : Pal.Faint);
            ((TextBlock)content.Children[1]).Foreground = on ? Pal.Accent : Pal.Faint;
            ((TextBlock)content.Children[1]).FontWeight = on ? FontWeight.SemiBold : FontWeight.Normal;
        }
        Glyph.Paint((Control)_gear.Content!, _settings ? Pal.Accent : Pal.Muted);
        UpdateChrome();
    }

    private string Describe()
    {
        var workshop = _app.Workshop;
        return workshop?.State is not { } state ? "Non connecté"
            : workshop.IsBusy ? "Synchronisation…"
            : workshop.Problem is not null || _app.WorkshopConnectionProblem is not null ? "Hors ligne · travail conservé sur le téléphone"
            : "Synchronisé " + Ago(state.RefreshedAt) + (workshop.PendingCount > 0 ? $" · {workshop.PendingCount} en attente" : "");
    }

    private void UpdateChrome()
    {
        _title.Text = _settings ? "Réglages" : _atelier.SelectedSection;
        var workshop = _app.Workshop;
        _sub.Text = _app.StorageProblem ?? Describe();
        var trouble = _app.StorageProblem is not null || workshop?.Problem is not null || _app.WorkshopConnectionProblem is not null;
        _sub.Foreground = _app.StorageProblem is not null ? Pal.Danger : trouble ? Pal.Warning : Pal.Faint;
        _status.Background = _app.StorageProblem is not null ? Pal.Danger : workshop?.State is null ? Pal.Faint : trouble ? Pal.Warning : Pal.Success;
    }

    private static string Ago(DateTimeOffset when)
    {
        var span = DateTimeOffset.Now - when;
        if (span < TimeSpan.FromMinutes(1)) return "à l’instant";
        if (span < TimeSpan.FromHours(1)) return $"il y a {(int)span.TotalMinutes} min";
        if (span < TimeSpan.FromDays(1)) return $"il y a {(int)span.TotalHours} h";
        return $"il y a {(int)span.TotalDays} j";
    }

    /// <summary>A sheet asking before anything is deleted; Cancel is the first and default choice.</summary>
    private void Confirm(string title, string message, Action onYes)
    {
        _overlay.Children.Clear();
        var cancel = Ui.Ui.Secondary("Annuler"); cancel.Click += (_, _) => _overlay.IsVisible = false;
        var yes = Ui.Ui.Danger("Confirmer", Glyph.Trash); yes.Click += (_, _) => { _overlay.IsVisible = false; onYes(); };
        var sheet = new Border
        {
            Background = Pal.Surface, BorderBrush = Pal.Border, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(18, 18, 0, 0), Padding = new Thickness(20, 22, 20, 24), VerticalAlignment = VerticalAlignment.Bottom,
            Child = new StackPanel { Spacing = 14, Children = { Ui.Ui.Text(title, 20, Pal.Text, bold: true), Ui.Ui.Muted(message, 15), cancel, yes } }
        };
        _overlay.Children.Add(sheet);
        _overlay.IsVisible = true;
        Avalonia.Threading.Dispatcher.UIThread.Post(() => cancel.Focus());
    }
}
