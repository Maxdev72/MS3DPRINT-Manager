using System.Net;
using System.Text;
using System.Text.Json;
using MS3DPRINT.Manager.Core.Clients;
using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Tasks;
using MS3DPRINT.Manager.Core.Workshop;

namespace MS3DPRINT.Manager.Core.Tests.Workshop;

public sealed class WorkshopAutonomyTests : IDisposable
{
    private readonly string _private = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    private readonly MemoryRemote _remote = new();
    private readonly DateTimeOffset _now = DateTimeOffset.UtcNow;

    private WorkshopChange Change(WorkTask value, WorkTask? original = null, WorkshopChange? parent = null)
        => new WorkshopChange(Guid.NewGuid(), _remote.Workspace, WorkshopEntityKind.Task, value.Id,
            original is null ? null : WorkshopCodec.ValueHash(WorkshopEntityKind.Task, WorkshopCodec.Value(original)),
            WorkshopCodec.Value(value), _now) { ParentId = parent?.Id };

    private WorkshopState Project(WorkTask? task, WorkshopChange[] changes, params WorkshopReceipt[] receipts)
        => WorkshopProjection.Build(_remote.Workspace, [], [], task is null ? [] : [task], changes, receipts, _now);

    [Fact]
    public void Forks_keep_both_proposals_and_do_not_pick_by_clock_or_filename()
    {
        var original = WorkTask.New("Initiale", 1);
        var a = Change(original with { Title = "A" }, original);
        var b = Change(original with { Title = "B" }, original) with { CreatedAt = _now.AddDays(-1) };
        foreach (var order in new[] { new[] { a, b }, new[] { b, a } })
        {
            var state = Project(original, order);
            Assert.Equal("Initiale", Assert.Single(state.Tasks).Title);
            Assert.Equal(2, state.Issues.Count);
        }
    }

    [Fact]
    public void Chains_wait_for_missing_parent_and_recognize_materialized_ancestors()
    {
        var first = WorkTask.New("Un", 1);
        var second = first with { Title = "Deux" };
        var third = first with { Title = "Trois" };
        var a = Change(first);
        var b = Change(second, first, a);
        var c = Change(third, second, b);
        Assert.Empty(Project(null, [b]).Tasks);
        Assert.Empty(Project(null, [b]).Issues);
        foreach (var canonical in new WorkTask?[] { null, first, second, third })
        {
            var state = Project(canonical, [c, b, a]);
            Assert.Empty(state.Issues);
            Assert.Equal("Trois", Assert.Single(state.Tasks).Title);
        }
    }

    [Fact]
    public void Only_bound_receipt_suppresses_change_after_desktop_edit()
    {
        var original = WorkTask.New("PC", 1);
        var change = Change(original with { Title = "Téléphone" }, original);
        var receipt = new WorkshopReceipt(change.Id, _remote.Workspace, WorkshopCodec.Hash(change), "Applied", "");
        var updated = original with { Title = "PC après" };
        Assert.Empty(Project(updated, [change], receipt).Issues);
        Assert.Equal(updated.Title, Assert.Single(Project(updated, [change], receipt).Tasks).Title);
        Assert.Single(Project(updated, [change], receipt with { ChangeHash = new string('0', 64) }).Issues);
        Assert.Single(Project(original, [change], receipt with { Status = "Conflict" }).Issues);
    }

    [Fact]
    public void Hash_ignores_only_updated_timestamp_and_envelope_roundtrips()
    {
        var task = WorkTask.New("Tâche", 0);
        string Hash(WorkTask t) => WorkshopCodec.ValueHash(WorkshopEntityKind.Task, WorkshopCodec.Value(t));
        Assert.Equal(Hash(task), Hash(task with { UpdatedAt = task.UpdatedAt.AddHours(1) }));
        Assert.NotEqual(Hash(task), Hash(task with { CreatedAt = task.CreatedAt.AddHours(1) }));
        var change = Change(task);
        Assert.Equal(WorkshopCodec.Hash(change), WorkshopCodec.Hash(WorkshopCodec.ParseChange(WorkshopCodec.Serialize(change))));
        Assert.NotEqual(WorkshopCodec.Hash(change), WorkshopCodec.Hash(change with { ParentId = Guid.NewGuid() }));
        Assert.ThrowsAny<Exception>(() => WorkshopCodec.Validate(change with { EntityId = Guid.NewGuid() }));
        Assert.ThrowsAny<Exception>(() => WorkshopCodec.Validate(change with { Value = WorkshopCodec.Value(task with { Title = "" }) }));
    }

    [Fact]
    public async Task Offline_save_restart_two_phones_and_parent_first_verified_synchronization()
    {
        var session = new WorkshopSession(_private, _remote);
        await session.RefreshAsync();
        _remote.Offline = true;
        var task = WorkTask.New("Une", 1);
        await session.SaveTaskAsync(task, null);
        await session.SaveTaskAsync(task with { Title = "Deux" }, task);
        var restart = new WorkshopSession(_private, _remote);
        Assert.Equal(2, restart.PendingCount);
        Assert.Equal("Deux", Assert.Single(restart.State!.Tasks).Title);
        _remote.Offline = false;
        await restart.RefreshAsync();
        Assert.Null(restart.Problem);
        Assert.Equal(0, restart.PendingCount);
        var changes = _remote.Writes.Select(bytes => WorkshopCodec.ParseChange(bytes)).ToList();
        Assert.Equal(2, changes.Count);
        Assert.Equal(changes[0].Id, changes[1].ParentId);
        var other = new WorkshopSession(Path.Combine(_private, "other"), _remote);
        await other.RefreshAsync();
        Assert.Equal("Deux", Assert.Single(other.State!.Tasks).Title);
        Assert.Empty(other.State.Issues);
    }

    [Fact]
    public async Task Changes_archived_by_the_pc_are_forgotten_and_never_sent_again()
    {
        var session = new WorkshopSession(_private, _remote);
        await session.RefreshAsync();
        var task = WorkTask.New("Archivée", 1);
        await session.SaveTaskAsync(task, null);
        await session.RefreshAsync();
        var change = WorkshopCodec.ParseChange(Assert.Single(_remote.Writes));
        // The PC applies the change and publishes its receipt.
        _remote.Files[$".ms3dprint-manager/tasks/{task.Id}.json"] = JsonSerializer.SerializeToUtf8Bytes(task);
        _remote.Files[WorkshopCodec.ReceiptPath(change.Id)] = WorkshopCodec.Serialize(
            new WorkshopReceipt(change.Id, _remote.Workspace, WorkshopCodec.Hash(change), "Applied", ""));
        await session.RefreshAsync();
        Assert.Empty(Directory.EnumerateFiles(_private, "*.json", SearchOption.AllDirectories)
            .Where(path => Path.GetFileName(Path.GetDirectoryName(path)) == "intentions"));

        // A month later the PC moves both files to its archive.
        _remote.Files.Remove(WorkshopCodec.ChangePath(change.Id));
        _remote.Files.Remove(WorkshopCodec.ReceiptPath(change.Id));
        await session.RefreshAsync();
        Assert.Null(session.Problem);
        Assert.Single(_remote.Writes);
        Assert.Equal("Archivée", Assert.Single(session.State!.Tasks).Title);

        await session.SaveTaskAsync(task with { Title = "Suite" }, task);
        await session.RefreshAsync();
        Assert.Null(session.Problem);
        Assert.Empty(session.State!.Issues);
        Assert.Null(WorkshopCodec.ParseChange(_remote.Writes[^1]).ParentId);
    }

    [Fact]
    public async Task Second_synchronization_downloads_only_the_files_that_changed()
    {
        var kept = WorkTask.New("Inchangée", 1);
        var edited = WorkTask.New("Avant", 2);
        _remote.Files[$".ms3dprint-manager/tasks/{kept.Id}.json"] = JsonSerializer.SerializeToUtf8Bytes(kept);
        _remote.Files[$".ms3dprint-manager/tasks/{edited.Id}.json"] = JsonSerializer.SerializeToUtf8Bytes(edited);
        var session = new WorkshopSession(_private, _remote);
        await session.RefreshAsync();
        Assert.Null(session.Problem);
        Assert.Contains($".ms3dprint-manager/tasks/{kept.Id}.json", _remote.Reads);

        _remote.Files[$".ms3dprint-manager/tasks/{edited.Id}.json"] = JsonSerializer.SerializeToUtf8Bytes(edited with { Title = "Après" });
        _remote.Reads.Clear();
        await new WorkshopSession(_private, _remote).RefreshAsync();
        var again = new WorkshopSession(_private, _remote);
        Assert.Equal(["Après", "Inchangée"], again.State!.Tasks.Select(task => task.Title).Order());
        Assert.DoesNotContain($".ms3dprint-manager/tasks/{kept.Id}.json", _remote.Reads);
        Assert.Contains($".ms3dprint-manager/tasks/{edited.Id}.json", _remote.Reads);
    }

    [Fact]
    public async Task Invalid_download_cancellation_and_workspace_replacement_preserve_original_queue()
    {
        var session = new WorkshopSession(_private, _remote);
        await session.RefreshAsync();
        var task = WorkTask.New("Préservée", 1);
        await session.SaveTaskAsync(task, null);
        _remote.Files[$".ms3dprint-manager/tasks/{Guid.NewGuid()}.json"] = "broken"u8.ToArray();
        await session.RefreshAsync();
        Assert.NotNull(session.Problem);
        Assert.Equal(task.Title, Assert.Single(session.State!.Tasks).Title);
        Assert.Equal(1, session.PendingCount);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => session.RefreshAsync(new CancellationToken(true)));
        _remote.Files.Clear();
        var first = _remote.Workspace;
        _remote.Workspace = Guid.NewGuid();
        await session.RefreshAsync();
        Assert.Empty(_remote.Writes);
        Assert.True(session.State is null || session.State.WorkspaceId != _remote.Workspace || session.State.Tasks.Count == 0);
        _remote.Workspace = first;
        await session.RefreshAsync();
        Assert.Equal(task.Title, Assert.Single(session.State!.Tasks).Title);
    }

    [Fact]
    public async Task Stale_form_and_existing_identity_edits_are_rejected()
    {
        var task = WorkTask.New("Ancienne", 1);
        _remote.Files[$".ms3dprint-manager/tasks/{task.Id}.json"] = JsonSerializer.SerializeToUtf8Bytes(task);
        var session = new WorkshopSession(_private, _remote);
        await session.RefreshAsync();
        await session.SaveTaskAsync(task with { Title = "Nouvelle" }, task);
        await Assert.ThrowsAnyAsync<Exception>(() => session.SaveTaskAsync(task with { Title = "Périmée" }, task));
        var current = Assert.Single(session.State!.Tasks);
        await Assert.ThrowsAnyAsync<Exception>(() => session.SaveTaskAsync(current with { Id = Guid.NewGuid() }, current));
        Assert.Equal(1, session.PendingCount);
    }

    [Fact]
    public async Task Documents_remain_available_offline_and_validate_relative_path()
    {
        _remote.Files["Docs/a.pdf"] = "example"u8.ToArray();
        var session = new WorkshopSession(_private, _remote);
        await session.RefreshAsync();
        var listing = await session.ListDocumentsAsync("Docs");
        Assert.Equal("Docs/a.pdf", Assert.Single(listing).Path);
        Assert.Equal("example"u8.ToArray(), await session.ReadDocumentAsync("Docs/a.pdf"));
        _remote.Offline = true;
        var restart = new WorkshopSession(_private, _remote);
        Assert.Single(await restart.ListDocumentsAsync("Docs"));
        Assert.Equal("example"u8.ToArray(), await restart.ReadDocumentAsync("Docs/a.pdf"));
        await Assert.ThrowsAnyAsync<Exception>(() => restart.ReadDocumentAsync("../private"));
    }

    [Fact]
    public async Task Client_and_project_edits_retain_business_identity_and_require_valid_relations()
    {
        var client = new ClientProfile(Guid.NewGuid(), ClientKind.Professional, "ACME", "ACME", "Acme", null, null,
            null, null, new PrimaryContact(null, null, null, null, null), _now, _now, RelativePath: "CLIENTS/ACME");
        var project = new ProjectProfile(Guid.NewGuid(), client.Id, "ACME", "ACME-2026-001", "ACME-2026-001_PLAN",
            "Plan", ProjectStatus.Quote, _now, null, null, null, _now, "CLIENTS/ACME/ACME-2026-001_PLAN");
        var session = new WorkshopSession(_private, _remote);
        await session.RefreshAsync();
        await Assert.ThrowsAnyAsync<Exception>(() => session.SaveProjectAsync(project, null));
        await session.SaveClientAsync(client, null);
        await session.SaveProjectAsync(project, null);
        await Assert.ThrowsAnyAsync<Exception>(() => session.SaveClientAsync(client with { ClientCode = "OTHER" }, client));
        await Assert.ThrowsAnyAsync<Exception>(() => session.SaveProjectAsync(project with { RelativePath = "../Plan" }, project));
        await Assert.ThrowsAnyAsync<Exception>(() => session.SaveProjectAsync(project with { Reference = "ACME-2026-002" }, project));
        Assert.Equal(2, session.PendingCount);
    }

    [Fact]
    public async Task A_different_immutable_file_under_the_same_id_never_acknowledges_local_intent()
    {
        var session = new WorkshopSession(_private, _remote);
        await session.RefreshAsync();
        await session.SaveTaskAsync(WorkTask.New("1", 1), null);
        _remote.CorruptNextWrite = true;
        await session.RefreshAsync();
        Assert.NotNull(session.Problem);
        Assert.Equal(1, session.PendingCount);
        Assert.Equal("1", Assert.Single(session.State!.Tasks).Title);
    }

    [Fact]
    public async Task Reverting_to_canonical_then_editing_again_remains_one_sequential_chain()
    {
        var original = WorkTask.New("Initiale", 1);
        _remote.Files[$".ms3dprint-manager/tasks/{original.Id}.json"] = JsonSerializer.SerializeToUtf8Bytes(original);
        var session = new WorkshopSession(_private, _remote);
        await session.RefreshAsync();
        await session.SaveTaskAsync(original with { Title = "B" }, original);
        await session.SaveTaskAsync(original, Assert.Single(session.State!.Tasks));
        await session.SaveTaskAsync(original with { Title = "C" }, Assert.Single(session.State!.Tasks));
        Assert.Equal("C", Assert.Single(session.State!.Tasks).Title);
        Assert.Empty(session.State.Issues);
        await session.RefreshAsync();
        var changes = _remote.Writes.Select(bytes => WorkshopCodec.ParseChange(bytes)).ToList();
        Assert.Equal(changes[1].Id, changes[2].ParentId);
    }

    [Fact]
    public async Task Cached_document_and_folder_listing_never_rebind_to_replacement_workspace()
    {
        _remote.Files["Docs/a.pdf"] = "One"u8.ToArray();
        var session = new WorkshopSession(_private, _remote);
        await session.RefreshAsync();
        await session.ListDocumentsAsync("Docs");
        await session.ReadDocumentAsync("Docs/a.pdf");
        _remote.Workspace = Guid.NewGuid();
        await Assert.ThrowsAnyAsync<Exception>(() => session.ReadDocumentAsync("Docs/a.pdf"));
    }

    [Fact]
    public async Task A_missing_marker_at_a_remembered_address_preserves_work_without_initializing_a_different_workshop()
    {
        var session = new WorkshopSession(_private, _remote);
        await session.RefreshAsync();
        await session.SaveTaskAsync(WorkTask.New("Intention", 1), null);
        _remote.MissingMarker = true;
        await session.RefreshAsync();
        Assert.Empty(_remote.Writes);
        Assert.NotNull(session.Problem);
        Assert.Equal(1, session.PendingCount);
    }

    [Fact]
    public async Task Draft_submitted_during_refresh_stays_bound_to_the_workspace_visible_at_submission()
    {
        var session = new WorkshopSession(_private, _remote);
        await session.RefreshAsync();
        _remote.Workspace = Guid.NewGuid();
        _remote.ListingStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _remote.ReleaseListing = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var refresh = session.RefreshAsync();
        await _remote.ListingStarted.Task.WaitAsync(TimeSpan.FromSeconds(30));
        var draft = session.SaveTaskAsync(WorkTask.New("Atelier A", 0), null);
        _remote.Files["Docs/b.pdf"] = "Atelier B"u8.ToArray();
        var folder = session.ListDocumentsAsync("Docs");
        var document = session.ReadDocumentAsync("Docs/b.pdf");
        _remote.ReleaseListing.SetResult();
        await refresh.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(_remote.Workspace, session.State!.WorkspaceId);
        await Assert.ThrowsAsync<InvalidOperationException>(() => draft);
        await Assert.ThrowsAsync<InvalidOperationException>(() => folder);
        await Assert.ThrowsAsync<InvalidOperationException>(() => document);
        Assert.Empty(session.State.Tasks);
        Assert.Equal(0, session.PendingCount);
    }

    [Fact]
    public async Task Project_files_survive_offline_restart_never_overwrite_and_wait_for_the_pc_folder()
    {
        var client = new ClientProfile(Guid.NewGuid(), ClientKind.Professional, "ACME", "ACME", "Acme", null, null,
            null, null, new PrimaryContact(null, null, null, null, null), _now, _now, RelativePath: "CLIENTS/ACME");
        var project = new ProjectProfile(Guid.NewGuid(), client.Id, "ACME", "ACME-2026-001", "ACME-2026-001_PLAN",
            "Plan", ProjectStatus.Quote, _now, null, null, null, _now, "CLIENTS/ACME/ACME-2026-001_PLAN");
        const string photos = "CLIENTS/ACME/ACME-2026-001_PLAN/06_PHOTOS_RENDUS/";
        _remote.Files[$".ms3dprint-manager/clients/{client.Id}.json"] = JsonSerializer.SerializeToUtf8Bytes(client);
        _remote.Files[$".ms3dprint-manager/projects/{project.Id}.json"] = JsonSerializer.SerializeToUtf8Bytes(project);
        _remote.Files[photos + "photo.jpg"] = "PC"u8.ToArray();
        var session = new WorkshopSession(_private, _remote);
        await session.RefreshAsync();

        _remote.Offline = true;
        await session.AddProjectFileAsync(project.Id, "06_PHOTOS_RENDUS", "../dcim/photo.jpg", "Téléphone"u8.ToArray());
        await session.RefreshAsync();
        var restart = new WorkshopSession(_private, _remote);
        Assert.Equal("photo.jpg", Assert.Single(restart.Uploads).FileName);
        _remote.Offline = false;
        await restart.RefreshAsync();
        Assert.Empty(restart.Uploads);
        Assert.Equal("PC"u8.ToArray(), _remote.Files[photos + "photo.jpg"]);
        Assert.Equal("Téléphone"u8.ToArray(), _remote.Files[photos + "photo (2).jpg"]);

        // An identical copy (a resend whose answer was lost) is recognized instead of duplicated.
        await restart.AddProjectFileAsync(project.Id, "06_PHOTOS_RENDUS", "photo.jpg", "Téléphone"u8.ToArray());
        await restart.RefreshAsync();
        Assert.Empty(restart.Uploads);
        Assert.Equal(2, _remote.Files.Keys.Count(key => key.StartsWith(photos, StringComparison.Ordinal)));

        var fresh = project with { Id = Guid.NewGuid(), Reference = "ACME-2026-002", FolderName = "ACME-2026-002_PIECE",
            ProjectName = "Pièce", RelativePath = "CLIENTS/ACME/ACME-2026-002_PIECE" };
        await restart.SaveProjectAsync(fresh, null);
        await restart.AddProjectFileAsync(fresh.Id, "02_FICHIERS_CLIENT", "plan.pdf", [1, 2, 3]);
        await restart.RefreshAsync();
        Assert.Contains("PC", Assert.Single(restart.Uploads).Problem);
        Assert.DoesNotContain(_remote.Files.Keys, key => key.StartsWith(fresh.RelativePath, StringComparison.Ordinal));
        _remote.Files[$".ms3dprint-manager/projects/{fresh.Id}.json"] = JsonSerializer.SerializeToUtf8Bytes(fresh);
        await restart.RefreshAsync();
        Assert.Empty(restart.Uploads);
        Assert.Equal(new byte[] { 1, 2, 3 }, _remote.Files[fresh.RelativePath + "/02_FICHIERS_CLIENT/plan.pdf"]);

        await Assert.ThrowsAnyAsync<Exception>(() => restart.AddProjectFileAsync(project.Id, ".ms3dprint-manager", "a.json", [1]));
        await Assert.ThrowsAnyAsync<Exception>(() => restart.AddProjectFileAsync(project.Id, "06_PHOTOS_RENDUS", "vide.jpg", []));
    }

    private sealed class MemoryRemote : IWorkshopRemote
    {
        public string Identity => "test-account/workshop";
        public Guid Workspace = Guid.NewGuid();
        public bool Offline;
        public bool CorruptNextWrite;
        public bool MissingMarker;
        public TaskCompletionSource? ListingStarted;
        public TaskCompletionSource? ReleaseListing;
        public Dictionary<string, byte[]> Files { get; } = [];
        public List<byte[]> Writes { get; } = [];
        public System.Collections.Concurrent.ConcurrentBag<string> Reads { get; } = [];
        // Like Nextcloud: the ETag follows the content.
        private static string Tag(byte[] bytes) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes))[..16];
        private void Check(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (Offline) throw new HttpRequestException("Déconnecté");
        }
        public async Task<IReadOnlyList<WorkshopRemoteEntry>> ListAsync(string path, CancellationToken token = default)
        {
            Check(token);
            if (ReleaseListing != null)
            {
                ListingStarted!.TrySetResult();
                await ReleaseListing.Task.WaitAsync(token);
            }
            return Files.Where(p => p.Key.StartsWith(path + "/") && !p.Key[(path.Length + 1)..].Contains('/'))
                .Select(p => new WorkshopRemoteEntry(p.Key, false, p.Value.Length, Tag(p.Value))).ToArray();
        }
        public Task<WorkshopRemoteFile?> ReadAsync(string path, int max, CancellationToken token = default)
        {
            Check(token);
            Reads.Add(path);
            var bytes = path == ".ms3dprint-manager/mobile-workspace-id.txt"
                ? (MissingMarker ? null : Encoding.UTF8.GetBytes(Workspace.ToString())) : Files.GetValueOrDefault(path);
            if (bytes?.Length > max) throw new InvalidDataException();
            return Task.FromResult(bytes is null ? null : new WorkshopRemoteFile(bytes, Tag(bytes)));
        }
        public Task CreateAsync(string path, byte[] bytes, CancellationToken token = default)
        {
            Check(token);
            if (Files.TryGetValue(path, out var existing) && !existing.SequenceEqual(bytes)) throw new IOException();
            if (Files.TryAdd(path, CorruptNextWrite ? "corrupted"u8.ToArray() : bytes)) Writes.Add(bytes);
            return Task.CompletedTask;
        }
        public Task EnsureDirectoryAsync(string path, CancellationToken token = default) { Check(token); return Task.CompletedTask; }
    }

    public void Dispose() { if (Directory.Exists(_private)) Directory.Delete(_private, true); }
}
