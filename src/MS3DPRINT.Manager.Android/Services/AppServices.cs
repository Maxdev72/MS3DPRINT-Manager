using MS3DPRINT.Manager.Core.Mobile;

namespace MS3DPRINT.Manager.Companion.Services;

/// <summary>
/// The phone's working state: its private storage and the direct connection to the Nextcloud workshop.
/// Files of the former exchange-folder mode (outbox, task changes, PC snapshot) stay on the phone untouched; they are only counted.
/// </summary>
public sealed partial class AppServices
{
    public static AppServices Current { get; } = new();

    public LocalStore Store { get; } = new();
    public string? StorageProblem { get; private set; }
    private bool _storageReady;
    public event Action? Changed;

    /// <summary>Entries of the former mode never sent to the PC; kept on the phone, no longer sent.</summary>
    public int LegacyUnsent { get; private set; }

    public void RaiseChanged() => Changed?.Invoke();

    public Task InitializeAsync()
    {
        try
        {
            var data = Store.Load(); _storageReady = true;
            LegacyUnsent = data.History.Count(h => h.Status != "Sent");
            try { LegacyUnsent += new MobileTaskOutbox(Store.TaskChangesDirectory).Load().Count(item => item.Receipt is null); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or ArgumentException) { }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        { StorageProblem = "Lecture des données du téléphone impossible. Les fichiers sont conservés : " + exception.Message; RaiseChanged(); return Task.CompletedTask; }
        LoadWorkshopConnection();
        RaiseChanged();
        _ = RefreshWorkshopAsync();
        return Task.CompletedTask;
    }
}
