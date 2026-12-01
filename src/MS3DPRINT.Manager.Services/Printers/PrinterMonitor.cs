using System.Collections.Concurrent;
using MS3DPRINT.Manager.Core.Printers;
using MS3DPRINT.Manager.Desktop.Dashboard;

namespace MS3DPRINT.Manager.Desktop.Printers;

/// <summary>One followed printer: its last state (null while offline) and, when offline, why.</summary>
public sealed class WatchedPrinter(PrinterProfile printer, PrinterConnection connection)
{
    public PrinterProfile Printer { get; } = printer;
    public PrinterConnection Connection { get; } = connection;
    public BambuStatus? Status { get; internal set; }
    /// <summary>Why the printer is not reachable; null while it answers or before the first answer.</summary>
    public string? Offline { get; internal set; }
    /// <summary>When the end of the print was seen live; a print already done when the link started has none.</summary>
    public DateTime? FinishedAt { get; internal set; }
    internal CancellationTokenSource Cancel { get; } = new();
}

/// <summary>
/// Read-only live link to every active printer that has a local connection (MainWindow.Monitoring.cs): started with the
/// application and shared by every window, so the end of a print or a new alert is announced from any page. No command is
/// ever sent to a printer.
/// </summary>
public sealed class PrinterMonitor : IDisposable
{
    private readonly ConcurrentDictionary<Guid, WatchedPrinter> _watched = new();

    /// <summary>The followed printers, in the order of the printer list.</summary>
    public IReadOnlyList<WatchedPrinter> Printers { get; private set; } = [];
    public string? ReadError { get; private set; }

    /// <summary>A printer's state changed (the argument), or the list itself changed (null).</summary>
    public event Action<WatchedPrinter?>? Changed;
    /// <summary>End of print, failure, pause or a new alert: title, text, error.</summary>
    public event Action<string, string, bool>? Announced;

    /// <summary>Reads the printers again; links whose printer and connection are unchanged keep running.</summary>
    public async Task RefreshAsync(string root)
    {
        IReadOnlyList<PrinterProfile> printers;
        bool keepUnread;
        try
        {
            var reader = new WorkspaceInventoryReader();
            printers = await Task.Run(() => reader.LoadPrinters(root));
            keepUnread = reader.ReadErrors.Count > 0;
            ReadError = null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or System.Text.Json.JsonException)
        {
            ReadError = exception.Message;
            Changed?.Invoke(null);
            return;
        }
        _ = BambuHmsTexts.LoadAsync();
        var wanted = printers.Where(p => p.IsActive).Select(p => (Printer: p, Connection: PrinterConnectionStore.Default.Get(p.Id)))
            .Where(x => x.Connection is not null).ToArray();
        foreach (var (id, watched) in _watched.ToArray())
        {
            // Some printer files unreadable (being synced, say): the printers missing from the list keep their link.
            if (keepUnread && printers.All(p => p.Id != id)) continue;
            if (wanted.Any(x => x.Printer.Id == id && x.Connection == watched.Connection && x.Printer.Name == watched.Printer.Name && x.Printer.Model == watched.Printer.Model)) continue;
            watched.Cancel.Cancel();
            _watched.TryRemove(id, out _);
        }
        foreach (var (printer, connection) in wanted)
            if (!_watched.ContainsKey(printer.Id)) Start(new WatchedPrinter(printer, connection!));
        Printers = [.. wanted.Select(x => _watched[x.Printer.Id]).Concat(_watched.Values).Distinct()];
        Changed?.Invoke(null);
    }

    private void Start(WatchedPrinter watched)
    {
        _watched[watched.Printer.Id] = watched;
        var token = watched.Cancel.Token;
        _ = Task.Run(() => BambuLink.WatchStatusAsync(watched.Connection,
            status => Update(watched, status, null),
            message => Update(watched, null, message), token));
    }

    private void Update(WatchedPrinter watched, BambuStatus? status, string? offline)
    {
        var before = watched.Status;
        var seen = before is not null || watched.Offline is not null;
        if (status?.State == "FINISH" && before?.State is "RUNNING" or "PAUSE" or "PREPARE" or "SLICING") watched.FinishedAt = DateTime.Now;
        if (status is not null && status.State != "FINISH") watched.FinishedAt = null;
        watched.Status = status;
        watched.Offline = offline;
        Changed?.Invoke(watched);
        // The first state received and a return from offline announce nothing: opening the software replays no old event.
        if (!seen || before is null || status is null) return;
        var name = watched.Printer.Name;
        var job = status.JobName ?? "Impression";
        if (before.IsPrinting && status.State == "FINISH") Announced?.Invoke($"Impression terminée · {name}", job, false);
        else if (before.State != "FAILED" && status.State == "FAILED") Announced?.Invoke($"Impression en échec · {name}", job, true);
        else if (before.State != "PAUSE" && status.State == "PAUSE") Announced?.Invoke($"Impression en pause · {name}", job, true);
        var known = before.Alerts.Select(a => a.Ecode).ToHashSet();
        foreach (var alert in status.Alerts.Where(a => !known.Contains(a.Ecode)))
            Announced?.Invoke($"Alerte · {name}", BambuHmsCatalog.Describe(alert, BambuHmsTexts.Current), true);
    }

    public void Dispose()
    {
        foreach (var watched in _watched.Values) watched.Cancel.Cancel();
        _watched.Clear();
    }
}

/// <summary>
/// The camera of each printer, shared by the cards of every window and its full screen view: opened by the first viewer,
/// closed after the last one, so one printer never gets two camera connections.
/// </summary>
public sealed class CameraHub
{
    private readonly Dictionary<Guid, (CameraFeed Feed, int Users)> _feeds = [];
    private readonly object _gate = new();

    public CameraFeed Acquire(PrinterProfile printer, PrinterConnection connection)
    {
        lock (_gate)
        {
            if (_feeds.TryGetValue(printer.Id, out var open)) { _feeds[printer.Id] = (open.Feed, open.Users + 1); return open.Feed; }
            var feed = new CameraFeed(printer.Model, connection);
            _feeds[printer.Id] = (feed, 1);
            return feed;
        }
    }

    public void Release(Guid printerId)
    {
        lock (_gate)
        {
            if (!_feeds.TryGetValue(printerId, out var open)) return;
            if (open.Users > 1) { _feeds[printerId] = (open.Feed, open.Users - 1); return; }
            _feeds.Remove(printerId);
            open.Feed.Dispose();
        }
    }
}
