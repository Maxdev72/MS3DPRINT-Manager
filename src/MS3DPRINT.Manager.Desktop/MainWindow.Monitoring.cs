using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using MS3DPRINT.Manager.Core.Printers;
using MS3DPRINT.Manager.Desktop.Dashboard;
using MS3DPRINT.Manager.Desktop.Printers;

namespace MS3DPRINT.Manager.Desktop;

/// <summary>
/// Surveillance page: live state and camera of the connected printers. The status links start with the window, so the
/// end of a print or a new alert is announced from any page and from the notification area; cameras run only on this page.
/// </summary>
public partial class MainWindow
{
    private async Task LoadMonitoringAsync()
    {
        var root = WorkspaceRoot;
        try
        {
            var reader = new WorkspaceInventoryReader();
            var printers = await Task.Run(() => reader.LoadPrinters(root));
            RefreshLiveCards(printers, keepUnread: reader.ReadErrors.Count > 0);
            _ = BambuHmsTexts.LoadAsync();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or System.Text.Json.JsonException)
        {
            MonitoringEmptyHost.Children.Clear();
            MonitoringEmptyHost.Children.Add(CreateReadErrorState("Parc indisponible", "Vérifiez l’accès au dossier de l’atelier, puis réessayez.", exception, LoadMonitoringAsync));
        }
    }

    private readonly Dictionary<Guid, PrinterLiveCard> _liveCards = [];
    private bool _liveCardsHooked;

    /// <summary>One live card per active printer that has a local connection; cards whose connection is unchanged keep running.</summary>
    /// <remarks><paramref name="keepUnread"/>: some printer files could not be read (being synced, say); cards of printers missing from the list stay.</remarks>
    private void RefreshLiveCards(IReadOnlyList<PrinterProfile> printers, bool keepUnread = false)
    {
        if (!_liveCardsHooked)
        {
            _liveCardsHooked = true;
            // Cameras follow the page; the status links keep running for the notifications.
            MonitoringWorkspacePanel.PropertyChanged += (_, e) =>
            {
                if (e.Property != IsVisibleProperty) return;
                foreach (var live in _liveCards.Values) live.SetCameraActive(CamerasWanted);
            };
            Closed += (_, _) => { _monitoringWindow?.Close(); StopLiveCards(); };
            // Equal columns of about the chosen card width, so every card has the same width and its sections line up.
            PrinterLivePanel.SizeChanged += (_, _) => UpdateMonitoringColumns();
        }
        var wanted = printers.Where(p => p.IsActive).Select(p => (Printer: p, Connection: PrinterConnectionStore.Default.Get(p.Id)))
            .Where(x => x.Connection is not null).ToArray();
        foreach (var id in _liveCards.Keys.ToArray())
            if (!(keepUnread && printers.All(p => p.Id != id)) && !wanted.Any(x => x.Printer.Id == id && x.Connection == _liveCards[id].Connection && x.Printer.Name == _liveCards[id].Printer.Name && x.Printer.Model == _liveCards[id].Printer.Model))
            { _liveCards[id].Dispose(); _liveCards.Remove(id); _lastPrinterStatus.Remove(id); }
        foreach (var (printer, connection) in wanted)
            if (!_liveCards.ContainsKey(printer.Id))
            {
                var card = new PrinterLiveCard(printer, connection!);
                card.Changed += () => { RefreshMonitoringSummary(); AnnouncePrinterChange(card); };
                card.SetCompact(_monitoringView.Compact);
                card.SetCameraActive(CamerasWanted);
                _liveCards[printer.Id] = card;
            }
        PrinterLivePanel.Children.Clear();
        foreach (var card in wanted.Select(x => _liveCards[x.Printer.Id]).Concat(_liveCards.Values).Distinct()) PrinterLivePanel.Children.Add(card);
        RefreshMonitoringSummary();
        MonitoringEmptyHost.Children.Clear();
        if (_liveCards.Count == 0)
            MonitoringEmptyHost.Children.Add(CreateEmptyState("IconCamera", "Aucune imprimante surveillée",
                "Dans Imprimantes, modifiez une Bambu Lab et renseignez son adresse IP, son numéro de série et son code d’accès.", "Ouvrir les imprimantes",
                async (_, _) => await NavigateToWorkspaceAsync("Imprimantes")));
    }

    private void StopLiveCards()
    {
        foreach (var card in _liveCards.Values) card.Dispose();
        _liveCards.Clear();
        PrinterLivePanel.Children.Clear();
        MonitoringSummary.IsVisible = false;
    }

    private readonly Dictionary<Guid, BambuStatus?> _lastPrinterStatus = [];

    /// <summary>
    /// End of print, failure, pause and new alerts: a toast in the window and a Windows notification. The first state
    /// received and a return from offline announce nothing, so opening the software does not replay old events.
    /// </summary>
    private void AnnouncePrinterChange(PrinterLiveCard card)
    {
        var now = card.Status;
        var seen = _lastPrinterStatus.TryGetValue(card.Printer.Id, out var before);
        _lastPrinterStatus[card.Printer.Id] = now;
        if (!seen || before is null || now is null) return;
        var name = card.Printer.Name;
        var job = now.JobName ?? "Impression";
        if (before.IsPrinting && now.State == "FINISH") AnnouncePrinter(card, $"Impression terminée · {name}", job, error: false);
        else if (before.State != "FAILED" && now.State == "FAILED") AnnouncePrinter(card, $"Impression en échec · {name}", job, error: true);
        else if (before.State != "PAUSE" && now.State == "PAUSE") AnnouncePrinter(card, $"Impression en pause · {name}", job, error: true);
        var known = before.Alerts.Select(a => a.Ecode).ToHashSet();
        foreach (var alert in now.Alerts.Where(a => !known.Contains(a.Ecode)))
            AnnouncePrinter(card, $"Alerte · {name}", BambuHmsCatalog.Describe(alert, BambuHmsTexts.Current), error: true);
    }

    /// <summary>In-window notification only: the user asked for no Windows notification.</summary>
    private void AnnouncePrinter(PrinterLiveCard card, string title, string body, bool error) => Notify(title + " : " + body, error);

    private readonly StatStage _watchedTile = new("Imprimantes"), _printingTile = new("En impression", "CyanBrush", "IconPlay"), _offlineTile = new("Hors ligne", "WarningBrush", "IconAlert"), _nextTile = new("Prochaine fin", "SuccessBrush", "IconClock");

    /// <summary>Four tiles above the cards: printers followed, printing, unreachable, and the next print to finish.</summary>
    private void RefreshMonitoringSummary()
    {
        if (MonitoringSummary.Children.Count == 0)
        {
            // Same counters as the Home page: equal columns, 16 px apart.
            var row = new Grid { ColumnDefinitions = new("*,*,*,*"), ColumnSpacing = 24 };
            var stages = new[] { _watchedTile, _printingTile, _offlineTile, _nextTile };
            for (var i = 0; i < stages.Length; i++) { Grid.SetColumn(stages[i], i); row.Children.Add(stages[i]); }
            // The display choices travel with the cards into the separate window.
            MonitoringSummary.Children.Add(new StackPanel { Spacing = 24, Children = { MonitoringViewBar(), row } });
        }
        var cards = _liveCards.Values.ToArray();
        _watchedTile.Set(cards.Length.ToString(), "Suivies en direct");
        var printing = cards.Count(c => c.Status?.IsPrinting == true);
        _printingTile.Set(printing.ToString(), printing == 0 ? "Aucune impression en cours" : "Avancement sur chaque carte");
        _printingTile.Active = printing > 0;
        var offline = cards.Count(c => c.Status is null);
        _offlineTile.Active = offline > 0;
        _offlineTile.Set(offline.ToString(), offline > 0 ? "Injoignables ou en connexion" : "Toutes répondent");
        if (cards.Where(c => c.Status is { IsPrinting: true, RemainingMinutes: > 0 }).MinBy(c => c.Status!.RemainingMinutes) is { } next)
        {
            var end = DateTime.Now.AddMinutes(next.Status!.RemainingMinutes!.Value);
            _nextTile.Set(end.ToString("HH:mm"), $"{PrinterLiveCard.FinishDay(end)} · {next.Printer.Name}");
        }
        else _nextTile.Set("—", "Aucune fin prévue");
        MonitoringSummary.IsVisible = cards.Length > 0;
        RefreshMonitoringDetached();
    }

    /// <summary>How the cards are shown, kept on this PC next to the window placement.</summary>
    private sealed record MonitoringView(bool Compact = false, double CardWidth = 420);

    private static readonly string MonitoringViewFile = Environment.GetEnvironmentVariable("MS3DPRINT_WINDOW_FILE") is { } file
        ? Path.Combine(Path.GetDirectoryName(file)!, "surveillance-view.json")
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify), "MS3DPRINT Manager", "surveillance-view.json");

    private MonitoringView _monitoringView = LoadMonitoringView();

    private static MonitoringView LoadMonitoringView()
    {
        try { return File.Exists(MonitoringViewFile) ? JsonSerializer.Deserialize<MonitoringView>(File.ReadAllText(MonitoringViewFile)) ?? new() : new(); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or NotSupportedException) { return new(); }
    }

    private void SaveMonitoringView(MonitoringView view)
    {
        _monitoringView = view;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(MonitoringViewFile)!);
            MS3DPRINT.Manager.Core.Storage.AtomicFile.WriteAllText(MonitoringViewFile, JsonSerializer.Serialize(view));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { } // a display choice not kept must not stop the page
    }

    /// <summary>Détaillé / Compact and the card size; the number of columns follows the width of the window.</summary>
    private Control MonitoringViewBar()
    {
        var detailed = new ToggleButton { Content = Icons.Glyph("IconCardsDetailed"), Classes = { "tool" }, IsChecked = !_monitoringView.Compact };
        var compact = new ToggleButton { Content = Icons.Glyph("IconCardsCompact"), Classes = { "tool" }, IsChecked = _monitoringView.Compact };
        ToolTip.SetTip(detailed, "Cartes détaillées : caméra, avancement, températures et AMS");
        ToolTip.SetTip(compact, "Cartes compactes : caméra, état, avancement et fin prévue, sans températures ni AMS");
        Avalonia.Automation.AutomationProperties.SetName(detailed, "Cartes détaillées");
        Avalonia.Automation.AutomationProperties.SetName(compact, "Cartes compactes");
        void Choose(bool isCompact)
        {
            detailed.IsChecked = !isCompact;
            compact.IsChecked = isCompact;
            SaveMonitoringView(_monitoringView with { Compact = isCompact });
            foreach (var live in _liveCards.Values) live.SetCompact(isCompact);
        }
        detailed.Click += (_, _) => Choose(false);
        compact.Click += (_, _) => Choose(true);
        var size = new Slider { Minimum = 280, Maximum = 900, TickFrequency = 20, IsSnapToTickEnabled = true, Width = 180, Value = Math.Clamp(_monitoringView.CardWidth, 280, 900), VerticalAlignment = VerticalAlignment.Center };
        Avalonia.Automation.AutomationProperties.SetName(size, "Taille des cartes");
        ToolTip.SetTip(size, "Petites cartes : plus d’imprimantes par ligne ; grandes cartes : écran éloigné ou télévision");
        size.ValueChanged += (_, e) => { SaveMonitoringView(_monitoringView with { CardWidth = e.NewValue }); UpdateMonitoringColumns(); };
        // Fills the screen with the window that shows the cards: the page or the separate window (Échap or F11 to leave).
        var fullScreen = new Button { Content = Icons.Label("IconExpand", "Plein écran"), Margin = new(16, 0, 0, 0) };
        ToolTip.SetTip(fullScreen, "Afficher la surveillance sur tout l’écran (F11 ; Échap pour quitter)");
        fullScreen.Click += (_, _) =>
        {
            if (TopLevel.GetTopLevel(fullScreen) is Window window)
                window.WindowState = window.WindowState == WindowState.FullScreen ? WindowState.Normal : WindowState.FullScreen;
        };
        // The separate window has its own F11 / Échap; the main window only needs Échap to leave full screen.
        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key != Avalonia.Input.Key.Escape || WindowState != WindowState.FullScreen) return;
            WindowState = WindowState.Normal;
            e.Handled = true;
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        return new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right,
            Children =
            {
                detailed, compact,
                new TextBlock { Text = "Taille", Classes = { "caption" }, VerticalAlignment = VerticalAlignment.Center, Margin = new(16, 0, 0, 0) },
                size,
                fullScreen
            }
        };
    }

    private void UpdateMonitoringColumns() => PrinterLivePanel.Columns = Math.Max(1, (int)(PrinterLivePanel.Bounds.Width / _monitoringView.CardWidth));
}
