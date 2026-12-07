using System.Text.Json;
using MS3DPRINT.Manager.Core.Mobile;

namespace MS3DPRINT.Manager.Companion.Services;

public sealed partial class AppServices
{
    private readonly SemaphoreSlim _taskSync = new(1, 1);
    private MobileTaskOutbox? _taskOutbox;
    private MobileTaskOutbox TaskOutbox => _taskOutbox ??= new(Store.TaskChangesDirectory);
    public IReadOnlyList<QueuedTaskChange> TaskChanges { get; private set; } = [];
    public string? TaskChangesProblem { get; private set; }
    public int PendingTaskChanges => TaskChanges.Count(item => item.Receipt is null);

    private void ReloadTaskChanges()
    {
        try { TaskChanges = TaskOutbox.Load(); TaskChangesProblem = null; }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
        { TaskChangesProblem = "Lecture des modifications de tâches impossible. Les fichiers sont conservés : " + exception.Message; }
    }

    public Task QueueTaskChangeAsync(MobileTaskChange change)
    {
        if (!_storageReady) throw new IOException(StorageProblem ?? "Les données du téléphone ne sont pas encore chargées.");
        var snapshot = Snapshot;
        if (snapshot is null || snapshot.WorkspaceId != change.WorkspaceId || snapshot.TaskChangesVersion != 1)
            throw new InvalidOperationException("L’atelier a changé ou le PC doit être mis à jour. Votre saisie est conservée.");
        if (change.ExpectedVersion is not null && snapshot.Tasks?.FirstOrDefault(t => t.Id == change.TaskId)?.UpdatedAt != change.ExpectedVersion)
            throw new InvalidOperationException("La tâche a changé depuis son ouverture. Votre saisie est conservée ; actualisez la tâche avant de réessayer.");
        ReloadTaskChanges();
        if (TaskChangesProblem is not null) throw new IOException(TaskChangesProblem);
        TaskOutbox.Enqueue(change);
        ReloadTaskChanges();
        RaiseChanged();
        _ = SyncTaskChangesAsync();
        return Task.CompletedTask;
    }

    public async Task SyncTaskChangesAsync()
    {
        if (!_storageReady || !Exchange.IsConfigured || Snapshot?.WorkspaceId is not { } workspace || Snapshot.TaskChangesVersion != 1) return;
        if (!await _taskSync.WaitAsync(0)) return;
        string? problem = null;
        try
        {
            ReloadTaskChanges();
            if (TaskChangesProblem is not null) return;
            foreach (var item in TaskChanges.Where(item => item.Receipt is null && item.Change.WorkspaceId == workspace).OrderBy(item => item.QueuedAt))
            {
                try
                {
                    var receiptBytes = await Exchange.ReadAsync(MobileTaskProtocol.ReceiptFile(item.Change.Id));
                    if (receiptBytes is not null)
                        TaskOutbox.AcceptReceipt(MobileTaskProtocol.ParseReceipt(receiptBytes), item.Change.Id);
                    else
                    {
                        // Retrying an archived command is safe: the PC reuses its durable receipt, never applies it twice.
                        await Exchange.WriteAsync(MobileTaskProtocol.ChangeFile(item.Change.Id), MobileTaskProtocol.Serialize(item.Change));
                        if (!item.Sent) TaskOutbox.MarkSent(item.Change.Id);
                    }
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or ArgumentException or InvalidOperationException or Java.Lang.Exception)
                { problem ??= "Échange des tâches impossible. Les modifications restent sur le téléphone : " + exception.Message; }
            }
            ReloadTaskChanges();
            TaskChangesProblem ??= problem;
        }
        finally { _taskSync.Release(); RaiseChanged(); }
    }
}
