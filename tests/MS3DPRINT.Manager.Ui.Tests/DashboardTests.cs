using MS3DPRINT.Manager.Core.Printers;
using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Tasks;
using MS3DPRINT.Manager.Desktop.Printers;
using MS3DPRINT.Manager.Services;
using MS3DPRINT.Manager.Ui.Components.Home;

namespace MS3DPRINT.Manager.Ui.Tests;

public sealed class DashboardTests
{
    private static readonly DateTime Now = new(2026, 12, 13, 17, 47, 0);
    private static readonly DateOnly Today = DateOnly.FromDateTime(Now);

    private static WatchedPrinter Printer(string name, string state, int remaining = 60) =>
        new(new PrinterProfile(Guid.NewGuid(), "Bambu Lab", "X1C", name, 0.4m, "", true, DateTimeOffset.Now, DateTimeOffset.Now), new PrinterConnection("1", "S", "C"))
        { Status = new BambuStatus(state, 40, remaining, 10, 100, "piece", 220, 220, 55, 55, 30, [], []) };

    private static WorkTask Task(string title, DateOnly due) =>
        new(Guid.NewGuid(), title, null, ProjectPriority.Medium, due, null, null, null, 0, DateTimeOffset.Now, DateTimeOffset.Now);

    private static QuoteInbox.LocalQuote Request(string reference, string status, int daysAgo) =>
        new(new QuoteInbox.Quote(reference, new DateTimeOffset(Now.AddDays(-daysAgo)).ToUnixTimeSeconds(), "Lampe", "Lucas M.", "l@example.invalid", "",
            "", "", status, "", 0, "", 1, []), []);

    [Fact]
    public void Now_follows_a_fixed_order_stopped_machine_then_late_task_then_request()
    {
        var paused = Printer("P1S", "PAUSE");
        paused.StoppedAt = Now.AddMinutes(-26);
        var actions = Dashboard.Actions([Printer("H2D", "RUNNING"), paused], [Task("Relancer Mme Durand", Today.AddDays(-2)), Task("Plus tard", Today.AddDays(3))],
            [Request("Q-2", "a_chiffrer", 1), Request("Q-1", "devis_envoye", 9)], [], 0, 2, Now);

        Assert.Equal(["La P1S est en pause depuis 26 min", "Relancer Mme Durand", "Chiffrer « Lampe »", "Compléter 2 fiches client"], actions.Select(a => a.Title));
        Assert.Equal("surveillance", actions[0].Href);
        Assert.Equal("demande arrivée hier · Lucas M.", actions[2].Detail);
    }

    [Fact]
    public void The_day_lists_what_frees_up_today_then_tonight_and_the_week_names_deadlines()
    {
        var day = Dashboard.Day([Printer("H2D", "RUNNING", 57), Printer("H2S", "RUNNING", 19 * 60 + 21), Printer("A1", "RUNNING", 3 * 24 * 60), Printer("P1S", "PAUSE", 30)], [], Now);

        Assert.Equal([("18:44", "L’H2D se libère"), ("nuit", "L’H2S tourne cette nuit")], day.Select(e => (e.Time, e.Title)));
        Assert.Equal("fin demain à 13:08", day[1].Detail);

        var week = Dashboard.Week([], [Task("Commander PETG", Today.AddDays(2)), Task("A", Today.AddDays(4)), Task("B", Today.AddDays(4)), Task("Hors semaine", Today.AddDays(9))], Today);
        Assert.Equal([(Today.AddDays(2), "Commander PETG"), (Today.AddDays(4), "2 tâches")], week.Select(d => (d.Date, d.Lines.Single().Text)));
    }

    [Fact]
    public void Greeting_counts_prints_running_overnight_and_stages_flag_what_waits_for_the_workshop()
    {
        var (hello, sentence) = Dashboard.Greeting([Printer("H2D", "RUNNING", 57), Printer("H2S", "RUNNING", 1200), Printer("P1S", "PAUSE")], 1, Now);
        Assert.Equal(("Bonjour.", "2 impressions tournent, 1 continuera cette nuit."), (hello, sentence));

        var stages = Dashboard.Stages([Request("1", "nouveau", 0), Request("2", "devis_envoye", 3), Request("3", "spam", 0)]);
        Assert.Equal([("nouveau", 1, true), ("infos_demandees", 0, false), ("a_chiffrer", 0, false), ("devis_envoye", 1, false)], stages.Select(s => (s.Key, s.Count, s.Attention)));
    }
}
