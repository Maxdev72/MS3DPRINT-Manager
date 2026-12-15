using System.Text.Json;
using MS3DPRINT.Manager.Core.Clients;
using MS3DPRINT.Manager.Core.Mobile;
using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Tasks;
using MS3DPRINT.Manager.Core.Workshop;
using MS3DPRINT.Manager.Core.Workspace;

namespace MS3DPRINT.Manager.Core.Tests.Workshop;

public sealed class WorkshopInboxProcessorTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "workshop-inbox-" + Guid.NewGuid().ToString("N"));
    private readonly Guid _workspaceId;
    private readonly ClientProfileStore _clients;
    private readonly ProjectProfileStore _projects;
    private readonly TaskStore _tasks;

    public WorkshopInboxProcessorTests()
    {
        _workspaceId = MobileTaskWorkspace.GetOrCreate(_root);
        var paths = new WorkspaceMetadataPaths(_root);
        _clients = new ClientProfileStore(paths);
        _projects = new ProjectProfileStore(paths);
        _tasks = new TaskStore(paths);
    }

    [Fact]
    public void Process_CreatesCatalogEntriesAndTaskWithRequestedIds()
    {
        var client = Client();
        var project = Project(client);
        var task = WorkTask.New("Contrôler le prototype", 1) with { ProjectId = project.Id, ClientId = client.Id };
        Write(Change(WorkshopEntityKind.Task, task.Id, task));
        Write(Change(WorkshopEntityKind.Project, project.Id, project));
        Write(Change(WorkshopEntityKind.Client, client.Id, client));

        var receipts = Processor().Process();

        Assert.Equal(3, receipts.Count);
        Assert.All(receipts, receipt => Assert.Equal("Applied", receipt.Status));
        var catalogClient = Assert.Single(new ClientCatalog(_clients).Load(_root));
        Assert.Equal(client.Id, catalogClient.Profile?.Id);
        Assert.True(Directory.Exists(Path.Combine(catalogClient.ClientPath, "00_CLIENT")));
        var catalogProject = Assert.Single(new ProjectCatalog(_projects).Load(_root));
        Assert.Equal(project.Id, catalogProject.Profile?.Id);
        Assert.True(Directory.Exists(Path.Combine(catalogProject.ProjectPath, "00_BRIEF_CLIENT")));
        Assert.Equal(task.Id, Assert.Single(_tasks.LoadActive()).Id);
        foreach (var receipt in receipts)
            Assert.Equal(receipt, WorkshopCodec.ParseReceipt(File.ReadAllBytes(ReceiptPath(receipt.ChangeId))));
    }

    [Fact]
    public void Process_ConflictsWithConcurrentPcEditWithoutDiscardingTheProposal()
    {
        var task = _tasks.Create(WorkTask.New("Préparer le dossier", 1));
        var change = Change(WorkshopEntityKind.Task, task.Id, task with { Notes = "Proposition du téléphone" }, task);
        Write(change);
        _tasks.Update(task with { Title = "Titre du PC" });

        var receipt = Assert.Single(Processor().Process());

        Assert.Equal("Conflict", receipt.Status);
        Assert.Equal(WorkshopCodec.Hash(change), receipt.ChangeHash);
        Assert.Equal("Titre du PC", _tasks.Find(task.Id)?.Title);
        Assert.Null(_tasks.Find(task.Id)?.Notes);
        Assert.Equal("Proposition du téléphone",
            WorkshopCodec.ParseChange(File.ReadAllBytes(ChangePath(change.Id))).Value.GetProperty("Notes").GetString());
    }

    [Fact]
    public void Process_RecoversWhenTheDesiredSheetWasWrittenBeforeTheReceipt()
    {
        var task = _tasks.Create(WorkTask.New("Mesurer", 1));
        var desired = task with { Notes = "100 mm" };
        var change = Change(WorkshopEntityKind.Task, task.Id, desired, task);
        Write(change);
        var saved = _tasks.Update(desired);

        var receipt = Assert.Single(Processor().Process());

        Assert.Equal("Applied", receipt.Status);
        Assert.Equal(saved.UpdatedAt, _tasks.Find(task.Id)?.UpdatedAt);
        Assert.Single(_tasks.LoadAll());
    }

    [Fact]
    public void Process_ReplaysDurableReceiptAfterPublicationFailsAndPcEditsTheSheet()
    {
        var task = _tasks.Create(WorkTask.New("Mesurer", 1));
        var change = Change(WorkshopEntityKind.Task, task.Id, task with { Notes = "101 mm" }, task);
        Write(change);
        var blockedReceiptPath = ReceiptPath(change.Id);
        Directory.CreateDirectory(blockedReceiptPath);
        var first = Processor();
        first.Process();
        Assert.NotEmpty(first.Errors);
        Assert.Equal("101 mm", _tasks.Find(task.Id)?.Notes);
        _tasks.Update(_tasks.Find(task.Id)! with { Notes = "102 mm" });
        Directory.Delete(blockedReceiptPath);

        var receipt = Assert.Single(Processor().Process());

        Assert.Equal("Applied", receipt.Status);
        Assert.Equal("102 mm", _tasks.Find(task.Id)?.Notes);
        Assert.Equal(receipt, WorkshopCodec.ParseReceipt(File.ReadAllBytes(blockedReceiptPath)));
    }

    [Fact]
    public void Process_PreservesSharedReceiptAndLaterPcEditWhenTheLocalCacheIsEmpty()
    {
        var task = _tasks.Create(WorkTask.New("Mesurer", 1));
        var change = Change(WorkshopEntityKind.Task, task.Id, task with { Notes = "101 mm" }, task);
        Write(change);
        Assert.Equal("Applied", Assert.Single(Processor().Process()).Status);
        var receiptPath = ReceiptPath(change.Id);
        var sharedReceipt = File.ReadAllBytes(receiptPath);
        var later = _tasks.Update(_tasks.Find(task.Id)! with { Notes = "102 mm" });

        var processor = new WorkshopInboxProcessor(_root, Path.Combine(_root + "-private", "new-profile"));
        Assert.Empty(processor.Process());

        Assert.Empty(processor.Errors);
        Assert.Equal(later, _tasks.Find(task.Id));
        Assert.Equal(sharedReceipt, File.ReadAllBytes(receiptPath));
    }

    [Fact]
    public void Process_ReportsIncompatiblePublicAndPrivateReceiptsWithoutOverwritingEither()
    {
        var task = WorkTask.New("Préparer la pièce", 1);
        var change = Change(WorkshopEntityKind.Task, task.Id, task);
        Write(change);
        var initial = Assert.Single(Processor().Process());
        var incompatible = initial with { Status = "Conflict", Message = "Issue d’un autre ordinateur" };
        var receiptPath = ReceiptPath(change.Id);
        var publicBytes = WorkshopCodec.Serialize(incompatible);
        File.WriteAllBytes(receiptPath, publicBytes);

        var processor = Processor();
        Assert.Empty(processor.Process());

        Assert.NotEmpty(processor.Errors);
        Assert.Equal(publicBytes, File.ReadAllBytes(receiptPath));
        Assert.Equal(task, _tasks.Find(task.Id));
    }

    [Fact]
    public void Process_RejectsPublicReceiptForAnotherWorkspaceBeforeApplyingChange()
    {
        var task = WorkTask.New("Préparer la pièce", 1);
        var change = Change(WorkshopEntityKind.Task, task.Id, task);
        Write(change);
        var receiptPath = ReceiptPath(change.Id);
        Directory.CreateDirectory(Path.GetDirectoryName(receiptPath)!);
        var unrelated = new WorkshopReceipt(change.Id, Guid.NewGuid(), WorkshopCodec.Hash(change), "Applied", "Autre atelier");
        var publicBytes = WorkshopCodec.Serialize(unrelated);
        File.WriteAllBytes(receiptPath, publicBytes);

        var processor = Processor();
        Assert.Empty(processor.Process());

        Assert.NotEmpty(processor.Errors);
        Assert.Equal(publicBytes, File.ReadAllBytes(receiptPath));
        Assert.Empty(_tasks.LoadAll());
    }

    [Fact]
    public void Process_WaitsForTheParentAndResumesWhenItArrives()
    {
        var task = _tasks.Create(WorkTask.New("Nettoyer la pièce", 1));
        var parentValue = task with { Notes = "Nettoyer à sec" };
        var parent = Change(WorkshopEntityKind.Task, task.Id, parentValue, task);
        var child = Change(WorkshopEntityKind.Task, task.Id, parentValue with { CompletedAt = DateTimeOffset.UtcNow }, parentValue)
            with { ParentId = parent.Id };
        Write(child);

        Assert.Empty(Processor().Process());
        Assert.False(File.Exists(ReceiptPath(child.Id)));
        Assert.False(_tasks.Find(task.Id)!.IsCompleted);

        Write(parent);
        Assert.All(Processor().Process(), receipt => Assert.Equal("Applied", receipt.Status));
        Assert.True(_tasks.Find(task.Id)!.IsCompleted);
        Assert.Equal("Nettoyer à sec", _tasks.Find(task.Id)!.Notes);
        Assert.True(File.Exists(ReceiptPath(child.Id)));
    }

    [Fact]
    public void Process_ArchivesOldAppliedChangesKeepsConflictsAndStillResolvesLateFollowUps()
    {
        var task = _tasks.Create(WorkTask.New("Poncer", 1));
        var first = task with { Notes = "Grain 120" };
        var applied = Change(WorkshopEntityKind.Task, task.Id, first, task);
        var other = _tasks.Create(WorkTask.New("Peindre", 1));
        var conflicted = Change(WorkshopEntityKind.Task, other.Id, other with { Notes = "Proposition" }, other);
        Write(applied);
        Write(conflicted);
        _tasks.Update(other with { Title = "Titre du PC" });
        var processor = Processor();
        Assert.Equal(2, processor.Process().Count);

        // Recent receipts stay where the phone reads them.
        Assert.Empty(processor.Process());
        Assert.True(File.Exists(ChangePath(applied.Id)));

        var old = DateTime.UtcNow.AddDays(-31);
        File.SetLastWriteTimeUtc(ReceiptPath(applied.Id), old);
        File.SetLastWriteTimeUtc(ReceiptPath(conflicted.Id), old);
        processor.Process();

        Assert.Empty(processor.Errors);
        Assert.False(File.Exists(ChangePath(applied.Id)));
        Assert.False(File.Exists(ReceiptPath(applied.Id)));
        var archive = Path.Combine(_root, WorkshopCodec.JournalDirectory, "archive");
        Assert.True(File.Exists(Path.Combine(archive, "changes", applied.Id.ToString("N") + ".json")));
        Assert.True(File.Exists(Path.Combine(archive, "receipts", applied.Id.ToString("N") + ".json")));
        Assert.True(File.Exists(ChangePath(conflicted.Id)));
        Assert.True(File.Exists(ReceiptPath(conflicted.Id)));

        // A phone offline for a month sends the follow-up of the archived change.
        var child = Change(WorkshopEntityKind.Task, task.Id, first with { CompletedAt = DateTimeOffset.UtcNow }, first)
            with { ParentId = applied.Id };
        Write(child);
        Assert.Equal("Applied", Assert.Single(processor.Process()).Status);
        Assert.True(_tasks.Find(task.Id)!.IsCompleted);
    }

    [Fact]
    public void Process_KeepsAnOldChangeWhileItsRecentFollowUpIsInTheJournal()
    {
        var task = _tasks.Create(WorkTask.New("Imprimer", 1));
        var first = task with { Notes = "PLA" };
        var parent = Change(WorkshopEntityKind.Task, task.Id, first, task);
        var child = Change(WorkshopEntityKind.Task, task.Id, first with { Notes = "PETG" }, first) with { ParentId = parent.Id };
        Write(parent);
        Write(child);
        var processor = Processor();
        Assert.Equal(2, processor.Process().Count);

        File.SetLastWriteTimeUtc(ReceiptPath(parent.Id), DateTime.UtcNow.AddDays(-40));
        processor.Process();

        Assert.True(File.Exists(ChangePath(parent.Id)));
        Assert.True(File.Exists(ReceiptPath(parent.Id)));
    }

    [Fact]
    public void Process_ConflictsWithTheChildOfAConflictedChange()
    {
        var task = _tasks.Create(WorkTask.New("Nettoyer la pièce", 1));
        var parentValue = task with { Notes = "Nettoyer à sec" };
        var parent = Change(WorkshopEntityKind.Task, task.Id, parentValue, task);
        var child = Change(WorkshopEntityKind.Task, task.Id, parentValue with { CompletedAt = DateTimeOffset.UtcNow }, parentValue)
            with { ParentId = parent.Id };
        Write(child);
        Write(parent);
        _tasks.Update(task with { Notes = "Nettoyer à l'eau" });

        var receipts = Processor().Process();

        Assert.Equal(2, receipts.Count);
        Assert.All(receipts, receipt => Assert.Equal("Conflict", receipt.Status));
        Assert.False(_tasks.Find(task.Id)!.IsCompleted);
    }

    [Fact]
    public void Process_RefusesToReuseAnAppliedChangeIdWithDifferentContent()
    {
        var task = WorkTask.New("Premier", 1);
        var original = Change(WorkshopEntityKind.Task, task.Id, task);
        Write(original);
        var initial = Assert.Single(Processor().Process());
        var collision = Change(WorkshopEntityKind.Task, task.Id, task with { Title = "Autre" }, task) with { Id = original.Id };
        Write(collision);

        var processor = Processor();
        processor.Process();

        Assert.NotEmpty(processor.Errors);
        Assert.Equal("Premier", _tasks.Find(task.Id)?.Title);
        Assert.Equal(initial, WorkshopCodec.ParseReceipt(File.ReadAllBytes(ReceiptPath(original.Id))));
    }

    [Fact]
    public void Process_RefusesToAdoptAnExistingLegacyDirectory()
    {
        var client = Client();
        var existing = Directory.CreateDirectory(Path.Combine(_root, "01_CLIENTS", client.FolderName));
        var document = Path.Combine(existing.FullName, "facture.txt");
        File.WriteAllText(document, "Facture historique");
        Write(Change(WorkshopEntityKind.Client, client.Id, client));

        var receipt = Assert.Single(Processor().Process());

        Assert.Equal("Conflict", receipt.Status);
        Assert.Empty(_clients.LoadAll());
        Assert.Equal("Facture historique", File.ReadAllText(document));
    }

    [Fact]
    public void Process_RefusesADuplicateProjectReferenceInAnotherFolder()
    {
        var client = Client();
        Write(Change(WorkshopEntityKind.Client, client.Id, client));
        Processor().Process();
        var project = Project(client);
        var legacy = Directory.CreateDirectory(Path.Combine(_root, "01_CLIENTS", client.FolderName,
            project.Reference + "_ANCIEN"));
        Write(Change(WorkshopEntityKind.Project, project.Id, project));

        var receipts = Processor().Process();

        Assert.Equal("Conflict", Assert.Single(receipts.Where(receipt => receipt.Status != "Applied")).Status);
        Assert.Empty(_projects.LoadAll());
        Assert.True(legacy.Exists);
    }

    [Fact]
    public void Process_ReportsInvalidJsonAndTraversalWithoutBlockingValidChanges()
    {
        var invalidPath = ChangePath(Guid.NewGuid());
        Directory.CreateDirectory(Path.GetDirectoryName(invalidPath)!);
        File.WriteAllText(invalidPath, "{");
        var client = Client() with { FolderName = "EVASION", RelativePath = "01_CLIENTS/../EVASION" };
        var malicious = new WorkshopChange(Guid.NewGuid(), _workspaceId, WorkshopEntityKind.Client, client.Id,
            null, WorkshopCodec.Value(client), DateTimeOffset.UtcNow);
        File.WriteAllText(ChangePath(malicious.Id), JsonSerializer.Serialize(malicious));
        var task = WorkTask.New("Contrôler le prototype", 1);
        Write(Change(WorkshopEntityKind.Task, task.Id, task));

        var processor = Processor();
        Assert.Contains(processor.Process(), receipt => receipt.Status == "Applied");

        Assert.NotEmpty(processor.Errors);
        Assert.Empty(_clients.LoadAll());
        Assert.False(Directory.Exists(Path.Combine(_root, "EVASION")));
        Assert.True(File.Exists(invalidPath));
        Assert.True(File.Exists(ChangePath(malicious.Id)));
    }

    [Fact]
    public void Process_RecoversItsOwnClientFolderAfterTheProfileWriteFails()
    {
        var client = Client();
        var paths = new WorkspaceMetadataPaths(_root);
        File.WriteAllText(paths.HistoryDirectory, "Simulation d'un dossier momentanément indisponible");
        Write(Change(WorkshopEntityKind.Client, client.Id, client));

        var first = Processor();
        Assert.Empty(first.Process());
        Assert.NotEmpty(first.Errors);
        var clientFolder = Path.Combine(_root, "01_CLIENTS", client.FolderName);
        Assert.True(Directory.Exists(clientFolder));
        Assert.Empty(_clients.LoadAll());
        var document = Path.Combine(clientFolder, "devis.txt");
        File.WriteAllText(document, "À conserver");
        File.Delete(paths.HistoryDirectory);

        Assert.Equal("Applied", Assert.Single(Processor().Process()).Status);
        Assert.Equal(client.Id, Assert.Single(_clients.LoadAll()).Id);
        Assert.Equal("À conserver", File.ReadAllText(document));
    }

    [Fact]
    public void Process_RefusesToChangeTheProjectIdentity()
    {
        var client = Client();
        var project = Project(client);
        Write(Change(WorkshopEntityKind.Client, client.Id, client));
        Write(Change(WorkshopEntityKind.Project, project.Id, project));
        Processor().Process();
        var requested = project with { RelativePath = null };

        Write(Change(WorkshopEntityKind.Project, project.Id, requested, project));
        var receipt = Assert.Single(Processor().Process());

        Assert.Equal("Rejected", receipt.Status);
        Assert.Equal(project.RelativePath, Assert.Single(_projects.LoadAll()).RelativePath);
    }

    [Fact]
    public void Process_PreservesThePcValueWhenTwoMobileChangesDivergeFromTheSameBase()
    {
        var task = _tasks.Create(WorkTask.New("Mesurer", 1));
        Write(Change(WorkshopEntityKind.Task, task.Id, task with { Notes = "Premier appareil" }, task));
        Write(Change(WorkshopEntityKind.Task, task.Id, task with { Notes = "Deuxième appareil" }, task));

        var receipts = Processor().Process();

        Assert.Equal(2, receipts.Count);
        Assert.All(receipts, receipt => Assert.Equal("Conflict", receipt.Status));
        Assert.Null(_tasks.Find(task.Id)?.Notes);
    }

    [Fact]
    public void Process_PreservesBothProposalsWhenNewClientsClaimTheSameCode()
    {
        var first = Client();
        var second = first with { Id = Guid.NewGuid(), CompanyName = "Un autre atelier", FolderName = "AUTRE",
            RelativePath = "01_CLIENTS/AUTRE" };
        Write(Change(WorkshopEntityKind.Client, first.Id, first));
        Write(Change(WorkshopEntityKind.Client, second.Id, second));

        var receipts = Processor().Process();

        Assert.Equal(2, receipts.Count);
        Assert.All(receipts, receipt => Assert.Equal("Conflict", receipt.Status));
        Assert.Empty(_clients.LoadAll());
    }

    [Fact]
    public void Process_WaitsForTheLinkedClientAndProjectToArrive()
    {
        var client = Client();
        var project = Project(client);
        var task = WorkTask.New("Contrôler le prototype", 1) with { ProjectId = project.Id, ClientId = client.Id };
        var taskChange = Change(WorkshopEntityKind.Task, task.Id, task);
        var projectChange = Change(WorkshopEntityKind.Project, project.Id, project);
        Write(taskChange);
        Write(projectChange);

        Assert.Empty(Processor().Process());
        Assert.False(File.Exists(ReceiptPath(taskChange.Id)));
        Assert.False(File.Exists(ReceiptPath(projectChange.Id)));

        Write(Change(WorkshopEntityKind.Client, client.Id, client));

        Assert.Equal(3, Processor().Process().Count);
        Assert.Equal(task.Id, Assert.Single(_tasks.LoadAll()).Id);
    }

    [Fact]
    public void Process_RejectsATaskWhoseClientDiffersFromTheProjectsClient()
    {
        var client = Client();
        var project = Project(client);
        var task = WorkTask.New("Contrôler le prototype", 1) with { ProjectId = project.Id, ClientId = Guid.NewGuid() };
        var change = Change(WorkshopEntityKind.Task, task.Id, task);
        Write(Change(WorkshopEntityKind.Client, client.Id, client));
        Write(Change(WorkshopEntityKind.Project, project.Id, project));
        Write(change);

        var receipt = Assert.Single(Processor().Process(), receipt => receipt.ChangeId == change.Id);

        Assert.Equal("Rejected", receipt.Status);
        Assert.Empty(_tasks.LoadAll());
    }

    [Fact]
    public void Process_RejectsReplacedPayloadEvenWhileTheOriginalIsWaitingForALinkedRecord()
    {
        var task = WorkTask.New("Contrôler le prototype", 1) with { ProjectId = Guid.NewGuid() };
        var original = Change(WorkshopEntityKind.Task, task.Id, task);
        Write(original);
        Assert.Empty(Processor().Process());

        Write(original with { Value = WorkshopCodec.Value(task with { ProjectId = null, Title = "Autre intention" }) });

        var processor = Processor();
        Assert.Empty(processor.Process());
        Assert.NotEmpty(processor.Errors);
        Assert.Empty(_tasks.LoadAll());
        Assert.False(File.Exists(ReceiptPath(original.Id)));
    }

    [Fact]
    public void Process_AppliesAFreshProposalAfterThePcRestoresAnOlderValue()
    {
        var task = _tasks.Create(WorkTask.New("Mesurer", 1));
        Write(Change(WorkshopEntityKind.Task, task.Id, task with { Notes = "Premier mobile" }, task));
        Assert.Equal("Applied", Assert.Single(Processor().Process()).Status);
        var saved = _tasks.Find(task.Id)!;
        var restored = _tasks.Update(saved with { Notes = task.Notes });
        Write(Change(WorkshopEntityKind.Task, task.Id, restored with { Notes = "Nouvelle proposition" }, restored));

        Assert.Equal("Applied", Assert.Single(Processor().Process()).Status);
        Assert.Equal("Nouvelle proposition", _tasks.Find(task.Id)?.Notes);
    }

    [Fact]
    public void Process_BindsChildPayloadWhileItsParentIsMissing()
    {
        var task = _tasks.Create(WorkTask.New("Préparer la pièce", 1));
        var child = Change(WorkshopEntityKind.Task, task.Id, task with { Notes = "Fraise de 6 mm" }, task)
            with { ParentId = Guid.NewGuid() };
        Write(child);
        Assert.Empty(Processor().Process());

        Write(child with { ParentId = null, Value = WorkshopCodec.Value(task with { Notes = "Proposition modifiée" }) });
        var processor = Processor();
        Assert.Empty(processor.Process());

        Assert.NotEmpty(processor.Errors);
        Assert.Equal(task, _tasks.Find(task.Id));
        Assert.False(File.Exists(ReceiptPath(child.Id)));
    }

    [Fact]
    public void Process_DefersWithoutRecreatingTheWorkspaceIdentity()
    {
        var task = WorkTask.New("Préparer la pièce", 1);
        var change = Change(WorkshopEntityKind.Task, task.Id, task);
        Write(change);
        var marker = Path.Combine(_root, ".ms3dprint-manager", "mobile-workspace-id.txt");
        File.Delete(marker);

        var processor = Processor();
        Assert.Empty(processor.Process());

        Assert.NotEmpty(processor.Errors);
        Assert.Null(MobileTaskWorkspace.Read(_root));
        Assert.Empty(_tasks.LoadAll());
        Assert.False(File.Exists(ReceiptPath(change.Id)));
    }

    [Fact]
    public void Process_PreservesTheBaseWhenLinkedAndIndependentProposalsDiverge()
    {
        var task = _tasks.Create(WorkTask.New("Préparer la pièce", 1));
        var acceptedValue = task with { Notes = "Fraise de 6 mm" };
        var accepted = Change(WorkshopEntityKind.Task, task.Id, acceptedValue, task);
        Write(accepted);
        Assert.Equal("Applied", Assert.Single(Processor().Process()).Status);
        var acceptedOnPc = _tasks.Find(task.Id)!;

        Write(Change(WorkshopEntityKind.Task, task.Id, acceptedValue with { Notes = "Fraise de 3 mm" }, acceptedValue)
            with { ParentId = accepted.Id });
        Write(Change(WorkshopEntityKind.Task, task.Id, acceptedOnPc with { Notes = "Fraise de 5 mm" }, acceptedOnPc));

        var receipts = Processor().Process();

        Assert.Equal(2, receipts.Count);
        Assert.All(receipts, result => Assert.Equal("Conflict", result.Status));
        Assert.Equal(acceptedOnPc, _tasks.Find(task.Id));
    }

    [Fact]
    public void Process_AllowsASequentialChainToReuseAnEarlierBase()
    {
        var task = _tasks.Create(WorkTask.New("Préparer la pièce", 1));
        var temporary = task with { Notes = "Fraise de 6 mm" };
        var first = Change(WorkshopEntityKind.Task, task.Id, temporary, task);
        var restored = Change(WorkshopEntityKind.Task, task.Id, task, temporary) with { ParentId = first.Id };
        var final = Change(WorkshopEntityKind.Task, task.Id, task with { Notes = "Fraise de 3 mm" }, task)
            with { ParentId = restored.Id };
        Write(final);
        Write(restored);
        Write(first);

        var receipts = Processor().Process();

        Assert.Equal(3, receipts.Count);
        Assert.All(receipts, result => Assert.Equal("Applied", result.Status));
        Assert.Equal("Fraise de 3 mm", _tasks.Find(task.Id)?.Notes);
    }

    [Fact]
    public void Process_PreservesUnknownFieldsInTheCurrentTaskFile()
    {
        var task = _tasks.Create(WorkTask.New("Préparer la pièce", 1));
        var path = Path.Combine(_root, ".ms3dprint-manager", "tasks", task.Id + ".json");
        var pcBytes = AddFutureField(path);
        Write(Change(WorkshopEntityKind.Task, task.Id, task with { Notes = "Fraise de 6 mm" }, task));

        var processor = Processor();
        Assert.Empty(processor.Process());

        Assert.NotEmpty(processor.Errors);
        Assert.Equal(pcBytes, File.ReadAllBytes(path));
    }

    [Fact]
    public void Process_PreservesUnknownFieldsInTheCurrentClientFile()
    {
        var client = Client();
        Write(Change(WorkshopEntityKind.Client, client.Id, client));
        Assert.Equal("Applied", Assert.Single(Processor().Process()).Status);
        var path = Path.Combine(_root, ".ms3dprint-manager", "clients", client.Id + ".json");
        var pcBytes = AddFutureField(path);
        Write(Change(WorkshopEntityKind.Client, client.Id, client with { Notes = "Planifier un rendez-vous" }, client));

        var processor = Processor();
        Assert.Empty(processor.Process());

        Assert.NotEmpty(processor.Errors);
        Assert.Equal(pcBytes, File.ReadAllBytes(path));
    }

    private static byte[] AddFutureField(string path)
    {
        var json = File.ReadAllText(path);
        File.WriteAllText(path, json.Insert(json.IndexOf('{') + 1, "\"FutureField\":\"À conserver\","));
        return File.ReadAllBytes(path);
    }

    private WorkshopInboxProcessor Processor() => new(_root, _root + "-private");

    private WorkshopChange Change<T>(WorkshopEntityKind kind, Guid entityId, T value, T? original = null) where T : class =>
        new(Guid.NewGuid(), _workspaceId, kind, entityId,
            original is null ? null : WorkshopCodec.ValueHash(kind, WorkshopCodec.Value(original)),
            WorkshopCodec.Value(value), DateTimeOffset.UtcNow);

    private static ClientProfile Client()
    {
        var now = DateTimeOffset.UtcNow;
        return new(Guid.NewGuid(), ClientKind.Professional, "ATELIER", "ATL", "Atelier", null, null, null, null,
            new PrimaryContact(null, null, null, null, null), now, now, RelativePath: "01_CLIENTS/ATELIER");
    }

    private static ProjectProfile Project(ClientProfile client)
    {
        var now = DateTimeOffset.UtcNow;
        var reference = $"ATL-{now.Year:D4}-001";
        var folder = reference + "_PROTOTYPE";
        return new(Guid.NewGuid(), client.Id, client.ClientCode, reference, folder, "Prototype", ProjectStatus.Quote,
            now, null, null, null, now, client.RelativePath + "/" + folder);
    }

    private void Write(WorkshopChange change)
    {
        var path = ChangePath(change.Id);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, WorkshopCodec.Serialize(change));
    }

    private string ChangePath(Guid id) => Path.Combine(_root, WorkshopCodec.ChangePath(id));
    private string ReceiptPath(Guid id) => Path.Combine(_root, WorkshopCodec.ReceiptPath(id));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
        if (Directory.Exists(_root + "-private")) Directory.Delete(_root + "-private", recursive: true);
    }
}
