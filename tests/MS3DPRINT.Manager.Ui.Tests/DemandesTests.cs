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
        Services.AddSingleton<Notifications>();
        JSInterop.Mode = JSRuntimeMode.Loose;
        for (var i = 0; i < 53; i++)
        {
            var quote = new QuoteInbox.Quote($"MS3-{i:D3}", 1700000000 + i, "Impression", $"Client {i:D3}",
                "client@example.invalid", "", "Une pièce", "", "nouveau", "Répondre", 0, "", 1, []);
            inbox.Current.Items.Add(quote.Ref, new(quote, []));
        }
    }

    /// <summary>A box linked in Discussions: Demandes writes through it (no server reached by these tests).</summary>
    private void LinkMailbox()
    {
        var folder = Path.Combine(root, "messagerie");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "comptes"), "[{\"id\":\"b\",\"kind\":\"ionos\",\"address\":\"atelier@example.invalid\",\"password\":\"fictif\"}]");
        inbox.Mailbox = new MailCenter(folder, bytes => bytes, bytes => bytes);
    }

    [Fact]
    public void SearchFindsRequestAndEmptyResultCanBeReset()
    {
        var page = Render<Demandes>();
        page.Find("input[type=search]").Input("MS3-052");
        Assert.Single(page.FindAll(".demandes-row"));
        Assert.Contains("Client 052", page.Find(".demandes-row").TextContent);
        page.Find("input[type=search]").Input("introuvable");
        Assert.Contains("Aucune demande trouvée", page.Markup);
        page.FindAll("button").Single(x => x.TextContent.Contains("Effacer la recherche")).Click();
        Assert.Equal(50, page.FindAll(".demandes-row").Count);
    }

    [Fact]
    public void LongGroupsKeepAllRequestsReachable()
    {
        var page = Render<Demandes>();
        Assert.Equal(50, page.FindAll(".demandes-row").Count);
        page.FindAll("button").Single(x => x.TextContent.Contains("Afficher les 3 suivantes")).Click();
        Assert.Equal(53, page.FindAll(".demandes-row").Count);
        Assert.Contains("Client 000", page.Markup);
    }

    [Fact]
    public async Task ReturningToListKeepsDraftWhenDiscardIsCancelled()
    {
        var page = Render<Demandes>();
        page.Find(".demandes-row").Click();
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
        var todo = page.FindAll(".demandes-group.todo .demandes-row");
        Assert.Single(todo);
        Assert.Contains("MS3-ADVANCED", todo[0].TextContent);
    }

    [Fact]
    public async Task ServerChangePreservesUnsavedNoteAndBlocksStaleSave()
    {
        var page = Render<Demandes>();
        page.Find(".demandes-row").Click();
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
        page.Find("#request-MS3-052").Click();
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
        LinkMailbox();
        var page = Render<Demandes>();
        page.Find(".demandes-row").Click();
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
        page.Find(".demandes-row").Click();
        await page.FindAll("button").Single(x => x.TextContent.Contains("Enregistrer le suivi")).ClickAsync(new());
        Assert.Equal("true", page.Find("input[type=date]").GetAttribute("aria-invalid"));
        Assert.Equal("demandes-save-error", page.Find("input[type=date]").GetAttribute("aria-describedby"));
        Assert.Contains(JSInterop.Invocations, call => call.Identifier == "ms3d.focus");
    }

    [Fact]
    public void EmailTemplateUsesTheStageCurrentlySelected()
    {
        PersistState();
        LinkMailbox();
        var page = Render<Demandes>();
        page.Find(".demandes-row").Click();
        page.Find(".col-side select").Change("devis_envoye");
        page.FindAll("button").Single(x => x.TextContent.Contains("Insérer le modèle")).Click();
        Assert.Contains("Avez-vous pu consulter le devis", page.Find("textarea[rows='8']").GetAttribute("value") ?? "");
        Assert.DoesNotContain("Modifications non enregistrées", page.Find(".col-side").TextContent);
        Assert.Contains("Brouillon non envoyé", page.Markup);
    }

    [Fact]
    public async Task NavigationAndPaginationKeepAKeyboardTarget()
    {
        var page = Render<Demandes>();
        page.Find(".demandes-row").Click();
        Assert.Equal("Client 052", page.Find("h1").TextContent);
        Assert.Contains(JSInterop.Invocations, call => call.Identifier == "ms3d.focus" && Equals(call.Arguments[0], "#demande-heading"));
        await page.Find("button[aria-label='Retour aux demandes']").ClickAsync(new());
        Assert.Contains(JSInterop.Invocations, call => call.Identifier == "ms3d.focus" && Equals(call.Arguments[0], "#request-MS3-052"));
    }

    [Fact]
    public async Task PendingStageStillAllowsANoteWithoutReplacingTheQueue()
    {
        var item = inbox.Current.Items["MS3-052"];
        var pending = new QuoteInbox.Pending("unchanged-key", new("a_chiffrer", "Préparer", 0, "", 1));
        inbox.Current.Items[item.Data.Ref] = item with { Pending = pending };
        PersistState();
        var page = Render<Demandes>();
        page.Find("#request-MS3-052").Click();
        page.Find("textarea[aria-label='Note au journal']").Input("Client rappelé hors ligne");
        await page.FindAll("button").Single(x => x.TextContent.Contains("Ajouter la note")).ClickAsync(new());
        Assert.Equal(pending, inbox.Current.Items[item.Data.Ref].Pending);
        Assert.Contains(inbox.Current.Items[item.Data.Ref].Journal, entry => entry.Text == "Client rappelé hors ligne");
    }

    [Fact]
    public async Task SaveConflictKeepsTheRejectedProposalAndDoesNotAnnounceSuccess()
    {
        var reservation = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        reservation.Start();
        var port = ((System.Net.IPEndPoint)reservation.LocalEndpoint).Port;
        reservation.Stop();
        using var listener = new System.Net.HttpListener();
        var address = $"http://127.0.0.1:{port}";
        listener.Prefixes.Add(address + "/");
        listener.Start();
        var server = Task.Run(async () =>
        {
            while (listener.IsListening)
            {
                System.Net.HttpListenerContext context;
                try { context = await listener.GetContextAsync(); }
                catch (Exception ex) when (ex is System.Net.HttpListenerException or ObjectDisposedException) { break; }
                await context.Request.InputStream.CopyToAsync(Stream.Null);
                var conflict = context.Request.HttpMethod == "POST";
                context.Response.StatusCode = conflict ? 409 : 200;
                context.Response.ContentType = "application/json";
                var json = conflict
                    ? "{\"status\":\"a_chiffrer\",\"next_action\":\"Valeur distante\",\"next_action_at\":0,\"lost_reason\":\"\",\"stage_version\":2}"
                    : "{\"events\":[],\"next\":0,\"more\":false}";
                var bytes = System.Text.Encoding.UTF8.GetBytes(json);
                context.Response.ContentLength64 = bytes.Length;
                await context.Response.OutputStream.WriteAsync(bytes);
                context.Response.Close();
            }
        });
        try
        {
            await inbox.ConfigureAsync(address, new string('a', 64), true);
            inbox.Current.Source = address;
            inbox.Current.LastSync = DateTimeOffset.Now;
            PersistState();
            var page = Render<Demandes>();
            page.Find(".demandes-row").Click();
            page.Find("#demande-action").Input("Ma proposition à conserver");
            page.Find("#demande-action-date").Change(DateTime.Today.ToString("yyyy-MM-dd"));
            await page.FindAll("button").Single(x => x.TextContent.Contains("Enregistrer le suivi")).ClickAsync(new());
            Assert.Equal("Ma proposition à conserver", page.Find("#demande-action").GetAttribute("value"));
            Assert.DoesNotContain("Suivi enregistré.", page.Markup);
            Assert.Contains("saisies", page.Find(".demandes-feedback[role=alert]").TextContent);
        }
        finally { listener.Stop(); await server.WaitAsync(TimeSpan.FromSeconds(30)); }
    }

    [Fact]
    public async Task ReturningToARequestFindsItsPageAfterNewArrivals()
    {
        var page = Render<Demandes>();
        page.Find(".demandes-row").Click();
        var original = inbox.Current.Items["MS3-052"];
        for (var i = 0; i < 60; i++)
        {
            var data = original.Data with { Ref = $"MS3-NEW{i}", CreatedAt = original.Data.CreatedAt + i + 1 };
            inbox.Current.Items.Add(data.Ref, new(data, []));
        }
        await page.Find("button[aria-label='Retour aux demandes']").ClickAsync(new());
        Assert.NotEmpty(page.FindAll("#request-MS3-052"));
    }

    [Fact]
    public void EmailDraftDoesNotMarkTheFollowupAsUnsaved()
    {
        PersistState();
        LinkMailbox();
        var page = Render<Demandes>();
        page.Find(".demandes-row").Click();
        page.Find("textarea[rows='8']").Input("Brouillon indépendant");
        Assert.Contains("Brouillon non envoyé", page.Markup);
        Assert.DoesNotContain("Modifié, à enregistrer", page.Find(".col-side").TextContent);
    }

    [Fact]
    public async Task OneClickLossAsksForTheReasonBeforeSaving()
    {
        var page = Render<Demandes>();
        page.Find(".demandes-row").Click();
        await page.FindAll(".demandes-nextaction button").Single(x => x.TextContent.Contains("Perdue")).ClickAsync(new());
        Assert.Equal("true", page.Find("#demande-reason").GetAttribute("aria-invalid"));
        Assert.Null(inbox.Current.Items["MS3-052"].Pending);
        Assert.Empty(inbox.Current.Items["MS3-052"].Journal);
    }

    [Fact]
    public void ExchangesShowMailsAndNotesInOrder()
    {
        var item = inbox.Current.Items["MS3-052"];
        item.Journal.Add(new(DateTimeOffset.Now.AddHours(-2), "Client rappelé"));
        inbox.Current.Mail.Add(new("m1", "MS3-052", "client@example.invalid", "Ma pièce", "Voici les cotes", DateTimeOffset.Now.AddHours(-3), "received"));
        var page = Render<Demandes>();
        page.Find(".demandes-row").Click();
        var feed = page.FindAll(".demandes-feed > li");
        Assert.Equal(2, feed.Count);
        Assert.Contains("Voici les cotes", feed[0].TextContent);
        Assert.Contains("Client rappelé", feed[1].TextContent);
    }

    [Fact]
    public async Task WaitingMailBecomesARequestFromTheList()
    {
        var workshop = Path.Combine(root, "atelier");
        using var local = new QuoteInbox(Path.Combine(workshop, "data", "quote-inbox"), bytes => bytes, bytes => bytes, workshop);
        Services.AddSingleton(local);
        Directory.CreateDirectory(Path.Combine(workshop, "data", "quote-inbox"));
        var state = new QuoteInbox.State();
        state.Mail.Add(new("m1", null, "jean.martin@example.invalid", "Pièce cassée", "Bonjour, pouvez-vous refaire ce support ?", DateTimeOffset.Now, "received"));
        File.WriteAllBytes(Path.Combine(workshop, "data", "quote-inbox", "demandes.json"), System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(state,
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web) { PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.SnakeCaseLower }));
        await local.SyncAsync();
        var page = Render<Demandes>();
        await page.FindAll("button").Single(x => x.TextContent.Contains("Créer une demande")).ClickAsync(new());
        Assert.Equal("Jean Martin", page.Find("#draft-name").GetAttribute("value"));
        await page.FindAll("button").Single(x => x.TextContent.Contains("Créer la demande")).ClickAsync(new());
        var created = Assert.Single(local.Current.Items.Values);
        Assert.Equal("mail", created.Data.Source);
        Assert.Equal(created.Data.Ref, local.Current.Mail.Single().Ref);
        Assert.Equal("Jean Martin", page.Find("h1").TextContent);
        Assert.Contains("E-mail", page.Find(".sheet-meta").TextContent);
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
