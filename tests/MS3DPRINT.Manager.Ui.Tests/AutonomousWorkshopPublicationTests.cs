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
            Assert.Null(PcSnapshotFile.Read(root.FullName));
            Assert.NotNull(publisher.Error);
        }
        finally { root.Delete(true); }
    }

    [Fact]
    public async Task Autonomous_changes_are_integrated_even_when_the_legacy_snapshot_share_is_off()
    {
        var root = Directory.CreateTempSubdirectory("workshop-publish-");
        try
        {
            var workspace = MobileTaskWorkspace.GetOrCreate(root.FullName);
            new MobileSettingsStore(root.FullName).Save(new(false));
            var task = WorkTask.New("Tâche autonome", 0);
            var change = new WorkshopChange(Guid.NewGuid(), workspace, WorkshopEntityKind.Task, task.Id, null, WorkshopCodec.Value(task), DateTimeOffset.UtcNow);
            var path = Path.Combine(root.FullName, WorkshopCodec.ChangePath(change.Id).Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllBytes(path, WorkshopCodec.Serialize(change));
            using var publisher = new MobilePublisher(new Notifications(), workshopProcessorFactory: workshopRoot => new WorkshopInboxProcessor(workshopRoot, Path.Combine(root.FullName, "private-receipts")));
            await publisher.PublishAsync(root.FullName, force: true);
            Assert.Null(publisher.Error);
            Assert.Null(PcSnapshotFile.Read(root.FullName));
            Assert.Equal(task.Id, Assert.Single(new TaskStore(new MS3DPRINT.Manager.Core.Workspace.WorkspaceMetadataPaths(root.FullName)).LoadAll()).Id);
            var receipt = Path.Combine(root.FullName, WorkshopCodec.ReceiptPath(change.Id).Replace('/', Path.DirectorySeparatorChar));
            Assert.True(File.Exists(receipt));
        }
        finally { root.Delete(true); }
    }
}
