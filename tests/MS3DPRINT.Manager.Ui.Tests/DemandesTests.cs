using Microsoft.Extensions.DependencyInjection;
using MS3DPRINT.Manager.Services;
using MS3DPRINT.Manager.Ui.Pages;
using MS3DPRINT.Manager.Ui.Platform;

namespace MS3DPRINT.Manager.Ui.Tests;

public sealed class DemandesTests : BunitContext, IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "manager-demandes-" + Guid.NewGuid());
    private readonly QuoteInbox inbox;

    public DemandesTests()
    {
        inbox = new QuoteInbox(root, bytes => bytes, bytes => bytes);
        Services.AddSingleton(inbox);
        Services.AddSingleton<IDesktop>(new FileBrowserTests.FakeDesktop());
        Services.AddScoped<Dialogs>();
        JSInterop.Mode = JSRuntimeMode.Loose;
        for (var i = 0; i < 53; i++)
        {
            var quote = new QuoteInbox.Quote($"MS3-{i:D3}", 1700000000 + i, "Impression", $"Client {i:D3}",
                "client@example.invalid", "", "Une pièce", "", "nouveau", "Répondre", 0, "", 1, []);
            inbox.Current.Items.Add(quote.Ref, new(quote, []));
        }
    }

    [Fact]
    public void SearchFindsRequestAndEmptyResultCanBeReset()
    {
        var page = Render<Demandes>();
        page.Find("input[type=search]").Input("MS3-052");
        Assert.Single(page.FindAll("table tbody tr"));
        Assert.Contains("Client 052", page.Find("table").TextContent);
        page.Find("input[type=search]").Input("introuvable");
        Assert.Contains("Aucune demande trouvée", page.Markup);
        page.FindAll("button").Single(x => x.TextContent.Contains("Effacer les filtres")).Click();
        Assert.Equal(50, page.FindAll("table tbody tr").Count);
    }

    [Fact]
    public void PaginationKeepsAllRequestsReachable()
    {
        var page = Render<Demandes>();
        Assert.Equal(50, page.FindAll("table tbody tr").Count);
        page.FindAll("button").First(x => x.TextContent.Contains("Suivant")).Click();
        Assert.Equal(3, page.FindAll("table tbody tr").Count);
        Assert.Contains("Client 000", page.Find("table").TextContent);
    }

    [Fact]
    public async Task ReturningToListKeepsDraftWhenDiscardIsCancelled()
    {
        var page = Render<Demandes>();
        page.Find("table tbody button").Click();
        page.Find("textarea[aria-label='Note au journal']").Input("À conserver");
        var click = page.Find("button[aria-label='Retour aux demandes']").ClickAsync(new());
        page.WaitForAssertion(() => Assert.NotNull(Services.GetRequiredService<Dialogs>().Current));
        Services.GetRequiredService<Dialogs>().Answer(false);
        await click;
        Assert.Equal("À conserver", page.Find("textarea[aria-label='Note au journal']").GetAttribute("value")
            ?? page.Find("textarea[aria-label='Note au journal']").TextContent);
    }

    [Fact]
    public void ChoosingMailRequestDoesNotPersistUntilConfirmed()
    {
        inbox.Current.Mail.Add(new("reply", null, "client@example.invalid", "Question", "Bonjour", DateTimeOffset.Now, "received"));
        var page = Render<Demandes>();
        page.Find("select[aria-label='Demande à rattacher']").Change("MS3-001");
        Assert.Null(inbox.Current.Mail.Single().Ref);
        Assert.False(page.Find("button[data-attach-mail]").HasAttribute("disabled"));
    }

    [Fact]
    public void TodayFilterUsesPendingStatusAndDueDate()
    {
        inbox.Current.Items.Clear();
        var tomorrow = new DateTimeOffset(DateTime.Today.AddDays(1)).ToUnixTimeSeconds();
        var today = new DateTimeOffset(DateTime.Today).ToUnixTimeSeconds();
        foreach (var (reference, due, nextDue, status) in new[]
        {
            ("MS3-POSTPONED", today, tomorrow, "devis_envoye"),
            ("MS3-ADVANCED", tomorrow, today, "devis_envoye"),
            ("MS3-WON", today, 0L, "gagne")
        })
        {
            var quote = new QuoteInbox.Quote(reference, today, "Impression", reference, "client@example.invalid", "", "", "",
                "devis_envoye", "Relancer", due, "", 1, []);
            inbox.Current.Items.Add(reference, new(quote, [], new("key", new(status, "Relancer", nextDue, "", 1))));
        }
        var page = Render<Demandes>();
        page.FindAll(".segmented button")[1].Click();
        Assert.Single(page.FindAll("table tbody tr"));
        Assert.Contains("MS3-ADVANCED", page.Find("table").TextContent);
    }

    [Fact]
    public async Task ServerChangePreservesUnsavedNoteAndBlocksStaleSave()
    {
        var page = Render<Demandes>();
        page.Find("table tbody button").Click();
        page.Find("textarea[aria-label='Note au journal']").Input("Ne pas perdre cette note");
        var old = inbox.Current.Items["MS3-052"];
        inbox.Current.Items[old.Data.Ref] = old with { Data = old.Data with { StageVersion = 2, Status = "a_chiffrer" } };
        PersistState();
        await page.InvokeAsync(() => inbox.EditAsync(old.Data.Ref, "Événement distant", null, null, null, null));
        Assert.Contains("Ne pas perdre cette note", page.Markup);
        Assert.Contains("Cette demande a changé", page.Markup);
        Assert.True(page.FindAll("button").Single(x => x.TextContent.Contains("Enregistrer le suivi")).HasAttribute("disabled"));
    }

    [Fact]
    public async Task OfferDraftIsProtectedWhenReturningToList()
    {
        var old = inbox.Current.Items["MS3-052"];
        inbox.Current.Items[old.Data.Ref] = old with { Data = old.Data with { Status = "devis_envoye" } };
        var page = Render<Demandes>();
        page.Find("table tbody button").Click();
        page.Find("input[type=url]").Input("https://example.invalid/acompte");
        var click = page.Find("button[aria-label='Retour aux demandes']").ClickAsync(new());
        page.WaitForAssertion(() => Assert.NotNull(Services.GetRequiredService<Dialogs>().Current));
        Services.GetRequiredService<Dialogs>().Answer(false);
        await click;
        Assert.Equal("https://example.invalid/acompte", page.Find("input[type=url]").GetAttribute("value"));
    }

    [Fact]
    public async Task SavingFollowupKeepsEmailDraftAndPersistsNoteOffline()
    {
        PersistState();
        File.WriteAllText(Path.Combine(root, "demandes-messagerie"),
            "{\"address\":\"atelier@example.invalid\",\"password\":\"fictif\",\"read_replies\":false}");
        var page = Render<Demandes>();
        page.Find("table tbody button").Click();
        page.Find("textarea[rows='8']").Input("Brouillon à conserver");
        page.Find("textarea[aria-label='Note au journal']").Input("Note enregistrée");
        page.Find("input[type=date]").Change(DateTime.Today.ToString("yyyy-MM-dd"));
        await page.FindAll("button").Single(x => x.TextContent.Contains("Enregistrer le suivi")).ClickAsync(new());
        Assert.Contains("Brouillon à conserver", page.Markup);
        Assert.Contains(inbox.Current.Items["MS3-052"].Journal, entry => entry.Text == "Note enregistrée");
        Assert.Contains("prochaine connexion", page.Markup);
    }

    [Fact]
    public async Task MissingFollowupDateFocusesTheInvalidField()
    {
        var page = Render<Demandes>();
        page.Find("table tbody button").Click();
        await page.FindAll("button").Single(x => x.TextContent.Contains("Enregistrer le suivi")).ClickAsync(new());
        Assert.Equal("true", page.Find("input[type=date]").GetAttribute("aria-invalid"));
        Assert.Equal("demandes-save-error", page.Find("input[type=date]").GetAttribute("aria-describedby"));
        Assert.Contains(JSInterop.Invocations, call => call.Identifier == "ms3d.focus");
    }

    private void PersistState()
    {
        Directory.CreateDirectory(root);
        File.WriteAllBytes(Path.Combine(root, "demandes.json"), System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(inbox.Current,
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web) { PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.SnakeCaseLower }));
    }

    void IDisposable.Dispose()
    {
        base.Dispose();
        inbox.Dispose();
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }
}
