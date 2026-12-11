using Microsoft.Extensions.DependencyInjection;
using MS3DPRINT.Manager.Core.Printers;
using MS3DPRINT.Manager.Desktop.Printers;
using MS3DPRINT.Manager.Ui.Components.Printers;

namespace MS3DPRINT.Manager.Ui.Tests;

/// <summary>The rules of the Surveillance cards (design v1.0.51), on cards rendered without a printer.</summary>
public sealed class PrinterCardTests : BunitContext
{
    public PrinterCardTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<CameraHub>();
    }

    private static WatchedPrinter Printer(BambuStatus? status, string? offline = null) =>
        new(new PrinterProfile(Guid.NewGuid(), "Bambu Lab", "H2D", "Bambu Lab H2D", 0.4m, "", true, DateTimeOffset.Now, DateTimeOffset.Now),
            new PrinterConnection("192.168.1.50", "SERIAL", "CODE")) { Status = status, Offline = offline };

    private static BambuStatus Running(int percent = 35) => new("RUNNING", percent, 554, 63, 122, "Pièce interne", 220, 220, 55, 55, 30,
        [new BambuAlert(0x0C000300, 0x00020001)], [new BambuTray("PLA", "FF8800"), new BambuTray("PETG", "FFFFFF")]);

    private IRenderedComponent<PrinterCard> Card(WatchedPrinter printer, bool compact = false) =>
        Render<PrinterCard>(p => p.Add(c => c.W, printer).Add(c => c.Compact, compact).Add(c => c.Preview, true));

    [Fact]
    public void Printing_shows_the_thin_line_with_its_dot_and_the_three_facts()
    {
        var card = Card(Printer(Running()));

        Assert.Contains("35", card.Find(".pcard-percent").TextContent);
        Assert.Contains("width:35%", card.Find(".pcard-fill").GetAttribute("style"));
        Assert.NotNull(card.Find(".pcard-dot"));
        Assert.Empty(card.FindAll(".pcard-check"));
        Assert.Equal(3, card.FindAll(".pcard-facts .ptile").Count);
        Assert.Empty(card.FindAll(".pcard-state"));
        Assert.Contains("1 alerte", card.Find("button.pbadge").TextContent);
    }

    [Fact]
    public void Done_and_offline_keep_every_part_of_the_card_so_all_cards_have_the_same_size()
    {
        var printing = Card(Printer(Running()));
        var done = Card(Printer(Running(100) with { State = "FINISH" }));
        var offline = Card(Printer(null, "Connexion perdue, nouvelle tentative…"));

        foreach (var card in new[] { done, offline })
        {
            Assert.NotNull(card.Find(".pcard-state"));
            Assert.Equal(3, card.FindAll(".pcard-facts .ptile").Count);
            Assert.Equal(printing.FindAll(".pcard-details .ptile").Count, card.FindAll(".pcard-details .ptile").Count);
            Assert.NotNull(card.Find(".pcard-progress"));
        }
        Assert.NotNull(done.Find(".pcard-check"));
        Assert.Contains("Impression terminée", done.Find(".pcard-state").TextContent);
        Assert.Contains("Hors ligne", offline.Find(".pcard-state").TextContent);
        Assert.Contains("opacity:0", offline.Find(".pcard-progress").GetAttribute("style"));
    }

    [Fact]
    public void Compact_keeps_the_camera_and_the_essentials_without_temperatures_or_ams()
    {
        var card = Card(Printer(Running()), compact: true);

        Assert.NotNull(card.Find(".pcard-camera"));
        Assert.NotNull(card.Find(".pcard-full"));
        Assert.Equal(3, card.FindAll(".pcard-facts .ptile").Count);
        Assert.Empty(card.FindAll(".pcard-details"));
    }

    [Fact]
    public void Two_nozzles_show_both_figures_and_a_tray_colour_is_only_hexadecimal()
    {
        var status = Running() with { SecondNozzle = 26, Trays = [new BambuTray("PLA", "red;x")] };
        var card = Card(Printer(status));

        Assert.Contains("Buses D · G", card.Markup);
        Assert.Contains("background:#808080", card.Find(".pcard-tray i").GetAttribute("style"));
    }

    [Theory]
    [InlineData(0, "aujourd’hui")]
    [InlineData(1, "demain")]
    public void Finish_day_reads_naturally(int days, string expected)
    {
        var now = new DateTime(2026, 12, 1, 10, 0, 0);
        Assert.Equal(expected, PrinterCard.FinishDay(now.AddDays(days), now));
    }

    [Fact]
    public void Alerts_panel_closes_with_escape()
    {
        var card = Card(Printer(Running()));
        card.Find("button.pbadge").Click();
        Assert.Equal("true", card.Find("button.pbadge").GetAttribute("aria-expanded"));
        card.Find(".pcard-alerts").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Escape" });
        Assert.Empty(card.FindAll(".pcard-alerts"));
    }

    [Fact]
    public void A_paused_or_failed_machine_lights_up_with_its_reason_on_the_image()
    {
        var paused = Card(Printer(Running() with { State = "PAUSE", Alerts = [] }));
        var failed = Card(Printer(Running() with { State = "FAILED" }));
        var printing = Card(Printer(Running()));
        var offline = Card(Printer(Running() with { State = "PAUSE" }, "Injoignable"));

        Assert.Contains("stop", paused.Find("article").ClassList);
        Assert.Contains("En pause", paused.Find(".pcard-stop").TextContent);
        Assert.Contains("Arrêtée sur erreur", failed.Find(".pcard-stop").TextContent);
        Assert.Contains("·", failed.Find(".pcard-stop").TextContent); // the alert says why
        Assert.Empty(printing.FindAll(".pcard-stop"));
        Assert.DoesNotContain("stop", offline.Find("article").ClassList);
    }

    [Fact]
    public void Counters_name_pauses_alerts_connecting_printers_and_the_next_end()
    {
        var now = new DateTime(2026, 12, 2, 14, 0, 0);
        var paused = Running() with { State = "PAUSE", RemainingMinutes = 30 };
        var printers = new[] { Printer(Running()), Printer(paused), Printer(null, "Injoignable"), Printer(null) };
        var c = SurveillanceBoard.Counters(printers, now).ToDictionary(x => x.Title);
        Assert.Equal(("1", "sur 4 imprimantes"), (c["En impression"].Value, c["En impression"].Note));
        Assert.Equal(("1", "Bambu Lab H2D", "stop warn"), (c["En pause"].Value, c["En pause"].Note, c["En pause"].Tone));
        Assert.False(c.ContainsKey("En erreur"));
        Assert.Equal(("2", "danger"), (c["Alertes"].Value, c["Alertes"].Tone));
        Assert.Equal(("1", "1 en connexion", "warn"), (c["Hors ligne"].Value, c["Hors ligne"].Note, c["Hors ligne"].Tone));
        Assert.Equal(("14:30", "aujourd’hui · Bambu Lab H2D"), (c["Prochaine fin"].Value, c["Prochaine fin"].Note));
        var calm = SurveillanceBoard.Counters([Printer(new BambuStatus("IDLE", null, null, null, null, null, 0, 0, 0, 0, 0, [], []))], now).ToDictionary(x => x.Title);
        Assert.Equal(("0", "Aucune alerte", ""), (calm["Alertes"].Value, calm["Alertes"].Note, calm["Alertes"].Tone));
        Assert.Equal("Toutes répondent", calm["Hors ligne"].Note);
    }
}
