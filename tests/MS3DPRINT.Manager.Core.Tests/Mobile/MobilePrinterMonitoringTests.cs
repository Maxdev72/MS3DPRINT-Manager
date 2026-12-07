using System.Text.Json;
using MS3DPRINT.Manager.Core.Mobile;
using MS3DPRINT.Manager.Core.Printers;

namespace MS3DPRINT.Manager.Core.Tests.Mobile;

public sealed class MobilePrinterMonitoringTests
{
    private static PcSnapshot Snapshot() => new(DateTimeOffset.UtcNow, "Atelier fictif", [], [], new(2026, 0, 0, 0, [], 0, [], 0), []);

    [Fact]
    public void Publishing_again_does_not_make_an_old_observation_recent()
    {
        var now = DateTimeOffset.UtcNow;
        Assert.Equal("Stale", MobilePrinterFreshness.Evaluate(now.AddMinutes(-11), now));
        Assert.Equal("Recent", MobilePrinterFreshness.Evaluate(now.AddMinutes(-10), now));
        Assert.Equal("ClockSkew", MobilePrinterFreshness.Evaluate(now.AddMinutes(3), now));
        Assert.Equal("Unknown", MobilePrinterFreshness.Evaluate(null, now));
    }

    [Fact]
    public void Monitoring_is_optional_and_round_trips_observations_and_alerts()
    {
        var legacy = PcSnapshotFile.Parse("""{"GeneratedAt":"2026-12-05T12:00:00Z","WorkshopName":"Ancien PC","Clients":[],"Projects":[],"Activity":{"Year":2026,"Total":0,"Goods":0,"Services":0,"Months":[],"PurchasesTotal":0,"Thresholds":[],"PendingFromPhone":0},"Suppliers":[],"Version":1}"""u8);
        Assert.Equal(0, legacy.MonitoringVersion);
        Assert.Null(legacy.Printers);
        var observed = DateTimeOffset.UtcNow.AddMinutes(-12);
        var status = new BambuStatus("PAUSE", 42, 18, 12, 100, "Pièce test", 210, 210, 60, 60, null, [new(1, 2)], []);
        var snapshot = Snapshot() with { MonitoringVersion = 1, Printers = [new(Guid.NewGuid(), "Atelier A1", "A1", "Offline", observed, status, [new("HMS_TEST", "Grave", "Vérifier le filament")])] };
        var parsed = PcSnapshotFile.Parse(PcSnapshotFile.Serialize(snapshot));
        var printer = Assert.Single(parsed.Printers!);
        Assert.Equal(observed, printer.ObservedAt);
        Assert.Equal(42, printer.Status!.Percent);
        Assert.Equal("Offline", printer.ConnectionState);
        Assert.Equal("Vérifier le filament", Assert.Single(printer.Alerts).Message);
        using var json = JsonDocument.Parse(PcSnapshotFile.Serialize(snapshot));
        Assert.False(json.RootElement.GetProperty("Printers")[0].TryGetProperty("Connection", out _));
        Assert.Equal(1, parsed.Version);
    }

    [Theory]
    [InlineData("[null]")]
    [InlineData("[{\"Id\":\"11111111-1111-1111-1111-111111111111\",\"Name\":\"A1\",\"Model\":\"A1\",\"ConnectionState\":\"Online\",\"Alerts\":null}]")]
    public void Damaged_monitoring_data_is_rejected_before_it_replaces_the_phone_cache(string printers)
    {
        var json = System.Text.Encoding.UTF8.GetString(PcSnapshotFile.Serialize(Snapshot()));
        var node = System.Text.Json.Nodes.JsonNode.Parse(json)!;
        node["MonitoringVersion"] = 1;
        node["Printers"] = System.Text.Json.Nodes.JsonNode.Parse(printers);
        Assert.Throws<JsonException>(() => PcSnapshotFile.Parse(System.Text.Encoding.UTF8.GetBytes(node.ToJsonString())));
    }
}
