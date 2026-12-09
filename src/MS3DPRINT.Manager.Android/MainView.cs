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
    private static readonly string[] Sections = ["Journée", "Demandes", "Projets", "Calendrier", "Clients", "Documents"];
    private static readonly string[] Labels = ["Journée", "Demandes", "Projets", "Agenda", "Clients", "Documents"];
    private readonly AppServices _app = AppServices.Current;
    private readonly AutonomousWorkshopPage _atelier;
    private readonly NextcloudConnectionPage _connection;
    private bool _settings;
    private readonly List<Button> _tabs = [];
    private readonly List<Border> _pills = [];
    private readonly Grid _nav = new() { Background = Pal.Canvas };
    private readonly TextBlock _title = Ui.Ui.Display("", 30);
    private readonly TextBlock _sub = new() { FontSize = 12.5, Foreground = Pal.Muted, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly Grid _overlay = new() { IsVisible = false, Background = Pal.Scrim };
    private readonly Control _gearIcon = Glyph.Icon(Glyph.Gear, 22, Pal.Muted);
    private readonly Button _gear;
    private readonly Button _back;
    private readonly Grid _root = new() { RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto") };
    private readonly StackPanel _update = new() { Spacing = 8, Margin = new Thickness(16, 0, 16, 8), IsVisible = false };
    private (AppRelease Release, Button Install)? _awaitingPermission;
    // Work kept on the phone while Nextcloud is out of reach: a dot on the gear, nothing more.
    private readonly Border _waiting = new() { Width = 9, Height = 9, CornerRadius = new CornerRadius(4.5), Background = Pal.Warning, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, -2, 0), IsVisible = false };
    private readonly StackPanel _subLine = new() { Orientation = Orientation.Horizontal, IsVisible = false };
    private readonly Border _status = new() { Width = 7, Height = 7, CornerRadius = new CornerRadius(3.5), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };

    /// <param name="restart">Rebuilt after a change of appearance: the services are already running.</param>
    /// <param name="inSettings">Reopen on Réglages, where the user just changed the appearance.</param>
    public MainView(bool restart = false, bool inSettings = true)
    {
        Background = Pal.Canvas;
        _atelier = new AutonomousWorkshopPage(() => _app.Workshop, OpenSettings, Confirm, WorkshopDocumentOpener.OpenAsync, WorkshopFilePicker.PickAsync,
            address => OpenAsync(address, "Aucune application du téléphone ne peut ouvrir ce lien."), new PhoneAgenda(), () => _app.Requests);
        _connection = new NextcloudConnectionPage(() => _app.WorkshopConnection,
            () => _app.StorageProblem ?? _app.WorkshopConnectionProblem ?? _app.Workshop?.Problem,
            _app.ConnectWorkshopAsync, _app.DisconnectWorkshopAsync, () => Show(settings: false), Confirm, () => _app.Workshop?.PendingCount ?? 0,
            OpenBrowserAsync, synchronize: _app.RefreshWorkshopAsync, describe: Describe, legacyUnsent: () => _app.LegacyUnsent,
            version: () => "Version " + AppUpdater.InstalledName, trials: (() => AppUpdater.Trials, on => { AppUpdater.Trials = on; _update.IsVisible = false; _ = CheckUpdateAsync(); }), report: LastError.Record, lastError: LastError.Read, network: AndroidNetwork.Handler,
            appearance: (Appearance.Read, look => { Appearance.Write(look); (Avalonia.Application.Current as App)?.ApplyAppearance(look); }));
        _atelier.SectionChanged += PaintNavigation;
        _atelier.PageChanged += UpdateChrome;
        AttachedToVisualTree += (_, _) =>
        {
            PaintSystemBar();
            if (TopLevel.GetTopLevel(this)?.InputPane is { } pane) pane.StateChanged += KeyboardChanged;
        };
        // Moving to another field may change the keypad (text, e-mail, digits) and its height.
        AddHandler(GotFocusEvent, async (_, _) => await Remeasure(), handledEventsToo: true);
        DetachedFromVisualTree += (_, _) =>
        {
            if (TopLevel.GetTopLevel(this)?.InputPane is { } pane) pane.StateChanged -= KeyboardChanged;
        };
        _app.Changed += OnAppChanged;

        _back = IconButton(Glyph.Back, "Retour");
        _back.Margin = new Thickness(-12, 0, 0, 0);
        _back.Click += (_, _) => HandleBack();
        _gear = IconButton(Glyph.Gear, "Réglages");
        _gear.Content = new Grid { Children = { _gearIcon, _waiting } };
        _gear.Click += (_, _) => { if (_settings) Leave(); else OpenSettings(); };
        _subLine.Children.Add(_status); _subLine.Children.Add(_sub);
        // The sync stays out of sight; this line only appears when the phone's own storage fails.
        var titleBlock = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center, Children = { _subLine, _title } };
        var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top, Children = { _gear } };
        var bar = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Margin = new Thickness(20, 10, 8, 6), Children = { _back, titleBlock, actions } };
        Grid.SetColumn(titleBlock, 1); Grid.SetColumn(actions, 2);

        string[] icons = [Glyph.Check, Glyph.Inbox, Glyph.Projects, Glyph.Calendar, Glyph.Users, Glyph.File];
        _nav.RowDefinitions = new RowDefinitions("Auto,Auto");
        var line = new Border { Height = 1, Background = Pal.Subtle };
        Grid.SetColumnSpan(line, Sections.Length);
        _nav.Children.Add(line);
        for (var i = 0; i < Sections.Length; i++)
        {
            _nav.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
            var section = Sections[i];
            var icon = Glyph.Icon(icons[i], 22, Pal.Faint); icon.HorizontalAlignment = HorizontalAlignment.Center; icon.VerticalAlignment = VerticalAlignment.Center;
            var pill = new Border { Width = 56, Height = 30, CornerRadius = new CornerRadius(15), HorizontalAlignment = HorizontalAlignment.Center, Child = icon };
            Motion.Glide(pill);
            _pills.Add(pill);
            var content = new StackPanel { Spacing = 4, HorizontalAlignment = HorizontalAlignment.Center, Children = { pill, new TextBlock { Text = Labels[i], FontSize = 11.5, Foreground = Pal.Faint, HorizontalAlignment = HorizontalAlignment.Center } } };
            var tab = new Button { Content = content, Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, MinHeight = 66, Padding = new Thickness(0, 8, 0, 10), CornerRadius = new CornerRadius(0) };
            tab.Click += (_, _) => GoSection(section);
            AutomationProperties.SetName(tab, "Onglet " + Labels[i]);
            Grid.SetColumn(tab, i); Grid.SetRow(tab, 1); _tabs.Add(tab); _nav.Children.Add(tab);
        }

        var host = new Grid { Children = { _atelier, _connection } };
        Grid.SetRow(_update, 1); Grid.SetRow(host, 2); Grid.SetRow(_nav, 3);
        _root.Children.Add(bar); _root.Children.Add(_update); _root.Children.Add(host); _root.Children.Add(_nav);
        Content = new Grid { Children = { _root, _overlay } };
        _atelier.SelectSection("Journée");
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
        if (TopLevel.GetTopLevel(this) is not { } top) return;
        // Android 15+ draws the app behind the bars: the strip under them is the window's own ground.
        top.Background = Pal.Canvas;
        if (top.InsetsManager is { } insets) insets.SystemBarColor = Pal.Canvas.Color;
    }

    /// <summary>The keyboard covers the bottom of the screen without shrinking the app: lift the whole frame above it,
    /// hide the bottom bar while typing, and bring the field being typed in back into view.</summary>
    private async void KeyboardChanged(object? sender, Avalonia.Controls.Platform.InputPaneStateEventArgs e)
    {
        var open = e.NewState == Avalonia.Controls.Platform.InputPaneState.Open;
        Lift(open ? e.EndRect : null);
        if (!open) return;
        await Task.Delay(120); // the frame takes its new height first
        ShowFocused();
        await Remeasure();
    }

    /// <summary>Android may swap to a shorter keypad (phone digits) or back without a new notice: measure again once it settled.</summary>
    private async Task Remeasure()
    {
        await Task.Delay(350);
        if (TopLevel.GetTopLevel(this)?.InputPane is { State: Avalonia.Controls.Platform.InputPaneState.Open } pane) { Lift(pane.OccludedRect); ShowFocused(); }
    }

    /// <summary>Lifts the frame above the keyboard (null: keyboard closed) and hides the tabs while typing.</summary>
    private void Lift(Rect? keyboard)
    {
        var top = TopLevel.GetTopLevel(this);
        var covered = 0.0;
        if (keyboard is { } rect && top is not null && _root.TranslatePoint(new Point(0, _root.Bounds.Height), top) is { } bottom)
            covered = Math.Max(0, bottom.Y + _root.Margin.Bottom - rect.Top);
        _root.Margin = new Thickness(0, 0, 0, covered);
        _nav.IsVisible = keyboard is null && _app.Workshop is not null;
    }

    private void ShowFocused()
    {
        if (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is Control focused)
            focused.BringIntoView(new Rect(0, -24, focused.Bounds.Width, focused.Bounds.Height + 48));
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
        if (_atelier.SelectedSection != "Journée") { GoSection("Journée"); return true; }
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

    /// <summary>Text shared from another app (WhatsApp, SMS, e-mail): it opens a new request, already filled in.</summary>
    public void Shared(string text, string source)
    {
        if (_app.Requests is null) return;
        _atelier.RequestLeave(() =>
        {
            Show(settings: false);
            _atelier.SelectSection("Demandes");
            _atelier.StartRequest(text, source);
        });
    }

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
        Motion.Enter(_settings ? _connection : _atelier, 10);
        _nav.IsVisible = _gear.IsVisible = _app.Workshop is not null;
        if (_settings) _connection.Refresh(); else _atelier.Refresh();
        PaintNavigation();
        UpdateChrome();
    }

    private void PaintNavigation()
    {
        for (var i = 0; i < Sections.Length; i++)
        {
            // The full task list is reached from the Journée, which stays lit.
            var shown = _atelier.SelectedSection == "Tâches" ? "Journée" : _atelier.SelectedSection;
            var on = !_settings && shown == Sections[i];
            var content = (StackPanel)_tabs[i].Content!;
            _pills[i].Background = on ? Pal.AccentSoft : Brushes.Transparent;
            Glyph.Paint(_pills[i].Child!, on ? Pal.Accent : Pal.Faint);
            ((TextBlock)content.Children[1]).Foreground = on ? Pal.Text : Pal.Faint;
            ((TextBlock)content.Children[1]).FontWeight = on ? FontWeight.SemiBold : FontWeight.Normal;
        }
        Glyph.Paint(_gearIcon, _settings ? Pal.Accent : Pal.Muted);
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
        // A detail page or form shows its own big title; the frame keeps only its buttons.
        _title.IsVisible = _settings || !_atelier.ShowsPage;
        _back.IsVisible = !_settings && _atelier.CanGoBack;
        _title.Text = _settings ? "Réglages" : _atelier.SelectedSection switch { "Journée" => "Bonjour", "Calendrier" => "Agenda", var name => name };
        var workshop = _app.Workshop;
        _subLine.IsVisible = _app.StorageProblem is not null;
        _sub.Text = _app.StorageProblem ?? "";
        _sub.Foreground = _status.Background = Pal.Danger;
        var unreachable = workshop?.Problem is not null || _app.WorkshopConnectionProblem is not null;
        _waiting.IsVisible = unreachable && workshop is not null && (workshop.PendingCount > 0 || workshop.Uploads.Count > 0);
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
        var yes = Ui.Ui.Danger("Confirmer"); yes.Click += (_, _) => { _overlay.IsVisible = false; onYes(); };
        var sheet = new Border
        {
            Background = Pal.Surface, BorderBrush = Pal.Border, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(18, 18, 0, 0), Padding = new Thickness(20, 22, 20, 24), VerticalAlignment = VerticalAlignment.Bottom,
            Child = new StackPanel { Spacing = 14, Children = { Ui.Ui.Text(title, 20, Pal.Text, bold: true), Ui.Ui.Muted(message, 15), cancel, yes } }
        };
        _overlay.Children.Add(sheet);
        _overlay.IsVisible = true;
        Motion.Enter(_overlay, 0, duration: 160);
        Motion.Enter(sheet, 120, duration: 240);
        Avalonia.Threading.Dispatcher.UIThread.Post(() => cancel.Focus());
    }
}
