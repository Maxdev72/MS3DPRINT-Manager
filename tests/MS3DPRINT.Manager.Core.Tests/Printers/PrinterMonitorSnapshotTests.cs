using System.Text.Json;
using MS3DPRINT.Manager.Core.Printers;
using MS3DPRINT.Manager.Desktop.Printers;

namespace MS3DPRINT.Manager.Core.Tests.Printers;

public sealed class PrinterMonitorSnapshotTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }
    private static PrinterProfile Printer(string name = "A1 test") => new(Guid.NewGuid(), "Bambu", "A1", name, 0, "", true, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);
    private static BambuStatus Status(string state = "RUNNING") => new(state, 42, 18, 12, 100, "Pièce test", 210, 210, 60, 60, null, [new(1, 2)], []);

    [Fact]
    public void Offline_preserves_the_true_observation_without_exporting_connection_secrets()
    {
        var clock = new Clock();
        using var monitor = new PrinterMonitor(clock, _ => new("192.0.2.3", "SERIAL_SENTINEL", "SECRET_SENTINEL"), (_, _, _, _) => Task.CompletedTask);
        var root = Path.GetFullPath("test-monitor-workshop");
        var printer = Printer();
        monitor.ApplyProfiles(root, [printer]);
        var watched = Assert.Single(monitor.Printers);
        Assert.Equal("Connecting", Assert.Single(monitor.CaptureMobileSnapshot(root)).ConnectionState);
        monitor.Update(watched, Status(), null);
        var observed = clock.Now;
        clock.Now = clock.Now.AddMinutes(15);
        monitor.Update(watched, null, "192.0.2.3 SECRET_SENTINEL connection failed");
        var captured = Assert.Single(monitor.CaptureMobileSnapshot(root));
        Assert.Equal("Offline", captured.ConnectionState);
        Assert.Equal(observed, captured.ObservedAt);
        Assert.Equal(42, captured.Status!.Percent);
        Assert.Null(watched.Status); // Existing Windows cards retain their offline behavior.
        var json = JsonSerializer.Serialize(captured);
        Assert.DoesNotContain("SECRET_SENTINEL", json);
        Assert.DoesNotContain("SERIAL_SENTINEL", json);
        Assert.DoesNotContain("192.0.2.3", json);
        Assert.NotEmpty(captured.Alerts);
    }

    [Fact]
    public void Unconfigured_active_printers_are_visible_and_obsolete_callbacks_are_ignored()
    {
        var connected = true;
        using var monitor = new PrinterMonitor(TimeProvider.System, _ => connected ? new("192.0.2.3", "test", "secret") : null, (_, _, _, _) => Task.CompletedTask);
        var root = Path.GetFullPath("test-monitor-workshop");
        var printer = Printer();
        monitor.ApplyProfiles(root, [printer]);
        var old = Assert.Single(monitor.Printers);
        monitor.Update(old, Status(), null);
        connected = false;
        monitor.ApplyProfiles(root, [printer, Printer("Inactive") with { IsActive = false }]);
        monitor.Update(old, Status("FAILED"), null);
        var captured = Assert.Single(monitor.CaptureMobileSnapshot(root));
        Assert.Equal("NotConfigured", captured.ConnectionState);
        Assert.Null(captured.Status);
        connected = true;
        monitor.ApplyProfiles(root, [printer]);
        monitor.Update(old, Status("FAILED"), null);
        Assert.Null(Assert.Single(monitor.CaptureMobileSnapshot(root)).Status);
        Assert.Throws<InvalidOperationException>(() => monitor.CaptureMobileSnapshot(Path.GetFullPath("another-workshop")));
    }

    [Fact]
    public void Switching_workshop_resets_even_an_identical_printer_and_disposal_ignores_callbacks()
    {
        using var monitor = new PrinterMonitor(TimeProvider.System, _ => new("192.0.2.3", "test", "secret"), (_, _, _, _) => Task.CompletedTask);
        var printer = Printer();
        var firstRoot = Path.GetFullPath("first-workshop");
        var secondRoot = Path.GetFullPath("second-workshop");
        monitor.ApplyProfiles(firstRoot, [printer]);
        var old = Assert.Single(monitor.Printers);
        monitor.Update(old, Status(), null);
        monitor.ApplyProfiles(secondRoot, [printer]);
        monitor.Update(old, Status("FAILED"), null);
        Assert.Null(Assert.Single(monitor.CaptureMobileSnapshot(secondRoot)).ObservedAt);
        var current = Assert.Single(monitor.Printers);
        monitor.Dispose();
        monitor.Update(current, Status(), null);
        Assert.Empty(monitor.Printers);
    }

    [Fact]
    public void Snapshots_do_not_share_mutable_arrays_and_reconnect_does_not_repeat_old_announcements()
    {
        using var monitor = new PrinterMonitor(TimeProvider.System, _ => new("192.0.2.3", "test", "secret"), (_, _, _, _) => Task.CompletedTask);
        var root = Path.GetFullPath("snapshot-workshop");
        monitor.ApplyProfiles(root, [Printer()]);
        var watched = Assert.Single(monitor.Printers);
        var announcements = new List<string>();
        monitor.Announced += (title, _, _) => announcements.Add(title);
        monitor.Update(watched, Status(), null);
        var captured = Assert.Single(monitor.CaptureMobileSnapshot(root));
        ((BambuAlert[])captured.Status!.Alerts)[0] = new(0, 0);
        Assert.Equal(1, Assert.Single(monitor.CaptureMobileSnapshot(root)).Status!.Alerts[0].Attr);
        monitor.Update(watched, Status("FINISH"), null);
        Assert.Single(announcements);
        monitor.Update(watched, null, "offline");
        monitor.Update(watched, Status("FINISH"), null);
        Assert.Single(announcements);
        Parallel.For(0, 100, i =>
        {
            if (i % 2 == 0) monitor.Update(watched, Status("FINISH"), null);
            else Assert.NotNull(Assert.Single(monitor.CaptureMobileSnapshot(root)).ObservedAt);
        });
    }

    [Fact]
    public async Task An_initial_unreadable_inventory_is_not_published_as_a_healthy_empty_fleet()
    {
        var directory = Directory.CreateTempSubdirectory("monitor-corrupt-inventory-");
        try
        {
            var profiles = Directory.CreateDirectory(Path.Combine(directory.FullName, ".ms3dprint-manager", "printers"));
            File.WriteAllText(Path.Combine(profiles.FullName, Guid.NewGuid() + ".json"), "{interrupted");
            using var monitor = new PrinterMonitor(TimeProvider.System, _ => null, (_, _, _, _) => Task.CompletedTask);
            await monitor.RefreshAsync(directory.FullName);
            Assert.NotNull(monitor.ReadError);
            Assert.Throws<InvalidOperationException>(() => monitor.CaptureMobileSnapshot(directory.FullName));
        }
        finally { directory.Delete(true); }
    }
}
