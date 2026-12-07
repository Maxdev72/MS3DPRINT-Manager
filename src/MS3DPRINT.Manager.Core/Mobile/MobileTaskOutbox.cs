using System.Text.Json;

namespace MS3DPRINT.Manager.Core.Mobile;

public sealed record QueuedTaskChange(MobileTaskChange Change, DateTimeOffset QueuedAt, bool Sent = false, MobileTaskReceipt? Receipt = null);

/// <summary>Private durable intentions, kept until the corresponding PC receipt has been checked.</summary>
public sealed class MobileTaskOutbox(string directory)
{
    private readonly object gate = new();
    private string PathFor(Guid id) => Path.Combine(directory, id.ToString("N") + ".json");

    public IReadOnlyList<QueuedTaskChange> Load()
    {
        lock (gate)
        {
            if (!Directory.Exists(directory)) return [];
            return Directory.EnumerateFiles(directory, "*.json").Select(Read).OrderByDescending(item => item.QueuedAt).ToArray();
        }
    }

    private QueuedTaskChange Read(string path)
    {
        var item = JsonSerializer.Deserialize<QueuedTaskChange>(MobileTaskProtocol.ReadFile(path, MobileTaskProtocol.MaxBytes + 32768), MobileTaskProtocol.Json)
            ?? throw new InvalidDataException("Une modification locale de tâche est illisible. Le fichier est conservé.");
        MobileTaskProtocol.Validate(item.Change);
        if (Path.GetFileName(path) != item.Change.Id.ToString("N") + ".json") throw new InvalidDataException("Identifiant de modification locale incohérent.");
        if (item.Receipt is { } receipt) CheckReceipt(item, MobileTaskProtocol.ParseReceipt(MobileTaskProtocol.Serialize(receipt)));
        return item;
    }

    private void Save(QueuedTaskChange item) => MobileTaskProtocol.WriteFile(PathFor(item.Change.Id), JsonSerializer.SerializeToUtf8Bytes(item, MobileTaskProtocol.Json));

    public void Enqueue(MobileTaskChange change)
    {
        MobileTaskProtocol.Serialize(change);
        lock (gate)
        {
            if (File.Exists(PathFor(change.Id))) throw new InvalidOperationException("Cette modification est déjà enregistrée.");
            if (Load().Any(item => item.Receipt is null && item.Change.WorkspaceId == change.WorkspaceId && item.Change.TaskId == change.TaskId))
                throw new InvalidOperationException("Une modification de cette tâche attend encore le retour du PC.");
            Save(new(change, DateTimeOffset.UtcNow));
        }
    }

    public void MarkSent(Guid id)
    {
        lock (gate) { var item = Read(PathFor(id)); Save(item with { Sent = true }); }
    }

    public void AcceptReceipt(MobileTaskReceipt receipt, Guid expectedChangeId)
    {
        receipt = MobileTaskProtocol.ParseReceipt(MobileTaskProtocol.Serialize(receipt));
        if (receipt.ChangeId != expectedChangeId) throw new InvalidDataException("Le reçu du PC ne correspond pas au fichier demandé.");
        lock (gate)
        {
            var item = Read(PathFor(receipt.ChangeId));
            CheckReceipt(item, receipt);
            Save(item with { Sent = true, Receipt = receipt });
        }
    }

    private static void CheckReceipt(QueuedTaskChange item, MobileTaskReceipt receipt)
    {
        if (receipt.ChangeId != item.Change.Id || receipt.WorkspaceId != item.Change.WorkspaceId ||
            !receipt.CommandHash.Equals(MobileTaskProtocol.Hash(item.Change), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Le reçu du PC ne correspond pas à la modification conservée sur ce téléphone.");
    }
}
