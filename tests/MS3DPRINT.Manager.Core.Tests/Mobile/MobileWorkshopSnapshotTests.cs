using MS3DPRINT.Manager.Core.Mobile;
using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Tasks;
using MS3DPRINT.Manager.Core.Workspace;
using MS3DPRINT.Manager.Desktop;
using MS3DPRINT.Manager.Desktop.Dashboard;

namespace MS3DPRINT.Manager.Core.Tests.Mobile;

public sealed class MobileWorkshopSnapshotTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "mobile-workshop-" + Guid.NewGuid());

    [Fact]
    public void Publication_includes_contacts_and_tasks_without_modifying_the_workshop()
    {
        Directory.CreateDirectory(root);
        new WorkspaceClientCreator().CreateProfessional(root, "Atelier Test", "TEST", email: "client@example.invalid", mobile: "0600000000");
        var client = Assert.Single(new WorkspaceClientReader().Load(root));
        new WorkspaceProjectCreator().CreateTracked(root, client, 2026, "Prototype");
        var project = Assert.Single(new WorkspaceProjectReader().Load(root));
        var store = new TaskStore(new WorkspaceMetadataPaths(root));
        var task = WorkTask.New("Préparer le colis", 1) with { ProjectId = project.Profile!.Id, DueDate = new DateOnly(2026, 12, 8), Notes = "Emballage renforcé" };
        store.Create(task);
        store.Create(WorkTask.New("Appeler le fournisseur", 2));
        store.Create(WorkTask.New("Supprimée", 3) with { DeletedAt = DateTimeOffset.UtcNow });

        var snapshot = MobileSnapshotPublisher.Build(root, DateTimeOffset.Now);
        Assert.Equal(1, snapshot.DetailsVersion);
        Assert.Equal("client@example.invalid", Assert.Single(snapshot.Clients).Email);
        Assert.Equal(2, snapshot.Tasks!.Count);
        var published = Assert.Single(snapshot.Tasks.Where(t => t.Id == task.Id));
        Assert.Equal(project.Reference, published.ProjectReference);
        Assert.Equal("Emballage renforcé", published.Notes);
        Assert.Equal(new DateOnly(2026, 12, 8), published.DueDate);
        Assert.Equal(3, store.LoadAll().Count);
        var restored = PcSnapshotFile.Parse(PcSnapshotFile.Serialize(snapshot));
        Assert.Equal(2, restored.Tasks!.Count);
    }

    [Fact]
    public void Agenda_excludes_completed_and_archived_projects_and_tasks()
    {
        var day = new DateOnly(2026, 12, 8);
        var snapshot = new PcSnapshot(DateTimeOffset.Now, "Atelier", [],
            [new("A", "À livrer", "Client", "InProgress", day, "High", false, null, 0, 0),
             new("B", "Terminé", "Client", "Completed", day, "None", false, null, 0, 0),
             new("C", "Archivé", "Client", "Quote", day, "None", true, null, 0, 0)],
            new(2026, 0, 0, 0, [], 0, [], 0), [])
        {
            Tasks = [new(Guid.NewGuid(), "Appeler", null, day, "None", false, null, null, null, null, null),
                     new(Guid.NewGuid(), "Fait", null, day, "None", true, null, null, null, null, null)]
        };
        var agenda = MobileAgenda.Between(snapshot, day, day);
        Assert.Equal(2, agenda.Count);
        Assert.Contains(agenda, item => item.Title == "À livrer");
        Assert.Contains(agenda, item => item.Title == "Appeler");
        Assert.Empty(MobileAgenda.Between(snapshot, day.AddDays(1), day.AddDays(10)));
    }

    [Fact]
    public void Oversized_publication_keeps_the_last_snapshot_that_the_phone_can_read()
    {
        Directory.CreateDirectory(root);
        var snapshot = new PcSnapshot(DateTimeOffset.Now, "Dernier état valide", [], [], new(2026, 0, 0, 0, [], 0, [], 0), []);
        PcSnapshotFile.Write(root, snapshot);
        var oversized = snapshot with { WorkshopName = new string('x', 4 * 1024 * 1024) };
        Assert.Throws<InvalidDataException>(() => PcSnapshotFile.Write(root, oversized));
        Assert.Equal("Dernier état valide", PcSnapshotFile.Read(root)!.WorkshopName);
    }

    public void Dispose() { if (Directory.Exists(root)) Directory.Delete(root, true); }
}
