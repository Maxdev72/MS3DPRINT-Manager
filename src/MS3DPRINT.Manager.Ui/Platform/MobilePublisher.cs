using MS3DPRINT.Manager.Core.Mobile;
using MS3DPRINT.Manager.Core.Storage;
using MS3DPRINT.Manager.Core.Workshop;

namespace MS3DPRINT.Manager.Ui.Platform;

/// <summary>
/// Link with the Android companion: every 3 minutes and on request, the PC takes in what the phone wrote in the workshop
/// (journal of changes, older task changes) and tells the user. The phone reads Nextcloud directly; nothing is published for it.
/// </summary>
public sealed class MobilePublisher(Notifications notifications, Func<string, WorkshopInboxProcessor>? workshopProcessorFactory = null) : IDisposable
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(3), MinimumGap = TimeSpan.FromSeconds(20);
    private Timer? _timer;
    private int _publishing;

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

    /// <summary>Takes in the phone's work for one workshop; shared by the scheduled publisher and isolated integration checks.</summary>
    public Task PublishAsync(string root, bool force = false)
    {
        TakeIn(root, force);
        return Task.CompletedTask;
    }

    private void TakeIn(string root, bool force)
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
            var taskProcessor = new MobileTaskProcessor(root);
            var taskResults = taskProcessor.Process();
            PublishedAt = DateTimeOffset.Now; Error = workshopError ?? taskProcessor.Errors.FirstOrDefault();
            if (taskResults.Count > 0)
                notifications.Notify($"Téléphone : {taskResults.Count(r => r.Status == "Applied")} modification(s) de tâche appliquée(s), {taskResults.Count(r => r.Status != "Applied")} à vérifier sur le téléphone.");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or System.Text.Json.JsonException)
        { Error = exception.Message; }
        finally { Interlocked.Exchange(ref _publishing, 0); }
    }

    public void Dispose() => _timer?.Dispose();
}
