using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using MS3DPRINT.Manager.Core.Files;
using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Tasks;
using MS3DPRINT.Manager.Core.Workspace;

namespace MS3DPRINT.Manager.Core.Mobile;

public sealed record MobileTaskChange(Guid Id, Guid WorkspaceId, Guid TaskId, DateTimeOffset? ExpectedVersion,
    string Title, string? Notes, DateOnly? DueDate, ProjectPriority Priority, bool IsCompleted,
    Guid? ProjectId = null, Guid? ClientId = null, string? List = null, IReadOnlyList<TaskStep>? Steps = null, int Version = 1);

public sealed record MobileTaskReceipt(Guid ChangeId, Guid WorkspaceId, string CommandHash, string Status,
    string Message, DateTimeOffset? AppliedVersion, DateTimeOffset ProcessedAt, int Version = 1);

public static class MobileTaskProtocol
{
    public const int MaxBytes = 512 * 1024;
    internal static readonly JsonSerializerOptions Json = new()
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string ChangeFile(Guid id) => $"modification-tache-{id:N}.json";
    public static string ReceiptFile(Guid id) => $"resultat-tache-{id:N}.json";

    public static void Validate(MobileTaskChange change)
    {
        if (change.Version != 1 || change.Id == Guid.Empty || change.WorkspaceId == Guid.Empty || change.TaskId == Guid.Empty)
            throw new ArgumentException("Cette modification de tâche est invalide ou nécessite une mise à jour.");
        WorkTask.Validate(new(change.TaskId, change.Title, change.Notes, change.Priority, change.DueDate,
            change.List, change.ProjectId, change.ClientId, 0, default, default, Steps: change.Steps));
    }

    public static byte[] Serialize(MobileTaskChange change)
    {
        Validate(change);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(change, Json);
        if (bytes.Length > MaxBytes) throw new InvalidDataException("La modification de tâche dépasse 512 Kio.");
        return bytes;
    }

    public static MobileTaskChange Parse(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is 0 or > MaxBytes) throw new InvalidDataException("La modification de tâche est vide ou trop volumineuse.");
        var change = JsonSerializer.Deserialize<MobileTaskChange>(bytes, Json) ?? throw new JsonException("Modification vide.");
        Validate(change);
        return change;
    }

    public static string Hash(MobileTaskChange change) => Convert.ToHexString(SHA256.HashData(Serialize(change)));
    public static byte[] Serialize(MobileTaskReceipt receipt) => JsonSerializer.SerializeToUtf8Bytes(receipt, Json);

    public static MobileTaskReceipt ParseReceipt(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is 0 or > 16384) throw new InvalidDataException("Le reçu du PC est vide ou trop volumineux.");
        var receipt = JsonSerializer.Deserialize<MobileTaskReceipt>(bytes, Json) ?? throw new JsonException("Reçu vide.");
        if (receipt.Version != 1 || receipt.ChangeId == Guid.Empty || receipt.WorkspaceId == Guid.Empty ||
            receipt.Status is not ("Applied" or "Conflict" or "Rejected") || receipt.CommandHash is not { Length: 64 } || !receipt.CommandHash.All(Uri.IsHexDigit))
            throw new InvalidDataException("Le reçu du PC est invalide.");
        return receipt;
    }

    internal static byte[] ReadFile(string path, int limit)
    {
        if (!OperatingSystem.IsAndroid()) WorkspacePathSafety.EnsureNoLinks(path);
        using var stream = new LimitedReadStream(File.OpenRead(path), new ReadBudget(limit), "Fichier mobile trop volumineux.");
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    internal static void WriteFile(string path, byte[] bytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (!OperatingSystem.IsAndroid()) WorkspacePathSafety.EnsureNoLinks(path);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            { stream.Write(bytes); stream.Flush(true); }
            File.Move(temporary, path, true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
