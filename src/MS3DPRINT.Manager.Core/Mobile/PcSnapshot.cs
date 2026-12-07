using System.Text.Json;
using MS3DPRINT.Manager.Core.Workspace;

namespace MS3DPRINT.Manager.Core.Mobile;

/// <summary>A read-only picture of the workshop that the computer publishes for the phone (projects, clients, activity). The phone never modifies it.</summary>
public sealed record PcSnapshot(DateTimeOffset GeneratedAt, string WorkshopName, IReadOnlyList<SnapshotClient> Clients, IReadOnlyList<SnapshotProject> Projects,
    SnapshotActivity Activity, IReadOnlyList<string> Suppliers, int Version = PcSnapshot.CurrentVersion)
{
    public const int CurrentVersion = 1;
    public const string FileName = "etat-pc.json";
    public int DetailsVersion { get; init; }
    public IReadOnlyList<SnapshotTask>? Tasks { get; init; }
    public IReadOnlyList<SnapshotRequest>? Requests { get; init; }
    public Guid? WorkspaceId { get; init; }
    public int TaskChangesVersion { get; init; }
    public int MonitoringVersion { get; init; }
    public IReadOnlyList<SnapshotPrinter>? Printers { get; init; }
    public string? MonitoringProblem { get; init; }
}

public sealed record SnapshotClient(string Name, string? Code)
{
    public string? Email { get; init; }
    public string? Phone { get; init; }
    public string? Address { get; init; }
}

public sealed record SnapshotTask(Guid Id, string Title, string? Notes, DateOnly? DueDate, string Priority,
    bool IsCompleted, string? ProjectReference, string? ProjectTitle, string? ClientName, string? List,
    IReadOnlyList<MS3DPRINT.Manager.Core.Tasks.TaskStep>? Steps)
{
    public DateTimeOffset? UpdatedAt { get; init; }
    public Guid? ProjectId { get; init; }
    public Guid? ClientId { get; init; }
}

public sealed record SnapshotRequest(string Reference, string Name, string Email, string Phone, string ProjectType,
    string Details, string Status, string NextAction, long NextActionAt, int AttachmentCount, bool PendingSync);

/// <param name="Status">"Quote", "InProgress" or "Completed".</param>
/// <param name="Priority">"None", "Low", "Medium" or "High".</param>
public sealed record SnapshotProject(string Reference, string Title, string ClientName, string Status, DateOnly? DueDate, string Priority, bool Archived,
    decimal? Quoted, decimal Collected, decimal Purchases)
{
    public Guid? Id { get; init; }
    public Guid? ClientId { get; init; }
}

public sealed record SnapshotThreshold(string Label, decimal Amount, decimal Limit, string Level);

/// <param name="Months">Twelve amounts, January first, cancelled lines excluded.</param>
public sealed record SnapshotActivity(int Year, decimal Total, decimal Goods, decimal Services, IReadOnlyList<decimal> Months, decimal PurchasesTotal,
    IReadOnlyList<SnapshotThreshold> Thresholds, int PendingFromPhone);

public static class PcSnapshotFile
{
    private const int MaxBytes = 4 * 1024 * 1024;
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static byte[] Serialize(PcSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(snapshot, Options);
        if (bytes.Length > MaxBytes) throw new InvalidDataException("L’état de l’atelier dépasse 4 Mio. La dernière publication lisible par le téléphone est conservée.");
        return bytes;
    }

    public static PcSnapshot Parse(ReadOnlySpan<byte> json)
    {
        if (json.Length is 0 or > MaxBytes) throw new JsonException("État du PC vide ou trop volumineux.");
        var snapshot = JsonSerializer.Deserialize<PcSnapshot>(json) ?? throw new JsonException("État du PC vide.");
        if (snapshot.Version > PcSnapshot.CurrentVersion) throw new JsonException("L’état du PC vient d’une version plus récente du logiciel : mettez l’application à jour.");
        if (snapshot.MonitoringVersion == 1 && snapshot.Printers is { } printers)
        {
            foreach (var printer in printers)
                if (printer is null || printer.Id == Guid.Empty || printer.Name is null || printer.Model is null || printer.ConnectionState is null
                    || printer.Alerts is null || printer.Alerts.Any(a => a is null || a.Code is null || a.Severity is null || a.Message is null)
                    || printer.Status is { } status && (status.State is null || status.Alerts is null || status.Trays is null
                        || status.Alerts.Any(a => a is null) || status.Trays.Any(t => t is null)))
                    throw new JsonException("Les données de surveillance sont incomplètes. Le dernier état valide est conservé.");
        }
        return snapshot;
    }

    /// <summary>Atomic write into the exchange folder; the phone never sees a half-written file.</summary>
    public static void Write(string workspaceRoot, PcSnapshot snapshot)
    {
        var folder = MobileInbox.FolderFor(workspaceRoot);
        WorkspacePathSafety.EnsureNoLinks(folder);
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, PcSnapshot.FileName);
        using var mutation = ProfileMutationLock.Acquire(path);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temporary, Serialize(snapshot));
            File.Move(temporary, path, true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    public static PcSnapshot? Read(string workspaceRoot)
    {
        var path = Path.Combine(MobileInbox.FolderFor(workspaceRoot), PcSnapshot.FileName);
        WorkspacePathSafety.EnsureNoLinks(path);
        return File.Exists(path) ? Parse(File.ReadAllBytes(path)) : null;
    }
}
