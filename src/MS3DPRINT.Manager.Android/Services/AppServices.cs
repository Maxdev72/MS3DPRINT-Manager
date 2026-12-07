using Avalonia.Platform.Storage;
using MS3DPRINT.Manager.Core.Mobile;

namespace MS3DPRINT.Manager.Companion.Services;

/// <summary>
/// The phone's working state: what it remembers, the exchange folder, the offline queue and the picture of the workshop published by the PC.
/// Anything noted is first saved on the phone and then sent: a missing network or folder never loses an entry.
/// </summary>
public sealed partial class AppServices
{
    public static AppServices Current { get; } = new();

    private readonly SemaphoreSlim _sending = new(1, 1);
    private readonly SemaphoreSlim _readingSnapshot = new(1, 1);
    public LocalStore Store { get; } = new();
    public LocalData Data { get; private set; } = new();
    public ExchangeFolder Exchange { get; } = new();
    public PcSnapshot? Snapshot { get; private set; }
    public string? SnapshotProblem { get; private set; }
    public string? StorageProblem { get; private set; }
    private bool _storageReady;
    private string? _snapshotBookmark;
    public event Action? Changed;

    public int PendingCount => Data.History.Count(h => h.Status != "Sent");
    public bool IsSending => _sending.CurrentCount == 0;

    public void RaiseChanged() => Changed?.Invoke();

    public async Task InitializeAsync(IStorageProvider storage)
    {
        try { Data = Store.Load(); _storageReady = true; }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        { StorageProblem = "Lecture des données du téléphone impossible. Les fichiers sont conservés : " + exception.Message; RaiseChanged(); return; }
        LoadCachedSnapshot();
        LoadWorkshopConnection();
        ReloadTaskChanges();
        await Exchange.RestoreAsync(storage, Data);
        RaiseChanged();
        await RefreshSnapshotAsync();
        await SendPendingAsync();
        _ = RefreshWorkshopAsync();
    }

    private void LoadCachedSnapshot()
    {
        _snapshotBookmark = Data.FolderBookmark;
        Data.SnapshotReadAt = null;
        try { Snapshot = Store.LoadSnapshot(_snapshotBookmark); }
        catch (Exception exception) when (exception is IOException or System.Text.Json.JsonException or UnauthorizedAccessException) { Snapshot = null; }
    }

    public void ExchangeChanged()
    {
        LoadCachedSnapshot();
        SnapshotProblem = null;
        RaiseChanged();
    }

    /// <summary>Reads the file the PC published. On failure the previous copy stays in use, so the screens still work away from the network.</summary>
    public async Task<string> RefreshSnapshotAsync()
    {
        if (_snapshotBookmark != Data.FolderBookmark) ExchangeChanged();
        await _readingSnapshot.WaitAsync();
        try { return await RefreshSnapshotCoreAsync(); }
        finally { _readingSnapshot.Release(); }
    }

    private async Task<string> RefreshSnapshotCoreAsync()
    {
        if (!_storageReady) { SnapshotProblem = StorageProblem ?? "Les données du téléphone ne sont pas encore chargées."; RaiseChanged(); return SnapshotProblem; }
        if (!Exchange.IsConfigured) { SnapshotProblem = "Dossier d’échange non choisi."; RaiseChanged(); return SnapshotProblem; }
        var generation = Exchange.Generation;
        var bookmark = Data.FolderBookmark;
        bool IsCurrent() => generation == Exchange.Generation && bookmark == Data.FolderBookmark;
        try
        {
            var bytes = await Exchange.ReadAsync(PcSnapshot.FileName);
            if (!IsCurrent()) return "Le dossier d’échange a changé ; une nouvelle lecture est nécessaire.";
            if (bytes is null) { SnapshotProblem = "Le PC n’a pas encore publié l’état de l’atelier (ouvrez MS3DPRINT Manager sur le PC)."; RaiseChanged(); return SnapshotProblem; }
            var snapshot = PcSnapshotFile.Parse(bytes);
            Store.SaveSnapshot(bookmark ?? throw new IOException("Le dossier d’échange n’est pas enregistré."), bytes);
            Snapshot = snapshot; SnapshotProblem = null; Data.SnapshotReadAt = DateTimeOffset.Now; Store.Save(Data);
            await SyncTaskChangesAsync();
            RaiseChanged();
            return "État de l’atelier mis à jour.";
        }
        catch (Exception exception) when (exception is IOException or System.Text.Json.JsonException or UnauthorizedAccessException or InvalidOperationException or Java.Lang.Exception)
        {
            if (!IsCurrent()) return "Le dossier d’échange a changé ; une nouvelle lecture est nécessaire.";
            SnapshotProblem = "Lecture de l’état du PC impossible : " + exception.Message; RaiseChanged(); return SnapshotProblem;
        }
    }

    /// <summary>Saves the entry on the phone first, then tries to send it.</summary>
    public async Task<HistoryItem> EnqueueAsync(HistoryItem item, byte[] json, byte[]? attachment)
    {
        if (!_storageReady) throw new IOException(StorageProblem ?? "Les données du téléphone ne sont pas encore chargées.");
        await Store.EnqueueAsync(Data, item, json, attachment);
        StorageProblem = null; RaiseChanged();
        await SendPendingAsync();
        return item;
    }

    /// <summary>Sends everything still waiting, oldest first. A failure keeps the entry and its photo for the next try.</summary>
    public async Task<int> SendPendingAsync()
    {
        if (!await _sending.WaitAsync(0)) return 0;
        RaiseChanged();
        var sent = 0;
        try
        {
            if (!_storageReady || !Exchange.IsConfigured) return 0;
            var waiting = Data.History.Where(h => h.Status != "Sent").OrderBy(h => h.At).ToList();
            if (waiting.Count == 0) return 0;
            try { _ = await Exchange.ListNamesAsync(); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or Java.Lang.Exception)
            { foreach (var h in waiting) { h.Status = "Failed"; h.Error = Friendly(exception); } TrySave(); RaiseChanged(); return 0; }
            foreach (var item in waiting)
            {
                var data = Path.Combine(Store.OutboxDirectory, item.BaseName + ".json");
                var extension = item.AttachmentExt ?? (item.HasPhoto ? ".jpg" : null);
                var photo = Path.Combine(Store.OutboxDirectory, item.BaseName + (extension ?? ".jpg"));
                try
                {
                    if (!File.Exists(data)) throw new IOException("Le fichier en attente a disparu du téléphone.");
                    // The photo goes first: the PC then never finds data whose photo has not arrived.
                    if (extension is not null)
                    {
                        if (!File.Exists(photo)) throw new IOException("La pièce jointe a disparu du téléphone. La saisie est conservée.");
                        await Exchange.WriteAsync(item.BaseName + extension, await File.ReadAllBytesAsync(photo));
                    }
                    await Exchange.WriteAsync(item.BaseName + ".json", await File.ReadAllBytesAsync(data));
                    item.Status = "Sent"; item.Error = null; item.At = DateTimeOffset.Now;
                    Store.Save(Data); sent++;
                    // The sent state is durable; failed cache cleanup must not turn it back into an unsent entry.
                    try { File.Delete(data); if (File.Exists(photo)) File.Delete(photo); }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or Java.Lang.Exception)
                { item.Status = "Failed"; item.Error = Friendly(exception); }
                TrySave(); RaiseChanged();
            }
        }
        finally { _sending.Release(); RaiseChanged(); }
        return sent;
    }

    public bool TrySave()
    {
        if (!_storageReady) return false;
        try { Store.Save(Data); StorageProblem = null; return true; }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        { StorageProblem = "Enregistrement sur le téléphone impossible : " + exception.Message; return false; }
    }

    /// <summary>The Android messages are technical ("Missing file for primary:..."): say what to do instead.</summary>
    public static string Friendly(Exception exception)
    {
        var text = exception.Message ?? "";
        if (exception is FileNotFoundException or DirectoryNotFoundException || text.Contains("Missing file", StringComparison.OrdinalIgnoreCase) || text.Contains("No such file", StringComparison.OrdinalIgnoreCase) || text.Contains("not found", StringComparison.OrdinalIgnoreCase))
            return "Le dossier d’échange est introuvable (déplacé, renommé ou pas encore synchronisé). Il repartira tout seul dès qu’il sera de nouveau là, ou choisissez-le à nouveau dans Réglages.";
        if (exception is UnauthorizedAccessException || text.Contains("Permission", StringComparison.OrdinalIgnoreCase) || text.Contains("denied", StringComparison.OrdinalIgnoreCase))
            return "L’accès au dossier d’échange a été retiré. Choisissez-le à nouveau dans Réglages.";
        return text;
    }

    public void ClearSent()
    {
        var previous = Data.History;
        Data.History = previous.Where(h => h.Status != "Sent").ToList();
        if (!TrySave()) Data.History = previous;
        RaiseChanged();
    }

    public void Discard(HistoryItem item)
    {
        if (IsSending) { StorageProblem = "Un envoi est en cours. Attendez sa fin avant de supprimer une saisie."; RaiseChanged(); return; }
        var previous = Data.History;
        Data.History = previous.Where(h => h != item).ToList();
        if (!TrySave()) { Data.History = previous; RaiseChanged(); return; }
        foreach (var extension in new[] { ".json", ".jpg", ".pdf" })
        {
            var path = Path.Combine(Store.OutboxDirectory, item.BaseName + extension);
            if (File.Exists(path)) File.Delete(path);
        }
        RaiseChanged();
    }
}
