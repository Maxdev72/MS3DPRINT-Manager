using MS3DPRINT.Manager.Core.Clients;
using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Tasks;
using MS3DPRINT.Manager.Core.Workspace;

namespace MS3DPRINT.Manager.Core.Mobile;

/// <summary>The local PC applies mobile intentions through the same version checks as its task editor.</summary>
public sealed class MobileTaskProcessor(string root)
{
    public List<string> Errors { get; } = [];
    private string ReceiptPath(Guid id) => Path.Combine(root, ".ms3dprint-manager", "mobile-task-receipts", id + ".json");

    public MobileTaskReceipt Apply(MobileTaskChange change)
    {
        MobileTaskProtocol.Validate(change);
        var hash = MobileTaskProtocol.Hash(change);
        var path = ReceiptPath(change.Id);
        using var mutation = ProfileMutationLock.Acquire(path);
        if (File.Exists(path))
        {
            var saved = MobileTaskProtocol.ParseReceipt(MobileTaskProtocol.ReadFile(path, 16384));
            if (saved.CommandHash != hash) throw new InvalidDataException("Un identifiant de modification a été réutilisé avec un autre contenu.");
            return saved;
        }
        MobileTaskReceipt Result(string status, string message, DateTimeOffset? version = null) =>
            new(change.Id, change.WorkspaceId, hash, status, message, version, DateTimeOffset.UtcNow);
        MobileTaskReceipt receipt;
        if (change.WorkspaceId != MobileTaskWorkspace.GetOrCreate(root))
            receipt = Result("Rejected", "Cette modification appartient à un autre atelier. Aucun changement appliqué.");
        else
        {
            try
            {
                var store = new TaskStore(new WorkspaceMetadataPaths(root));
                var current = store.Find(change.TaskId);
                if (current?.IsDeleted == true || (current is null && change.ExpectedVersion is not null))
                    receipt = Result("Conflict", "La tâche a été supprimée ou n’existe plus sur le PC. Votre proposition est conservée.");
                else
                {
                    var desired = Desired(change, current, store);
                    if (current is not null && SameState(current, desired))
                        receipt = Result("Applied", "La modification est déjà appliquée sur le PC.", current.UpdatedAt);
                    else if (current is not null && (change.ExpectedVersion is null || current.UpdatedAt != change.ExpectedVersion))
                        receipt = Result("Conflict", "La tâche a changé sur le PC. Actualisez-la avant de réappliquer votre proposition.", current.UpdatedAt);
                    else
                    {
                        var written = current is null ? store.Create(desired) : store.Update(desired);
                        receipt = Result("Applied", "Modification appliquée sur le PC.", written.UpdatedAt);
                    }
                }
            }
            catch (ProfileConflictException) { receipt = Result("Conflict", "La tâche a changé pendant l’enregistrement. Votre proposition est conservée."); }
            catch (ArgumentException exception) { receipt = Result("Rejected", exception.Message); }
        }
        MobileTaskProtocol.WriteFile(path, MobileTaskProtocol.Serialize(receipt));
        return receipt;
    }

    private WorkTask Desired(MobileTaskChange change, WorkTask? current, TaskStore store)
    {
        var paths = new WorkspaceMetadataPaths(root);
        var clientId = change.ClientId;
        if (change.ProjectId is { } projectId)
        {
            var project = new ProjectProfileStore(paths).LoadReadable().SingleOrDefault(p => p.Id == projectId)
                ?? throw new ArgumentException("Le projet lié à la tâche est introuvable sur le PC.");
            if (clientId is not null && clientId != project.ClientId) throw new ArgumentException("Le client ne correspond pas au projet.");
            clientId = project.ClientId;
        }
        if (clientId is { } client && !new ClientProfileStore(paths).LoadReadable().Any(c => c.Id == client))
            throw new ArgumentException("Le client lié à la tâche est introuvable sur le PC.");
        var now = DateTimeOffset.UtcNow;
        var task = current ?? WorkTask.New(change.Title, store.LoadAll().Select(t => t.Order).DefaultIfEmpty(-1).Max() + 1) with { Id = change.TaskId };
        return task with
        {
            Title = change.Title.Trim(), Notes = Clean(change.Notes), DueDate = change.DueDate, Priority = change.Priority,
            List = Clean(change.List), ProjectId = change.ProjectId, ClientId = clientId, Steps = change.Steps ?? [],
            CompletedAt = change.IsCompleted ? task.CompletedAt ?? now : null
        };
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static bool SameState(WorkTask a, WorkTask b) => a.Title == b.Title && a.Notes == b.Notes && a.DueDate == b.DueDate &&
        a.Priority == b.Priority && a.List == b.List && a.ProjectId == b.ProjectId && a.ClientId == b.ClientId &&
        a.IsCompleted == b.IsCompleted && (a.Steps ?? []).SequenceEqual(b.Steps ?? []);

    public IReadOnlyList<MobileTaskReceipt> Process()
    {
        Errors.Clear();
        var folder = MobileInbox.FolderFor(root);
        WorkspacePathSafety.EnsureNoLinks(folder);
        if (!Directory.Exists(folder)) return [];
        TaskMigration.FromProjects(root);
        var results = new List<MobileTaskReceipt>();
        foreach (var path in Directory.EnumerateFiles(folder, "modification-tache-*.json").Order(StringComparer.Ordinal))
        {
            if (results.Count >= 100) break;
            try
            {
                var change = MobileTaskProtocol.Parse(MobileTaskProtocol.ReadFile(path, MobileTaskProtocol.MaxBytes));
                if (Path.GetFileName(path) != MobileTaskProtocol.ChangeFile(change.Id)) throw new InvalidDataException("Nom de fichier de modification incohérent.");
                var receipt = Apply(change);
                MobileTaskProtocol.WriteFile(Path.Combine(folder, MobileTaskProtocol.ReceiptFile(change.Id)), MobileTaskProtocol.Serialize(receipt));
                var archive = Path.Combine(folder, MobileExchange.ProcessedFolderName, "Modifications");
                WorkspacePathSafety.EnsureNoLinks(archive);
                Directory.CreateDirectory(archive);
                var destination = Path.Combine(archive, Path.GetFileName(path));
                if (File.Exists(destination))
                {
                    var old = MobileTaskProtocol.Parse(MobileTaskProtocol.ReadFile(destination, MobileTaskProtocol.MaxBytes));
                    if (MobileTaskProtocol.Hash(old) != receipt.CommandHash) throw new InvalidDataException("Une autre modification occupe l’archive.");
                    File.Delete(path);
                }
                else File.Move(path, destination);
                results.Add(receipt);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or System.Text.Json.JsonException)
            { if (Errors.Count < 20) Errors.Add(Path.GetFileName(path) + " : " + exception.Message); }
        }
        return results;
    }
}
