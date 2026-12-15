using MS3DPRINT.Manager.Core.Printers;
using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Tasks;
using MS3DPRINT.Manager.Desktop.Printers;
using MS3DPRINT.Manager.Services;
using MS3DPRINT.Manager.Ui.Components.Home;
using MS3DPRINT.Manager.Ui.Platform;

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
    public void Reviews_to_ask_and_to_remind_come_last_and_open_the_filtered_clients()
    {
        var actions = Dashboard.Actions([], [], [], [], 0, 0, Now, reviewsToAsk: 2, reviewsToRemind: 1);

        Assert.Equal(["Demander un avis Google à 2 clients", "Relancer 1 demande d’avis"], actions.Select(a => a.Title));
        Assert.Equal(["clients?avis=demander", "clients?avis=relancer"], actions.Select(a => a.Href));
        Assert.Empty(Dashboard.Actions([], [], [], [], 0, 0, Now));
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

        var stages = Dashboard.Stages([Request("1", "nouveau", 0), Request("2", "devis_envoye", 3), Request("4", "infos_demandees", 3), Request("3", "spam", 0)]);
        Assert.Equal([("nouveau", 1, true), ("a_chiffrer", 0, false), ("attente", 2, false)], stages.Select(s => (s.Key, s.Count, s.Attention)));
    }

    [Fact]
    public void A_layout_is_kept_only_whole_inside_the_grid_at_the_sizes_drawn_and_without_overlap()
    {
        Assert.NotNull(Dashboard.Valid(Dashboard.DefaultLayout));
        Assert.All(Dashboard.DefaultLayout, t => Assert.Contains((t.W, t.H), Dashboard.Tiles.Single(x => x.Id == t.Id).Sizes));
        // Two boxes of the same size swapped stay valid, and come back in reading order.
        var swapped = Dashboard.DefaultLayout.Select(t => t.Id switch { "journee" => t with { C = 3 }, "taches" => t with { C = 2 }, _ => t }).ToArray();
        Assert.Equal(Dashboard.Tiles.Select(t => t.Id), Dashboard.Valid(swapped.Reverse().ToArray())!.Select(t => t.Id));

        DashTile[] Change(string id, Func<DashTile, DashTile> change) => Dashboard.DefaultLayout.Select(t => t.Id == id ? change(t) : t).ToArray();
        Assert.Null(Dashboard.Valid(null));
        Assert.Null(Dashboard.Valid(Dashboard.DefaultLayout.Skip(1).ToArray()));                     // a box missing
        Assert.Null(Dashboard.Valid(Change("kpis", t => t with { C = 2 })));                           // over « Maintenant »
        Assert.Null(Dashboard.Valid(Change("recents", t => t with { R = 7 })));                        // past the last band
        Assert.NotNull(Dashboard.Valid(Change("now", t => t with { W = 1 })));                       // a size drawn for it, a free slot left
        Assert.NotNull(Dashboard.Valid(Change("now", t => t with { H = 1 })));                       // one band, wide: drawn for it
        Assert.Null(Dashboard.Valid(Change("now", t => t with { W = 1, H = 1 })));                     // not a size drawn for it (cut)
        Assert.Null(Dashboard.Valid(Change("kpis", t => t with { H = 1 })));                           // nor this one
        Assert.Null(Dashboard.Valid([.. Dashboard.DefaultLayout.Take(7), new DashTile("autre", 3, 6, 1, 1)])); // a box it does not know
    }
}
