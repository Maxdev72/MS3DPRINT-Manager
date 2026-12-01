using MS3DPRINT.Manager.Core.Mobile;
using MS3DPRINT.Manager.Core.Storage;
using MS3DPRINT.Manager.Desktop;

namespace MS3DPRINT.Manager.Ui.Platform;

/// <summary>
/// Link with the Android companion (MainWindow.Mobile.cs): the picture of the workshop is published every 3 minutes and after
/// changes (quick successive requests merged); the user is told when the phone has sent something new.
/// </summary>
public sealed class MobilePublisher(Notifications notifications) : IDisposable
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
        if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) return;
        if (!force && DateTimeOffset.Now - PublishedAt < MinimumGap) return;
        if (Interlocked.Exchange(ref _publishing, 1) == 1) return;
        _ = Task.Run(() =>
        {
            try
            {
                if (!new MobileSettingsStore(root).Load().PublishEnabled) return;
                var snapshot = MobileSnapshotPublisher.Publish(root);
                PublishedAt = DateTimeOffset.Now; Error = null;
                var pending = snapshot.Activity.PendingFromPhone;
                if (pending > Interlocked.Exchange(ref _pendingSeen, pending))
                    notifications.Notify(pending == 1 ? "1 saisie du téléphone à importer (pages Achats et Recettes, bouton « Téléphone »)."
                        : $"{pending} saisies du téléphone à importer (pages Achats et Recettes, bouton « Téléphone »).");
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or System.Text.Json.JsonException)
            { Error = exception.Message; }
            finally { Interlocked.Exchange(ref _publishing, 0); }
        });
    }

    public void Dispose() => _timer?.Dispose();
}
