using System.Text.Json;
using MS3DPRINT.Manager.Core.Mobile;

namespace MS3DPRINT.Manager.Core.Tests.Mobile;

public sealed class PcSnapshotTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ms3d-mobile2-" + Guid.NewGuid().ToString("N"));
    public PcSnapshotTests() => Directory.CreateDirectory(_root);
    public void Dispose() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }

    private static PcSnapshot Snapshot() => new(new DateTimeOffset(2026, 10, 25, 12, 0, 0, TimeSpan.Zero), "MS3DPRINT",
        [new SnapshotClient("Atelier Martin", "MAR")],
        [new SnapshotProject("MAR-2026-001", "Support caméra", "Atelier Martin", "InProgress", new DateOnly(2026, 11, 3), "High", false, 150m, 60m, 12.5m)],
        new SnapshotActivity(2026, 1234.5m, 200m, 1034.5m, [0, 0, 0, 0, 0, 0, 0, 0, 0, 1234.5m, 0, 0], 80m,
            [new SnapshotThreshold("Plafond micro", 1234.5m, 203100m, "Ok")], 2),
        ["Bambu Lab", "Leroy Merlin"]);

    [Fact]
    public void The_pc_snapshot_round_trips_through_the_exchange_folder_and_is_replaced_atomically()
    {
        Assert.Null(PcSnapshotFile.Read(_root));
        PcSnapshotFile.Write(_root, Snapshot());
        var read = PcSnapshotFile.Read(_root)!;
        Assert.Equal("MS3DPRINT", read.WorkshopName); Assert.Equal(new DateOnly(2026, 11, 3), read.Projects[0].DueDate); Assert.Equal(12, read.Activity.Months.Count);
        Assert.Equal("Ok", read.Activity.Thresholds[0].Level); Assert.Equal(2, read.Activity.PendingFromPhone);
        PcSnapshotFile.Write(_root, Snapshot() with { WorkshopName = "Autre" });
        Assert.Equal("Autre", PcSnapshotFile.Read(_root)!.WorkshopName);
        Assert.Empty(Directory.GetFiles(MobileInbox.FolderFor(_root), "*.tmp"));
    }

    [Fact]
    public void A_snapshot_from_a_newer_version_or_garbage_is_refused()
    {
        Assert.Throws<JsonException>(() => PcSnapshotFile.Parse(JsonSerializer.SerializeToUtf8Bytes(Snapshot() with { Version = 99 })));
        Assert.Throws<JsonException>(() => PcSnapshotFile.Parse("{ nope"u8));
        Assert.Throws<JsonException>(() => PcSnapshotFile.Parse(ReadOnlySpan<byte>.Empty));
    }
}
