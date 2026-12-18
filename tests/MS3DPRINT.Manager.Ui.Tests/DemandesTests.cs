using Microsoft.AspNetCore.Components.Web;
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
            var quote = new QuoteInbox.Quote($"MS3-{i:D3}", 1700000000 - i, "Impression", $"Client {i:D3}",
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
    public void TheSiteFormIsShownAsFieldsWithoutTheContactLines()
    {
        var old = inbox.Current.Items["MS3-000"];
        var form = "NOUVEAU PROJET 3D - MS3DPRINT\n\nType de projet : Je veux une modélisation\n\n---- Infos projet ----\nDimensions : 3 litres\nUsage et contraintes :\nUrne en forme de pingouin\nsur deux lignes\n\n---- Coordonnées ----\nNom complet : Client 000\nProfil : Particulier\nEmail : client@example.invalid\n";
        inbox.Current.Items[old.Data.Ref] = old with { Data = old.Data with { Details = form } };
        var page = Render<Demandes>();
        page.Find("#request-MS3-000").Click();
        var fields = page.Find(".demandes-form").TextContent;
        Assert.Contains("3 litres", fields);
        Assert.Contains("Urne en forme de pingouin\nsur deux lignes", fields);
        Assert.Contains("Particulier", fields);
        Assert.DoesNotContain("Nom complet", fields);
        Assert.DoesNotContain("Type de projet", fields);
        Assert.DoesNotContain("----", fields);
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
        var click = page.Find("button[aria-label='Fermer la fiche']").ClickAsync(new());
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
        page.FindAll(".demandes-today .demandes-chip").Single(x => x.TextContent.Contains("relance")).Click();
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
        var click = page.Find("button[aria-label='Fermer la fiche']").ClickAsync(new());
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
        page.Find("#request-MS3-000").Click();
        Assert.Contains("prochaine connexion", page.Markup);
        Assert.Equal("À traiter · En attente du client", page.Find(".demandes-stage-now").TextContent);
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
        Assert.Equal("Client 000", page.Find("#demande-heading").TextContent);
        Assert.Contains(JSInterop.Invocations, call => call.Identifier == "ms3d.focus" && Equals(call.Arguments[0], "#demande-heading"));
        await page.Find("button[aria-label='Fermer la fiche']").ClickAsync(new());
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
            Assert.DoesNotContain(Services.GetRequiredService<Notifications>().Entries, n => n.Title.Contains("mise à jour"));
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
        await page.Find("button[aria-label='Fermer la fiche']").ClickAsync(new());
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
    public void TheSheetShowsTheRequestAndItsJournalButNoConversation()
    {
        var item = inbox.Current.Items["MS3-000"];
        item.Journal.Add(new(DateTimeOffset.Now.AddHours(-1), "Client rappelé"));
        item.Journal.Add(new(DateTimeOffset.Now.AddHours(-2), "Étape demandée : infos_demandees"));
        inbox.Current.Mail.Add(new("m1", "MS3-000", "client@example.invalid", "Ma pièce", "Voici les cotes", DateTimeOffset.Now.AddHours(-3), "received"));
        inbox.Current.Mail.Add(new("m2", null, "autre@example.invalid", "Question", "", DateTimeOffset.Now, "received", SuggestedRef: "MS3-000", SuggestedWhy: "référence écrite dans le message"));
        var page = Render<Demandes>();
        page.Find("#request-MS3-000").Click();
        // « Demande » first: what the client asked.
        Assert.Contains("Une pièce", page.Find(".demandes-sheet").TextContent);
        Assert.Contains("2", page.Find("#history-title").TextContent);
        // « Suivi et historique »: the newest on top.
        var journal = page.FindAll(".demandes-journal > li").Select(x => x.TextContent).ToList();
        Assert.Equal(2, journal.Count);
        Assert.Contains("Client rappelé", journal[0]);
        Assert.Contains("Étape demandée : Infos demandées", journal[1]);
        Assert.DoesNotContain("Voici les cotes", page.Markup);
        Assert.DoesNotContain("référence écrite dans le message", page.Markup);
    }

    [Fact]
    public void EveryRowHasItsMenuOfActions()
    {
        var page = Render<Demandes>();
        page.Find("#more-MS3-000").Click();
        var items = page.FindAll(".pop-item").Select(x => x.TextContent.Trim()).ToList();
        Assert.Contains("Ouvrir", items);
        Assert.Contains("Copier la référence", items);
        Assert.Contains("Reporter à demain", items);
        Assert.Contains("À chiffrer…", items);
        Assert.Contains("Supprimer la demande…", items);
        page.FindAll(".pop-item").Single(x => x.TextContent.Contains("Ouvrir")).Click();
        Assert.Equal("Client 000", page.Find("#demande-heading").TextContent);
    }

    [Fact]
    public async Task TheQuoteSentKeepsItsAmount()
    {
        var old = inbox.Current.Items["MS3-000"];
        inbox.Current.Items[old.Data.Ref] = old with { Data = old.Data with { Status = "a_chiffrer", NextAction = "Chiffrer", NextActionAt = new DateTimeOffset(DateTime.Today).ToUnixTimeSeconds() } };
        PersistState();
        var page = Render<Demandes>();
        page.Find("#request-MS3-000").Click();
        await page.FindAll(".demandes-nextaction button").Single(x => x.TextContent.Contains("Devis envoyé")).ClickAsync(new());
        page.Find("#demande-amount").Change("1250.5");
        await page.FindAll(".demandes-step button").Single(x => x.TextContent.Contains("Enregistrer l’envoi")).ClickAsync(new());
        Assert.Equal(1250.5m, inbox.Current.Items["MS3-000"].Amount);
        // The quote sent leaves today's work: the sheet goes on to the next request to deal with.
        Assert.NotEqual("Client 000", page.Find("#demande-heading").TextContent);
        page.Find("#request-MS3-000").Click();
        Assert.Contains("1 250,50", page.Find(".demandes-amount").TextContent.Replace('\u202F', ' ').Replace('\u00A0', ' '));
        await page.InvokeAsync(() => inbox.EditAsync("MS3-000", "Une note", null, null, null, null));
        Assert.Equal(1250.5m, inbox.Current.Items["MS3-000"].Amount);
    }

    [Fact]
    public async Task AClientAnswerProposesTheNextStageWithoutTakingIt()
    {
        var old = inbox.Current.Items["MS3-000"];
        inbox.Current.Items[old.Data.Ref] = old with { Data = old.Data with { Status = "infos_demandees", NextAction = "Relancer", NextActionAt = new DateTimeOffset(DateTime.Today.AddDays(3)).ToUnixTimeSeconds() } };
        inbox.Current.Mail.Add(new("r1", "MS3-000", "client@example.invalid", "Re: dimensions", "", DateTimeOffset.Now, "received"));
        PersistState();
        var page = Render<Demandes>();
        page.Find("#request-MS3-000").Click();
        Assert.Contains("Passer à « À chiffrer » ?", page.Find(".demandes-suggest").TextContent);
        Assert.Equal("infos_demandees", inbox.Current.Items["MS3-000"].Data.Status);
        page.FindAll(".demandes-suggest button").Single(x => x.TextContent == "Oui").Click();
        Assert.NotNull(page.Find(".demandes-step"));
        Assert.Contains("Passer au chiffrage", page.Find("#step-title").TextContent);
        page.FindAll(".demandes-step button").Single(x => x.TextContent.Contains("Annuler")).Click();
        await page.FindAll(".demandes-suggest button").Single(x => x.TextContent == "Pas encore").ClickAsync(new());
        Assert.False(inbox.HasNewAnswer("MS3-000"));
        Assert.Empty(page.FindAll(".demandes-suggest"));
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
        Assert.Contains(inbox.OpenRequest(email)!.Data.Ref, page.Find(".demandes-fields .demandes-notice").TextContent);
    }

    [Fact]
    public void FiltersFilterTheListAndTheMonthShowsItsReport()
    {
        var old = inbox.Current.Items["MS3-001"];
        inbox.Current.Items[old.Data.Ref] = old with { Data = old.Data with { Status = "a_chiffrer", NextActionAt = new DateTimeOffset(DateTime.Today.AddDays(-2)).ToUnixTimeSeconds() } };
        var page = Render<Demandes>();
        Assert.Contains("1 en retard", page.Find(".demandes-group.chiffrer .demandes-summary").TextContent);
        Assert.Contains("warn", page.FindAll(".demandes-today .demandes-chip").Single(x => x.TextContent.Contains("à chiffrer")).ClassList);
        page.Find("#request-MS3-001").Click();
        Assert.Equal(DateTime.Today.AddDays(-2).ToString("yyyy-MM-dd"), page.Find(".demandes-due input").GetAttribute("value"));
        page.Find("button[aria-label='Fermer la fiche']").Click();
        page.FindAll(".demandes-today .demandes-chip").Single(x => x.TextContent.Contains("à chiffrer")).Click();
        Assert.Equal("true", page.FindAll(".demandes-today .demandes-chip").Single(x => x.TextContent.Contains("à chiffrer")).GetAttribute("aria-pressed"));
        Assert.Equal(["request-MS3-001"], page.FindAll(".demandes-row").Select(x => x.Id));
        page.FindAll(".demandes-today .demandes-chip").Single(x => x.TextContent.Contains("à chiffrer")).Click();
        Assert.Equal(53, page.FindAll(".demandes-row").Count); // all of them: closing the sheet opened every group to find its row again
        page.FindAll("button").Single(x => x.TextContent == "Bilan du mois").Click();
        Assert.NotNull(page.Find("[aria-label='Bilan du mois']"));
    }

    [Fact]
    public void TheRequestOpensBesideTheListAndGoesToItsNeighbours()
    {
        var page = Render<Demandes>();
        page.Find("#request-MS3-000").KeyDown(new KeyboardEventArgs { Key = "ArrowDown" });
        Assert.Contains(JSInterop.Invocations, call => call.Identifier == "ms3d.focus" && Equals(call.Arguments[0], "#request-MS3-001"));
        page.Find("#request-MS3-000").Click();
        Assert.Equal("Client 000", page.Find("#demande-heading").TextContent);
        Assert.NotEmpty(page.FindAll(".demandes-row"));
        Assert.Contains("1 sur 50", page.Find(".demandes-bar").TextContent);
        Assert.True(page.Find("button[aria-label='Demande précédente']").HasAttribute("disabled"));
        page.Find("button[aria-label='Demande suivante']").Click();
        Assert.Equal("Client 001", page.Find("#demande-heading").TextContent);
    }

    [Fact]
    public void AClientAnswerBringsTheRequestBackToAnswer()
    {
        var old = inbox.Current.Items["MS3-002"];
        inbox.Current.Items[old.Data.Ref] = old with { Data = old.Data with { Status = "devis_envoye", NextActionAt = new DateTimeOffset(DateTime.Today.AddDays(5)).ToUnixTimeSeconds() } };
        inbox.Current.Mail.Add(new("<r@x>", "MS3-002", "client@example.invalid", "Re: devis", "", DateTimeOffset.Now, "received"));
        inbox.Current.Mail.Add(new("<s@x>", null, "client@example.invalid", "Autre", "", DateTimeOffset.Now, "received", SuggestedRef: "MS3-003", SuggestedWhy: "même adresse"));
        var page = Render<Demandes>();
        Assert.Contains("Le client a répondu", page.Find("#request-MS3-002").TextContent);
        Assert.NotEmpty(page.FindAll(".demandes-group.repondre #request-MS3-002"));
        Assert.Contains("1 réponse du client", page.Find(".demandes-group.repondre .demandes-summary").TextContent);
    }

    [Fact]
    public async Task ADeletedRequestLeavesTheListAndComesBackWithAnnuler()
    {
        inbox.Current.Mail.Add(new("m1", "MS3-000", "client@example.invalid", "Ma pièce", "", DateTimeOffset.Now, "received"));
        PersistState();
        var page = Render<Demandes>();
        page.Find("#request-MS3-000").Click();
        var click = page.FindAll(".pop-item").Single(x => x.TextContent.Contains("Supprimer la demande")).ClickAsync(new());
        var dialogs = Services.GetRequiredService<Dialogs>();
        page.WaitForAssertion(() => Assert.NotNull(dialogs.Current));
        Assert.Contains("reste sur le site", dialogs.Current!.Description);
        Assert.Contains("1 mail reste dans Email", dialogs.Current.Description);
        dialogs.Answer(true);
        await click;
        Assert.Empty(page.FindAll("#request-MS3-000"));
        Assert.False(inbox.Current.Items.ContainsKey("MS3-000"));
        Assert.NotEmpty(page.FindAll(".demandes-row"));
        var done = Services.GetRequiredService<Notifications>().Entries.First(n => n.Title.Contains("supprimée"));
        done.Action!.Value.Run();
        page.WaitForAssertion(() => Assert.Equal("Client 000", page.Find("#demande-heading").TextContent));
        Assert.Contains(inbox.Current.Mail, m => m.Id == "m1" && m.Ref == "MS3-000");
    }

    [Fact]
    public async Task AStageWaitingForTheSiteCanBeTakenBack()
    {
        PersistState();
        var page = Render<Demandes>();
        page.Find("#request-MS3-000").Click();
        await page.FindAll(".demandes-nextaction button").Single(x => x.TextContent == "Infos demandées").ClickAsync(new());
        page.WaitForAssertion(() => Assert.Equal("infos_demandees", inbox.Current.Items["MS3-000"].Pending?.Update.Status));
        Assert.Equal("Client 001", page.Find("#demande-heading").TextContent);
        // A mistake: back on the request, « Corriger » takes the step before, which drops the change instead of sending it.
        page.Find("#request-MS3-000").Click();
        Assert.Equal("À traiter · En attente du client", page.Find(".demandes-stage-now").TextContent);
        await page.Find("#demande-stage").ClickAsync(new());
        await page.FindAll("[role=menuitemradio]").Single(x => x.TextContent.Trim() == "Nouvelle").ClickAsync(new());
        page.WaitForAssertion(() => Assert.Null(inbox.Current.Items["MS3-000"].Pending));
        Assert.Equal("À traiter · Nouvelle", page.Find(".demandes-stage-now").TextContent);
    }

    [Fact]
    public void AFileFieldOfTheFormReadsAsItsNameAndSize()
    {
        var old = inbox.Current.Items["MS3-000"];
        inbox.Current.Items["MS3-000"] = old with { Data = old.Data with { Details = "X\n---- Fichiers ----\n- Champ : reference_image | Nom : photo.png | Taille : 143890 octets\n" } };
        var page = Render<Demandes>();
        page.Find("#request-MS3-000").Click();
        Assert.Equal("Image de référence", page.Find(".demandes-form dt").TextContent);
        Assert.Equal("photo.png · 140,5 Ko", page.Find(".demandes-form dd").TextContent);
    }

    [Fact]
    public async Task TheStagePickerMovesAnyWayAndAnnulerDropsTheChange()
    {
        PersistState();
        var page = Render<Demandes>();
        page.Find("#request-MS3-000").Click();
        await page.Find("#demande-stage").ClickAsync(new());
        // A stage without detail moves at once; one with a detail opens its fields.
        Assert.Contains(page.FindAll("[role=menuitemradio]"), x => x.TextContent.Contains("Devis envoyé…"));
        await page.FindAll("[role=menuitemradio]").Single(x => x.TextContent.Trim() == "Infos demandées").ClickAsync(new());
        page.WaitForAssertion(() => Assert.Equal("infos_demandees", inbox.Current.Items["MS3-000"].Pending?.Update.Status));
        var done = Services.GetRequiredService<Notifications>().Entries.First(n => n.Title.StartsWith("Étape : Infos demandées"));
        done.Action!.Value.Run();
        page.WaitForAssertion(() => Assert.Null(inbox.Current.Items["MS3-000"].Pending));
        Assert.Contains(inbox.Current.Items["MS3-000"].Journal, e => e.Text == "Passage à « Infos demandées » annulé");
        // « Annuler » brought the request back; a stage with a detail opens its fields.
        Assert.Equal("Client 000", page.Find("#demande-heading").TextContent);
        await page.Find("#demande-stage").ClickAsync(new());
        await page.FindAll("[role=menuitemradio]").Single(x => x.TextContent.Contains("Devis envoyé")).ClickAsync(new());
        Assert.Contains("Devis envoyé", page.Find("#step-title").TextContent);
    }

    [Fact]
    public async Task AnOtherLossReasonAsksForItsTextAndShowsIt()
    {
        PersistState();
        var page = Render<Demandes>();
        page.Find("#request-MS3-000").Click();
        await page.Find("#demande-stage").ClickAsync(new());
        await page.FindAll("[role=menuitemradio]").Single(x => x.TextContent.Contains("Perdue")).ClickAsync(new());
        page.Find("#demande-reason").Change("autre");
        await page.FindAll(".demandes-step button").Single(x => x.TextContent.Contains("Marquer perdue")).ClickAsync(new());
        Assert.Equal("true", page.Find("#demande-loss-detail").GetAttribute("aria-invalid"));
        Assert.Null(inbox.Current.Items["MS3-000"].Pending);
        page.Find("#demande-loss-detail").Input("A imprimé lui-même");
        await page.FindAll(".demandes-step button").Single(x => x.TextContent.Contains("Marquer perdue")).ClickAsync(new());
        page.WaitForAssertion(() => Assert.Equal("perdu", inbox.Current.Items["MS3-000"].Pending?.Update.Status));
        Assert.Equal("autre", inbox.Current.Items["MS3-000"].Pending!.Update.LostReason);
        page.Find(".demandes-folds .demandes-fold").Click();
        page.Find("#request-MS3-000").Click();
        Assert.Contains("A imprimé lui-même", page.Find(".demandes-nextaction strong").TextContent);
    }

    [Fact]
    public async Task KeepingTheRequestDeletesNothing()
    {
        var page = Render<Demandes>();
        page.Find("#request-MS3-000").Click();
        var click = page.FindAll(".pop-item").Single(x => x.TextContent.Contains("Supprimer la demande")).ClickAsync(new());
        page.WaitForAssertion(() => Assert.NotNull(Services.GetRequiredService<Dialogs>().Current));
        Services.GetRequiredService<Dialogs>().Answer(false);
        await click;
        Assert.True(inbox.Current.Items.ContainsKey("MS3-000"));
        Assert.Equal("Client 000", page.Find("#demande-heading").TextContent);
    }

    /// <summary>The columns of the workshop (17 December 2026): a stage of the site is shown in its column and keeps its code.</summary>
    private void Stage(string reference, string status, string action = "", int dueInDays = 0, string source = "")
    {
        var old = inbox.Current.Items[reference];
        inbox.Current.Items[reference] = old with { Data = old.Data with { Status = status, NextAction = action, Source = source,
            NextActionAt = new DateTimeOffset(DateTime.Today.AddDays(dueInDays)).ToUnixTimeSeconds() } };
    }

    private void Columns() => Services.AddSingleton(new UiPreferences(Path.Combine(root, "interface.json")) { RequestColumns = true });

    [Fact]
    public void TheColumnsGroupTheStagesWithoutChangingThem()
    {
        Columns();
        Stage("MS3-001", "infos_demandees", "Relancer pour les informations", 2);
        Stage("MS3-002", "devis_envoye", "Première relance du devis", 3);
        var page = Render<Demandes>();
        var lanes = page.FindAll(".demandes-lane");
        Assert.Equal(3, lanes.Count);
        Assert.Contains("Client 001", lanes[0].TextContent);
        Assert.Contains("En attente du client", lanes[0].TextContent);
        Assert.Contains("Client 002", lanes[1].TextContent);
        Assert.DoesNotContain("Client 002", lanes[0].TextContent);
        Assert.Equal("infos_demandees", inbox.Current.Items["MS3-001"].Data.Status);
        page.FindAll(".demandes-view button").Single(x => x.TextContent == "Liste").Click();
        Assert.Empty(page.FindAll(".demandes-lane"));
        Assert.False(new UiPreferences(Path.Combine(root, "interface.json")).RequestColumns);
    }

    [Fact]
    public async Task ACardDroppedOnAnotherColumnAsksWhatTheStageNeeds()
    {
        Columns();
        var page = Render<Demandes>();
        page.Find("#request-MS3-000").DragStart();
        await page.InvokeAsync(() => page.FindAll(".demandes-lane")[1].Drop());
        page.WaitForAssertion(() => Assert.NotNull(page.Find("#demande-expires")));
        Assert.Equal("Client 000", page.Find("#demande-heading").TextContent);
        Assert.Equal("nouveau", inbox.Current.Items["MS3-000"].Data.Status);
    }

    [Fact]
    public async Task AQuoteLeftWithoutAnswerIsClosedOnlyWithAClick()
    {
        Columns();
        Stage("MS3-002", "devis_envoye", MS3DPRINT.Manager.Core.Workshop.Requests.CloseAction, -1);
        PersistState();
        var page = Render<Demandes>();
        Assert.Null(inbox.Current.Items["MS3-002"].Pending);
        await page.FindAll(".demandes-card-close button").Single().ClickAsync(new());
        page.WaitForAssertion(() => Assert.Equal("perdu", inbox.Current.Items["MS3-002"].Pending?.Update.Status));
        Assert.Equal("sans_reponse", inbox.Current.Items["MS3-002"].Pending!.Update.LostReason);
    }

    [Fact]
    public async Task CommencerOpensTheReminderDueFirst()
    {
        Stage("MS3-005", "devis_envoye", "Première relance du devis", -1);
        var page = Render<Demandes>();
        await page.FindAll(".demandes-today button").Single(x => x.TextContent.Contains("Commencer")).ClickAsync(new());
        Assert.Equal("Client 005", page.Find("#demande-heading").TextContent);
    }

    [Fact]
    public void TheSourceFilterKeepsTheRequestsOfThatSource()
    {
        Stage("MS3-003", "nouveau", "Répondre à la demande", 0, "telephone");
        var page = Render<Demandes>();
        page.Find(".demandes-source").Change("telephone");
        Assert.Equal(["request-MS3-003"], page.FindAll(".demandes-row").Select(x => x.Id));
    }

    [Fact]
    public async Task AMailToAClientWhoseReminderIsDueIsTheReminder()
    {
        Stage("MS3-004", "devis_envoye", "Première relance du devis", 0);
        Stage("MS3-006", "devis_envoye", "Première relance du devis", 2);
        PersistState();
        await inbox.MailSentAsync(["CLIENT@example.invalid"]);
        var reminded = inbox.Current.Items["MS3-004"];
        Assert.Equal("Deuxième relance du devis", reminded.Pending?.Update.NextAction);
        Assert.Equal(new DateTimeOffset(DateTime.Today.AddDays(4)).ToUnixTimeSeconds(), reminded.Pending!.Update.NextActionAt);
        Assert.Contains(reminded.Journal, e => e.Text == "Relance faite · mail envoyé");
        // Not due yet: a mail then is not the reminder.
        Assert.Null(inbox.Current.Items["MS3-006"].Pending);
        // A new request is not waiting on the client.
        Assert.Null(inbox.Current.Items["MS3-000"].Pending);
    }

    [Fact]
    public void TheRemindersFollowThreeThenSevenDaysAndLeaveTheClosingToTheUser()
    {
        var day = new DateTime(2026, 12, 1);
        Assert.Equal(("Deuxième relance du devis", day.AddDays(4)), MS3DPRINT.Manager.Core.Workshop.Requests.NextReminder("devis_envoye", "Première relance du devis", day));
        Assert.Equal((MS3DPRINT.Manager.Core.Workshop.Requests.CloseAction, day.AddDays(7)), MS3DPRINT.Manager.Core.Workshop.Requests.NextReminder("devis_envoye", "Deuxième relance du devis", day));
        Assert.Null(MS3DPRINT.Manager.Core.Workshop.Requests.NextReminder("devis_envoye", MS3DPRINT.Manager.Core.Workshop.Requests.CloseAction, day));
        Assert.Equal(day.AddDays(3), MS3DPRINT.Manager.Core.Workshop.Requests.NextReminder("infos_demandees", "", day)!.Value.Due);
        Assert.Equal(["traiter", "traiter", "traiter", "devis", "gagne"],
            new[] { "nouveau", "infos_demandees", "a_chiffrer", "devis_envoye", "gagne" }.Select(MS3DPRINT.Manager.Core.Workshop.Requests.Lane));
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
