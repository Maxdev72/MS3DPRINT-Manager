using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using MS3DPRINT.Manager.Core.Clients;
using MS3DPRINT.Manager.Core.Naming;
using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Tasks;

namespace MS3DPRINT.Manager.Core.Workshop;

public static class WorkshopCodec
{
    public const string JournalDirectory = ".ms3dprint-manager/mobile-workshop";
    public const int MetadataLimit = 256 * 1024;
    internal const int SyncLimit = 32 * 1024 * 1024;
    internal const int ListingLimit = 4 * 1024 * 1024;
    internal const int EntryLimit = 10_000;
    private static readonly JsonSerializerOptions Reader = new()
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,
        RespectRequiredConstructorParameters = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string ChangePath(Guid id) => $"{JournalDirectory}/changes/{id:N}.json";
    public static string ReceiptPath(Guid id) => $"{JournalDirectory}/receipts/{id:N}.json";
    public static JsonElement Value<T>(T value) => JsonSerializer.SerializeToElement(value);
    public static T ReadValue<T>(JsonElement value) =>
        value.Deserialize<T>(Reader) ?? throw new InvalidDataException("La fiche est vide.");
    internal static T ReadFile<T>(ReadOnlySpan<byte> bytes) =>
        JsonSerializer.Deserialize<T>(bytes, Reader) ?? throw new InvalidDataException("Le fichier est vide.");

    public static byte[] Serialize(WorkshopChange change) => Bounded(JsonSerializer.SerializeToUtf8Bytes(change));
    public static byte[] Serialize(WorkshopReceipt receipt) => Bounded(JsonSerializer.SerializeToUtf8Bytes(receipt));
    public static string Hash(WorkshopChange change) => Digest(Serialize(change));
    internal static string Digest(ReadOnlySpan<byte> bytes) => Convert.ToHexString(SHA256.HashData(bytes));
    private static byte[] Bounded(byte[] bytes)
    {
        if (bytes.Length > MetadataLimit) throw new InvalidDataException("La fiche dépasse 256 Kio.");
        return bytes;
    }

    public static WorkshopChange ParseChange(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length > MetadataLimit) throw new InvalidDataException("Le changement dépasse 256 Kio.");
        var change = ReadFile<WorkshopChange>(bytes);
        Validate(change);
        return change;
    }

    public static WorkshopReceipt ParseReceipt(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length > MetadataLimit) throw new InvalidDataException("Le reçu dépasse 256 Kio.");
        var receipt = ReadFile<WorkshopReceipt>(bytes);
        if (receipt.Version != 1 || receipt.ChangeId == Guid.Empty || receipt.WorkspaceId == Guid.Empty
            || !IsHash(receipt.ChangeHash) || receipt.Status is not ("Applied" or "Conflict" or "Rejected") || receipt.Message is null)
            throw new InvalidDataException("Le reçu d’atelier est invalide.");
        return receipt;
    }

    public static string ValueHash(WorkshopEntityKind kind, JsonElement value)
    {
        object normalized = kind switch
        {
            WorkshopEntityKind.Client => ReadValue<ClientProfile>(value) with { UpdatedAt = default },
            WorkshopEntityKind.Project => ReadValue<ProjectProfile>(value) with { UpdatedAt = default },
            WorkshopEntityKind.Task => ReadValue<WorkTask>(value) with { UpdatedAt = default },
            _ => throw new InvalidDataException("Type de fiche inconnu.")
        };
        return Digest(JsonSerializer.SerializeToUtf8Bytes(normalized));
    }

    private static bool IsHash(string? value) => value is { Length: 64 } && value.All(Uri.IsHexDigit);

    public static void Validate(WorkshopChange change)
    {
        if (change.Version != 1 || change.Id == Guid.Empty || change.EntityId == Guid.Empty
            || change.WorkspaceId == Guid.Empty || change.CreatedAt == default || change.ParentId == Guid.Empty
            || change.ParentId == change.Id || (change.ParentId.HasValue && change.BaseHash is null)
            || (change.BaseHash is not null && !IsHash(change.BaseHash)))
            throw new InvalidDataException("Les identifiants ou la version du changement sont invalides.");
        if (ValidateValue(change.Kind, change.Value, change.BaseHash is not null) != change.EntityId)
            throw new InvalidDataException("L’identifiant du changement diffère de la fiche.");
        _ = Serialize(change);
    }

    internal static Guid ValidateValue(WorkshopEntityKind kind, JsonElement value, bool existing)
    {
        switch (kind)
        {
            case WorkshopEntityKind.Client:
                var c = ReadValue<ClientProfile>(value);
                CheckIdentity(c.Id, c.FolderName, c.RelativePath, c.CreatedAt, c.UpdatedAt, existing);
                Segment(c.ClientCode);
                if (NameNormalizer.Normalize(c.ClientCode).Length == 0 || !Enum.IsDefined(c.Kind) || c.PrimaryContact is null
                    || string.IsNullOrWhiteSpace(c.Kind == ClientKind.Professional ? c.CompanyName : c.LastName))
                    throw new InvalidDataException("Le nom, le type ou le contact du client est invalide.");
                if (c.Review is { } review && (!Enum.IsDefined(review.State) || review.At == default))
                    throw new InvalidDataException("Le suivi d’avis du client est invalide.");
                CheckText(c.Notes, 10000);
                CheckText(c.Address, 4000);
                foreach (var s in new[] { c.CompanyName, c.FirstName, c.LastName, c.Siret, c.PrimaryContact.FirstName,
                    c.PrimaryContact.LastName, c.PrimaryContact.Role, c.PrimaryContact.Phone, c.PrimaryContact.Mobile, c.PrimaryContact.Email }) CheckText(s, 500);
                return c.Id;
            case WorkshopEntityKind.Project:
                var p = ReadValue<ProjectProfile>(value);
                CheckIdentity(p.Id, p.FolderName, p.RelativePath, p.CreatedAt, p.UpdatedAt, existing);
                Segment(p.ClientCode);
                Segment(p.Reference);
                if (p.ClientId == Guid.Empty || string.IsNullOrWhiteSpace(p.ProjectName) || !Enum.IsDefined(p.Priority) || !Enum.IsDefined(p.Status))
                    throw new InvalidDataException("Le client, le nom, le statut ou la priorité du projet est invalide.");
                if (!existing && (!ProjectReferenceFormat.TryParseFolderName(p.FolderName, out var reference)
                    || reference != p.Reference || !p.Reference.StartsWith(NameNormalizer.Normalize(p.ClientCode) + "-", StringComparison.Ordinal)))
                    throw new InvalidDataException("La référence du projet ne correspond pas à son dossier.");
                CheckText(p.ProjectName, 500);
                CheckText(p.Description, 10000);
                CheckText(p.Notes, 10000);
                ProjectTasks.Validate(p.Tasks);
                return p.Id;
            case WorkshopEntityKind.Task:
                var t = ReadValue<WorkTask>(value);
                WorkTask.Validate(t);
                if (t.CreatedAt == default || t.UpdatedAt == default) throw new InvalidDataException("La date de la tâche est invalide.");
                return t.Id;
            default: throw new InvalidDataException("Type de fiche inconnu.");
        }
    }

    internal static void CheckImmutable(WorkshopEntityKind kind, JsonElement original, JsonElement value)
    {
        bool unchanged;
        if (kind == WorkshopEntityKind.Client)
        {
            var a = ReadValue<ClientProfile>(original);
            var b = ReadValue<ClientProfile>(value);
            unchanged = (a.Id, a.ClientCode, a.RelativePath, a.FolderName, a.CreatedAt) == (b.Id, b.ClientCode, b.RelativePath, b.FolderName, b.CreatedAt);
        }
        else if (kind == WorkshopEntityKind.Project)
        {
            var a = ReadValue<ProjectProfile>(original);
            var b = ReadValue<ProjectProfile>(value);
            unchanged = (a.Id, a.ClientId, a.ClientCode, a.Reference, a.RelativePath, a.FolderName, a.CreatedAt)
                == (b.Id, b.ClientId, b.ClientCode, b.Reference, b.RelativePath, b.FolderName, b.CreatedAt);
        }
        else
        {
            var a = ReadValue<WorkTask>(original);
            var b = ReadValue<WorkTask>(value);
            unchanged = a.Id == b.Id && a.CreatedAt == b.CreatedAt && a.DeletedAt == b.DeletedAt;
        }
        if (!unchanged) throw new InvalidDataException("L’identité technique de la fiche a changé.");
    }

    private static void CheckIdentity(Guid id, string folder, string? path, DateTimeOffset created, DateTimeOffset updated, bool existing)
    {
        if (id == Guid.Empty || created == default || updated == default) throw new InvalidDataException("Identifiant ou date de fiche invalide.");
        Segment(folder);
        if (path is null) return;
        var safe = existing ? path.Replace('\\', '/') : path;
        ValidatePath(safe);
        if (!string.Equals(safe.Split('/')[^1], folder, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Le chemin de la fiche diffère de son dossier.");
    }

    private static void CheckText(string? value, int limit)
    {
        if (value?.Length > limit) throw new InvalidDataException($"Le texte dépasse {limit} caractères.");
    }

    internal static void ValidatePath(string path, bool allowRoot = false)
    {
        if (allowRoot && path == "") return;
        if (string.IsNullOrWhiteSpace(path) || path.Length > 4096) throw new InvalidDataException("Chemin d’atelier invalide.");
        foreach (var part in path.Split('/')) Segment(part);
    }

    private static void Segment(string part)
    {
        if (string.IsNullOrWhiteSpace(part) || part.Length > 255 || part.EndsWith('.') || part.EndsWith(' ')
            || part.Any(c => char.IsControl(c) || "/\\:*?\"<>|".Contains(c)))
            throw new InvalidDataException("Nom ou chemin de dossier invalide.");
        var encoded = part;
        while (encoded.Contains('%'))
        {
            var decoded = Uri.UnescapeDataString(encoded);
            if (decoded == encoded) break;
            if (decoded is "." or ".." || decoded.Contains('/') || decoded.Contains('\\') || decoded.Any(char.IsControl))
                throw new InvalidDataException("Le chemin contient un séparateur ou une traversée encodée.");
            encoded = decoded;
        }
    }
}
