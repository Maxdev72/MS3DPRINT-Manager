using System.Text.Json;
using MS3DPRINT.Manager.Core.Mobile;

namespace MS3DPRINT.Manager.Companion.Services;

/// <summary>One line of the "Envois" screen: what the user noted, and whether it already reached the exchange folder.</summary>
public sealed class HistoryItem
{
    public Guid Id { get; set; }
    /// <summary>"achat" or "recette".</summary>
    public string Kind { get; set; } = "achat";
    public string BaseName { get; set; } = "";
    public string Title { get; set; } = "";
    public string Label { get; set; } = "";
    public decimal Amount { get; set; }
    public DateOnly Date { get; set; }
    public bool HasPhoto { get; set; }
    /// <summary>".jpg" for a photo, ".pdf" for a shared invoice; null when nothing is attached.</summary>
    public string? AttachmentExt { get; set; }
    public DateTimeOffset At { get; set; }
    /// <summary>"Pending", "Sent" or "Failed".</summary>
    public string Status { get; set; } = "Pending";
    public string? Error { get; set; }
    public string? ProjectRef { get; set; }
}

/// <summary>The form as the user left it, so that a closed app (Android does it while the camera is open) never loses the typing.</summary>
public sealed class EntryDraft
{
    public int Mode { get; set; }
    public int Nature { get; set; }
    public string Supplier { get; set; } = "";
    public string Client { get; set; } = "";
    public string Label { get; set; } = "";
    public string Amount { get; set; } = "";
    public string Goods { get; set; } = "";
    public string Payment { get; set; } = "";
    public string Reference { get; set; } = "";
    public string Invoice { get; set; } = "";
    public string Project { get; set; } = "";
    public DateTime? Date { get; set; }

    public bool IsEmpty => Supplier.Length + Client.Length + Label.Length + Amount.Length + Goods.Length + Reference.Length + Invoice.Length + Project.Length == 0;
}

/// <summary>Everything the phone remembers between two launches.</summary>
public sealed class LocalData
{
    public string? FolderBookmark { get; set; }
    public string? FolderName { get; set; }
    public string DefaultPayment { get; set; } = "Carte bancaire";
    public List<HistoryItem> History { get; set; } = [];
    public List<string> Suppliers { get; set; } = [];
    public List<string> Clients { get; set; } = [];
    public DateTimeOffset? SnapshotReadAt { get; set; }
    public EntryDraft? Draft { get; set; }
}

public sealed class LocalStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    private readonly string _directory;
    private readonly object _gate = new();
    private readonly SemaphoreSlim _outbox = new(1, 1);

    public LocalStore(string? directory = null)
    {
        _directory = directory ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        Directory.CreateDirectory(_directory);
        Directory.CreateDirectory(OutboxDirectory);
    }

    public string OutboxDirectory => Path.Combine(_directory, "outbox");
    public string TaskChangesDirectory => Path.Combine(_directory, "task-changes");
    public string WorkshopDirectory => Path.Combine(_directory, "workshops");
    private string DataPath => Path.Combine(_directory, "compagnon.json");
    private string SnapshotPathFor(string folderBookmark) => Path.Combine(_directory, "etat-pc-" +
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(folderBookmark))) + ".json");

    public PcSnapshot? LoadSnapshot(string? folderBookmark)
    {
        if (string.IsNullOrEmpty(folderBookmark)) return null;
        var path = SnapshotPathFor(folderBookmark);
        return File.Exists(path) ? PcSnapshotFile.Parse(File.ReadAllBytes(path)) : null;
    }

    public void SaveSnapshot(string folderBookmark, byte[] bytes)
    {
        ArgumentException.ThrowIfNullOrEmpty(folderBookmark);
        _ = PcSnapshotFile.Parse(bytes);
        var path = SnapshotPathFor(folderBookmark);
        var temporary = path + ".tmp";
        try
        {
            File.WriteAllBytes(temporary, bytes);
            File.Move(temporary, path, true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    public LocalData Load()
    {
        lock (_gate)
        {
            return File.Exists(DataPath)
                ? JsonSerializer.Deserialize<LocalData>(File.ReadAllText(DataPath)) ?? throw new JsonException("La sauvegarde locale est vide.")
                : new();
        }
    }

    /// <summary>Written to a temporary file first so that a crash never leaves a half-written state.</summary>
    public void Save(LocalData data)
    {
        lock (_gate)
        {
            var temporary = DataPath + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(data, Options));
            File.Move(temporary, DataPath, true);
        }
    }

    public async Task EnqueueAsync(LocalData data, HistoryItem item, byte[] json, byte[]? attachment)
    {
        if (string.IsNullOrWhiteSpace(item.BaseName) || Path.GetFileName(item.BaseName) != item.BaseName ||
            item.BaseName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || item.AttachmentExt is not (null or ".jpg" or ".pdf"))
            throw new IOException("Le nom de la saisie est invalide.");
        await _outbox.WaitAsync();
        List<HistoryItem>? previous = null;
        var path = Path.Combine(OutboxDirectory, item.BaseName + ".json");
        var photo = Path.Combine(OutboxDirectory, item.BaseName + (item.AttachmentExt ?? ".jpg"));
        var created = new List<string>();
        try
        {
            if (File.Exists(path) || File.Exists(photo)) throw new IOException("Cette saisie existe déjà sur le téléphone.");
            if (attachment is not null)
            {
                created.Add(photo);
                await File.WriteAllBytesAsync(photo, attachment);
            }
            created.Add(path);
            await File.WriteAllBytesAsync(path, json);
            previous = data.History;
            item.Status = "Pending"; item.At = DateTimeOffset.Now; item.HasPhoto = attachment is not null;
            item.AttachmentExt = attachment is null ? null : item.AttachmentExt ?? ".jpg";
            var recentSent = previous.Where(h => h.Status == "Sent").Take(120).ToHashSet();
            data.History = [item, .. previous.Where(h => h.Status != "Sent" || recentSent.Contains(h))];
            Save(data);
        }
        catch
        {
            if (previous is not null) data.History = previous;
            foreach (var file in created) File.Delete(file);
            throw;
        }
        finally { _outbox.Release(); }
    }

    public static void Remember(List<string> list, string value, int max = 40)
    {
        value = value.Trim();
        if (value.Length == 0) return;
        list.RemoveAll(item => string.Equals(item, value, StringComparison.CurrentCultureIgnoreCase));
        list.Insert(0, value);
        if (list.Count > max) list.RemoveRange(max, list.Count - max);
    }
}
