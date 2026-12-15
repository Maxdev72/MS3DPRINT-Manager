using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using MS3DPRINT.Manager.Core.Clients;
using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Tasks;

namespace MS3DPRINT.Manager.Core.Workshop;

public sealed class WorkshopSession : IWorkshopSession
{
    private const string Metadata = ".ms3dprint-manager";
    private const string IdentityPath = Metadata + "/mobile-workspace-id.txt";
    private const string Changes = WorkshopCodec.JournalDirectory + "/changes";
    private const string Receipts = WorkshopCodec.JournalDirectory + "/receipts";
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Gates = new(StringComparer.Ordinal);
    private readonly string _directory;
    private readonly IWorkshopRemote _remote;
    private readonly SemaphoreSlim _gate;
    private Snapshot? _snapshot;
    private Dictionary<Guid, WorkshopChange> _local = [];
    private Dictionary<(WorkshopEntityKind, Guid), Guid> _tips = [];
    private int _busy;
    public WorkshopState? State { get; private set; }
    public string? Problem { get; private set; }
    public bool IsBusy => Volatile.Read(ref _busy) != 0;
    public int PendingCount { get; private set; }
    public IReadOnlyList<WorkshopUpload> Uploads { get; private set; } = [];
    private readonly Dictionary<Guid, string> _uploadProblems = [];
    public event Action? Changed;

    private sealed record Snapshot(Guid Id, ClientProfile[] Clients, ProjectProfile[] Projects, WorkTask[] Tasks,
        WorkshopChange[] Changes, WorkshopReceipt[] Receipts, DateTimeOffset RefreshedAt, Dictionary<string, string>? ETags = null);
    private sealed record DocumentCopy(string? ETag, string ContentHash);

    public WorkshopSession(string privateDirectory, IWorkshopRemote remote)
    {
        _remote = remote;
        _directory = Path.GetFullPath(Path.Combine(privateDirectory, WorkshopCodec.Digest(Encoding.UTF8.GetBytes(remote.Identity))));
        _gate = Gates.GetOrAdd(_directory, _ => new(1, 1));
        try { Restore(); }
        catch (Exception ex) when (IsDataFailure(ex)) { Problem = Describe(ex); }
    }

    private string WorkspaceDirectory(Guid id) => Path.Combine(_directory, id.ToString("N"));
    private string CachePath(Guid id) => Path.Combine(WorkspaceDirectory(id), "cache.json");
    private string QueueDirectory(Guid id) => Path.Combine(WorkspaceDirectory(id), "intentions");
    private string ActivePath => Path.Combine(_directory, "atelier.txt");

    private void Restore()
    {
        if (!File.Exists(ActivePath)) return;
        var id = Guid.Parse(File.ReadAllText(ActivePath));
        var snapshot = ReadCache(id) ?? throw new InvalidDataException("La copie privée de l’atelier manque.");
        Install(snapshot, ReadQueue(id));
        LoadUploads(id);
    }

    private Snapshot? ReadCache(Guid id)
    {
        var path = CachePath(id);
        if (!File.Exists(path)) return null;
        using var stream = File.OpenRead(path);
        var cache = JsonSerializer.Deserialize<Snapshot>(stream);
        if (cache == null || cache.Id != id) throw new InvalidDataException("La copie privée de l’atelier est invalide.");
        return cache;
    }

    private Dictionary<Guid, WorkshopChange> ReadQueue(Guid id)
    {
        var queue = new Dictionary<Guid, WorkshopChange>();
        var path = QueueDirectory(id);
        if (!Directory.Exists(path)) return queue;
        foreach (var file in Directory.EnumerateFiles(path, "*.json"))
        {
            if (new FileInfo(file).Length > WorkshopCodec.MetadataLimit) throw new InvalidDataException("Le changement privé dépasse la limite.");
            var change = WorkshopCodec.ParseChange(File.ReadAllBytes(file));
            if (change.WorkspaceId != id || Path.GetFileName(file) != change.Id.ToString("N") + ".json" || !queue.TryAdd(change.Id, change))
                throw new InvalidDataException("L’identité du changement privé est invalide.");
        }
        return queue;
    }

    private void Install(Snapshot snapshot, Dictionary<Guid, WorkshopChange> local)
    {
        var changes = snapshot.Changes.ToDictionary(c => c.Id);
        var pending = 0;
        foreach (var c in local.Values)
        {
            if (changes.TryAdd(c.Id, c)) pending++;
            else RequireSame(changes[c.Id], c);
        }
        var state = WorkshopProjection.Build(snapshot.Id, snapshot.Clients, snapshot.Projects, snapshot.Tasks,
            changes.Values, snapshot.Receipts, snapshot.RefreshedAt, out var tips);
        _snapshot = snapshot;
        _local = local;
        _tips = tips;
        PendingCount = pending;
        State = state;
    }

    private static void RequireSame(WorkshopChange a, WorkshopChange b)
    {
        if (WorkshopCodec.Hash(a) != WorkshopCodec.Hash(b)) throw new InvalidDataException("Deux contenus utilisent le même identifiant de changement.");
    }

    private static void WriteAtomic(string path, ReadOnlySpan<byte> content, bool replace = true)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                file.Write(content);
                file.Flush(true);
            }
            File.Move(temporary, path, replace);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            Volatile.Write(ref _busy, 1);
            Changed?.Invoke();
            int budget = WorkshopCodec.SyncLimit;
            // The five folders are listed together and their files downloaded together: at most eight requests at once for the box.
            using var downloads = new SemaphoreSlim(8);
            async Task<WorkshopRemoteFile?> Read(string path, int limit, CancellationToken token)
            {
                WorkshopRemoteFile? file;
                await downloads.WaitAsync(token).ConfigureAwait(false);
                try { file = await _remote.ReadAsync(path, Math.Min(limit, Volatile.Read(ref budget)), token).ConfigureAwait(false); }
                finally { downloads.Release(); }
                if (file is null) return null;
                // Files are read several at a time: the shared budget is taken atomically.
                if (file.Content.Length > limit || Interlocked.Add(ref budget, -file.Content.Length) < 0)
                    throw new InvalidDataException("La synchronisation dépasse la limite de taille.");
                return file;
            }
            async Task<byte[]> Get(string path, int limit, CancellationToken token) =>
                (await Read(path, limit, token).ConfigureAwait(false))?.Content
                    ?? throw new IOException("Un fichier a disparu pendant la synchronisation. Actualisez l’atelier.");

            var id = await ReadIdentity(create: !File.Exists(ActivePath), cancellationToken, Read).ConfigureAwait(false);
            var prior = ReadCache(id);
            var local = ReadQueue(id);
            var etags = new System.Collections.Concurrent.ConcurrentDictionary<string, string>(StringComparer.Ordinal);

            // A file whose ETag has not changed since the last synchronisation is taken from the private copy instead of
            // downloaded again; the others are read a few at a time. Before this, every sync fetched every file in turn.
            async Task<List<T>> Load<T>(string directory, Func<byte[], Guid, T> parse, bool journal, IEnumerable<T>? kept = null, Func<T, Guid>? key = null)
            {
                IReadOnlyList<WorkshopRemoteEntry> entries;
                if (_remote is WebDavWorkshopRemote dav)
                {
                    var listing = await dav.ListBoundedAsync(directory, Volatile.Read(ref budget), cancellationToken).ConfigureAwait(false);
                    entries = listing.Entries;
                    Interlocked.Add(ref budget, -listing.Bytes);
                }
                else entries = await _remote.ListAsync(directory, cancellationToken).ConfigureAwait(false);
                if (Volatile.Read(ref budget) < 0 || entries.Count > WorkshopCodec.EntryLimit) throw new InvalidDataException("La synchronisation dépasse la limite de taille.");
                var reuse = kept is null || key is null ? new Dictionary<Guid, T>() : kept.ToDictionary(key);
                var files = new List<(WorkshopRemoteEntry Entry, Guid Id)>();
                var ids = new HashSet<Guid>();
                foreach (var entry in entries)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var name = ChildName(directory, entry.Path);
                    if (entry.IsDirectory || !name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) continue;
                    if (!Guid.TryParseExact(name[..^5], journal ? "N" : "D", out var fileId) &&
                        (journal || !Guid.TryParseExact(name[..^5], "N", out fileId)) || !ids.Add(fileId))
                        throw new InvalidDataException("Une fiche porte un nom invalide ou dupliqué.");
                    if (entry.Length > Math.Min(Volatile.Read(ref budget), WorkshopCodec.MetadataLimit)) throw new InvalidDataException("La synchronisation dépasse la limite de taille.");
                    files.Add((entry, fileId));
                    if (entry.ETag is { Length: > 0 } tag) etags[entry.Path] = tag;
                }
                var result = new T[files.Count];
                await Parallel.ForEachAsync(Enumerable.Range(0, files.Count), new ParallelOptions { MaxDegreeOfParallelism = 8, CancellationToken = cancellationToken },
                    async (index, token) =>
                    {
                        var (entry, fileId) = files[index];
                        result[index] = entry.ETag is { Length: > 0 } tag && prior?.ETags?.GetValueOrDefault(entry.Path) == tag && reuse.TryGetValue(fileId, out var copy)
                            ? copy
                            : parse(await Get(entry.Path, WorkshopCodec.MetadataLimit, token).ConfigureAwait(false), fileId);
                    }).ConfigureAwait(false);
                return [.. result];
            }

            T Profile<T>(byte[] bytes, Guid fileId, WorkshopEntityKind kind)
            {
                var profile = WorkshopCodec.ReadFile<T>(bytes);
                if (WorkshopCodec.ValidateValue(kind, WorkshopCodec.Value(profile), true) != fileId)
                    throw new InvalidDataException("L’identifiant de la fiche diffère de son nom de fichier.");
                return profile;
            }
            // The five folders are read at the same time: one round trip to the box instead of five in a row.
            var loadingClients = Load(Metadata + "/clients", (b, i) => Profile<ClientProfile>(b, i, WorkshopEntityKind.Client), false,
                prior?.Clients, c => c.Id);
            var loadingProjects = Load(Metadata + "/projects", (b, i) => Profile<ProjectProfile>(b, i, WorkshopEntityKind.Project), false,
                prior?.Projects, p => p.Id);
            var loadingTasks = Load(Metadata + "/tasks", (b, i) => Profile<WorkTask>(b, i, WorkshopEntityKind.Task), false,
                prior?.Tasks, t => t.Id);
            var loadingChanges = Load(Changes, (bytes, fileId) =>
            {
                var change = WorkshopCodec.ParseChange(bytes);
                if (change.WorkspaceId != id || change.Id != fileId) throw new InvalidDataException("Identité du changement invalide.");
                if (local.TryGetValue(fileId, out var intent) && !bytes.AsSpan().SequenceEqual(WorkshopCodec.Serialize(intent)))
                    throw new InvalidDataException("Le fichier Nextcloud diffère du changement enregistré sur le téléphone.");
                return change;
            }, true, prior?.Changes.Where(c => !local.ContainsKey(c.Id)), c => c.Id);
            var loadingReceipts = Load(Receipts, (bytes, fileId) =>
            {
                var receipt = WorkshopCodec.ParseReceipt(bytes);
                if (receipt.WorkspaceId != id || receipt.ChangeId != fileId) throw new InvalidDataException("Identité du reçu invalide.");
                return receipt;
            }, true, prior?.Receipts, r => r.ChangeId);
            await Task.WhenAll(loadingClients, loadingProjects, loadingTasks, loadingChanges, loadingReceipts).ConfigureAwait(false);
            var (clients, projects, tasks) = (loadingClients.Result, loadingProjects.Result, loadingTasks.Result);
            var observed = loadingChanges.Result.ToDictionary(c => c.Id);
            var receipts = loadingReceipts.Result.ToDictionary(r => r.ChangeId);

            var verified = new Dictionary<Guid, WorkshopChange>(observed);
            if (prior != null)
            {
                // An applied change no longer listed was archived by the PC: forget it with its receipt.
                var applied = prior.Receipts.Where(r => r.Status == "Applied").Select(r => r.ChangeId).ToHashSet();
                var archived = prior.Changes.Where(c => applied.Contains(c.Id) && !observed.ContainsKey(c.Id) && !local.ContainsKey(c.Id))
                    .Select(c => c.Id).ToHashSet();
                foreach (var c in prior.Changes) if (!archived.Contains(c.Id) && !verified.TryAdd(c.Id, c)) RequireSame(verified[c.Id], c);
                foreach (var r in prior.Receipts)
                    if (!archived.Contains(r.ChangeId) && !receipts.TryAdd(r.ChangeId, r) && receipts[r.ChangeId] != r) throw new InvalidDataException("Le reçu immuable a changé.");
            }
            foreach (var r in receipts.Values)
                if ((verified.TryGetValue(r.ChangeId, out var c) || local.TryGetValue(r.ChangeId, out c))
                    && !StringComparer.OrdinalIgnoreCase.Equals(r.ChangeHash, WorkshopCodec.Hash(c)))
                    throw new InvalidDataException("L’empreinte du reçu ne correspond pas au changement.");

            await VerifyIdentity(id, cancellationToken, Read).ConfigureAwait(false);
            bool Applied(Guid change) => receipts.TryGetValue(change, out var r) && r.Status == "Applied";
            // An applied change may have been archived by the PC: sending it again would only bring it back.
            var toSend = local.Values.Where(c => !observed.ContainsKey(c.Id) && !Applied(c.Id)).ToDictionary(c => c.Id);
            if (toSend.Count != 0)
            {
                await _remote.EnsureDirectoryAsync(WorkshopCodec.JournalDirectory, cancellationToken).ConfigureAwait(false);
                await _remote.EnsureDirectoryAsync(Changes, cancellationToken).ConfigureAwait(false);
                var children = toSend.Values.Where(c => c.ParentId.HasValue).ToLookup(c => c.ParentId!.Value);
                var ready = new Queue<WorkshopChange>(toSend.Values.Where(c => !c.ParentId.HasValue || observed.ContainsKey(c.ParentId.Value)).OrderBy(c => c.Id));
                while (ready.TryDequeue(out var c))
                {
                    var path = WorkshopCodec.ChangePath(c.Id);
                    var bytes = WorkshopCodec.Serialize(c);
                    await VerifyIdentity(id, cancellationToken, Read).ConfigureAwait(false);
                    if (bytes.Length > budget) throw new InvalidDataException("La synchronisation dépasse 32 Mio.");
                    await CreateOrVerifyLater(path, bytes, cancellationToken).ConfigureAwait(false);
                    var stored = await Get(path, WorkshopCodec.MetadataLimit, cancellationToken).ConfigureAwait(false);
                    if (!bytes.AsSpan().SequenceEqual(stored))
                        throw new IOException("La relecture du changement Nextcloud a échoué.");
                    verified[c.Id] = c;
                    foreach (var child in children[c.Id]) ready.Enqueue(child);
                }
            }

            // Nothing was sent: the check just above still holds, no need for a second round trip.
            if (toSend.Count != 0) await VerifyIdentity(id, cancellationToken, Read).ConfigureAwait(false);
            var snapshot = new Snapshot(id, [.. clients], [.. projects], [.. tasks], [.. verified.Values], [.. receipts.Values], DateTimeOffset.UtcNow, new Dictionary<string, string>(etags, StringComparer.Ordinal));
            cancellationToken.ThrowIfCancellationRequested();
            // Validate the projection before replacing the last good cache on disk.
            var combined = new Dictionary<Guid, WorkshopChange>(verified);
            foreach (var c in local.Values) if (!combined.TryAdd(c.Id, c)) RequireSame(combined[c.Id], c);
            var projected = WorkshopProjection.Build(id, clients, projects, tasks, combined.Values, receipts.Values, snapshot.RefreshedAt, out var tips);
            WriteAtomic(CachePath(id), JsonSerializer.SerializeToUtf8Bytes(snapshot));
            WriteAtomic(ActivePath, Encoding.UTF8.GetBytes(id.ToString("N")));
            // The PC applied these intentions: the receipt replaces the private copy, kept until now in case of loss.
            foreach (var change in local.Keys.Where(Applied).ToArray())
            {
                File.Delete(Path.Combine(QueueDirectory(id), change.ToString("N") + ".json"));
                local.Remove(change);
            }
            _local = local;
            _snapshot = snapshot;
            State = projected;
            _tips = tips;
            PendingCount = local.Keys.Count(key => !verified.ContainsKey(key));
            Problem = null;
            await SendUploads(id, snapshot, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex) when (IsDataFailure(ex)) { Problem = Describe(ex); }
        finally
        {
            Volatile.Write(ref _busy, 0);
            _gate.Release();
            Changed?.Invoke();
        }
    }

    private async Task CreateOrVerifyLater(string path, byte[] bytes, CancellationToken token)
    {
        // The caller verifies the full file on both success and HTTP 412, charging the read once.
        if (_remote is WebDavWorkshopRemote dav) await dav.TryCreateAsync(path, bytes, token).ConfigureAwait(false);
        else await _remote.CreateAsync(path, bytes, token).ConfigureAwait(false);
    }

    private async Task<Guid> ReadIdentity(bool create, CancellationToken token,
        Func<string, int, CancellationToken, Task<WorkshopRemoteFile?>>? read = null)
    {
        read ??= _remote.ReadAsync;
        var file = await read(IdentityPath, 100, token).ConfigureAwait(false);
        if (file is null && create)
        {
            await _remote.EnsureDirectoryAsync(Metadata, token).ConfigureAwait(false);
            var bytes = Encoding.UTF8.GetBytes(Guid.NewGuid().ToString("D"));
            try { await CreateOrVerifyLater(IdentityPath, bytes, token).ConfigureAwait(false); }
            catch (IOException) { /* Another device may have initialized this folder. Read its immutable ID. */ }
            file = await read(IdentityPath, 100, token).ConfigureAwait(false);
        }
        if (file == null || file.Content.Length > 100 || !Guid.TryParse(Encoding.UTF8.GetString(file.Content).Trim().TrimStart('\uFEFF'), out var id) || id == Guid.Empty)
            throw new InvalidDataException("L’identifiant de l’atelier est introuvable ou invalide.");
        return id;
    }

    private async Task VerifyIdentity(Guid expected, CancellationToken token,
        Func<string, int, CancellationToken, Task<WorkshopRemoteFile?>>? read = null)
    {
        if (await ReadIdentity(false, token, read).ConfigureAwait(false) != expected)
            throw new InvalidDataException("L’atelier a changé pendant la synchronisation.");
    }

    public Task SaveClientAsync(ClientProfile value, ClientProfile? original, CancellationToken cancellationToken = default)
        => Save(WorkshopEntityKind.Client, value.Id, value, original, cancellationToken);
    public Task SaveProjectAsync(ProjectProfile value, ProjectProfile? original, CancellationToken cancellationToken = default)
        => Save(WorkshopEntityKind.Project, value.Id, value, original, cancellationToken);
    public Task SaveTaskAsync(WorkTask value, WorkTask? original, CancellationToken cancellationToken = default)
        => Save(WorkshopEntityKind.Task, value.Id, value, original, cancellationToken);

    private async Task Save<T>(WorkshopEntityKind kind, Guid entityId, T value, T? original, CancellationToken token) where T : class
    {
        var expectedWorkspace = VisibleWorkspace();
        await _gate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            Restore();
            RequireVisibleWorkspace(expectedWorkspace);
            var state = State!;
            object? current = kind switch
            {
                WorkshopEntityKind.Client => state.Clients.FirstOrDefault(c => c.Id == entityId),
                WorkshopEntityKind.Project => state.Projects.FirstOrDefault(c => c.Id == entityId),
                _ => state.Tasks.FirstOrDefault(c => c.Id == entityId)
            };
            var json = WorkshopCodec.Value(value);
            string? baseHash = original is null ? null : WorkshopCodec.ValueHash(kind, WorkshopCodec.Value(original));
            if ((current is null) != (original is null) || (current != null && baseHash != WorkshopCodec.ValueHash(kind, WorkshopCodec.Value(current))))
                throw new InvalidOperationException("La fiche a changé depuis l’ouverture du formulaire. Rechargez-la avant d’enregistrer.");
            if (current != null) WorkshopCodec.CheckImmutable(kind, WorkshopCodec.Value(current), json);
            var change = new WorkshopChange(Guid.NewGuid(), state.WorkspaceId, kind, entityId, baseHash, json, DateTimeOffset.UtcNow)
            { ParentId = _tips.TryGetValue((kind, entityId), out var parent) ? parent : null };
            WorkshopCodec.Validate(change);
            WorkshopProjection.CheckRelations(kind, json, state.Clients, state.Projects);
            if (baseHash == WorkshopCodec.ValueHash(kind, json)) return;
            token.ThrowIfCancellationRequested();
            WriteAtomic(Path.Combine(QueueDirectory(state.WorkspaceId), change.Id.ToString("N") + ".json"), WorkshopCodec.Serialize(change), false);
            _local.Add(change.Id, change);
            Install(_snapshot!, _local);
        }
        finally { _gate.Release(); Changed?.Invoke(); }
    }

    public async Task<IReadOnlyList<WorkshopRemoteEntry>> ListDocumentsAsync(string relativePath, CancellationToken cancellationToken = default)
    {
        CheckDocumentPath(relativePath, true);
        var id = VisibleWorkspace();
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            RequireVisibleWorkspace(id);
            var cache = DocumentPath(id, "list", relativePath);
            try
            {
                await VerifyIdentity(id, cancellationToken).ConfigureAwait(false);
                var entries = await _remote.ListAsync(relativePath, cancellationToken).ConfigureAwait(false);
                await VerifyIdentity(id, cancellationToken).ConfigureAwait(false);
                if (entries.Count > WorkshopCodec.EntryLimit) throw new InvalidDataException("Ce dossier dépasse 10 000 entrées.");
                var visible = entries.Where(e => !InternalDocument(ChildName(relativePath, e.Path))).ToArray();
                var bytes = JsonSerializer.SerializeToUtf8Bytes(visible);
                WriteAtomic(cache, bytes);
                return visible;
            }
            catch (Exception ex) when (Offline(ex, cancellationToken) && File.Exists(cache))
            {
                return JsonSerializer.Deserialize<WorkshopRemoteEntry[]>(File.ReadAllBytes(cache)) ?? [];
            }
        }
        finally { _gate.Release(); }
    }

    public async Task<byte[]> ReadDocumentAsync(string relativePath, CancellationToken cancellationToken = default)
    {
        CheckDocumentPath(relativePath, false);
        var id = VisibleWorkspace();
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            RequireVisibleWorkspace(id);
            var pointer = DocumentPath(id, "index", relativePath);
            var folder = relativePath.Contains('/') ? relativePath[..relativePath.LastIndexOf('/')] : "";
            var listing = DocumentPath(id, "list", folder);
            var entry = File.Exists(listing) ? JsonSerializer.Deserialize<WorkshopRemoteEntry[]>(File.ReadAllBytes(listing))?.FirstOrDefault(e => e.Path == relativePath) : null;
            if (entry?.IsDirectory == true || entry?.Length > WorkshopCodec.SyncLimit)
                throw new InvalidDataException("Ce document dépasse 32 Mio ou désigne un dossier.");
            var existing = File.Exists(pointer) ? JsonSerializer.Deserialize<DocumentCopy>(File.ReadAllBytes(pointer)) : null;
            string? blob = existing == null ? null : DocumentPath(id, "content", existing.ContentHash);
            bool cached = blob != null && File.Exists(blob) && (entry?.ETag == null || entry.ETag == existing!.ETag);
            try
            {
                await VerifyIdentity(id, cancellationToken).ConfigureAwait(false);
                if (cached && entry?.ETag != null) return File.ReadAllBytes(blob!);
                var file = await _remote.ReadAsync(relativePath, WorkshopCodec.SyncLimit, cancellationToken).ConfigureAwait(false)
                    ?? throw new FileNotFoundException("Ce document est introuvable.");
                if (file.Content.Length > WorkshopCodec.SyncLimit) throw new InvalidDataException("Ce document dépasse 32 Mio.");
                await VerifyIdentity(id, cancellationToken).ConfigureAwait(false);
                string hash = WorkshopCodec.Digest(file.Content);
                WriteAtomic(DocumentPath(id, "content", hash), file.Content);
                WriteAtomic(pointer, JsonSerializer.SerializeToUtf8Bytes(new DocumentCopy(file.ETag ?? entry?.ETag, hash)));
                return file.Content;
            }
            catch (Exception ex) when (cached && Offline(ex, cancellationToken)) { return File.ReadAllBytes(blob!); }
        }
        finally { _gate.Release(); }
    }

    // No gate: a long upload in RefreshAsync must not block adding photos. Files are new and uniquely named.
    public Task AddProjectFileAsync(Guid projectId, string folder, string fileName, byte[] content, CancellationToken cancellationToken = default)
    {
        if (content.Length is 0 or > WorkshopCodec.SyncLimit) throw new InvalidDataException("Le fichier doit être non vide et ne pas dépasser 32 Mio.");
        var name = SafeFileName(fileName);
        CheckDocumentPath(folder + "/" + name, false);
        var id = VisibleWorkspace();
        if (State!.Projects.All(project => project.Id != projectId)) throw new InvalidOperationException("Ce projet n’existe plus dans l’atelier.");
        cancellationToken.ThrowIfCancellationRequested();
        var upload = new WorkshopUpload(Guid.NewGuid(), projectId, folder, name, content.Length, WorkshopCodec.Digest(content), DateTimeOffset.UtcNow);
        // Content first: a description without its content is never listed.
        WriteAtomic(UploadPath(id, upload.Id, ".bin"), content, false);
        WriteAtomic(UploadPath(id, upload.Id, ".json"), JsonSerializer.SerializeToUtf8Bytes(upload), false);
        LoadUploads(id);
        Changed?.Invoke();
        return Task.CompletedTask;
    }

    private string UploadPath(Guid workspace, Guid upload, string extension) =>
        Path.Combine(WorkspaceDirectory(workspace), "uploads", upload.ToString("N") + extension);

    private void LoadUploads(Guid id)
    {
        var directory = Path.Combine(WorkspaceDirectory(id), "uploads");
        var uploads = new List<WorkshopUpload>();
        if (Directory.Exists(directory))
            foreach (var file in Directory.EnumerateFiles(directory, "*.json"))
            {
                var upload = JsonSerializer.Deserialize<WorkshopUpload>(File.ReadAllBytes(file));
                if (upload is null || Path.GetFileName(file) != upload.Id.ToString("N") + ".json")
                    throw new InvalidDataException("La description d’un fichier en attente est invalide.");
                uploads.Add(upload);
            }
        lock (_uploadProblems)
            Uploads = uploads.OrderBy(upload => upload.CreatedAt)
                .Select(upload => upload with { Problem = _uploadProblems.GetValueOrDefault(upload.Id) }).ToArray();
    }

    private async Task SendUploads(Guid id, Snapshot snapshot, CancellationToken token)
    {
        LoadUploads(id);
        foreach (var upload in Uploads)
        {
            string? problem = null;
            try
            {
                // Only the PC creates project folders: a file for a phone-made project waits for the PC fiche.
                if (ProjectFolder(snapshot, upload.ProjectId) is not { } project)
                    problem = "En attente du dossier du projet : il sera créé à la prochaine ouverture du PC.";
                else
                {
                    var folder = project + "/" + upload.Folder;
                    CheckDocumentPath(folder + "/" + upload.FileName, false);
                    var content = File.ReadAllBytes(UploadPath(id, upload.Id, ".bin"));
                    if (content.Length != upload.Length || WorkshopCodec.Digest(content) != upload.ContentHash)
                        throw new InvalidDataException("La copie du fichier sur le téléphone est abîmée.");
                    await VerifyIdentity(id, token).ConfigureAwait(false);
                    await _remote.EnsureDirectoryAsync(folder, token).ConfigureAwait(false);
                    await Place(folder, upload, content, token).ConfigureAwait(false);
                    File.Delete(UploadPath(id, upload.Id, ".json"));
                    File.Delete(UploadPath(id, upload.Id, ".bin"));
                }
            }
            // The fiches are already synchronized: an interrupted file only waits for the next synchronization.
            catch (OperationCanceledException) when (token.IsCancellationRequested) { problem = "Envoi interrompu : il reprendra à la prochaine synchronisation."; }
            catch (Exception ex) when (IsDataFailure(ex)) { problem = Describe(ex); }
            lock (_uploadProblems)
            {
                if (problem is null) _uploadProblems.Remove(upload.Id);
                else _uploadProblems[upload.Id] = problem;
            }
            if (token.IsCancellationRequested) break;
        }
        LoadUploads(id);
    }

    private static string? ProjectFolder(Snapshot snapshot, Guid projectId)
    {
        if (snapshot.Projects.FirstOrDefault(project => project.Id == projectId) is not { } project) return null;
        if (project.RelativePath is { } path) return path.Replace('\\', '/');
        if (snapshot.Clients.FirstOrDefault(client => client.Id == project.ClientId) is not { } client) return null;
        return (client.RelativePath?.Replace('\\', '/') ?? "01_CLIENTS/" + client.FolderName) + "/" + project.FolderName;
    }

    /// <summary>Never overwrites: an identical file (an earlier attempt whose answer was lost) counts as sent, another one gets « nom (2) ».</summary>
    private async Task Place(string folder, WorkshopUpload upload, byte[] content, CancellationToken token)
    {
        var existing = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in await _remote.ListAsync(folder, token).ConfigureAwait(false))
            existing.TryAdd(ChildName(folder, entry.Path), entry.IsDirectory ? -1 : entry.Length);
        var stem = Path.GetFileNameWithoutExtension(upload.FileName);
        var extension = Path.GetExtension(upload.FileName);
        for (var copy = 1; copy <= 100; copy++)
        {
            var path = folder + "/" + (copy == 1 ? upload.FileName : $"{stem} ({copy}){extension}");
            if (existing.TryGetValue(NameOf(path), out var length))
            {
                if (length == content.Length && await _remote.ReadAsync(path, content.Length, token).ConfigureAwait(false) is { } file
                    && WorkshopCodec.Digest(file.Content) == upload.ContentHash) return;
                continue;
            }
            await _remote.CreateAsync(path, content, token).ConfigureAwait(false);
            return;
        }
        throw new IOException("Trop de fichiers portent déjà ce nom dans le dossier du projet.");
    }

    private static string NameOf(string path) => path[(path.LastIndexOf('/') + 1)..];

    internal static string SafeFileName(string name)
    {
        var clean = new string(Path.GetFileName(name.Replace('\\', '/')).Select(c => char.IsControl(c) || "/\\:*?\"<>|".Contains(c) ? '_' : c).ToArray())
            .Trim().TrimEnd('.').Trim();
        var extension = Path.GetExtension(clean);
        if (extension.Length > 16) extension = "";
        var stem = clean[..^extension.Length].TrimEnd('.', ' ');
        if (stem.Length > 120) stem = stem[..120].TrimEnd('.', ' ');
        return (stem.Length == 0 || stem.StartsWith('.') ? "fichier" + stem : stem) + extension;
    }

    private Guid VisibleWorkspace() => State?.WorkspaceId ?? throw new InvalidOperationException("Chargez d’abord l’atelier.");

    private void RequireVisibleWorkspace(Guid expected)
    {
        if (State?.WorkspaceId != expected) throw new InvalidOperationException("L’atelier a changé. Rouvrez la fiche ou le dossier.");
    }

    private string DocumentPath(Guid id, string type, string key) =>
        Path.Combine(WorkspaceDirectory(id), "documents", type, WorkshopCodec.Digest(Encoding.UTF8.GetBytes(key)));
    private static bool InternalDocument(string name) => name.Equals(Metadata, StringComparison.OrdinalIgnoreCase);
    private static void CheckDocumentPath(string path, bool directory)
    {
        WorkshopCodec.ValidatePath(path, allowRoot: directory);
        if (path.Split('/').Any(InternalDocument)) throw new InvalidDataException("Les métadonnées internes ne sont pas des documents.");
    }
    private static string ChildName(string parent, string path)
    {
        WorkshopCodec.ValidatePath(path);
        var prefix = parent.Length == 0 ? "" : parent + "/";
        if (!path.StartsWith(prefix, StringComparison.Ordinal) || path[prefix.Length..].Contains('/'))
            throw new InvalidDataException("La ressource sort du dossier demandé.");
        return path[prefix.Length..];
    }
    private static bool Offline(Exception ex, CancellationToken token) => !token.IsCancellationRequested && ex is HttpRequestException { StatusCode: null } or TaskCanceledException;
    private static bool IsDataFailure(Exception ex) => ex is IOException or HttpRequestException or JsonException or InvalidDataException or FormatException
        or InvalidOperationException or ArgumentException or UnauthorizedAccessException or System.Xml.XmlException or OperationCanceledException;
    private static string Describe(Exception ex) => ex switch
    {
        HttpRequestException { StatusCode: System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden } => "Nextcloud a refusé l’accès. Vérifiez le compte et le mot de passe d’application.",
        HttpRequestException { StatusCode: System.Net.HttpStatusCode.Conflict } => "Le dossier du projet est introuvable sur Nextcloud. Le fichier reste sur le téléphone.",
        HttpRequestException { StatusCode: System.Net.HttpStatusCode.RequestEntityTooLarge or System.Net.HttpStatusCode.InsufficientStorage } => "Nextcloud refuse ce fichier : espace ou taille insuffisants. Le fichier reste sur le téléphone.",
        HttpRequestException or OperationCanceledException => "Connexion Nextcloud indisponible. La copie privée et les changements sont conservés.",
        JsonException or System.Xml.XmlException => "Un fichier Nextcloud est illisible. La dernière copie valide est conservée.",
        _ => ex.Message
    };
}
