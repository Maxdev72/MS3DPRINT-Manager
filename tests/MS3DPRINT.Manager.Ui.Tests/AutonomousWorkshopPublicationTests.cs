using MS3DPRINT.Manager.Core.Mobile;
using MS3DPRINT.Manager.Core.Workshop;
using MS3DPRINT.Manager.Core.Tasks;
using MS3DPRINT.Manager.Ui.Platform;

namespace MS3DPRINT.Manager.Ui.Tests;

public sealed class AutonomousWorkshopPublicationTests
{
    [Fact]
    public async Task A_journal_arriving_before_its_marker_does_not_invent_a_different_workshop_identity()
    {
        var root = Directory.CreateTempSubdirectory("workshop-marker-publish-");
        try
        {
            Directory.CreateDirectory(Path.Combine(root.FullName, WorkshopCodec.JournalDirectory, "changes"));
            using var publisher = new MobilePublisher(new Notifications(), workshopProcessorFactory: workshopRoot => new WorkshopInboxProcessor(workshopRoot, Path.Combine(root.FullName, "private-receipts")));
            await publisher.PublishAsync(root.FullName, force: true);
            Assert.Null(MobileTaskWorkspace.Read(root.FullName));
            Assert.False(File.Exists(Path.Combine(MobileInbox.FolderFor(root.FullName), "etat-pc.json")));
            Assert.NotNull(publisher.Error);
        }
        finally { root.Delete(true); }
    }

    [Fact]
    public async Task Autonomous_changes_are_integrated_and_no_snapshot_is_written()
    {
        var root = Directory.CreateTempSubdirectory("workshop-publish-");
        try
        {
            var workspace = MobileTaskWorkspace.GetOrCreate(root.FullName);
            var task = WorkTask.New("Tâche autonome", 0);
            var change = new WorkshopChange(Guid.NewGuid(), workspace, WorkshopEntityKind.Task, task.Id, null, WorkshopCodec.Value(task), DateTimeOffset.UtcNow);
            var path = Path.Combine(root.FullName, WorkshopCodec.ChangePath(change.Id).Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllBytes(path, WorkshopCodec.Serialize(change));
            using var publisher = new MobilePublisher(new Notifications(), workshopProcessorFactory: workshopRoot => new WorkshopInboxProcessor(workshopRoot, Path.Combine(root.FullName, "private-receipts")));
            await publisher.PublishAsync(root.FullName, force: true);
            Assert.Null(publisher.Error);
            Assert.False(File.Exists(Path.Combine(MobileInbox.FolderFor(root.FullName), "etat-pc.json")));
            Assert.Equal(task.Id, Assert.Single(new TaskStore(new MS3DPRINT.Manager.Core.Workspace.WorkspaceMetadataPaths(root.FullName)).LoadAll()).Id);
            var receipt = Path.Combine(root.FullName, WorkshopCodec.ReceiptPath(change.Id).Replace('/', Path.DirectorySeparatorChar));
            Assert.True(File.Exists(receipt));
        }
        finally { root.Delete(true); }
    }
}
