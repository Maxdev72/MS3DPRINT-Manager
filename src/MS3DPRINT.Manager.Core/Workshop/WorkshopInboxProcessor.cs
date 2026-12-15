using System.Text;
using System.Text.Json;
using MS3DPRINT.Manager.Core.Clients;
using MS3DPRINT.Manager.Core.Mobile;
using MS3DPRINT.Manager.Core.Naming;
using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Storage;
using MS3DPRINT.Manager.Core.Tasks;
using MS3DPRINT.Manager.Core.Templates;
using MS3DPRINT.Manager.Core.Workspace;

namespace MS3DPRINT.Manager.Core.Workshop;

public sealed class WorkshopInboxProcessor(string root, string? privateDirectory = null)
{
    private const int CycleLimit = 100;
    private static readonly TimeSpan ArchiveAge = TimeSpan.FromDays(30);
    private const string ClientDirectory = "01_CLIENTS";
    private const string FolderMarker = ".ms3dprint-workshop-creation";
    private readonly WorkspaceMetadataPaths _paths = new(root);
    public List<string> Errors { get; } = [];
    public bool WaitingForWorkspaceIdentity { get; private set; }

    public IReadOnlyList<WorkshopReceipt> Process()
    {
        Errors.Clear();
        WaitingForWorkspaceIdentity = false;
        var published = new List<WorkshopReceipt>();
        var changes = Path.GetDirectoryName(Path.Combine(_paths.RootPath, WorkshopCodec.ChangePath(Guid.Empty)))!;
        try
        {
            WorkspacePathSafety.EnsureNoLinks(changes);
            if (!Directory.Exists(changes)) return published;
            using var batch = ProfileMutationLock.Acquire(changes);
            if (MobileTaskWorkspace.Read(_paths.RootPath) is not { } workspace)
            {
                WaitingForWorkspaceIdentity = true;
                Errors.Add("L’identifiant de l’atelier mobile n’est pas encore synchronisé.");
                return published;
            }
            var workspacePath = Path.TrimEndingDirectorySeparator(_paths.RootPath);
            if (OperatingSystem.IsWindows()) workspacePath = workspacePath.ToUpperInvariant();
            var key = WorkshopCodec.Digest(Encoding.UTF8.GetBytes(workspacePath));
            var state = Path.Combine(privateDirectory ?? Path.Combine(ApplicationPaths.DataDirectory, "mobile-workshop-receipts"),
                workspace.ToString("N"), key);
            WorkspacePathSafety.EnsureNoLinks(state);
            var journal = ReadJournal(changes, state, workspace);
            var duplicateCreations = FindDuplicateCreations(journal.Values);
            var cycles = FindCycles(journal);
            var archive = Path.Combine(Path.GetDirectoryName(changes)!, "archive");
            var archived = new Dictionary<Guid, Entry?>();
            Entry? Archived(Guid id)
            {
                if (archived.TryGetValue(id, out var known)) return known;
                var path = Path.Combine(archive, "changes", id.ToString("N") + ".json");
                WorkspacePathSafety.EnsureNoLinks(path);
                Entry? entry = null;
                if (File.Exists(path))
                {
                    entry = new Entry(WorkshopCodec.ParseChange(MobileTaskProtocol.ReadFile(path, WorkshopCodec.MetadataLimit)));
                    entry.Receipt = entry.Change.Id == id && entry.Change.WorkspaceId == workspace ? ReadReceipt(LocalReceiptPath(state, id), entry) : null;
                    if (entry.Receipt is null) entry = null;
                }
                return archived[id] = entry;
            }
            var pending = journal.Values.OrderBy(entry => entry.Change.Kind).ThenBy(entry => entry.Change.Id).ToList();
            var operations = 0;
            while (pending.Count > 0 && operations < CycleLimit)
            {
                var ready = new List<(Entry Entry, (string Status, string Message)? ParentFailure)>();
                var waiting = new List<Entry>();
                foreach (var entry in pending)
                {
                    if (entry.Receipt is not null) ready.Add((entry, null));
                    else if (ResolveParent(entry, journal, Archived, cycles, out var failure)) ready.Add((entry, failure));
                    else waiting.Add(entry);
                }

                // Compare only changes eligible in the same round. A later descendant can revisit an earlier base.
                var forks = ready.Where(candidate => candidate.Entry.Receipt is null && candidate.ParentFailure is null)
                    .Select(candidate => candidate.Entry).GroupBy(BaseKey)
                    .Where(group => group.Select(entry => entry.DesiredHash).Distinct().Skip(1).Any())
                    .Select(group => group.Key).ToHashSet();
                var progressed = false;
                foreach (var (entry, parentFailure) in ready)
                {
                    if (operations >= CycleLimit) break;
                    try
                    {
                        var completed = false;
                        if (entry.Receipt is null)
                        {
                            var collision = forks.Contains(BaseKey(entry))
                                ? "Plusieurs appareils ont modifié cette fiche à partir de la même version. Votre proposition est conservée."
                                : duplicateCreations.Contains(entry.Change.Id)
                                    ? "Plusieurs créations utilisent le même code, la même référence ou le même dossier. Votre proposition est conservée."
                                    : null;
                            if (!TryComplete(entry, state, parentFailure, collision))
                            {
                                waiting.Add(entry);
                                continue;
                            }
                            completed = true;
                            operations++;
                        }

                        progressed = true;
                        if (Publish(entry))
                        {
                            published.Add(entry.Receipt!);
                            if (!completed) operations++;
                        }
                        CleanupMarker(entry, state);
                        File.Delete(BindingPath(state, entry.Change.Id));
                    }
                    catch (Exception exception) when (IsFileError(exception))
                    {
                        AddError(entry.Change.Id.ToString("N"), exception);
                    }
                }
                if (!progressed) break;
                pending = waiting;
            }
            Archive(journal, archive);
        }
        catch (Exception exception) when (IsFileError(exception))
        {
            AddError("Atelier mobile", exception);
        }
        return published;
    }

    private Dictionary<Guid, Entry> ReadJournal(string changes, string state, Guid workspace)
    {
        var journal = new Dictionary<Guid, Entry>();
        foreach (var path in Directory.EnumerateFiles(changes, "*.json"))
        {
            try
            {
                var change = WorkshopCodec.ParseChange(MobileTaskProtocol.ReadFile(path, WorkshopCodec.MetadataLimit));
                if (change.WorkspaceId != workspace || Path.GetFileName(path) != Path.GetFileName(WorkshopCodec.ChangePath(change.Id)))
                    throw new InvalidDataException("Le nom du fichier ou l’identifiant d’atelier ne correspond pas au changement.");

                var entry = new Entry(change);
                var receiptPath = LocalReceiptPath(state, change.Id);
                if (Directory.Exists(receiptPath)) throw new IOException("Le reçu local est inaccessible.");
                var local = ReadReceipt(receiptPath, entry);
                var shared = ReadReceipt(PublicReceiptPath(change.Id), entry);
                if (local is not null && shared is not null) VerifySameReceipt(local, shared);
                if (local is null)
                {
                    var binding = BindingPath(state, change.Id);
                    WorkspacePathSafety.EnsureNoLinks(binding);
                    var bound = File.Exists(binding);
                    var hash = Encoding.UTF8.GetBytes(entry.Hash);
                    if (bound && !MobileTaskProtocol.ReadFile(binding, hash.Length).AsSpan().SequenceEqual(hash))
                        throw new InvalidDataException("Un identifiant de changement a été réutilisé avec un autre contenu.");
                    if (shared is not null) SaveReceipt(entry, state, shared);
                    else if (!bound) MobileTaskProtocol.WriteFile(binding, hash);
                }
                entry.Receipt = local ?? shared;
                journal.Add(change.Id, entry);
            }
            catch (Exception exception) when (IsFileError(exception))
            {
                AddError(Path.GetFileName(path), exception);
            }
        }
        return journal;
    }

    private static (WorkshopEntityKind Kind, Guid EntityId, string? BaseHash) BaseKey(Entry entry) =>
        (entry.Change.Kind, entry.Change.EntityId, entry.Change.BaseHash?.ToUpperInvariant());

    private static HashSet<Guid> FindDuplicateCreations(IEnumerable<Entry> journal) =>
        journal.Where(entry => entry.Receipt is null && entry.Change.BaseHash is null)
            .SelectMany(entry => WorkshopProjection.CreationKeys(entry.Change).Select(key => (Key: key, entry.Change)))
            .GroupBy(claim => claim.Key, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Select(claim => claim.Change.EntityId).Distinct().Skip(1).Any())
            .SelectMany(group => group.Select(claim => claim.Change.Id)).ToHashSet();

    private static HashSet<Guid> FindCycles(IReadOnlyDictionary<Guid, Entry> journal)
    {
        var visited = new HashSet<Guid>();
        var cycles = new HashSet<Guid>();
        foreach (var start in journal.Values)
        {
            if (visited.Contains(start.Change.Id)) continue;
            var chain = new HashSet<Guid>();
            for (var entry = start; !visited.Contains(entry.Change.Id);)
            {
                if (!chain.Add(entry.Change.Id))
                {
                    cycles.Add(entry.Change.Id);
                    break;
                }
                if (entry.Change.ParentId is not { } parent || !journal.TryGetValue(parent, out entry)) break;
            }
            visited.UnionWith(chain);
        }
        return cycles;
    }

    private static bool ResolveParent(Entry entry, IReadOnlyDictionary<Guid, Entry> journal, Func<Guid, Entry?> archived,
        HashSet<Guid> cycles, out (string Status, string Message)? failure)
    {
        failure = null;
        if (entry.Change.ParentId is not { } id) return true;
        // A phone that stayed offline can still send the follow-up of a change archived meanwhile.
        if (!journal.TryGetValue(id, out var parent) && (parent = archived(id)) is null) return false;
        if (parent.Change.Kind != entry.Change.Kind || parent.Change.EntityId != entry.Change.EntityId ||
            !Same(parent.DesiredHash, entry.Change.BaseHash) || cycles.Contains(entry.Change.Id))
            failure = ("Rejected", "Le lien avec la modification précédente est invalide.");
        else if (parent.Receipt is null) return false;
        else if (parent.Receipt.Status != "Applied")
            failure = ("Conflict", "La modification précédente n’a pas pu être appliquée. Votre proposition est conservée.");
        return true;
    }

    private bool TryComplete(Entry entry, string state, (string Status, string Message)? failure, string? collision)
    {
        WorkshopReceipt Receipt(string status, string message) =>
            new(entry.Change.Id, entry.Change.WorkspaceId, entry.Hash, status, message);

        using var mutation = ProfileMutationLock.AcquireMany(MutationPaths(entry));
        if (ReadReceipt(PublicReceiptPath(entry.Change.Id), entry) is { } shared)
        {
            SaveReceipt(entry, state, shared);
            return true;
        }

        WorkshopReceipt receipt;
        try
        {
            if (failure is { } problem) receipt = Receipt(problem.Status, problem.Message);
            else
            {
                var written = entry.Value switch
                {
                    ClientProfile client => ApplyClient(entry, client, state, collision),
                    ProjectProfile project => ApplyProject(entry, project, state, collision),
                    WorkTask task => ApplyTask(entry, task, collision),
                    _ => throw new InvalidDataException("Type de fiche inconnu.")
                };
                receipt = Receipt("Applied", written ? "Modification appliquée sur le PC." : "Modification déjà appliquée sur le PC.");
            }
        }
        catch (MissingRelationException) { return false; }
        catch (Exception exception) when (exception is FolderConflictException or InvalidOperationException)
        { receipt = Receipt("Conflict", exception.Message); }
        catch (ArgumentException exception)
        { receipt = Receipt("Rejected", exception.Message); }

        SaveReceipt(entry, state, receipt);
        return true;
    }

    private static void SaveReceipt(Entry entry, string state, WorkshopReceipt receipt)
    {
        MobileTaskProtocol.WriteFile(LocalReceiptPath(state, entry.Change.Id), WorkshopCodec.Serialize(receipt));
        entry.Receipt = receipt;
    }

    private bool ApplyClient(Entry entry, ClientProfile desired, string state, string? collision)
    {
        var clients = new ClientProfileStore(_paths);
        var current = FindClient(desired.Id);
        if (!ShouldWrite(entry, current, collision)) return false;
        var destination = ClientPath(desired);
        if (current is not null)
        {
            clients.Update(desired with { UpdatedAt = DateTimeOffset.UtcNow }, current.UpdatedAt);
            return true;
        }

        if (!Same(destination, Path.Combine(_paths.RootPath, ClientDirectory, desired.FolderName)) ||
            FolderTemplates.Client.Contains(desired.FolderName, StringComparer.OrdinalIgnoreCase) ||
            desired.FolderName.StartsWith(".", StringComparison.Ordinal))
            throw new ArgumentException("Le nouveau client doit avoir son propre dossier dans 01_CLIENTS.");
        if (NameNormalizer.Normalize(desired.ClientCode) != desired.ClientCode)
            throw new ArgumentException("Le code client ne correspond pas au format de l’atelier.");
        var registryDirectory = Path.Combine(_paths.RootPath, "data");
        WorkspacePathSafety.EnsureNoLinks(Path.Combine(registryDirectory, "client-codes.json"));
        var codes = new ClientCodeRegistry(registryDirectory);
        if (clients.LoadAll().Any(client => Same(client.ClientCode, desired.ClientCode) || Same(client.FolderName, desired.FolderName)) ||
            codes.GetCode(desired.FolderName) is not null ||
            new ClientCatalog(clients, codes).Load(_paths.RootPath).Any(client =>
                Same(client.ClientCode, desired.ClientCode) && !Same(client.ClientPath, destination)))
            throw new FolderConflictException("Ce code ou ce dossier client est déjà utilisé.");

        PrepareFolder(entry, state, destination, FolderTemplates.Client);
        clients.Create(desired);
        return true;
    }

    private bool ApplyProject(Entry entry, ProjectProfile desired, string state, string? collision)
    {
        var projects = new ProjectProfileStore(_paths);
        var current = FindProject(desired.Id);
        if (!ShouldWrite(entry, current, collision)) return false;

        var client = FindClient(desired.ClientId) ?? throw new MissingRelationException();
        if (!Same(desired.ClientCode, client.ClientCode)) throw new ArgumentException("Le code du projet ne correspond pas à son client.");
        var clientPath = ClientPath(client);
        if (!Directory.Exists(clientPath)) throw new MissingRelationException();
        var destination = EntityPath(desired.RelativePath, Path.Combine(clientPath, desired.FolderName));
        var parent = Path.GetDirectoryName(destination);
        if (!Same(parent, clientPath) && !(current is not null && Same(parent, Path.Combine(clientPath, ProjectSummary.ArchiveFolderName))))
            throw new ArgumentException("Le chemin du projet doit se trouver dans le dossier du client associé.");
        RequireFolderName(destination, desired.FolderName);
        if (current is not null)
        {
            projects.Update(desired with { UpdatedAt = DateTimeOffset.UtcNow }, current.UpdatedAt);
            return true;
        }

        var name = NameNormalizer.Normalize(desired.ProjectName);
        if (name.Length == 0 || !ProjectReferenceFormat.TryParseFolderName(desired.FolderName, out var reference) ||
            reference != desired.Reference || !reference.StartsWith(NameNormalizer.Normalize(client.ClientCode) + "-", StringComparison.Ordinal) ||
            reference[^8] == '0' || reference.EndsWith("-000", StringComparison.Ordinal) ||
            desired.FolderName != reference + "_" + name)
            throw new ArgumentException("La référence ou le dossier du projet ne correspond pas au format de l’atelier.");

        var reservations = new ProjectReferenceReservations(_paths.RootPath);
        using var mutex = new Mutex(false, ProjectCreationService.LockName(reservations.DirectoryPath));
        try { mutex.WaitOne(); }
        catch (AbandonedMutexException) { }
        try
        {
            var reservation = ReadReservation(entry, state);
            if (projects.LoadAll().Any(project => Same(project.Reference, desired.Reference) || Same(project.FolderName, desired.FolderName)) ||
                (!OwnsFolder(destination, reservation) && reservations.ExistingNames().Any(candidate =>
                    ProjectReferenceFormat.TryParseFolderName(candidate.ToUpperInvariant(), out var existing) && Same(existing, reference))))
                throw new FolderConflictException("Cette référence ou ce dossier projet est déjà utilisé.");

            WorkspacePathSafety.EnsureNoLinks(Path.Combine(_paths.MetadataDirectory, "project-template.json"));
            PrepareFolder(entry, state, destination, new ProjectTemplateStore(_paths).Load().Paths, reservation);
            projects.Create(desired);
        }
        finally { mutex.ReleaseMutex(); }
        return true;
    }

    private bool ApplyTask(Entry entry, WorkTask desired, string? collision)
    {
        var tasks = new TaskStore(_paths);
        var current = ProfileExists(WorkshopEntityKind.Task, desired.Id)
            ? WorkshopCodec.ReadFile<WorkTask>(MobileTaskProtocol.ReadFile(
                ProfilePath(WorkshopEntityKind.Task, desired.Id), WorkshopCodec.MetadataLimit))
            : null;
        if (current is not null)
        {
            if (current.Id != desired.Id) throw new InvalidDataException("L’identifiant de la fiche de tâche du PC est incohérent.");
            WorkTask.Validate(current);
        }
        if (current?.IsDeleted == true) throw new FolderConflictException("Cette tâche a été supprimée sur le PC.");
        if (desired.IsDeleted) throw new ArgumentException("Le journal de l’atelier mobile ne peut pas supprimer de tâche.");
        if (!ShouldWrite(entry, current, collision)) return false;

        if (desired.ProjectId is { } projectId)
        {
            var project = FindProject(projectId) ?? throw new MissingRelationException();
            if (desired.ClientId is { } suppliedClient && suppliedClient != project.ClientId)
                throw new ArgumentException("Le client de la tâche ne correspond pas à son projet.");
            if (FindClient(project.ClientId) is null) throw new MissingRelationException();
        }
        if (desired.ClientId is { } clientId && FindClient(clientId) is null) throw new MissingRelationException();

        if (current is null) tasks.Create(desired);
        else tasks.Update(desired with { UpdatedAt = current.UpdatedAt });
        return true;
    }

    private static bool ShouldWrite<T>(Entry entry, T? current, string? collision) where T : class
    {
        var value = current is null ? default : WorkshopCodec.Value(current);
        var currentHash = current is null ? null : WorkshopCodec.ValueHash(entry.Change.Kind, value);
        if (currentHash == entry.DesiredHash) return false;
        if (!Same(currentHash, entry.Change.BaseHash))
            throw new FolderConflictException("La fiche a changé sur le PC. Votre proposition est conservée.");
        if (current is not null)
        {
            try { WorkshopCodec.CheckImmutable(entry.Change.Kind, value, entry.Change.Value); }
            catch (InvalidDataException exception) { throw new ArgumentException(exception.Message, exception); }
        }
        if (collision is not null) throw new FolderConflictException(collision);
        return true;
    }

    private ClientProfile? FindClient(Guid id)
    {
        if (!ProfileExists(WorkshopEntityKind.Client, id)) return null;
        var profile = WorkshopCodec.ReadFile<ClientProfile>(MobileTaskProtocol.ReadFile(
            ProfilePath(WorkshopEntityKind.Client, id), WorkshopCodec.MetadataLimit));
        if (profile.Id != id) throw new InvalidDataException("L’identifiant de la fiche client du PC est incohérent.");
        return profile;
    }

    private ProjectProfile? FindProject(Guid id)
    {
        if (!ProfileExists(WorkshopEntityKind.Project, id)) return null;
        var profile = WorkshopCodec.ReadFile<ProjectProfile>(MobileTaskProtocol.ReadFile(
            ProfilePath(WorkshopEntityKind.Project, id), WorkshopCodec.MetadataLimit));
        ProjectTasks.Validate(profile.Tasks);
        if (profile.Id != id) throw new InvalidDataException("L’identifiant de la fiche projet du PC est incohérent.");
        return profile;
    }

    private IEnumerable<string> MutationPaths(Entry entry)
    {
        yield return ProfilePath(entry.Change.Kind, entry.Change.EntityId);
        if (entry.Value is ProjectProfile project) yield return ProfilePath(WorkshopEntityKind.Client, project.ClientId);
        if (entry.Value is WorkTask task)
        {
            if (task.ProjectId is { } projectId) yield return ProfilePath(WorkshopEntityKind.Project, projectId);
            if (task.ClientId is { } clientId) yield return ProfilePath(WorkshopEntityKind.Client, clientId);
        }
    }

    private string ProfilePath(WorkshopEntityKind kind, Guid id)
    {
        var directory = kind switch
        {
            WorkshopEntityKind.Client => _paths.ClientsDirectory,
            WorkshopEntityKind.Project => _paths.ProjectsDirectory,
            _ => Path.Combine(_paths.MetadataDirectory, "tasks")
        };
        return Path.Combine(directory, id + ".json");
    }

    private bool ProfileExists(WorkshopEntityKind kind, Guid id)
    {
        var path = ProfilePath(kind, id);
        WorkspacePathSafety.EnsureNoLinks(path);
        if (Directory.Exists(path)) throw new IOException("Le chemin de la fiche du PC est occupé par un dossier.");
        return File.Exists(path);
    }

    private string ClientPath(ClientProfile profile)
    {
        var path = EntityPath(profile.RelativePath, Path.Combine(_paths.RootPath, ClientDirectory, profile.FolderName));
        RequireFolderName(path, profile.FolderName);
        return path;
    }

    private string EntityPath(string? relative, string fallback)
    {
        var path = relative?.Replace('\\', '/') ?? Path.GetRelativePath(_paths.RootPath, fallback).Replace('\\', '/');
        WorkshopCodec.ValidatePath(path);
        var absolute = WorkspaceEntityPaths.Resolve(_paths.RootPath, path, ClientDirectory);
        WorkspacePathSafety.EnsureNoLinks(absolute);
        return absolute;
    }

    private static void RequireFolderName(string path, string folder)
    {
        if (!Same(Path.GetFileName(path), folder))
            throw new ArgumentException("Le chemin de la fiche ne correspond pas à son dossier.");
    }

    private static string LocalReceiptPath(string state, Guid id) => Path.Combine(state, id.ToString("N") + ".json");
    private static string BindingPath(string state, Guid id) => Path.Combine(state, id.ToString("N") + ".pending");
    private static string ReservationPath(string state, Guid id) => Path.Combine(state, id.ToString("N") + ".folder");
    private static string StagingPath(string destination, FolderReservation reservation) =>
        Path.Combine(Path.GetDirectoryName(destination)!, ".MS3DPRINT-STAGING-" + reservation.Token.ToString("N"));

    private static FolderReservation? ReadReservation(Entry entry, string state)
    {
        var path = ReservationPath(state, entry.Change.Id);
        WorkspacePathSafety.EnsureNoLinks(path);
        if (!File.Exists(path)) return null;
        var reservation = WorkshopCodec.ReadFile<FolderReservation>(MobileTaskProtocol.ReadFile(path, 1024));
        if (reservation.ChangeHash != entry.Hash || reservation.Token == Guid.Empty)
            throw new InvalidDataException("La réservation locale ne correspond pas au changement.");
        return reservation;
    }

    private static bool OwnsFolder(string destination, FolderReservation? reservation)
    {
        if (reservation is null || !Directory.Exists(destination)) return false;
        var marker = Path.Combine(destination, FolderMarker);
        WorkspacePathSafety.EnsureNoLinks(marker);
        return File.Exists(marker) &&
            Encoding.UTF8.GetString(MobileTaskProtocol.ReadFile(marker, 128)) == reservation.Token.ToString("N");
    }

    private static void PrepareFolder(Entry entry, string state, string destination, IReadOnlyList<string> template,
        FolderReservation? reservation = null)
    {
        reservation ??= ReadReservation(entry, state);
        if (Directory.Exists(destination) || File.Exists(destination))
        {
            if (OwnsFolder(destination, reservation)) return;
            throw new FolderConflictException("Un autre fichier ou dossier occupe déjà cet emplacement.");
        }

        if (reservation is null)
        {
            reservation = new(entry.Hash, Guid.NewGuid());
            MobileTaskProtocol.WriteFile(ReservationPath(state, entry.Change.Id), JsonSerializer.SerializeToUtf8Bytes(reservation));
        }

        // Move the marker with the tree so a restart can distinguish our folder from a legacy folder.
        var staging = StagingPath(destination, reservation);
        WorkspacePathSafety.EnsureNoLinks(staging);
        if (!Directory.Exists(staging)) new FolderTreeService().CreateTree(staging, template);
        var marker = Path.Combine(staging, FolderMarker);
        WorkspacePathSafety.EnsureNoLinks(marker);
        if (!File.Exists(marker))
            MobileTaskProtocol.WriteFile(marker, Encoding.UTF8.GetBytes(reservation.Token.ToString("N")));
        else if (!OwnsFolder(staging, reservation))
            throw new InvalidDataException("Le dossier temporaire appartient à une autre création.");
        WorkspacePathSafety.EnsureNoLinks(destination);
        try { Directory.Move(staging, destination); }
        catch (IOException) when (Directory.Exists(destination) || File.Exists(destination))
        { throw new FolderConflictException("Un autre fichier ou dossier occupe déjà cet emplacement."); }
    }

    private void CleanupMarker(Entry entry, string state)
    {
        if (entry.Receipt?.Status != "Applied" || entry.Change.BaseHash is not null || entry.Value is WorkTask) return;
        var reservation = ReadReservation(entry, state);
        if (reservation is null) return;
        var destination = entry.Value switch
        {
            ClientProfile client => ClientPath(client),
            ProjectProfile project when FindClient(project.ClientId) is { } client =>
                EntityPath(project.RelativePath, Path.Combine(ClientPath(client), project.FolderName)),
            _ => null
        };
        if (destination is null) return;
        if (OwnsFolder(destination, reservation)) File.Delete(Path.Combine(destination, FolderMarker));
        if (!Directory.Exists(StagingPath(destination, reservation))) File.Delete(ReservationPath(state, entry.Change.Id));
    }

    /// <summary>
    /// The journal only grows and the phone refuses a folder of more than 10 000 files: changes applied more than
    /// 30 days ago (receipt date) move to archive/. Conflicts and refusals stay, so do links still needed by a newer change.
    /// </summary>
    private void Archive(Dictionary<Guid, Entry> journal, string archive)
    {
        var limit = DateTime.UtcNow - ArchiveAge;
        var old = journal.Values.Where(entry => entry.Receipt?.Status == "Applied" && File.Exists(PublicReceiptPath(entry.Change.Id))
            && File.GetLastWriteTimeUtc(PublicReceiptPath(entry.Change.Id)) < limit).Select(entry => entry.Change.Id).ToHashSet();
        bool kept;
        do
        {
            kept = false;
            foreach (var entry in journal.Values)
                if (entry.Change.ParentId is { } parent && !old.Contains(entry.Change.Id) && old.Remove(parent)) kept = true;
        } while (kept);
        foreach (var id in old)
        {
            try
            {
                // Receipt first: if interrupted, the next pass publishes it again rather than leaving a receipt without its change.
                MoveToArchive(PublicReceiptPath(id), Path.Combine(archive, "receipts", id.ToString("N") + ".json"));
                MoveToArchive(Path.Combine(_paths.RootPath, WorkshopCodec.ChangePath(id)), Path.Combine(archive, "changes", id.ToString("N") + ".json"));
            }
            catch (Exception exception) when (IsFileError(exception))
            {
                AddError(id.ToString("N"), exception);
            }
        }
    }

    private static void MoveToArchive(string source, string destination)
    {
        WorkspacePathSafety.EnsureNoLinks(source);
        WorkspacePathSafety.EnsureNoLinks(destination);
        if (!File.Exists(source)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        // Same immutable content (checked by the receipt hash) when a phone sent an archived change again.
        File.Move(source, destination, overwrite: true);
    }

    private string PublicReceiptPath(Guid id) => Path.Combine(_paths.RootPath, WorkshopCodec.ReceiptPath(id));

    private static WorkshopReceipt? ReadReceipt(string path, Entry entry)
    {
        WorkspacePathSafety.EnsureNoLinks(path);
        if (!File.Exists(path)) return null;
        var receipt = WorkshopCodec.ParseReceipt(MobileTaskProtocol.ReadFile(path, WorkshopCodec.MetadataLimit));
        if (receipt.ChangeId != entry.Change.Id || receipt.WorkspaceId != entry.Change.WorkspaceId || !Same(receipt.ChangeHash, entry.Hash))
            throw new InvalidDataException("Le reçu ne correspond pas à cet atelier ou au contenu du changement.");
        return receipt with { ChangeHash = entry.Hash };
    }

    private static void VerifySameReceipt(WorkshopReceipt local, WorkshopReceipt shared)
    {
        if (local != shared)
            throw new InvalidDataException("Le reçu local et le reçu partagé diffèrent. Les deux reçus ont été conservés.");
    }

    private bool Publish(Entry entry)
    {
        var path = PublicReceiptPath(entry.Change.Id);
        var receipt = entry.Receipt!;
        if (ReadReceipt(path, entry) is { } shared)
        {
            VerifySameReceipt(receipt, shared);
            return false;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(WorkshopCodec.Serialize(receipt));
                stream.Flush(flushToDisk: true);
            }
            WorkspacePathSafety.EnsureNoLinks(path);
            try { File.Move(temporary, path, overwrite: false); }
            catch (IOException) when (File.Exists(path))
            {
                if (ReadReceipt(path, entry) is not { } existing) throw;
                VerifySameReceipt(receipt, existing);
                return false;
            }
            return true;
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    private void AddError(string name, Exception exception)
    {
        if (Errors.Count < 20) Errors.Add(name + " : " + exception.Message);
    }

    private static bool IsFileError(Exception exception) =>
        exception is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or JsonException;

    private static bool Same(string? left, string? right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    private sealed class Entry(WorkshopChange change)
    {
        public WorkshopChange Change { get; } = change;
        public string Hash { get; } = WorkshopCodec.Hash(change);
        public string DesiredHash { get; } = WorkshopCodec.ValueHash(change.Kind, change.Value);
        public object Value { get; } = change.Kind switch
        {
            WorkshopEntityKind.Client => WorkshopCodec.ReadValue<ClientProfile>(change.Value),
            WorkshopEntityKind.Project => WorkshopCodec.ReadValue<ProjectProfile>(change.Value),
            _ => WorkshopCodec.ReadValue<WorkTask>(change.Value)
        };
        public WorkshopReceipt? Receipt { get; set; }
    }

    private sealed record FolderReservation(string ChangeHash, Guid Token);
    private sealed class MissingRelationException : Exception;
}
