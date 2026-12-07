using MS3DPRINT.Manager.Core.Mobile;
using MS3DPRINT.Manager.Core.Storage;
using MS3DPRINT.Manager.Core.Workshop;
using MS3DPRINT.Manager.Desktop;

namespace MS3DPRINT.Manager.Ui.Platform;

/// <summary>
/// Link with the Android companion (MainWindow.Mobile.cs): the picture of the workshop is published every 3 minutes and after
/// changes (quick successive requests merged); the user is told when the phone has sent something new.
/// </summary>
public sealed class MobilePublisher(Notifications notifications, MS3DPRINT.Manager.Services.QuoteInbox? inbox = null,
    Func<string, Task<IReadOnlyList<SnapshotPrinter>>>? capturePrinters = null,
    Func<string, WorkshopInboxProcessor>? workshopProcessorFactory = null) : IDisposable
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(3), MinimumGap = TimeSpan.FromSeconds(20);
    private Timer? _timer;
    private int _publishing, _pendingSeen;

    public DateTimeOffset PublishedAt { get; private set; } = DateTimeOffset.MinValue;
    public string? Error { get; private set; }
    /// <summary>False while the application works on the online workshop: the phone reads the local one only.</summary>
    public Func<bool> Enabled { get; set; } = () => true;

    public void Start() => _timer ??= new Timer(_ => Request(force: true), null, TimeSpan.FromSeconds(6), Interval);

    public void Request(bool force = false)
    {
        if (!Enabled()) return;
        var root = new WorkspaceLocation().Resolve();
        _ = Task.Run(() => PublishAsync(root, force));
    }

    /// <summary>Publishes one workshop; shared by the scheduled publisher and isolated integration checks.</summary>
    public async Task PublishAsync(string root, bool force = false)
    {
        if (!Enabled()) return;
        if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) return;
        if (!force && DateTimeOffset.Now - PublishedAt < MinimumGap) return;
        if (Interlocked.Exchange(ref _publishing, 1) == 1) return;
        try
        {
            var workshopProcessor = workshopProcessorFactory?.Invoke(root) ?? new WorkshopInboxProcessor(root);
            var workshopResults = workshopProcessor.Process();
            var workshopError = workshopProcessor.Errors.FirstOrDefault();
            if (workshopProcessor.WaitingForWorkspaceIdentity) { Error = workshopError; return; }
            if (workshopResults.Count > 0)
                notifications.Notify($"Atelier mobile : {workshopResults.Count(r => r.Status == "Applied")} modification(s) reprise(s), {workshopResults.Count(r => r.Status != "Applied")} à vérifier sur le téléphone.");
            if (!new MobileSettingsStore(root).Load().PublishEnabled) { Error = workshopError; return; }
            var workspaceId = MobileTaskWorkspace.GetOrCreate(root);
            var taskProcessor = new MobileTaskProcessor(root);
            var taskResults = taskProcessor.Process();
            var snapshot = MobileSnapshotPublisher.Build(root, DateTimeOffset.Now) with { WorkspaceId = workspaceId, TaskChangesVersion = 1 };
            string? monitoringError = null;
            if (capturePrinters is not null)
            {
                try { snapshot = snapshot with { MonitoringVersion = 1, Printers = await capturePrinters(root) }; }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or System.Text.Json.JsonException)
                {
                    snapshot = snapshot with { MonitoringVersion = 1, MonitoringProblem = "ReadError" };
                    monitoringError = "La surveillance des imprimantes n’a pas pu être publiée.";
                }
            }
            string? requestsError = null;
            if (inbox is not null)
            {
                try { snapshot = snapshot with { Requests = await inbox.ExportMobileAsync(root) }; }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or System.Text.Json.JsonException or System.Security.Cryptography.CryptographicException)
                { requestsError = "Les demandes n’ont pas pu être publiées : " + exception.Message; }
            }
            PcSnapshotFile.Write(root, snapshot);
            PublishedAt = DateTimeOffset.Now; Error = workshopError ?? taskProcessor.Errors.FirstOrDefault() ?? requestsError ?? monitoringError;
            if (taskResults.Count > 0)
                notifications.Notify($"Téléphone : {taskResults.Count(r => r.Status == "Applied")} modification(s) de tâche appliquée(s), {taskResults.Count(r => r.Status != "Applied")} à vérifier sur le téléphone.");
            var pending = snapshot.Activity.PendingFromPhone;
            if (pending > Interlocked.Exchange(ref _pendingSeen, pending))
                notifications.Notify(pending == 1 ? "1 saisie du téléphone à importer (pages Achats et Recettes, bouton « Téléphone »)."
                    : $"{pending} saisies du téléphone à importer (pages Achats et Recettes, bouton « Téléphone »).");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or System.Text.Json.JsonException)
        { Error = exception.Message; }
        finally { Interlocked.Exchange(ref _publishing, 0); }
    }

    public void Dispose() => _timer?.Dispose();
}
