using System.Text.Json;
using MS3DPRINT.Manager.Core.Clients;
using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Tasks;

namespace MS3DPRINT.Manager.Core.Workshop;

public enum WorkshopEntityKind { Client, Project, Task }

public sealed record WorkshopChange(Guid Id, Guid WorkspaceId, WorkshopEntityKind Kind,
    Guid EntityId, string? BaseHash, JsonElement Value, DateTimeOffset CreatedAt, int Version = 1)
{
    public Guid? ParentId { get; init; }
}

public sealed record WorkshopReceipt(Guid ChangeId, Guid WorkspaceId, string ChangeHash,
    string Status, string Message, int Version = 1);

public sealed record WorkshopIssue(WorkshopChange Change, string Message);

public sealed record WorkshopState(Guid WorkspaceId, IReadOnlyList<ClientProfile> Clients,
    IReadOnlyList<ProjectProfile> Projects, IReadOnlyList<WorkTask> Tasks,
    IReadOnlyList<WorkshopIssue> Issues, DateTimeOffset RefreshedAt);

public sealed record WorkshopRemoteEntry(string Path, bool IsDirectory, long Length, string? ETag);
public sealed record WorkshopRemoteFile(byte[] Content, string? ETag);

/// <summary>A file kept on the phone until it is placed in its project folder (Folder is relative to the project).</summary>
public sealed record WorkshopUpload(Guid Id, Guid ProjectId, string Folder, string FileName, long Length,
    string ContentHash, DateTimeOffset CreatedAt)
{
    [System.Text.Json.Serialization.JsonIgnore] public string? Problem { get; init; }
}

public interface IWorkshopRemote
{
    string Identity { get; }
    Task<IReadOnlyList<WorkshopRemoteEntry>> ListAsync(string relativePath, CancellationToken cancellationToken = default);
    Task<WorkshopRemoteFile?> ReadAsync(string relativePath, int maximumBytes, CancellationToken cancellationToken = default);
    Task CreateAsync(string relativePath, byte[] content, CancellationToken cancellationToken = default);
    Task EnsureDirectoryAsync(string relativePath, CancellationToken cancellationToken = default);
}

public interface IWorkshopSession
{
    WorkshopState? State { get; }
    string? Problem { get; }
    bool IsBusy { get; }
    int PendingCount { get; }
    event Action? Changed;
    Task RefreshAsync(CancellationToken cancellationToken = default);
    Task SaveClientAsync(ClientProfile value, ClientProfile? original, CancellationToken cancellationToken = default);
    Task SaveProjectAsync(ProjectProfile value, ProjectProfile? original, CancellationToken cancellationToken = default);
    Task SaveTaskAsync(WorkTask value, WorkTask? original, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WorkshopRemoteEntry>> ListDocumentsAsync(string relativePath, CancellationToken cancellationToken = default);
    Task<byte[]> ReadDocumentAsync(string relativePath, CancellationToken cancellationToken = default);
    IReadOnlyList<WorkshopUpload> Uploads { get; }
    Task AddProjectFileAsync(Guid projectId, string folder, string fileName, byte[] content, CancellationToken cancellationToken = default);
}
