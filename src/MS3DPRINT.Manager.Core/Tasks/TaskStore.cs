using System.Text.Json;
using MS3DPRINT.Manager.Core.Workspace;

namespace MS3DPRINT.Manager.Core.Tasks;

/// <summary>One JSON file per task in <c>.ms3dprint-manager/tasks</c>. A removed task stays as a dated tombstone so sync never brings it back.</summary>
public sealed class TaskStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _directory;

    public TaskStore(WorkspaceMetadataPaths paths) => _directory = Path.Combine(paths.MetadataDirectory, "tasks");

    /// <summary>Every task, tombstones included; an unreadable file is skipped rather than blocking the page.</summary>
    public IReadOnlyList<WorkTask> LoadAll()
    {
        WorkspacePathSafety.EnsureNoLinks(_directory);
        if (!Directory.Exists(_directory)) return [];
        return Directory.EnumerateFiles(_directory, "*.json").Select(TryRead).OfType<WorkTask>().ToArray();
    }

    public IReadOnlyList<WorkTask> LoadActive() => LoadAll().Where(t => !t.IsDeleted).ToArray();

    public WorkTask? Find(Guid id) => File.Exists(FilePath(id)) ? TryRead(FilePath(id)) : null;

    public WorkTask Create(WorkTask task)
    {
        WorkTask.Validate(task);
        using var mutation = ProfileMutationLock.Acquire(FilePath(task.Id));
        if (File.Exists(FilePath(task.Id))) throw new InvalidOperationException("Cette tâche existe déjà.");
        Write(task);
        return task;
    }

    /// <summary>A change made here: refused if the task changed since it was read, then dated now.</summary>
    public WorkTask Update(WorkTask task)
    {
        WorkTask.Validate(task);
        using var mutation = ProfileMutationLock.Acquire(FilePath(task.Id));
        var previous = Find(task.Id) ?? throw new InvalidOperationException("La tâche est introuvable. Actualisez la liste.");
        ProfileMutationLock.CheckVersion(previous.UpdatedAt, task.UpdatedAt);
        var saved = task with { UpdatedAt = ProfileMutationLock.NextVersion(previous.UpdatedAt, previous.UpdatedAt) };
        Write(saved);
        return saved;
    }

    public WorkTask Remove(WorkTask task) => Update(task with { DeletedAt = DateTimeOffset.UtcNow });

    /// <summary>Sync: keeps the copy with the latest <c>UpdatedAt</c>, its date unchanged. Returns true when this copy was written.</summary>
    public bool Merge(WorkTask incoming)
    {
        WorkTask.Validate(incoming);
        using var mutation = ProfileMutationLock.Acquire(FilePath(incoming.Id));
        if (Find(incoming.Id) is { } current && current.UpdatedAt >= incoming.UpdatedAt) return false;
        Write(incoming);
        return true;
    }

    /// <summary>
    /// Server side of the sync: a copy newer than the held one is kept, dated by the server's clock (never earlier than the
    /// held one), so a device whose clock runs ahead cannot make later changes made elsewhere lose. Returns the held copy.
    /// </summary>
    public WorkTask MergeDated(WorkTask incoming, DateTimeOffset now)
    {
        WorkTask.Validate(incoming);
        using var mutation = ProfileMutationLock.Acquire(FilePath(incoming.Id));
        var current = Find(incoming.Id);
        if (current is not null && current.UpdatedAt >= incoming.UpdatedAt) return current;
        var kept = incoming with { UpdatedAt = current is not null && current.UpdatedAt >= now ? current.UpdatedAt.AddTicks(1) : now };
        Write(kept);
        return kept;
    }

    /// <summary>Takes the server's dated copy of a change sent from here, unless the task changed here meanwhile.</summary>
    public bool Adopt(WorkTask kept, DateTimeOffset sentVersion)
    {
        WorkTask.Validate(kept);
        using var mutation = ProfileMutationLock.Acquire(FilePath(kept.Id));
        if (Find(kept.Id) is { } current && current.UpdatedAt != sentVersion) return false;
        Write(kept);
        return true;
    }

    private void Write(WorkTask task)
    {
        Directory.CreateDirectory(_directory);
        WorkspacePathSafety.EnsureNoLinks(_directory);
        var path = FilePath(task.Id);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            { JsonSerializer.Serialize(stream, task, JsonOptions); stream.Flush(true); }
            if (File.Exists(path)) Storage.AtomicFile.Replace(temporary, path);
            else File.Move(temporary, path);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
        WorkspaceSignal.Raise();
    }

    private static WorkTask? TryRead(string path)
    {
        // A file being replaced by a save or a sync is briefly locked: read it again rather than hide the task.
        for (var attempt = 0; ; attempt++)
        {
            try { return ReadOnce(path); }
            catch (IOException) when (attempt < 4 && File.Exists(path)) { Thread.Sleep(25); }
            catch (IOException) { return null; }
        }
    }

    private static WorkTask? ReadOnce(string path)
    {
        try
        {
            WorkspacePathSafety.EnsureNoLinks(path);
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            var task = JsonSerializer.Deserialize<WorkTask>(stream);
            if (task is null) return null;
            WorkTask.Validate(task);
            return task;
        }
        catch (Exception e) when (e is JsonException or UnauthorizedAccessException or ArgumentException) { return null; }
    }

    private string FilePath(Guid id) => Path.Combine(_directory, id + ".json");
}
