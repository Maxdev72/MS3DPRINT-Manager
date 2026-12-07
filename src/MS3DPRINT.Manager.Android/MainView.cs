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

/// <summary>Frame of the app: title bar, the five screens, bottom navigation, and a confirmation sheet for anything that deletes.</summary>
public sealed class MainView : UserControl
{
    private readonly AppServices _app = AppServices.Current;
    private readonly string[] _titles = ["Saisir", "Projets", "Activité", "Envois", "Réglages", "Serveur", "Atelier", "Plus", "Surveillance", "Mon atelier", "Connexion Nextcloud"];
    // Saisir (achats/recettes) et Activité mis de côté le 7 décembre 2026 : la comptabilité se fait dans Indy.
    private readonly int[] _navPages = [1, 6, 7];
    private readonly MS3DPRINT.Manager.Native.RemoteWorkspaceView _remote = new();
    private readonly Control[] _pages;
    private readonly EntryPage _entry = new();
    private readonly ProjectsPage _projects;
    private readonly OutboxPage _outbox;
    private readonly WorkshopPage _workshop;
    private readonly MonitoringPage _monitoring;
    private readonly AutonomousWorkshopPage _atelier;
    private readonly NextcloudConnectionPage _connection;
    private bool _foreground = true;
    private readonly List<Button> _tabs = [];
    private readonly TextBlock _title = new() { FontSize = 20, FontWeight = FontWeight.SemiBold, Foreground = Pal.Text, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _sub = new() { FontSize = 12, Foreground = Pal.Faint };
    private readonly Border _badge = new() { Background = Pal.Warning, CornerRadius = new CornerRadius(9), MinWidth = 18, Height = 18, Padding = new Thickness(5, 0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, IsVisible = false };
    private readonly TextBlock _badgeText = new() { FontSize = 11, FontWeight = FontWeight.Bold, Foreground = Pal.Canvas, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private readonly Grid _overlay = new() { IsVisible = false, Background = Brush.Parse("#CC060A12") };
    private readonly Button _refresh;
    private readonly Border _status = new() { Width = 10, Height = 10, CornerRadius = new CornerRadius(5), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
    private readonly List<Border> _pills = [];
    private int _current;

    public MainView()
    {
        Background = Pal.Canvas;
        _projects = new ProjectsPage();
        _outbox = new OutboxPage(Confirm);
        _workshop = new WorkshopPage(() => _app.Snapshot, () => _app.TaskChanges, _app.QueueTaskChangeAsync, Confirm, () => Go(8));
        _monitoring = new MonitoringPage(() => _app.Snapshot, () => _app.SnapshotProblem, _app.RefreshSnapshotAsync);
        _atelier = new AutonomousWorkshopPage(() => _app.Workshop, () => Go(10), Confirm, WorkshopDocumentOpener.OpenAsync, WorkshopFilePicker.PickAsync);
        _connection = new NextcloudConnectionPage(() => _app.WorkshopConnection,
            () => _app.WorkshopConnectionProblem ?? _app.Workshop?.Problem,
            _app.ConnectWorkshopAsync, _app.DisconnectWorkshopAsync, () => Go(9), Confirm, () => _app.Workshop?.PendingCount ?? 0,
            OpenBrowserAsync);
        _atelier.SectionChanged += () => { if (_current == 9) PaintNavigation(); };
        _app.Changed += () => Avalonia.Threading.Dispatcher.UIThread.Post(() => { _atelier.Refresh(); _connection.Refresh(); });
        _app.Changed += () => Avalonia.Threading.Dispatcher.UIThread.Post(_monitoring.Refresh);
        _app.Changed += _workshop.Refresh;
        _pages = [_entry, _projects, new ActivityPage(), _outbox, new SettingsPage(() => Go(10)), _remote, _workshop, MorePage(), _monitoring, _atelier, _connection];

        _refresh = new Button { Content = Glyph.Icon(Glyph.Refresh, 22, Pal.Muted), Background = Brushes.Transparent, MinWidth = 48, MinHeight = 48, Padding = new Thickness(0) };
        AutomationProperties.SetName(_refresh, "Actualiser l’atelier");
        _refresh.Click += async (_, _) => await RefreshAsync();
        var subLine = new StackPanel { Orientation = Orientation.Horizontal, Children = { _status, _sub } };
        var titleBlock = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { _title, subLine } };
        var logo = Look.Logo(38); logo.Margin = new Thickness(0, 0, 12, 0); logo.VerticalAlignment = VerticalAlignment.Center;
        var bar = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Margin = new Thickness(18, 10, 8, 8), Children = { logo, titleBlock, _refresh } };
        Grid.SetColumn(titleBlock, 1); Grid.SetColumn(_refresh, 2);

        var nav = new Grid { Background = Pal.Sidebar };
        string[] icons = [Glyph.Projects, Glyph.Check, Glyph.Settings];
        for (var i = 0; i < _navPages.Length; i++)
        {
            nav.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
            var index = _navPages[i];
            var pill = new Border { CornerRadius = new CornerRadius(16), Padding = new Thickness(12, 4), HorizontalAlignment = HorizontalAlignment.Center, Child = Glyph.Icon(icons[i], 24, Pal.Faint) };
            _pills.Add(pill);
            var content = new StackPanel { Spacing = 2, HorizontalAlignment = HorizontalAlignment.Center, Children = { pill, new TextBlock { Text = _titles[index], FontSize = 11, Foreground = Pal.Faint, HorizontalAlignment = HorizontalAlignment.Center } } };
            var tab = new Button { Content = content, Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, MinHeight = 62, Padding = new Thickness(0, 6), CornerRadius = new CornerRadius(0) };
            tab.Click += (_, _) => Go(index);
            AutomationProperties.SetName(tab, "Onglet " + _titles[index]);
            var holder = new Grid { Children = { tab } };
            if (index == 7) { _badge.Child = _badgeText; _badge.Margin = new Thickness(0, 8, 14, 0); holder.Children.Add(_badge); }
            Grid.SetColumn(holder, i); _tabs.Add(tab); nav.Children.Add(holder);
        }

        var host = new Grid();
        foreach (var page in _pages) host.Children.Add(page);

        var root = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto") };
        Grid.SetRow(host, 1); Grid.SetRow(nav, 2);
        root.Children.Add(bar); root.Children.Add(host); root.Children.Add(nav);
        var shell = new Grid { Children = { root, _overlay } };
        Content = shell;
        _app.Changed += UpdateChrome;
        Go(1);
        Loaded += async (_, _) =>
        {
            if (TopLevel.GetTopLevel(this)?.StorageProvider is { } storage) await _app.InitializeAsync(storage);
            _entry.RestoreDraft();
            if (_app.StorageProblem is { } storageProblem) _entry.ShowProblem(storageProblem);
            if (CameraCapture.Recovered is not null) PhotoRecovered();
            if (ShareInbox.Pending is not null || ShareInbox.Failure is not null) ReceiveShared();
            else if (_app.WorkshopConnection is not null) Go(9);
            else if (!_app.Exchange.IsConfigured) Go(4);
        };
    }

    /// <summary>The Android back button: closes a sheet, then a project, then returns to the first screen; false lets the app go to the background.</summary>
    public bool HandleBack()
    {
        if (_overlay.IsVisible) { _overlay.IsVisible = false; return true; }
        if (_current == 1 && _projects.CanGoBack) { _projects.GoBack(); return true; }
        if (_current == 6 && _workshop.CanGoBack) { _workshop.GoBack(); return true; }
        if (_current == 9 && _atelier.CanGoBack) { _atelier.RequestBack(); return true; }
        if (_current == 10) { _connection.RequestLeave(() => GoCore(_app.Workshop is not null ? 9 : 7)); return true; }
        var home = _app.Workshop?.State is not null ? 9 : 1;
        if (_current != home) { Go(home); return true; }
        return false;
    }

    /// <summary>A file arrived through the Android Share menu: open the entry screen with it attached.</summary>
    public void ReceiveShared()
    {
        var failure = ShareInbox.TakeFailure();
        var shared = ShareInbox.Take();
        if (failure is null && shared is null) return;
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            Go(0);
            if (failure is not null) _entry.ShowProblem(failure);
            else if (shared is { } file) _entry.Receive(file.Bytes, file.Name);
        });
    }

    private static Task OpenBrowserAsync(Uri address)
    {
        var activity = MainActivity.Instance ?? throw new IOException("Le navigateur ne peut pas être ouvert.");
        try
        {
            using var intent = new Android.Content.Intent(Android.Content.Intent.ActionView, Android.Net.Uri.Parse(address.AbsoluteUri));
            activity.StartActivity(intent);
        }
        catch (Java.Lang.Exception exception) { throw new IOException("Aucun navigateur n’est disponible sur ce téléphone.", exception); }
        return Task.CompletedTask;
    }

    public void PhotoRecovered()
    {
        if (CameraCapture.TakeRecovered() is not { } photo) return;
        Avalonia.Threading.Dispatcher.UIThread.Post(() => { Go(0); _entry.AttachRecovered(photo); });
    }

    public void Resumed()
    {
        _foreground = true;
        _ = _app.SendPendingAsync();
        _ = _app.RefreshWorkshopAsync();
        if (_current == 8) _monitoring.SetActive(true);
        else _ = _app.RefreshSnapshotAsync();
    }

    public void Suspended()
    {
        _foreground = false;
        _monitoring.SetActive(false);
    }

    private void Go(int index, bool pcCopy = false)
    {
        string? section = null;
        if (!pcCopy && _app.Workshop?.State is not null && index is 1 or 6)
        { section = index == 1 ? "Projets" : null; index = 9; }
        void Navigate()
        {
            if (section is not null) _atelier.SelectSection(section);
            GoCore(index);
        }
        if (_current == 9 && (index != 9 || section is not null)) { _atelier.RequestLeave(Navigate); return; }
        if (_current == 10 && index != 10) { _connection.RequestLeave(Navigate); return; }
        Navigate();
    }

    private void GoCore(int index)
    {
        _current = index;
        _monitoring.SetActive(index == 8 && _foreground);
        for (var i = 0; i < _pages.Length; i++) _pages[i].IsVisible = i == index;
        PaintNavigation();
        if (index == 9) _atelier.Refresh();
        if (index == 10) _connection.Refresh();
        UpdateChrome();
    }

    private void PaintNavigation()
    {
        for (var i = 0; i < _navPages.Length; i++)
        {
            var on = _navPages[i] == _current || (_navPages[i] == 7 && _current is 3 or 4 or 5 or 8 or 10)
                || _current == 9 && _navPages[i] == (_atelier.SelectedSection == "Projets" ? 1 : 6);
            var content = (StackPanel)_tabs[i].Content!;
            _pills[i].Background = on ? Pal.AccentSoft : Brushes.Transparent;
            Glyph.Paint(_pills[i].Child!, on ? Pal.Accent : Pal.Faint);
            ((TextBlock)content.Children[1]).Foreground = on ? Pal.Accent : Pal.Faint;
            ((TextBlock)content.Children[1]).FontWeight = on ? FontWeight.SemiBold : FontWeight.Normal;
        }
    }

    private Control MorePage()
    {
        var body = new StackPanel { Spacing = 12, Margin = new Thickness(16, 12, 16, 28) };
        var outbox = Ui.Ui.Secondary("Envois et saisies en attente", Glyph.Upload); outbox.Click += (_, _) => Go(3);
        var settings = Ui.Ui.Secondary("Réglages et dossier Nextcloud", Glyph.Settings); settings.Click += (_, _) => Go(4);
        var monitoring = Ui.Ui.Secondary("Surveillance des imprimantes", Glyph.Activity); monitoring.Click += (_, _) => Go(8);
        AutomationProperties.SetName(monitoring, "Surveillance des imprimantes");
        var server = Ui.Ui.Quiet("Ouvrir l’atelier serveur séparé", Glyph.Projects); server.Click += (_, _) => Go(5);
        var atelier = Ui.Ui.Primary("Mon atelier autonome", Glyph.Projects); atelier.Click += (_, _) => Go(9);
        AutomationProperties.SetName(atelier, "Mon atelier autonome");
        var direct = Ui.Ui.Secondary("Connexion directe Nextcloud", Glyph.Folder); direct.Click += (_, _) => Go(10);
        AutomationProperties.SetName(direct, "Connexion directe Nextcloud");
        var copy = Ui.Ui.Quiet("Calendrier et demandes (copie PC)", Glyph.Clock); copy.Click += (_, _) => Go(6, pcCopy: true);
        body.Children.Add(Ui.Ui.Section("Mon atelier Nextcloud"));
        body.Children.Add(atelier); body.Children.Add(direct); body.Children.Add(monitoring); body.Children.Add(outbox); body.Children.Add(settings); body.Children.Add(copy);
        body.Children.Add(Ui.Ui.Section("Autre connexion"));
        body.Children.Add(Ui.Ui.Muted("L’atelier serveur utilise ses propres données. Il ne modifie pas les projets de votre dossier Nextcloud."));
        body.Children.Add(server);
        return new ScrollViewer { Content = body };
    }

    private async Task RefreshAsync()
    {
        if (_current == 5) { await _remote.RefreshServerAsync(); return; }
        if (_current is 9 or 10)
        { _refresh.IsEnabled = false; try { await _app.RefreshWorkshopAsync(); } finally { _refresh.IsEnabled = true; } return; }
        _refresh.IsEnabled = false;
        await _app.RefreshSnapshotAsync();
        await _app.SendPendingAsync();
        _refresh.IsEnabled = true;
    }

    private void UpdateChrome()
    {
        _title.Text = _titles[_current];
        if (_current is 9 or 10)
        {
            var workshop = _app.Workshop;
            _sub.Text = workshop?.State is not { } state ? "Connexion directe à configurer"
                : workshop.IsBusy ? "Synchronisation Nextcloud…"
                : workshop.Problem is not null || _app.WorkshopConnectionProblem is not null ? "Hors ligne · travail conservé"
                : "Nextcloud : " + Ago(state.RefreshedAt) + (workshop.PendingCount > 0 ? $" · {workshop.PendingCount} en attente" : "");
            _sub.Foreground = workshop?.Problem is not null ? Pal.Warning : Pal.Faint;
            _status.Background = workshop?.State is null ? Pal.Faint : workshop.Problem is not null ? Pal.Warning : Pal.Success;
            return;
        }
        if (_current == 5)
        {
            _sub.Text = "Atelier distant · clients, projets et tâches";
            _sub.Foreground = Pal.Faint; _status.Background = Pal.Accent;
            return;
        }
        var snapshot = _app.Snapshot;
        _sub.Text = !_app.Exchange.IsConfigured ? "Dossier d’échange non choisi"
            : snapshot is null ? "En attente de l’état du PC"
            : "État du PC : " + Ago(snapshot.GeneratedAt) + (_app.PendingCount > 0 ? $" · {_app.PendingCount} en attente d’envoi" : "");
        var attention = !_app.Exchange.IsConfigured || _app.PendingCount > 0;
        _sub.Foreground = attention ? Pal.Warning : Pal.Faint;
        _status.Background = attention ? Pal.Warning : snapshot is null ? Pal.Faint : Pal.Success;
        _badge.IsVisible = _app.PendingCount > 0; _badgeText.Text = _app.PendingCount.ToString();
        if (_app.StorageProblem is { } problem) { _sub.Text = problem; _sub.Foreground = Pal.Danger; _status.Background = Pal.Danger; }
        else if (_app.TaskChangesProblem is { } taskProblem) { _sub.Text = taskProblem; _sub.Foreground = Pal.Danger; _status.Background = Pal.Danger; }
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
