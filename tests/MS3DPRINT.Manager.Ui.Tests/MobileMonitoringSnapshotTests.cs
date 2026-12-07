using MS3DPRINT.Manager.Core.Mobile;
using MS3DPRINT.Manager.Core.Tasks;
using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Workspace;
using MS3DPRINT.Manager.Ui.Platform;

namespace MS3DPRINT.Manager.Ui.Tests;

public sealed class MobileMonitoringSnapshotTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("mobile-monitoring-").FullName;

    [Fact]
    public async Task Publication_preserves_monitor_observation_and_applies_phone_tasks()
    {
        var observed = DateTimeOffset.UtcNow.AddMinutes(-11);
        var workspaceId = MobileTaskWorkspace.GetOrCreate(_root);
        var change = new MobileTaskChange(Guid.NewGuid(), workspaceId, Guid.NewGuid(), null,
            "Tâche du téléphone", null, null, ProjectPriority.None, false);
        var folder = MobileInbox.FolderFor(_root);
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, MobileTaskProtocol.ChangeFile(change.Id)), MobileTaskProtocol.Serialize(change));
        using var publisher = new MobilePublisher(new Notifications(), capturePrinters: root =>
        {
            Assert.Equal(_root, root);
            IReadOnlyList<SnapshotPrinter> printers = [new(Guid.NewGuid(), "A1 test", "A1", "Offline", observed, null,
                [new("HMS_TEST", "Grave", "Vérifier le filament")])];
            return Task.FromResult(printers);
        });
        await publisher.PublishAsync(_root, force: true);
        Assert.Null(publisher.Error);
        var snapshot = PcSnapshotFile.Read(_root)!;
        Assert.Equal(1, snapshot.MonitoringVersion);
        Assert.Equal(observed, Assert.Single(snapshot.Printers!).ObservedAt);
        Assert.Equal("HMS_TEST", Assert.Single(snapshot.Printers![0].Alerts).Code);
        Assert.Equal("Tâche du téléphone", Assert.Single(snapshot.Tasks!).Title);
        Assert.True(File.Exists(Path.Combine(folder, MobileTaskProtocol.ReceiptFile(change.Id))));
    }

    [Fact]
    public async Task Capture_failure_publishes_other_sections_without_network_error_text()
    {
        using var publisher = new MobilePublisher(new Notifications(), capturePrinters: _ => throw new IOException("SECRET_SENTINEL 192.0.2.3"));
        await publisher.PublishAsync(_root, force: true);
        var snapshot = PcSnapshotFile.Read(_root)!;
        Assert.Equal("ReadError", snapshot.MonitoringProblem);
        Assert.Null(snapshot.Printers);
        Assert.DoesNotContain("SECRET_SENTINEL", System.Text.Encoding.UTF8.GetString(PcSnapshotFile.Serialize(snapshot)));
        Assert.NotNull(publisher.Error);
        Assert.NotNull(snapshot.Tasks);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Disabled_publication_never_captures_or_writes(bool disableSetting)
    {
        if (disableSetting) new MobileSettingsStore(_root).Save(new(false));
        using var publisher = new MobilePublisher(new Notifications(), capturePrinters: _ => throw new Exception("Must not capture"));
        publisher.Enabled = () => disableSetting;
        await publisher.PublishAsync(_root, force: true);
        Assert.Null(PcSnapshotFile.Read(_root));
        Assert.Null(publisher.Error);
    }

    public void Dispose() => Directory.Delete(_root, true);
}
