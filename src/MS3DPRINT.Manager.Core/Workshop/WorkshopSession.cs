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
    public event Action? Changed;

    private sealed record Snapshot(Guid Id, ClientProfile[] Clients, ProjectProfile[] Projects, WorkTask[] Tasks,
        WorkshopChange[] Changes, WorkshopReceipt[] Receipts, DateTimeOffset RefreshedAt);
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
            async Task<WorkshopRemoteFile?> Read(string path, int limit, CancellationToken token)
            {
                var file = await _remote.ReadAsync(path, Math.Min(limit, budget), token).ConfigureAwait(false);
                if (file is null) return null;
                if (file.Content.Length > limit || file.Content.Length > budget) throw new InvalidDataException("La synchronisation dépasse la limite de taille.");
                budget -= file.Content.Length;
                return file;
            }
            async Task<byte[]> Get(string path, int limit) =>
                (await Read(path, limit, cancellationToken).ConfigureAwait(false))?.Content
                    ?? throw new IOException("Un fichier a disparu pendant la synchronisation. Actualisez l’atelier.");

            var id = await ReadIdentity(create: !File.Exists(ActivePath), cancellationToken, Read).ConfigureAwait(false);
            var prior = ReadCache(id);
            var local = ReadQueue(id);

            async Task<List<T>> Load<T>(string directory, Func<byte[], Guid, T> parse, bool journal)
            {
                IReadOnlyList<WorkshopRemoteEntry> entries;
                if (_remote is WebDavWorkshopRemote dav)
                {
                    var listing = await dav.ListBoundedAsync(directory, budget, cancellationToken).ConfigureAwait(false);
                    entries = listing.Entries;
                    budget -= listing.Bytes;
                }
                else entries = await _remote.ListAsync(directory, cancellationToken).ConfigureAwait(false);
                if (budget < 0 || entries.Count > WorkshopCodec.EntryLimit) throw new InvalidDataException("La synchronisation dépasse la limite de taille.");
                var result = new List<T>();
                var ids = new HashSet<Guid>();
                foreach (var entry in entries)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var name = ChildName(directory, entry.Path);
                    if (entry.IsDirectory || !name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) continue;
                    if (!Guid.TryParseExact(name[..^5], journal ? "N" : "D", out var fileId) &&
                        (journal || !Guid.TryParseExact(name[..^5], "N", out fileId)) || !ids.Add(fileId))
                        throw new InvalidDataException("Une fiche porte un nom invalide ou dupliqué.");
                    if (entry.Length > Math.Min(budget, WorkshopCodec.MetadataLimit)) throw new InvalidDataException("La synchronisation dépasse la limite de taille.");
                    result.Add(parse(await Get(entry.Path, WorkshopCodec.MetadataLimit).ConfigureAwait(false), fileId));
                }
                return result;
            }

            T Profile<T>(byte[] bytes, Guid fileId, WorkshopEntityKind kind)
            {
                var profile = WorkshopCodec.ReadFile<T>(bytes);
                if (WorkshopCodec.ValidateValue(kind, WorkshopCodec.Value(profile), true) != fileId)
                    throw new InvalidDataException("L’identifiant de la fiche diffère de son nom de fichier.");
                return profile;
            }
            var clients = await Load(Metadata + "/clients", (b, i) => Profile<ClientProfile>(b, i, WorkshopEntityKind.Client), false).ConfigureAwait(false);
            var projects = await Load(Metadata + "/projects", (b, i) => Profile<ProjectProfile>(b, i, WorkshopEntityKind.Project), false).ConfigureAwait(false);
            var tasks = await Load(Metadata + "/tasks", (b, i) => Profile<WorkTask>(b, i, WorkshopEntityKind.Task), false).ConfigureAwait(false);
            var observed = (await Load(Changes, (bytes, fileId) =>
            {
                var change = WorkshopCodec.ParseChange(bytes);
                if (change.WorkspaceId != id || change.Id != fileId) throw new InvalidDataException("Identité du changement invalide.");
                if (local.TryGetValue(fileId, out var intent) && !bytes.AsSpan().SequenceEqual(WorkshopCodec.Serialize(intent)))
                    throw new InvalidDataException("Le fichier Nextcloud diffère du changement enregistré sur le téléphone.");
                return change;
            }, true).ConfigureAwait(false)).ToDictionary(c => c.Id);
            var receipts = (await Load(Receipts, (bytes, fileId) =>
            {
                var receipt = WorkshopCodec.ParseReceipt(bytes);
                if (receipt.WorkspaceId != id || receipt.ChangeId != fileId) throw new InvalidDataException("Identité du reçu invalide.");
                return receipt;
            }, true).ConfigureAwait(false)).ToDictionary(r => r.ChangeId);

            var verified = new Dictionary<Guid, WorkshopChange>(observed);
            if (prior != null)
            {
                foreach (var c in prior.Changes) if (!verified.TryAdd(c.Id, c)) RequireSame(verified[c.Id], c);
                foreach (var r in prior.Receipts)
                    if (!receipts.TryAdd(r.ChangeId, r) && receipts[r.ChangeId] != r) throw new InvalidDataException("Le reçu immuable a changé.");
            }
            foreach (var r in receipts.Values)
                if ((verified.TryGetValue(r.ChangeId, out var c) || local.TryGetValue(r.ChangeId, out c))
                    && !StringComparer.OrdinalIgnoreCase.Equals(r.ChangeHash, WorkshopCodec.Hash(c)))
                    throw new InvalidDataException("L’empreinte du reçu ne correspond pas au changement.");

            await VerifyIdentity(id, cancellationToken, Read).ConfigureAwait(false);
            var toSend = local.Values.Where(c => !observed.ContainsKey(c.Id)).ToDictionary(c => c.Id);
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
                    var stored = await Get(path, WorkshopCodec.MetadataLimit).ConfigureAwait(false);
                    if (!bytes.AsSpan().SequenceEqual(stored))
                        throw new IOException("La relecture du changement Nextcloud a échoué.");
                    verified[c.Id] = c;
                    foreach (var child in children[c.Id]) ready.Enqueue(child);
                }
            }

            await VerifyIdentity(id, cancellationToken, Read).ConfigureAwait(false);
            var snapshot = new Snapshot(id, [.. clients], [.. projects], [.. tasks], [.. verified.Values], [.. receipts.Values], DateTimeOffset.UtcNow);
            cancellationToken.ThrowIfCancellationRequested();
            // Validate the projection before replacing the last good cache on disk.
            var combined = new Dictionary<Guid, WorkshopChange>(verified);
            foreach (var c in local.Values) if (!combined.TryAdd(c.Id, c)) RequireSame(combined[c.Id], c);
            var projected = WorkshopProjection.Build(id, clients, projects, tasks, combined.Values, receipts.Values, snapshot.RefreshedAt, out var tips);
            WriteAtomic(CachePath(id), JsonSerializer.SerializeToUtf8Bytes(snapshot));
            WriteAtomic(ActivePath, Encoding.UTF8.GetBytes(id.ToString("N")));
            _local = local;
            _snapshot = snapshot;
            State = projected;
            _tips = tips;
            PendingCount = local.Keys.Count(key => !verified.ContainsKey(key));
            Problem = null;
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
        HttpRequestException or OperationCanceledException => "Connexion Nextcloud indisponible. La copie privée et les changements sont conservés.",
        JsonException or System.Xml.XmlException => "Un fichier Nextcloud est illisible. La dernière copie valide est conservée.",
        _ => ex.Message
    };
}
