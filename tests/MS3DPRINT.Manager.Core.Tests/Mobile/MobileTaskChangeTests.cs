using MS3DPRINT.Manager.Core.Mobile;
using MS3DPRINT.Manager.Core.Tasks;
using MS3DPRINT.Manager.Core.Workspace;
using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Desktop.Dashboard;
using MS3DPRINT.Manager.Desktop;

namespace MS3DPRINT.Manager.Core.Tests.Mobile;

public sealed class MobileTaskChangeTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "mobile-task-" + Guid.NewGuid());
    private TaskStore Store => new(new WorkspaceMetadataPaths(root));
    private MobileTaskChange Change(WorkTask task, string title = "Modifiée depuis le téléphone") =>
        new(Guid.NewGuid(), MobileTaskWorkspace.GetOrCreate(root), task.Id, task.UpdatedAt, title, "Note mobile", task.DueDate,
            task.Priority, task.IsCompleted, task.ProjectId, task.ClientId, task.List, task.Steps);

    [Fact]
    public void A_mobile_edit_is_applied_and_a_duplicate_does_not_change_the_version()
    {
        var task = Store.Create(WorkTask.New("Avant", 8));
        var change = Change(task);
        var processor = new MobileTaskProcessor(root);
        Assert.Equal("Applied", processor.Apply(change).Status);
        var saved = Store.Find(task.Id)!;
        Assert.Equal(change.Title, saved.Title);
        Assert.Equal(8, saved.Order);
        Assert.Equal(task.CreatedAt, saved.CreatedAt);
        Assert.Equal("Applied", new MobileTaskProcessor(root).Apply(change).Status);
        Assert.Equal(saved.UpdatedAt, Store.Find(task.Id)!.UpdatedAt);
    }

    [Fact]
    public void A_task_changed_on_the_pc_is_not_overwritten()
    {
        var task = Store.Create(WorkTask.New("Avant", 0));
        var change = Change(task);
        var pc = Store.Update(task with { Notes = "Note PC plus récente" });
        var result = new MobileTaskProcessor(root).Apply(change);
        Assert.Equal("Conflict", result.Status);
        Assert.Equal(pc, Store.Find(task.Id));
    }

    [Fact]
    public void A_retry_after_a_crash_between_task_write_and_receipt_recognizes_the_achieved_state()
    {
        var task = Store.Create(WorkTask.New("Avant", 0));
        var change = Change(task);
        var written = Store.Update(task with { Title = change.Title, Notes = change.Notes });
        Assert.Equal("Applied", new MobileTaskProcessor(root).Apply(change).Status);
        Assert.Equal(written.UpdatedAt, Store.Find(task.Id)!.UpdatedAt);
    }

    [Fact]
    public void The_phone_can_create_a_task_once_and_complete_its_steps()
    {
        var task = WorkTask.New("Préparer le colis", 0) with { Steps = [new(Guid.NewGuid(), "Emballer", true)] };
        var change = Change(task, task.Title) with { ExpectedVersion = null, IsCompleted = true };
        var processor = new MobileTaskProcessor(root);
        Assert.Equal("Applied", processor.Apply(change).Status);
        Assert.Equal("Applied", processor.Apply(change).Status);
        var created = Assert.Single(Store.LoadAll());
        Assert.True(created.IsCompleted);
        Assert.True(Assert.Single(created.Steps!).IsCompleted);
    }

    [Fact]
    public void A_change_from_another_workshop_is_rejected_without_writing_a_task()
    {
        var change = Change(WorkTask.New("Autre atelier", 0)) with { WorkspaceId = Guid.NewGuid(), ExpectedVersion = null };
        Assert.Equal("Rejected", new MobileTaskProcessor(root).Apply(change).Status);
        Assert.Empty(Store.LoadAll());
    }

    [Fact]
    public void Processing_the_exchange_exports_the_receipt_and_keeps_a_private_replay_record()
    {
        var task = Store.Create(WorkTask.New("Avant", 0));
        var change = Change(task);
        var folder = MobileInbox.FolderFor(root);
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, MobileTaskProtocol.ChangeFile(change.Id)), MobileTaskProtocol.Serialize(change));
        var results = new MobileTaskProcessor(root).Process();
        Assert.Equal("Applied", Assert.Single(results).Status);
        var receipt = MobileTaskProtocol.ParseReceipt(File.ReadAllBytes(Path.Combine(folder, MobileTaskProtocol.ReceiptFile(change.Id))));
        Assert.Equal(MobileTaskProtocol.Hash(change), receipt.CommandHash);
        Assert.Empty(Directory.GetFiles(folder, "modification-tache-*.json"));
        Assert.Equal(receipt, new MobileTaskProcessor(root).Apply(change));
    }

    [Fact]
    public void Reusing_a_command_id_with_different_contents_does_not_modify_the_task()
    {
        var task = Store.Create(WorkTask.New("Avant", 0));
        var change = Change(task);
        var processor = new MobileTaskProcessor(root);
        processor.Apply(change);
        var saved = Store.Find(task.Id)!;
        var savedBytes = File.ReadAllBytes(Path.Combine(root, ".ms3dprint-manager", "tasks", task.Id + ".json"));
        Assert.Throws<InvalidDataException>(() => processor.Apply(change with { Title = "Autre contenu" }));
        Assert.Equal(saved.UpdatedAt, Store.Find(task.Id)!.UpdatedAt);
        Assert.Equal(savedBytes, File.ReadAllBytes(Path.Combine(root, ".ms3dprint-manager", "tasks", task.Id + ".json")));
    }

    [Fact]
    public void Invalid_exchange_files_do_not_starve_a_valid_change_after_the_first_100_files()
    {
        var folder = MobileInbox.FolderFor(root);
        Directory.CreateDirectory(folder);
        for (var i = 0; i < 100; i++) File.WriteAllText(Path.Combine(folder, $"modification-tache-{i:D32}.json"), "{ incomplet");
        var change = Change(WorkTask.New("Nouvelle", 0)) with { Id = Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff"), ExpectedVersion = null };
        File.WriteAllBytes(Path.Combine(folder, MobileTaskProtocol.ChangeFile(change.Id)), MobileTaskProtocol.Serialize(change));
        Assert.Equal("Applied", Assert.Single(new MobileTaskProcessor(root).Process()).Status);
    }

    [Fact]
    public void A_legacy_project_checklist_can_be_edited_before_the_pc_tasks_page_was_opened()
    {
        new WorkspaceClientCreator().CreateProfessional(root, "Client test", "TEST");
        var client = Assert.Single(new WorkspaceClientReader().Load(root));
        new WorkspaceProjectCreator().CreateTracked(root, client, 2026, "Projet test");
        var project = Assert.Single(new WorkspaceProjectReader().Load(root)).Profile!;
        var legacy = new ProjectTask(Guid.NewGuid(), "Ancienne tâche");
        new ProjectProfileStore(new WorkspaceMetadataPaths(root)).Update(project with { Tasks = [legacy] }, project.UpdatedAt);
        var published = Assert.Single(MobileSnapshotPublisher.Build(root, DateTimeOffset.Now).Tasks!);
        var change = new MobileTaskChange(Guid.NewGuid(), MobileTaskWorkspace.GetOrCreate(root), legacy.Id, published.UpdatedAt,
            "Tâche modifiée", null, null, ProjectPriority.None, false, project.Id, project.ClientId);
        var folder = MobileInbox.FolderFor(root);
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, MobileTaskProtocol.ChangeFile(change.Id)), MobileTaskProtocol.Serialize(change));
        Assert.Equal("Applied", Assert.Single(new MobileTaskProcessor(root).Process()).Status);
        Assert.Equal("Tâche modifiée", Store.Find(legacy.Id)!.Title);
    }

    [Fact]
    public void An_unreadable_existing_task_does_not_block_an_independent_change()
    {
        var blocked = Change(WorkTask.New("Illisible", 0)) with { Id = Guid.Parse("00000000-0000-0000-0000-000000000001"), ExpectedVersion = null };
        var tasks = Path.Combine(root, ".ms3dprint-manager", "tasks");
        Directory.CreateDirectory(tasks);
        File.WriteAllText(Path.Combine(tasks, blocked.TaskId + ".json"), "{ incomplet");
        var valid = Change(WorkTask.New("Valide", 0)) with { Id = Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff"), ExpectedVersion = null };
        var folder = MobileInbox.FolderFor(root);
        Directory.CreateDirectory(folder);
        foreach (var command in new[] { blocked, valid })
            File.WriteAllBytes(Path.Combine(folder, MobileTaskProtocol.ChangeFile(command.Id)), MobileTaskProtocol.Serialize(command));
        Assert.Equal("Applied", Assert.Single(new MobileTaskProcessor(root).Process()).Status);
        Assert.Equal("{ incomplet", File.ReadAllText(Path.Combine(tasks, blocked.TaskId + ".json")));
    }

    public void Dispose() { if (Directory.Exists(root)) Directory.Delete(root, true); }
}
