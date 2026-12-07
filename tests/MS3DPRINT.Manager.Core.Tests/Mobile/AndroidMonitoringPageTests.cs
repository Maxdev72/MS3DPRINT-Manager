using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using MS3DPRINT.Manager.Companion.Pages;
using MS3DPRINT.Manager.Core.Mobile;
using MS3DPRINT.Manager.Core.Tests.Estimates;

namespace MS3DPRINT.Manager.Core.Tests.Mobile;

[Collection("WorkspaceEnvironment")]
public sealed class AndroidMonitoringPageTests
{
    private static PcSnapshot Snapshot(DateTimeOffset observed) => new(DateTimeOffset.UtcNow, "Atelier fictif", [], [], new(2026, 0, 0, 0, [], 0, [], 0), [])
    {
        MonitoringVersion = 1,
        Printers = [new(Guid.NewGuid(), "A1 test", "A1", "Online", observed,
            new("RUNNING", 42, 18, 12, 100, "Pièce test", 210, 210, 60, 60, null, [], []),
            [new("HMS_TEST", "Grave", "Vérifier le filament")])]
    };
    private static string Text(Control control) => string.Join("\n", control.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text));

    [Fact]
    public async Task Screen_shows_progress_temperatures_and_alerts_and_marks_stale_data()
    {
        await using var session = HeadlessUnitTestSession.StartNew(typeof(EstimateTestApplication));
        await session.Dispatch(() =>
        {
            var snapshot = Snapshot(DateTimeOffset.UtcNow.AddMinutes(-11));
            var page = new MonitoringPage(() => snapshot, () => "Nextcloud indisponible", () => Task.FromResult("ok"));
            var window = new Window { Content = page }; window.Show();
            try
            {
                var text = Text(page);
                Assert.Contains("42 %", text);
                Assert.Contains("12 / 100", text);
                Assert.Contains("210", text);
                Assert.Contains("HMS_TEST", text);
                Assert.Contains("Vérifier le filament", text);
                Assert.Contains("Données anciennes", text);
                Assert.Contains("Nextcloud indisponible", text);
                snapshot = snapshot with { Printers = [snapshot.Printers![0] with { ConnectionState = "Offline", Status = null, ObservedAt = null, Alerts = [] }] };
                page.Refresh();
                Assert.Contains("Hors ligne", Text(page));
                Assert.DoesNotContain("42 %", Text(page));
                Assert.Contains("Aucun état reçu", Text(page));
            }
            finally { window.Close(); }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task Old_pc_and_capture_failure_have_distinct_explanations()
    {
        await using var session = HeadlessUnitTestSession.StartNew(typeof(EstimateTestApplication));
        await session.Dispatch(() =>
        {
            var snapshot = Snapshot(DateTimeOffset.UtcNow) with { MonitoringVersion = 0, Printers = null };
            var page = new MonitoringPage(() => snapshot, () => null, () => Task.FromResult("ok"));
            var window = new Window { Content = page }; window.Show();
            try
            {
                Assert.Contains("Mettez Manager à jour sur le PC", Text(page));
                snapshot = snapshot with { MonitoringVersion = 1, MonitoringProblem = "ReadError" };
                page.Refresh();
                Assert.Contains("surveillance du PC est indisponible", Text(page));
                Assert.DoesNotContain("Mettez Manager à jour sur le PC", Text(page));
            }
            finally { window.Close(); }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task Refresh_is_serialized_and_the_timer_stops_when_the_page_is_hidden()
    {
        await using var session = HeadlessUnitTestSession.StartNew(typeof(EstimateTestApplication));
        await session.Dispatch(async () =>
        {
            var pending = new TaskCompletionSource<string>();
            var calls = 0;
            var page = new MonitoringPage(() => Snapshot(DateTimeOffset.UtcNow), () => null, () => { calls++; return pending.Task; });
            var window = new Window { Content = page }; window.Show();
            try
            {
                page.SetActive(true);
                await page.RefreshNowAsync();
                Assert.Equal(1, calls);
                Assert.True(page.IsRefreshScheduled);
                page.SetActive(false);
                Assert.False(page.IsRefreshScheduled);
                pending.SetResult("ok");
                await Task.Delay(20);
                Assert.False(page.IsRefreshScheduled);
                Assert.Equal(1, calls);
            }
            finally { page.SetActive(false); window.Close(); }
            return true;
        }, CancellationToken.None);
    }
}
