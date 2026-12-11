namespace MS3DPRINT.Manager.Core.Mobile;

/// <summary>A task as the phone edits it (TaskEditor of the Compagnon).</summary>
public sealed record SnapshotTask(Guid Id, string Title, string? Notes, DateOnly? DueDate, string Priority,
    bool IsCompleted, string? ProjectReference, string? ProjectTitle, string? ClientName, string? List,
    IReadOnlyList<MS3DPRINT.Manager.Core.Tasks.TaskStep>? Steps)
{
    public DateTimeOffset? UpdatedAt { get; init; }
    public Guid? ProjectId { get; init; }
    public Guid? ClientId { get; init; }
}
