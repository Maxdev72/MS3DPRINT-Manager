using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Avalonia.Platform.Storage;
using MS3DPRINT.Manager.Core.Clients;
using MS3DPRINT.Manager.Core.Files;
using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Printers;
using MS3DPRINT.Manager.Core.Estimates;
using MS3DPRINT.Manager.Desktop.Dashboard;
using MS3DPRINT.Manager.Desktop.Viewer;

namespace MS3DPRINT.Manager.Desktop;

public partial class MainWindow : Window
{
    private sealed record ProjectDirectoryContext(ProjectSummary? Project, string Directory, string Path);

    private readonly MS3DPRINT.Manager.Core.Storage.WorkspaceLocation _workspaceLocation = new();

    /// <summary>The workspace in use: the environment override, else the folder chosen in the settings, else the default.</summary>
    // In server mode the PC workshop still serves the pages not yet hosted by the server.
    private string WorkspaceRoot => _workspaceLocation.Resolve();

    private CancellationTokenSource? _searchCancellation;

    private Button? _selectedNavigationButton;

    private EstimateInputs? _latestEstimateInputs;

    private EstimateResult? _latestEstimateResult;

    private EstimateProfile? _loadedEstimate;

    private string? _folderWorkspaceRoot;

    private string? _folderWorkspaceDirectory;

    private string? _folderWorkspaceReturnTitle;

    private string? _folderWorkspaceReturnSubtitle;

    private readonly WindowPlacementStore _placement = new(Environment.GetEnvironmentVariable("MS3DPRINT_WINDOW_FILE"));

    public MainWindow() : this(null, null, null, null, useHostDefaults: true) { }

    public MainWindow(HttpClient http, MS3DPRINT.Manager.Core.Remote.RemoteWorkspaceCache cache, string modePreferencePath)
        : this(http, cache, modePreferencePath, null, useHostDefaults: false) { }

    public MainWindow(HttpClient http, MS3DPRINT.Manager.Core.Remote.RemoteWorkspaceCache cache, string modePreferencePath,
        MS3DPRINT.Manager.Core.Remote.IRemoteSessionStore sessions)
        : this(http, cache, modePreferencePath, sessions, useHostDefaults: false) { }

    private MainWindow(HttpClient? http, MS3DPRINT.Manager.Core.Remote.RemoteWorkspaceCache? cache, string? modePreferencePath,
        MS3DPRINT.Manager.Core.Remote.IRemoteSessionStore? sessions, bool useHostDefaults)
    {
        ConfigureWorkspaceMode(http, cache, modePreferencePath, sessions, useHostDefaults);
        InitializeComponent();
        foreach (var filter in new[] { ProjectFilterBox, TaskFilterBox, ClientFilterBox }) ListToolbar.AddClearButton((Grid)filter.Parent!, filter);
        InitializeNotifications();
        InitializeShellPresentation();
        InitializeFilamentFilters();
        InitializeEstimateV2();
        InitializeEstimateDrafts();
        InitializeNavigationHistory();
        InitializeServerWorkspace();
        MS3DPRINT.Estimator.Parallelism.Apply(new PerformanceSettings().Load());
        if (DesktopApplication.ReduceMotion) Classes.Add("reduce-motion");
        if (_placement.Load() is { } saved)
        {
            _closeAction = saved.CloseAction is "quit" or "tray" ? saved.CloseAction : null;
            Width = Math.Max(MinWidth, saved.Width);
            Height = Math.Max(MinHeight, saved.Height);
            if (saved.ProjectSortColumn is >= -1 and <= PrioritySortColumn)
            {
                _projectSortColumn = saved.ProjectSortColumn;
                _projectSortAscending = saved.ProjectSortAscending;
            }
            if (saved.X is { } x && saved.Y is { } y)
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                Position = new PixelPoint(x, y);
                _normalPosition = Position;
                _positionRestored = true;
            }
            if (saved.Maximized) WindowState = WindowState.Maximized;
        }
        PositionChanged += (_, e) => { if (WindowState == WindowState.Normal) _normalPosition = e.Point; };
        Closing += (_, e) =>
        {
            SaveWindowPreferences();
            // Only the window's own close button asks; an update restart or Windows shutdown must not be blocked.
            // Without a desktop lifetime (headless tests) nobody can answer the question.
            if (_closeConfirmed || e.CloseReason != WindowCloseReason.WindowClosing
                || Application.Current?.ApplicationLifetime is not Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime) return;
            e.Cancel = true;
            _ = ConfirmCloseAsync();
        };
        Closed += (_, _) => { DisposeServerWorkspace(); _mobilePublishTimer?.Stop(); CancelFileRead(); _searchCancellation?.Cancel(); _searchCancellation?.Dispose(); _searchCancellation = null; };
    }

    private bool _closeConfirmed;

    /// <summary>What the close button does once the user has chosen: "quit" or "tray"; null asks again.</summary>
    private string? _closeAction;
    private TrayIcon? _tray;

    private async Task ConfirmCloseAsync()
    {
        if (_closeAction is null)
        {
            if (await ConfirmCloseWindow.AskAsync(this) is not { } quit) return;
            _closeAction = quit ? "quit" : "tray";
            SaveWindowPreferences();
        }
        if (_closeAction == "quit") QuitApplication();
        else MinimizeToTray();
    }

    private void QuitApplication()
    {
        _closeConfirmed = true; Close(); _closeConfirmed = false; // reset if the draft handler refused
    }

    /// <summary>Hides the window behind an icon of the notification area (bottom right of the taskbar); a plain minimize where there is no such area.</summary>
    private void MinimizeToTray()
    {
        if (!OperatingSystem.IsWindows()) { WindowState = WindowState.Minimized; return; }
        if (_tray is null)
        {
            var open = new NativeMenuItem("Ouvrir MS3DPRINT Manager"); open.Click += (_, _) => RestoreFromTray();
            var watch = new NativeMenuItem("Fenêtre de surveillance"); watch.Click += (_, _) => OpenMonitoringWindow();
            var quit = new NativeMenuItem("Quitter"); quit.Click += (_, _) => { RestoreFromTray(); QuitApplication(); };
            using var icon = Avalonia.Platform.AssetLoader.Open(new Uri("avares://MS3DPRINT.Manager.Desktop/Assets/app-icon.png"));
            _tray = new TrayIcon { Icon = new WindowIcon(icon), ToolTipText = "MS3DPRINT Manager", Menu = new NativeMenu { open, watch, quit } };
            _tray.Clicked += (_, _) => RestoreFromTray();
            // A TrayIcon built in code is only shown once it belongs to the application.
            TrayIcon.SetIcons(Application.Current!, new TrayIcons { _tray });
        }
        _tray.IsVisible = true;
        Hide();
    }

    private void RestoreFromTray()
    {
        if (_tray is not null) _tray.IsVisible = false;
        Show(); WindowState = WindowState.Normal; Activate();
    }

    private void AskCloseAgain() { _closeAction = null; SaveWindowPreferences(); Notify("Le logiciel redemandera quoi faire à la fermeture."); }

    private PixelPoint? _normalPosition;
    private bool _positionRestored;

    private void SaveWindowPreferences()
        => _placement.Save(new WindowPlacement(
            WindowState == WindowState.Normal ? Bounds.Width : Width,
            WindowState == WindowState.Normal ? Bounds.Height : Height,
            WindowState == WindowState.Maximized,
            (WindowState == WindowState.Normal ? Position : _normalPosition)?.X,
            (WindowState == WindowState.Normal ? Position : _normalPosition)?.Y,
            _projectSortColumn, _projectSortAscending, _closeAction));

    /// <summary>Puts the window back on a visible monitor when its saved place is no longer reachable.</summary>
    private void EnsureOnScreen()
    {
        if (!_positionRestored || WindowState != WindowState.Normal || Screens is not { All.Count: > 0 } screens) return;
        var scale = RenderScaling;
        var size = new PixelSize((int)(Bounds.Width * scale), (int)(Bounds.Height * scale));
        if (size.Width < 100) size = new PixelSize((int)(Width * scale), (int)(Height * scale));
        var areas = screens.All.Select(screen => screen.WorkingArea).ToList();
        if (WindowPlacementStore.IsReachable(new PixelRect(Position, size), areas)) return;
        Position = WindowPlacementStore.CentreIn((screens.Primary ?? screens.All[0]).WorkingArea, size);
    }

    private bool _preloaded;
    private string? _preloadedRoot;

    private string _collectionCategoryFilter = string.Empty;

    private async void Window_Opened(object? sender, EventArgs e)
    {
        EnsureOnScreen();
        UpdateCentralWorkspaceWidth(Bounds.Width);
        StartUpdateChecks();
        var shortcut = 1;
        // Ctrl+1 to Ctrl+9, then Ctrl+0 for the tenth page
        foreach (var navigation in NavigationButtons().Take(10))
            ToolTip.SetTip(navigation, $"{navigation.Tag} (Ctrl+{shortcut++ % 10})");
        if (_workspaceLocation.NeedsSetup) await RunWorkspaceSetupAsync();
        if (!await EnsureWorkspaceAvailableAsync()) return;
        await PreloadAsync();
        // Printers are followed from the start, for the end-of-print notifications.
        _ = LoadMonitoringAsync();
        DesktopApplication.ShowPage = page => Dispatcher.UIThread.Post(async () =>
        {
            RestoreFromTray();
            if (NavigationButtons().FirstOrDefault(b => b.Tag as string == page) is { } target) NavigationButton_Click(target, new RoutedEventArgs());
        });
        // MS3DPRINT_START_PAGE=Clients opens that page directly (screenshots, demos).
        if (Environment.GetEnvironmentVariable("MS3DPRINT_START_PAGE") is { Length: > 0 } page &&
            NavigationButtons().FirstOrDefault(button => button.Tag as string == page) is { } target)
            NavigationButton_Click(target, new RoutedEventArgs());
        // MS3DPRINT_START_PROJECT=<reference> opens that project (screenshots, demos).
        if (Environment.GetEnvironmentVariable("MS3DPRINT_START_PROJECT") is { Length: > 0 } reference)
        {
            var root = WorkspaceRoot;
            var projects = await Task.Run(() => new WorkspaceProjectReader().Load(root));
            if (projects.FirstOrDefault(project => project.Reference == reference) is { } found)
            {
                _projectOriginClient = null;
                ShowWorkspaceForDetail("Projets");
                PageTitle.Text = found.Title();
                PageSubtitle.Text = $"{found.Reference} · {found.ClientTitle()}";
                await LoadProjectDirectoryAsync(found, found.ProjectPath);
            }
        }
        // MS3DPRINT_START_CLIENT=<code> opens that client sheet (screenshots, demos).
        if (Environment.GetEnvironmentVariable("MS3DPRINT_START_CLIENT") is { Length: > 0 } clientCode)
        {
            var root = WorkspaceRoot;
            var clients = await Task.Run(() => new WorkspaceClientReader().Load(root));
            if (clients.FirstOrDefault(client => client.ClientCode == clientCode) is { } found)
            {
                ShowWorkspaceForDetail("Clients");
                PageTitle.Text = "Clients";
                await LoadClientDetailAsync(found);
            }
        }
        // MS3DPRINT_START_DIALOG=client|project|printer|filament|collection|template|setup|viewer|toast opens that dialog (screenshots, demos).
        switch (Environment.GetEnvironmentVariable("MS3DPRINT_START_DIALOG"))
        {
            case "client": CreateClient_Click(this, new RoutedEventArgs()); break;
            case "project": CreateProject_Click(this, new RoutedEventArgs()); break;
            case "printer": CreatePrinter_Click(this, new RoutedEventArgs()); break;
            case "filament": CreateFilament_Click(this, new RoutedEventArgs()); break;
            case "collection": CreateCollection_Click(this, new RoutedEventArgs()); break;
            case "template": EditProjectTemplate_Click(this, new RoutedEventArgs()); break;
            case "setup": _ = RunWorkspaceSetupAsync(); break;
            case "viewer": ShowModelViewer(Environment.GetEnvironmentVariable("MS3DPRINT_START_MODEL")); break;
#if DEBUG
            case "picker": _ = PickWorkspaceFolderAsync(WorkspaceRoot, "Déplacer « essai.stl »"); break;
#endif
            case "toast":
                Notify("Projet créé avec succès.");
                Notify("Impossible d’écrire dans ce dossier : accès refusé.", error: true);
                break;
        }
    }

    /// <summary>Reads the dashboard data once, so a splash screen can wait for it before showing the window.</summary>
    public async Task PreloadAsync(bool force = false)
    {
        if (IsServerWorkspace) await PreloadServerAsync();
        var workspaceRoot = WorkspaceRoot;
        if (!Directory.Exists(workspaceRoot)) { _preloaded = false; return; }
        if (_preloaded && !force && _preloadedRoot == workspaceRoot) return;
        _preloaded = true;
        _preloadedRoot = workspaceRoot;
        var load = StartWorkspaceLoad("dashboard", workspaceRoot, trackNavigation: false);
        RefreshWorkspaceIdentity();

        try
        {
            var dashboard = await Task.Run(() => new WorkspaceDashboardReader().Load(workspaceRoot));
            if (!IsWorkspaceLoadCurrent(load)) return;
            ProjectCountText.Text = dashboard.ProjectCount.ToString();
            QuoteCountText.Text = dashboard.QuoteCount.ToString();
            InProgressCountText.Text = dashboard.InProgressCount.ToString();
            // Menu counts show what asks for action, not totals: late projects, sheets to complete, tasks due.
            var today = DateOnly.FromDateTime(DateTime.Today);
            // shortcut: counts late projects among the dashboard lists (5 + 4 entries); exact unless more than 9 projects are late at once.
            var lateProjects = dashboard.WorkQueue.Concat(dashboard.Deadlines).DistinctBy(p => p.Reference)
                .Count(p => p.Profile is { DueDate: { } due, Status: not MS3DPRINT.Manager.Core.Projects.ProjectStatus.Completed } && due < today && !p.IsArchived);
            NavProjectsCount.Text = lateProjects.ToString();
            NavProjectsBadge.IsVisible = lateProjects > 0;
            NavProjectsBadge.Classes.Set("warning", true);
            ToolTip.SetTip(NavProjectsBadge, "Projets en retard");
            NavClientsCount.Text = dashboard.IncompleteClients.ToString();
            NavClientsBadge.IsVisible = dashboard.IncompleteClients > 0;
            ToolTip.SetTip(NavClientsBadge, "Fiches client à compléter");
            var dueTasks = dashboard.Tasks.Count(t => !t.IsCompleted && t.DueDate <= today);
            NavTasksCount.Text = dueTasks.ToString();
            NavTasksBadge.IsVisible = dueTasks > 0;
            BuildWorkQueue(dashboard);
            BuildAttention(dashboard);
            await LoadRecentFilesAsync();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            if (!IsWorkspaceLoadCurrent(load)) return;
            Notify("Impossible de lire l’espace de travail.", error: true);
        }
    }

    private void Window_SizeChanged(object? sender, SizeChangedEventArgs e)
    {
        // The side panel moves on resize; dismiss suggestions before their cached popup position becomes stale.
        if (SidePanelBody?.Child is Control panel)
            foreach (var search in panel.GetVisualDescendants().OfType<AutoCompleteBox>()) search.IsDropDownOpen = false;
        UpdateCentralWorkspaceWidth(e.NewSize.Width);
    }

    private double _lastWindowWidth;

    /// <summary>The 3D viewer and the model search (a browser) use the whole width; every other page keeps its comfortable reading width.</summary>
    private void RefreshCentralWidth() => UpdateCentralWorkspaceWidth(_lastWindowWidth > 0 ? _lastWindowWidth : Width);

    private void UpdateCentralWorkspaceWidth(double windowWidth)
    {
        _lastWindowWidth = windowWidth;
        // Below 1100 px the sidebar shrinks to an icon rail so the content keeps its room.
        var compact = windowWidth < 1100;
        if (compact) Classes.Add("compact"); else Classes.Remove("compact");
        var sidebarWidth = compact ? 68d : 248d;
        RootGrid.ColumnDefinitions[0].Width = new GridLength(sidebarWidth);
        GlobalSearchContainer.Width = compact ? 260 : 300;
        // The model search is a browser: its page chrome is thinned so the web page gets the room.
        var browser = ModelSearchWorkspacePanel.IsVisible;
        CentralWorkspace.Margin = browser ? new Avalonia.Thickness(16, 12) : new Avalonia.Thickness(32, 32);
        CentralWorkspace.RowSpacing = browser ? 8 : 24;
        PageSubtitle.IsVisible = !browser;
        var centralMargins = browser ? 32d : 68d;
        var available = Math.Max(0, windowWidth - sidebarWidth - centralMargins);
        var wide = ViewerWorkspacePanel.IsVisible || RenderWorkspacePanel.IsVisible || browser;
        CentralWorkspace.MaxWidth = wide ? double.PositiveInfinity : 1400;
        CentralWorkspace.Width = wide ? available : Math.Min(1400, available);
        SearchResultsPanel.Width = Math.Min(compact ? 500 : 560, available);
        SearchResultsPanel.MaxHeight = Math.Max(180, Math.Min(520, (Bounds.Height > 0 ? Bounds.Height : Height) - 160));
        if (SearchResultsPanel.IsVisible) Dispatcher.UIThread.Post(PositionSearchResults, DispatcherPriority.Render);
    }

    private bool _askingRestart;

    /// <summary>
    /// Last line of defence. A disk or access error changed nothing in memory: it is shown and the work goes on. A program error
    /// may have left an operation half done: after logging it, the user is offered to restart from what is saved.
    /// </summary>
    public void ReportUnexpectedError(Exception exception)
    {
        ErrorLog.Write(exception);
        EndBusyAll();
        if (exception is IOException or UnauthorizedAccessException)
        {
            Notify("Le fichier ou le dossier est indisponible. Réessayez ; si l’erreur persiste, le détail est dans erreurs.log. (" + exception.Message + ")", error: true);
            return;
        }
        if (_askingRestart) return;
        _askingRestart = true;
        Dispatcher.UIThread.Post(async () =>
        {
            try
            {
                if (await new ConfirmRestartWindow(exception.Message).ShowDialog<bool>(this)) RestartApplication();
                else Notify("Le logiciel continue. En cas de comportement étrange, redémarrez-le.", error: true);
            }
            finally { _askingRestart = false; }
        });
    }

    /// <summary>Starts a new instance (it waits for this one to close), then closes normally so drafts and window position are kept.</summary>
    private void RestartApplication()
    {
        if (Environment.ProcessPath is { } exe)
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = false, ArgumentList = { "--after-restart" } })?.Dispose(); }
            catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException) { ErrorLog.Write(exception); }
        }
        QuitApplication();
    }

    private void EndBusyAll()
    {
        _busy = 0;
        BusyBar.IsVisible = false;
    }

    private int _busy;

    private void BeginBusy()
    {
        _busy++;
        BusyBar.IsVisible = true;
    }

    private void EndBusy()
    {
        if (--_busy <= 0) { _busy = 0; BusyBar.IsVisible = false; }
    }

    public void NotifyInfo(string message) => Notify(message);

    /// <summary>Short feedback bubble below the search in the top-right corner; it fades away on its own.</summary>
    private void Notify(string message, bool error = false, (string Label, Action Run)? action = null)
    {
        var entry = AddNotification(message, "", error);
        // an identical toast already on screen is not stacked a second time
        if (ToastHost.Children.OfType<Border>().Any(existing => existing.Tag as string == message)) return;
        var icon = new Avalonia.Controls.Shapes.Path { Classes = { "icon", error ? "icon-danger" : "icon-success" }, Width = 18, Height = 18, VerticalAlignment = VerticalAlignment.Top, Margin = new Avalonia.Thickness(0, 1, 0, 0) };
        if (Avalonia.Application.Current?.TryFindResource(error ? "IconAlert" : "IconCheck", out var geometry) == true && geometry is Geometry data) icon.Data = data;
        var text = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, MaxLines = 3, TextTrimming = TextTrimming.CharacterEllipsis, LineHeight = 20, VerticalAlignment = VerticalAlignment.Center };
        ToolTip.SetTip(text, message);
        var close = new Button { Content = Icons.Glyph("IconClose", 14), Classes = { "icon-action" }, MinWidth = 36, MinHeight = 36, Padding = new Avalonia.Thickness(4, 0), VerticalAlignment = VerticalAlignment.Top };
        ToolTip.SetTip(close, "Fermer");
        Avalonia.Automation.AutomationProperties.SetName(close, "Fermer la notification");
        var layout = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), RowDefinitions = new RowDefinitions("Auto,Auto"), ColumnSpacing = 12 };
        Grid.SetColumn(text, 1); Grid.SetColumn(close, 2);
        layout.Children.Add(icon); layout.Children.Add(text); layout.Children.Add(close);
        var toast = new Border { Classes = { "toast", error ? "error" : "success" }, Child = layout, Tag = message };
        Avalonia.Automation.AutomationProperties.SetName(toast, message);
        Avalonia.Automation.AutomationProperties.SetLiveSetting(toast, Avalonia.Automation.AutomationLiveSetting.Polite);
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(error ? 8 : 4.5) };
        void Dismiss() { timer.Stop(); ToastHost.Children.Remove(toast); }
        timer.Tick += (_, _) => Dismiss();
        toast.PointerEntered += (_, _) => timer.Stop();
        toast.PointerExited += (_, _) => { if (!toast.IsKeyboardFocusWithin) timer.Start(); };
        toast.GotFocus += (_, _) => timer.Stop();
        toast.LostFocus += (_, _) => Dispatcher.UIThread.Post(() => { if (ToastHost.Children.Contains(toast) && !toast.IsPointerOver && !toast.IsKeyboardFocusWithin) timer.Start(); });
        toast.DetachedFromVisualTree += (_, _) => timer.Stop();
        if (error || message.Length > 120)
        {
            var details = new Button { Content = "Détails", Classes = { "ghost" }, Padding = new Thickness(8, 2), MinHeight = 32, HorizontalAlignment = HorizontalAlignment.Left };
            Avalonia.Automation.AutomationProperties.SetName(details, "Consulter la notification complète");
            details.Click += async (_, _) => { if (CanShowPanel) { Dismiss(); await ShowNotificationAsync(entry); } };
            Grid.SetColumn(details, 1); Grid.SetRow(details, 1); layout.Children.Add(details);
        }
        if (action is { } act)
        {
            // An action on the result, e.g. « Ouvrir le dossier » after saving a file.
            var run = new Button { Content = act.Label, Classes = { "ghost" }, Padding = new Thickness(8, 2), MinHeight = 32, HorizontalAlignment = HorizontalAlignment.Left };
            run.Click += (_, _) => { Dismiss(); act.Run(); };
            Grid.SetColumn(run, 1); Grid.SetRow(run, 1); layout.Children.Add(run);
        }
        close.Click += (_, _) => Dismiss();
        ToastHost.Children.Insert(0, toast);
        BrandMotion.Enter(toast, MotionReduced, 18);
        while (ToastHost.Children.Count > 2) ToastHost.Children.RemoveAt(ToastHost.Children.Count - 1);
        timer.Start();
    }

    private IEnumerable<Button> NavigationButtons()
        => NavigationItems.Children.OfType<Button>().Concat(FooterNavigation.Children.OfType<Button>()).Where(button => button.Tag is string);

    private static readonly Dictionary<string, string> PageSubtitles = new()
    {
        ["Accueil"] = "Bienvenue dans votre atelier. Voici ce qui mérite votre attention.",
        ["Projets"] = "Suivez vos devis, vos fabrications et vos livraisons.",
        ["Tâches"] = "Tout ce qu’il reste à faire, projet par projet, l’échéance la plus proche en premier.",
        ["Clients"] = "Particuliers et professionnels, avec leurs projets.",
        ["Collections"] = "Modèles 3D, produits et fournisseurs.",
        ["Filaments"] = "Votre stock de matières et leurs coûts.",
        ["Estimations"] = "Calculez un prix de vente à partir de vos coûts réels.",
        ["Achats"] = "Registre chronologique de vos achats de matières et fournitures, avec leurs justificatifs.",
        ["Documents"] = "Administratif, comptabilité, commercial : les documents de votre entreprise.",
        ["Recettes"] = "Registre chronologique de vos encaissements, avec exports pour la déclaration.",
        ["Imprimantes"] = "Votre parc machines et leurs coûts horaires.",
        ["Surveillance"] = "Vos imprimantes en direct : avancement, températures et caméra.",
        ["Modèles 3D"] = "Cherchez un modèle sur plusieurs sites à la fois, dans des onglets.",
        ["Rendu produit"] = "Une image produit de votre modèle avec Blender : couleur, finition et ambiance, sans scène à préparer.",
        ["Corbeille"] = "Retrouvez et restaurez ce que vous avez supprimé.",
        ["Paramètres"] = "Stockage, arborescence et journal des modifications."
    };
}
