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
        page.Find("#request-MS3-000").Click();
        page.Find("textarea[aria-label='Note au journal']").Input("À conserver");
        var click = page.Find("button[aria-label='Retour aux demandes']").ClickAsync(new());
        page.WaitForAssertion(() => Assert.NotNull(Services.GetRequiredService<Dialogs>().Current));
        Services.GetRequiredService<Dialogs>().Answer(false);
        await click;
        Assert.Equal("À conserver", page.Find("textarea[aria-label='Note au journal']").GetAttribute("value")
            ?? page.Find("textarea[aria-label='Note au journal']").TextContent);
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
        var todo = page.FindAll(".demandes-group.relancer .demandes-row");
        Assert.Single(todo);
        Assert.Contains("MS3-ADVANCED", todo[0].TextContent);
    }

    [Fact]
    public async Task ServerChangePreservesUnsavedNoteAndBlocksStaleSave()
    {
        var page = Render<Demandes>();
        page.Find("#request-MS3-000").Click();
        page.Find("textarea[aria-label='Note au journal']").Input("Ne pas perdre cette note");
        var old = inbox.Current.Items["MS3-000"];
        inbox.Current.Items[old.Data.Ref] = old with { Data = old.Data with { StageVersion = 2, Status = "a_chiffrer" } };
        PersistState();
        await page.InvokeAsync(() => inbox.EditAsync(old.Data.Ref, "Événement distant", null, null, null, null));
        Assert.Contains("Ne pas perdre cette note", page.Markup);
        Assert.Contains("Cette demande a changé", page.Markup);
        Assert.All(page.FindAll(".demandes-nextaction button"), button => Assert.True(button.HasAttribute("disabled")));
    }

    [Fact]
    public async Task OfferDraftIsProtectedWhenReturningToList()
    {
        var old = inbox.Current.Items["MS3-000"];
        inbox.Current.Items[old.Data.Ref] = old with { Data = old.Data with { Status = "devis_envoye", NextActionAt = new DateTimeOffset(DateTime.Today).ToUnixTimeSeconds() } };
        var page = Render<Demandes>();
        page.Find("#request-MS3-000").Click();
        page.Find("input[type=url]").Input("https://example.invalid/acompte");
        var click = page.Find("button[aria-label='Retour aux demandes']").ClickAsync(new());
        page.WaitForAssertion(() => Assert.NotNull(Services.GetRequiredService<Dialogs>().Current));
        Services.GetRequiredService<Dialogs>().Answer(false);
        await click;
        Assert.Equal("https://example.invalid/acompte", page.Find("input[type=url]").GetAttribute("value"));
    }

    [Fact]
    public async Task NoteAndStageAreKeptOfflineUntilTheSiteIsReached()
    {
        PersistState();
        var page = Render<Demandes>();
        page.Find("#request-MS3-000").Click();
        page.Find("textarea[aria-label='Note au journal']").Input("Note enregistrée");
        await page.FindAll("button").Single(x => x.TextContent.Contains("Ajouter au journal")).ClickAsync(new());
        Assert.Contains(inbox.Current.Items["MS3-000"].Journal, entry => entry.Text == "Note enregistrée");
        await page.FindAll(".demandes-nextaction button").Single(x => x.TextContent.Contains("Infos demandées")).ClickAsync(new());
        Assert.Equal("infos_demandees", inbox.Current.Items["MS3-000"].Pending?.Update.Status);
        Assert.Contains("prochaine connexion", page.Markup);
        Assert.Contains("En attente du client", page.Find(".sheet-meta").TextContent);
    }

    [Fact]
    public async Task PricingAsksForTheProjectNameAndFocusesItWhenMissing()
    {
        var page = Render<Demandes>();
        page.Find("#request-MS3-000").Click();
        await page.FindAll(".demandes-nextaction button").Single(x => x.TextContent.Contains("À chiffrer")).ClickAsync(new());
        page.Find("#demande-project").Input("");
        await page.FindAll(".demandes-step button").Single(x => x.TextContent.Contains("Créer le projet et chiffrer")).ClickAsync(new());
        Assert.Equal("true", page.Find("#demande-project").GetAttribute("aria-invalid"));
        Assert.Equal("demandes-save-error", page.Find("#demande-project").GetAttribute("aria-describedby"));
        Assert.Contains(JSInterop.Invocations, call => call.Identifier == "ms3d.focus" && Equals(call.Arguments[0], "#demande-project"));
        Assert.Equal("nouveau", inbox.Current.Items["MS3-000"].Data.Status);
    }

    [Fact]
    public async Task WritingOpensTheWindowOfDiscussionsAddressedToTheRequest()
    {
        PersistState();
        LinkMailbox();
        var page = Render<Demandes>();
        await page.InvokeAsync(() => page.Find("#request-MS3-000").Click());
        await page.InvokeAsync(() => page.FindAll(".demandes-nextaction button").Single(x => x.TextContent.Contains("Répondre")).Click());
        var uri = Uri.UnescapeDataString(Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>().Uri);
        Assert.Contains("discussions?ecrire=", uri);
        Assert.Contains("[MS3-000] Votre demande", uri);
        Assert.Contains("Merci pour votre demande", uri);
    }

    [Fact]
    public async Task NavigationAndPaginationKeepAKeyboardTarget()
    {
        var page = Render<Demandes>();
        page.Find("#request-MS3-000").Click();
        Assert.Equal("Client 000", page.Find("h1").TextContent);
        Assert.Contains(JSInterop.Invocations, call => call.Identifier == "ms3d.focus" && Equals(call.Arguments[0], "#demande-heading"));
        await page.Find("button[aria-label='Retour aux demandes']").ClickAsync(new());
        Assert.Contains(JSInterop.Invocations, call => call.Identifier == "ms3d.focus" && Equals(call.Arguments[0], "#request-MS3-000"));
    }

    [Fact]
    public async Task PendingStageStillAllowsANoteWithoutReplacingTheQueue()
    {
        var item = inbox.Current.Items["MS3-000"];
        var pending = new QuoteInbox.Pending("unchanged-key", new("a_chiffrer", "Préparer", 0, "", 1));
        inbox.Current.Items[item.Data.Ref] = item with { Pending = pending };
        PersistState();
        var page = Render<Demandes>();
        page.Find("#request-MS3-000").Click();
        page.Find("textarea[aria-label='Note au journal']").Input("Client rappelé hors ligne");
        await page.FindAll("button").Single(x => x.TextContent.Contains("Ajouter au journal")).ClickAsync(new());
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
            page.Find("#request-MS3-000").Click();
            await page.FindAll(".demandes-nextaction button").Single(x => x.TextContent.Contains("Infos demandées")).ClickAsync(new());
            Assert.NotNull(inbox.Current.Items["MS3-000"].Conflict);
            Assert.DoesNotContain(Services.GetRequiredService<Notifications>().Entries, n => n.Message.Contains("mise à jour"));
            Assert.Contains("saisies", page.Find(".demandes-feedback[role=alert]").TextContent);
        }
        finally { listener.Stop(); await server.WaitAsync(TimeSpan.FromSeconds(30)); }
    }

    [Fact]
    public async Task ReturningToARequestFindsItsPageAfterNewArrivals()
    {
        var page = Render<Demandes>();
        page.Find("#request-MS3-000").Click();
        var original = inbox.Current.Items["MS3-000"];
        for (var i = 0; i < 60; i++)
        {
            var data = original.Data with { Ref = $"MS3-NEW{i}", CreatedAt = original.Data.CreatedAt + i + 1 };
            inbox.Current.Items.Add(data.Ref, new(data, []));
        }
        await page.Find("button[aria-label='Retour aux demandes']").ClickAsync(new());
        Assert.NotEmpty(page.FindAll("#request-MS3-000"));
    }

    [Fact]
    public async Task OneClickLossAsksForTheReasonBeforeSaving()
    {
        var page = Render<Demandes>();
        page.Find("#request-MS3-000").Click();
        await page.FindAll(".pop-item").Single(x => x.TextContent.Contains("Demande perdue")).ClickAsync(new());
        await page.FindAll(".demandes-step button").Single(x => x.TextContent.Contains("Marquer perdue")).ClickAsync(new());
        Assert.Equal("true", page.Find("#demande-reason").GetAttribute("aria-invalid"));
        Assert.Null(inbox.Current.Items["MS3-000"].Pending);
        Assert.Empty(inbox.Current.Items["MS3-000"].Journal);
    }

    [Fact]
    public void ExchangesShowMailsAndNotesInOrder()
    {
        var item = inbox.Current.Items["MS3-000"];
        item.Journal.Add(new(DateTimeOffset.Now.AddHours(-2), "Client rappelé"));
        inbox.Current.Mail.Add(new("m1", "MS3-000", "client@example.invalid", "Ma pièce", "Voici les cotes", DateTimeOffset.Now.AddHours(-3), "received"));
        var page = Render<Demandes>();
        page.Find("#request-MS3-000").Click();
        var feed = page.FindAll(".demandes-feed > li");
        Assert.Equal(2, feed.Count);
        Assert.Contains("Voici les cotes", feed[0].TextContent);
        Assert.Contains("Client rappelé", feed[1].TextContent);
    }

    [Fact]
    public void TheNewRequestWaitingLongestComesFirst()
    {
        var page = Render<Demandes>();
        Assert.Contains("Client 000", page.Find(".demandes-group.repondre .demandes-row").TextContent);
    }

    [Fact]
    public async Task ANoteAloneIsSavedWithoutAskingForANextAction()
    {
        var item = inbox.Current.Items["MS3-000"];
        inbox.Current.Items[item.Data.Ref] = item with { Data = item.Data with { NextAction = "", Source = "telephone" } };
        PersistState();
        var page = Render<Demandes>();
        page.Find("#request-MS3-000").Click();
        page.Find("textarea[aria-label='Note au journal']").Input("Rappel du client");
        await page.FindAll("button").Single(x => x.TextContent.Contains("Ajouter au journal")).ClickAsync(new());
        Assert.Contains(inbox.Current.Items["MS3-000"].Journal, entry => entry.Text == "Rappel du client");
        Assert.Empty(page.FindAll("[aria-invalid=true]"));
    }

    [Fact]
    public void ANewRequestForAnAddressWithOneInProgressIsFlagged()
    {
        var email = inbox.Current.Items["MS3-052"].Data.Email;
        var page = Render<Demandes>();
        page.FindAll("button").First(x => x.TextContent.Contains("Nouvelle demande")).Click();
        Assert.Empty(page.FindAll(".demandes-fields .demandes-notice"));
        page.Find("input[type=email]").Input(email);
        Assert.Contains("MS3-052", page.Find(".demandes-fields .demandes-notice").TextContent);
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
