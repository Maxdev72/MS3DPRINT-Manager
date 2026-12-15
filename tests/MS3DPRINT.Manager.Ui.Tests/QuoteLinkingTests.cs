using System.Text.Json;
using MS3DPRINT.Manager.Services;

namespace MS3DPRINT.Manager.Ui.Tests;

/// <summary>Mails and requests: the sure links made alone, the likely ones only suggested, the refused ones left; deleting a request.</summary>
public sealed class QuoteLinkingTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "manager-linking-" + Guid.NewGuid());
    private string Root => Path.Combine(folder, "demandes");
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static MailCenter.Message Mail(string key, string folder, string from, string to, string subject, int minutes, string text = "Bonjour", string[]? references = null) =>
        new(key, "box", folder, 1, $"<{key}@x>", from, "", [to], subject, text, DateTimeOffset.Now.AddMinutes(minutes), true, [], references ?? []);

    private static QuoteInbox.LocalQuote Request(string reference, string email, string status = "nouveau", int daysAgo = 0) =>
        new(new(reference, DateTimeOffset.Now.AddDays(-daysAgo).ToUnixTimeSeconds(), "Pièce", "Client " + reference, email, "", "", "", status, "", 0, "", 1, []),
            [new(DateTimeOffset.Now.AddDays(-daysAgo), "Demande reçue")]);

    private QuoteInbox Open(QuoteInbox.LocalQuote[] requests, params MailCenter.Message[] messages)
    {
        Directory.CreateDirectory(Root);
        File.WriteAllBytes(Path.Combine(folder, "comptes"), JsonSerializer.SerializeToUtf8Bytes(new[] { new MailCenter.Account("box", "ionos", "contact@ms3dprint.fr", "x") }, Web));
        File.WriteAllBytes(Path.Combine(folder, "box.boite"), JsonSerializer.SerializeToUtf8Bytes(new MailCenter.Box { Messages = [.. messages] }, Web));
        var state = new QuoteInbox.State();
        foreach (var request in requests) state.Items[request.Data.Ref] = request;
        File.WriteAllBytes(Path.Combine(Root, "demandes.json"), JsonSerializer.SerializeToUtf8Bytes(state, Core.Workshop.Requests.Json));
        return new QuoteInbox(Root, b => b, b => b) { Mailbox = new MailCenter(folder, b => b, b => b) };
    }

    private static QuoteInbox.QuoteMail Entry(QuoteInbox inbox, string key) => inbox.Current.Mail.Single(m => m.Id == $"<{key}@x>");

    [Fact]
    public async Task TheRestOfALinkedConversationFollowsWithoutReference()
    {
        using var inbox = Open([Request("MS3-0139", "contact@atelier.invalid")],
            Mail("a", "inbox", "c.berthier@atelier.invalid", "contact@ms3dprint.fr", "Clips de panier", -60),
            // Its webmail dropped the reply headers and the reference: same subject, same correspondent.
            Mail("b", "inbox", "c.berthier@atelier.invalid", "contact@ms3dprint.fr", "RE: Clips de panier", -10));
        var first = inbox.Mailbox!.Find("<a@x>")!.Value.Conversation;
        await inbox.LinkAsync("MS3-0139", [first.Messages[0]]);
        await inbox.SyncMailAsync();

        Assert.Equal("MS3-0139", Entry(inbox, "b").Ref);
        // Joined by hand from another address than the client's: learned for the request.
        Assert.Equal(["c.berthier@atelier.invalid"], inbox.Current.Addresses["MS3-0139"]);
    }

    [Fact]
    public async Task LikelyMailsAreOnlySuggestedWithTheirReason()
    {
        using var inbox = Open([Request("MS3-0128", "contact@garage.invalid", "devis_envoye"), Request("MS3-0137", "lucas@example.invalid", "a_chiffrer")],
            Mail("a", "inbox", "contact@garage.invalid", "contact@ms3dprint.fr", "Question sur le devis", -30),
            Mail("b", "inbox", "l.ferrand@other.invalid", "contact@ms3dprint.fr", "Fichiers", -20, "Suite à ma demande MS3-0137, voici le fichier."),
            Mail("c", "inbox", "news@shop.invalid", "contact@ms3dprint.fr", "Promotions", -10, "MS3-0137") with { Automated = true });
        await inbox.SyncMailAsync();
        await inbox.SyncMailAsync(); // worked out again, not doubled

        Assert.All(inbox.Current.Mail, m => Assert.Null(m.Ref));
        Assert.Equal(("MS3-0128", "même adresse que la demande en cours"), (Entry(inbox, "a").SuggestedRef, Entry(inbox, "a").SuggestedWhy));
        Assert.Equal(("MS3-0137", "référence écrite dans le message"), (Entry(inbox, "b").SuggestedRef, Entry(inbox, "b").SuggestedWhy));
        Assert.DoesNotContain(inbox.Current.Mail, m => m.Id == "<c@x>"); // a newsletter is never suggested
        Assert.Equal(2, inbox.Current.Mail.Count);
        var garage = inbox.Mailbox!.Find("<a@x>")!.Value.Conversation;
        Assert.Equal(("MS3-0128", "même adresse que la demande en cours"), inbox.SuggestionFor(garage.Messages));

        // Accepted: the suggestion becomes a link.
        await inbox.LinkAsync("MS3-0128", garage.Messages);
        Assert.Equal("MS3-0128", Entry(inbox, "a").Ref);
        Assert.Null(Entry(inbox, "a").SuggestedRef);
    }

    [Fact]
    public async Task ADetachedOrIgnoredConversationIsNeverTakenAgain()
    {
        using var inbox = Open([Request("MS3-0139", "contact@atelier.invalid"), Request("MS3-0128", "contact@garage.invalid")],
            Mail("a", "inbox", "contact@atelier.invalid", "contact@ms3dprint.fr", "Re: [MS3-0139] Votre demande", -30),
            Mail("b", "inbox", "contact@garage.invalid", "contact@ms3dprint.fr", "Question", -20));
        await inbox.SyncMailAsync();
        Assert.Equal("MS3-0139", Entry(inbox, "a").Ref);
        var atelier = inbox.Mailbox!.Find("<a@x>")!.Value.Conversation;
        var garage = inbox.Mailbox!.Find("<b@x>")!.Value.Conversation;

        await inbox.UnlinkAsync(atelier.Messages);
        await inbox.IgnoreSuggestionAsync(garage.Messages);
        await inbox.SyncMailAsync();

        // The reference in the subject and the client's address no longer count for these two conversations.
        Assert.Empty(inbox.Current.Mail);
        Assert.Contains(inbox.Current.Items["MS3-0139"].Journal, j => j.Text == "Conversation détachée depuis Email");
        Assert.Null(inbox.LinkedRequest(atelier.Messages));
        Assert.Null(inbox.SuggestionFor(garage.Messages));

        // Joined again by hand: the refusal no longer holds.
        await inbox.LinkAsync("MS3-0139", atelier.Messages);
        await inbox.SyncMailAsync();
        Assert.Equal("MS3-0139", inbox.LinkedRequest(atelier.Messages));
    }

    [Fact]
    public async Task AMailForARequestClosedLongAgoIsOnlySuggested()
    {
        using var inbox = Open([Request("MS3-0100", "ancien@example.invalid", "gagne", daysAgo: 90)],
            Mail("a", "inbox", "ancien@example.invalid", "contact@ms3dprint.fr", "Re: [MS3-0100] Votre devis", -10));
        await inbox.SyncMailAsync();

        Assert.Null(Entry(inbox, "a").Ref);
        Assert.Equal(("MS3-0100", "demande clôturée depuis plus d’un mois"), (Entry(inbox, "a").SuggestedRef, Entry(inbox, "a").SuggestedWhy));
    }

    [Fact]
    public async Task ANewAnswerIsOneAfterOurLastMailAndAfterTheRequestWasOpened()
    {
        using var inbox = Open([Request("MS3-0139", "contact@atelier.invalid", "infos_demandees")],
            Mail("a", "sent", "contact@ms3dprint.fr", "contact@atelier.invalid", "[MS3-0139] Dimensions ?", -60),
            Mail("b", "inbox", "contact@atelier.invalid", "contact@ms3dprint.fr", "Re: [MS3-0139] Dimensions ?", -10));
        await inbox.SyncMailAsync();
        Assert.True(inbox.HasNewAnswer("MS3-0139"));
        await inbox.MarkSeenAsync("MS3-0139");
        Assert.False(inbox.HasNewAnswer("MS3-0139"));
    }

    [Fact]
    public async Task ASiteRequestDeletedHereStaysOutAndCanBeRestoredWithItsMails()
    {
        using var inbox = Open([Request("MS3-0131", "julie@example.invalid", "devis_envoye")],
            Mail("a", "inbox", "julie@example.invalid", "contact@ms3dprint.fr", "Re: [MS3-0131] Votre devis", -10));
        await inbox.SyncMailAsync();

        await inbox.DeleteAsync("MS3-0131");
        Assert.False(inbox.Current.Items.ContainsKey("MS3-0131"));
        Assert.Empty(inbox.Current.Mail);
        Assert.True(inbox.Current.Deleted.ContainsKey("MS3-0131"));

        // The mail is no longer linked or suggested to a deleted request, even with its reference.
        await inbox.SyncMailAsync();
        Assert.Empty(inbox.Current.Mail);

        await inbox.RestoreAsync("MS3-0131");
        Assert.Equal("MS3-0131", Entry(inbox, "a").Ref);
        Assert.Contains(inbox.Current.Items["MS3-0131"].Journal, j => j.Text == "Suppression annulée");
        Assert.Empty(inbox.Current.Deleted);
    }

    [Fact]
    public async Task ARequestEnteredByHandLosesItsWorkshopFileAndThePhoneNoteIsKeptAside()
    {
        var workshop = Path.Combine(folder, "atelier");
        var requests = Path.Combine(workshop, ".ms3dprint-manager", "demandes");
        using var inbox = new QuoteInbox(Root, b => b, b => b, workshop);
        var reference = await inbox.CreateAsync("telephone", "Lucas Ferrand", "", "", "Boîtier", "Trois prototypes");
        Assert.True(File.Exists(Path.Combine(requests, reference + ".json")));

        await inbox.DeleteAsync(reference);
        Assert.False(File.Exists(Path.Combine(requests, reference + ".json")));

        // A note the phone left for it afterwards: taken off the phone's queue, never recreating the request.
        Directory.CreateDirectory(Path.Combine(requests, "intentions"));
        File.WriteAllBytes(Path.Combine(requests, "intentions", "note.json"), JsonSerializer.SerializeToUtf8Bytes(
            new Core.Workshop.RequestChange(Guid.NewGuid(), reference, DateTimeOffset.Now, "Rappeler lundi", null, "", 0, "", 1), Core.Workshop.Requests.Json));
        await inbox.SyncAsync();
        Assert.False(inbox.Current.Items.ContainsKey(reference));
        Assert.Empty(Directory.EnumerateFiles(Path.Combine(requests, "intentions")));

        await inbox.RestoreAsync(reference);
        Assert.True(File.Exists(Path.Combine(requests, reference + ".json")));
        Assert.Contains(inbox.Current.Items[reference].Journal, j => j.Text == "Rappeler lundi (téléphone, après la suppression)");
    }

    [Fact]
    public void AStateWrittenBeforeTheseFieldsIsReadWhole()
    {
        var old = """{"mail":[{"id":"<1@x>","ref":"MS3-1","sender":"a@b.c","subject":"S","text":"","at":"2026-12-01T10:00:00+01:00","state":"received"}],"cursor":4,"items":{}}""";
        var state = JsonSerializer.Deserialize<QuoteInbox.State>(old, Core.Workshop.Requests.Json)!;
        Assert.Equal("MS3-1", Assert.Single(state.Mail).Ref);
        Assert.Equal(4, state.Cursor);
        Assert.Empty(state.Deleted);
        Assert.Empty(state.Refused);
        Assert.Empty(state.Seen);
        Assert.Empty(state.Addresses);
    }

    [Fact]
    public async Task EmailShowsOneRequestPerConversationAndChangesIt()
    {
        using var inbox = Open([Request("MS3-0128", "contact@garage.invalid", "devis_envoye"), Request("MS3-0137", "lucas@example.invalid", "a_chiffrer"),
                Request("MS3-0100", "old@example.invalid", "gagne")],
            Mail("a", "inbox", "contact@garage.invalid", "contact@ms3dprint.fr", "Question sur le devis", -30),
            Mail("s", "sent", "contact@ms3dprint.fr", "lucas@example.invalid", "Votre pièce", -5));
        await inbox.SyncMailAsync();
        var c = inbox.Mailbox!.Find("<a@x>")!.Value.Conversation;

        Assert.Equal(new("MS3-0128", false, "même adresse que la demande en cours"), Components.Mail.MailLinks.LinkOf(inbox, c));
        // Ours, never suggested by the linking: the request in progress of the correspondent is offered all the same.
        Assert.Equal(new("MS3-0137", false, "demande en cours pour cette adresse"), Components.Mail.MailLinks.LinkOf(inbox, inbox.Mailbox.Find("<s@x>")!.Value.Conversation));
        // The sender's request first, never a closed one.
        Assert.Equal(["MS3-0128", "MS3-0137"], Components.Mail.MailLinks.Choices(inbox, c.Address).Select(x => x.Data.Ref));

        await inbox.IgnoreSuggestionAsync(c.Messages);
        Assert.Null(Components.Mail.MailLinks.LinkOf(inbox, c));

        await inbox.LinkAsync("MS3-0137", c.Messages);
        Assert.Equal(new("MS3-0137", true, ""), Components.Mail.MailLinks.LinkOf(inbox, c));
        // « Changer » : out of the first, into the other.
        await inbox.UnlinkAsync(c.Messages);
        await inbox.LinkAsync("MS3-0128", c.Messages);
        Assert.Equal(new("MS3-0128", true, ""), Components.Mail.MailLinks.LinkOf(inbox, c));
        Assert.Contains(inbox.Current.Items["MS3-0137"].Journal, e => e.Text.Contains("détachée"));
    }

    public void Dispose() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
}
