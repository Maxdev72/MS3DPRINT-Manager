using MS3DPRINT.Manager.Companion.Services;

namespace MS3DPRINT.Manager.Core.Tests.Mobile;

public sealed class CompanionStorageTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "compagnon-storage-" + Guid.NewGuid());

    [Fact]
    public void Failed_save_reports_the_error_and_keeps_the_previous_state()
    {
        var store = new LocalStore(root);
        store.Save(new LocalData { FolderName = "Atelier conservé" });
        Directory.CreateDirectory(Path.Combine(root, "compagnon.json.tmp"));

        var error = Record.Exception(() => store.Save(new LocalData { FolderName = "Modification non enregistrée" }));
        Assert.True(error is IOException or UnauthorizedAccessException);
        Assert.Equal("Atelier conservé", new LocalStore(root).Load().FolderName);
    }

    [Fact]
    public void Corrupted_state_is_reported_instead_of_being_replaced_by_an_empty_history()
    {
        var store = new LocalStore(root);
        var path = Path.Combine(root, "compagnon.json");
        File.WriteAllText(path, "{ état interrompu");
        Assert.Throws<System.Text.Json.JsonException>(() => store.Load());
        Assert.Equal("{ état interrompu", File.ReadAllText(path));
    }

    [Fact]
    public async Task More_than_120_offline_entries_remain_available_after_restart()
    {
        var store = new LocalStore(root);
        var state = new LocalData();
        for (var i = 0; i < 125; i++)
            await store.EnqueueAsync(state, new HistoryItem { Id = Guid.NewGuid(), BaseName = "achat-" + i }, "{}"u8.ToArray(), null);
        var restored = new LocalStore(root).Load();
        Assert.Equal(125, restored.History.Count);
        Assert.All(restored.History, item => Assert.Equal("Pending", item.Status));
        Assert.Equal(125, Directory.GetFiles(store.OutboxDirectory, "*.json").Length);
    }

    [Fact]
    public async Task A_failed_enqueue_preserves_the_existing_queue_and_does_not_leave_a_duplicate()
    {
        var store = new LocalStore(root);
        var state = new LocalData();
        await store.EnqueueAsync(state, new HistoryItem { BaseName = "achat-first" }, "{}"u8.ToArray(), null);
        Directory.CreateDirectory(Path.Combine(root, "compagnon.json.tmp"));
        await Assert.ThrowsAnyAsync<Exception>(() => store.EnqueueAsync(state, new HistoryItem { BaseName = "achat-new" }, "{}"u8.ToArray(), null));
        Assert.Single(state.History);
        Assert.Single(new LocalStore(root).Load().History);
        Assert.False(File.Exists(Path.Combine(store.OutboxDirectory, "achat-new.json")));
    }

    [Fact]
    public void Snapshot_cache_is_bound_to_the_selected_folder_and_invalid_updates_keep_the_last_copy()
    {
        var store = new LocalStore(root);
        var snapshot = new MS3DPRINT.Manager.Core.Mobile.PcSnapshot(DateTimeOffset.UtcNow, "Atelier A", [], [], new(2026, 0, 0, 0, [], 0, [], 0), []);
        store.SaveSnapshot("bookmark-A", MS3DPRINT.Manager.Core.Mobile.PcSnapshotFile.Serialize(snapshot));
        Assert.Equal("Atelier A", store.LoadSnapshot("bookmark-A")!.WorkshopName);
        Assert.Null(store.LoadSnapshot("bookmark-B"));
        Assert.Throws<System.Text.Json.JsonException>(() => store.SaveSnapshot("bookmark-A", "{broken"u8.ToArray()));
        Assert.Equal("Atelier A", store.LoadSnapshot("bookmark-A")!.WorkshopName);
    }

    public void Dispose() => Directory.Delete(root, true);
}
