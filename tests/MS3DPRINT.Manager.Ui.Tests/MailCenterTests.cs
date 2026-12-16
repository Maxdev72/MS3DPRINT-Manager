using MS3DPRINT.Manager.Services;

namespace MS3DPRINT.Manager.Ui.Tests;

/// <summary>Discussions: the boxes shown as conversations (no server here, only the local copy).</summary>
public sealed class MailCenterTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "manager-mail-" + Guid.NewGuid());
    private static readonly HashSet<string> Own = new(["contact@ms3dprint.fr", "moi@gmail.com"], StringComparer.OrdinalIgnoreCase);

    private static MailCenter.Message Mail(string key, string account, string folder, string from, string to, string id, int minutes, bool seen = true) =>
        new(key, account, folder, 1, id, from, from == "lea@example.invalid" ? "Léa Martin" : "", [to], "Devis", "Bonjour", DateTimeOffset.Now.AddMinutes(minutes), seen, [], []);

    [Fact]
    public void OneConversationPerCorrespondentAcrossBothBoxes()
    {
        var conversations = MailCenter.Group([
            Mail("a", "ionos", "inbox", "lea@example.invalid", "contact@ms3dprint.fr", "<1@x>", -30, seen: false),
            Mail("b", "ionos", "sent", "contact@ms3dprint.fr", "Lea@Example.invalid", "<2@x>", -20),
            Mail("c", "gmail", "inbox", "lea@example.invalid", "moi@gmail.com", "<3@x>", -10, seen: false),
            // The same message in both boxes (sent to both addresses) is shown once.
            Mail("d", "gmail", "inbox", "lea@example.invalid", "moi@gmail.com", "<1@x>", -30, seen: false),
            Mail("e", "ionos", "inbox", "news@shop.invalid", "contact@ms3dprint.fr", "<4@x>", -5),
        ], Own);

        Assert.Equal(2, conversations.Count);
        var lea = Assert.Single(conversations, c => c.Address == "lea@example.invalid");
        Assert.Equal("Léa Martin", lea.Name);
        Assert.Equal(["<1@x>", "<2@x>", "<3@x>"], lea.Messages.Select(m => m.MessageId));
        Assert.Equal(2, lea.Unread);
    }

    [Fact]
    public void MessagesBetweenOwnBoxesAreShown()
    {
        var conversations = MailCenter.Group([
            Mail("a", "ionos", "inbox", "contact@ms3dprint.fr", "contact@ms3dprint.fr", "<1@x>", -20),
            Mail("b", "gmail", "inbox", "contact@ms3dprint.fr", "moi@gmail.com", "<2@x>", -10),
        ], Own);

        Assert.Equal(2, conversations.Sum(c => c.Messages.Count()));
    }

    [Fact]
    public void OneConversationPerSubjectLinkedByRepliesOrSubject()
    {
        MailCenter.Message With(MailCenter.Message m, string subject, params string[] references) => m with { Subject = subject, References = references };
        var conversations = MailCenter.Group([
            With(Mail("a", "ionos", "inbox", "lea@example.invalid", "contact@ms3dprint.fr", "<1@x>", -60), "Devis figurine"),
            // Our answer, with a subject changed by hand, stays in the thread through its references.
            With(Mail("b", "ionos", "sent", "contact@ms3dprint.fr", "lea@example.invalid", "<2@x>", -50), "Votre figurine", "<1@x>"),
            // A reply from a program that sends no reference: put with its message by the subject.
            With(Mail("c", "gmail", "inbox", "lea@example.invalid", "moi@gmail.com", "<3@x>", -40), "RE: Tr: Devis figurine"),
            // Another subject with the same person: another conversation.
            With(Mail("d", "ionos", "inbox", "lea@example.invalid", "contact@ms3dprint.fr", "<4@x>", -30), "Facture"),
            // The same subject with someone else: another conversation too.
            With(Mail("e", "ionos", "inbox", "lucas@example.invalid", "contact@ms3dprint.fr", "<5@x>", -20), "Devis figurine"),
            // A message filed in Spam counts as received.
            With(Mail("f", "ionos", "junk", "lea@example.invalid", "contact@ms3dprint.fr", "<6@x>", -10, seen: false), "Promo"),
        ], Own);

        Assert.Equal(4, conversations.Count);
        var devis = Assert.Single(conversations, c => c.Messages.Count == 3);
        Assert.Equal(["<1@x>", "<2@x>", "<3@x>"], devis.Messages.Select(m => m.MessageId));
        Assert.Equal("<1@x>", devis.Id);
        Assert.Equal("lea@example.invalid", devis.Address);
        Assert.Equal("RE: Tr: Devis figurine", devis.Subject);
        Assert.Equal(1, Assert.Single(conversations, c => c.Subject == "Promo").Unread);
        Assert.Equal("devis figurine", MailCenter.Topic("Re: TR : Fwd: Devis figurine "));
    }

    [Fact]
    public void AutomaticMailsOfClientsCountAmongTheMainOnes()
    {
        using var mail = new MailCenter(folder, b => b, b => b) { KnownAddresses = () => [" Lea@Example.invalid ", ""] };
        mail.RefreshKnown();
        var conversations = MailCenter.Group([
            Mail("a", "ionos", "inbox", "lea@example.invalid", "contact@ms3dprint.fr", "<1@x>", -20, seen: false) with { Automated = true },
            Mail("b", "ionos", "inbox", "news@shop.invalid", "contact@ms3dprint.fr", "<2@x>", -10, seen: false) with { Automated = true },
        ], Own);
        Assert.True(mail.IsMain(Assert.Single(conversations, c => c.Address == "lea@example.invalid")));
        Assert.False(mail.IsMain(Assert.Single(conversations, c => c.Address == "news@shop.invalid")));
    }

    [Fact]
    public void OlderMessagesAskedForStayInTheCopy()
    {
        var old = DateTimeOffset.Now.AddDays(-400);
        var box = new MailCenter.Box();
        box.Folders["inbox"] = new() { Last = 9, Floor = 5 };
        box.Messages.AddRange([
            Mail("a", "ionos", "inbox", "lea@example.invalid", "contact@ms3dprint.fr", "<1@x>", 0) with { Uid = 5, At = old },
            Mail("b", "ionos", "inbox", "lea@example.invalid", "contact@ms3dprint.fr", "<2@x>", 0) with { Uid = 3, At = old },
            Mail("c", "ionos", "sent", "contact@ms3dprint.fr", "lea@example.invalid", "<3@x>", 0) with { Uid = 7, At = old },
        ]);
        Assert.True(MailCenter.Prune(box, DateTimeOffset.Now));
        Assert.Equal(["<1@x>"], box.Messages.Select(m => m.MessageId));
    }

    [Fact]
    public void TablesAndQuotesAreStyledInlineAndReadInText()
    {
        var html = MailCenter.Inline("<table><tbody><tr><th>Pièce</th><td colspan=\"2\">2 €</td></tr></tbody></table><blockquote>Avant</blockquote><td style=\"x\">gardé</td>");
        Assert.StartsWith("<table style=\"border-collapse:collapse", html);
        Assert.Contains("<th style=\"border:1px solid #ccc", html);
        Assert.Contains("<td style=\"border:1px solid #ccc;padding:4px 8px;text-align:left;vertical-align:top\" colspan=\"2\">", html);
        Assert.Contains("<blockquote style=\"margin:0 0 0 .8ex", html);
        Assert.Contains("<td style=\"x\">gardé", html);
        Assert.Equal("Pièce\t2 €", MailCenter.PlainText("<table><tr><th>Pièce</th><td>2 €</td></tr></table>"));
    }

    [Fact]
    public void TheWindowForWritingOpensAtTheLastSizeChosen()
    {
        var path = Path.Combine(Path.GetTempPath(), "manager-interface-" + Guid.NewGuid() + ".json");
        try
        {
            Assert.True(new Platform.UiPreferences(path).ComposeLarge);
            new Platform.UiPreferences(path).ComposeLarge = false;
            Assert.False(new Platform.UiPreferences(path).ComposeLarge);
            var state = new Platform.ComposeState { Opening = "" };
            state.Show();
            Assert.Equal("", state.Size);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void ListsKeepTheirLinesInTheTextVersion() =>
        Assert.Equal("Bonjour\n• un\n• deux\nMerci", MailCenter.PlainText("<div>Bonjour</div><ul><li>un</li><li>deux</li></ul><div>Merci</div>"));

    [Fact]
    public void HtmlOnlyMessagesKeepTheirLinesWithoutMarkup()
    {
        var text = MailCenter.PlainText("<style>p{color:red}</style><p>Bonjour&nbsp;Max,</p><div>Merci pour le <b>devis</b>.<br>Léa</div><script>alert(1)</script>");
        Assert.Equal("Bonjour Max,\nMerci pour le devis.\nLéa", text);
    }

    private MailCenter Open() => new(folder, Scramble, Scramble);
    private static byte[] Scramble(byte[] bytes) => [.. bytes.Select(b => (byte)(b ^ 0x5A))];

    [Fact]
    public async Task AccountsAreKeptEncryptedAndAdoptedOnce()
    {
        var center = Open();
        center.Adopt("ionos", "contact@ms3dprint.fr", "secret-ionos");
        center.Adopt("ionos", "contact@ms3dprint.fr", "autre");
        Assert.Single(center.Accounts);
        Assert.DoesNotContain("secret-ionos", File.ReadAllText(Path.Combine(folder, "comptes")));

        var reopened = Open();
        Assert.Equal("secret-ionos", Assert.Single(reopened.Accounts).Password);
        await reopened.RemoveAccountAsync(reopened.Accounts[0].Id);

        // A box removed by hand is not brought back by the adoption at the next start.
        var next = Open();
        next.Adopt("ionos", "contact@ms3dprint.fr", "secret-ionos");
        Assert.Empty(next.Accounts);
    }

    [Fact]
    public void NewslettersAndRobotsAreToldApartFromPeople()
    {
        var list = new MimeKit.HeaderList { { "List-Unsubscribe", "<mailto:stop@shop.invalid>" } };
        var bulk = new MimeKit.HeaderList { { "Precedence", "bulk" } };
        var auto = new MimeKit.HeaderList { { "Auto-Submitted", "auto-replied" } };
        var person = new MimeKit.HeaderList { { "Auto-Submitted", "no" } };
        Assert.True(MailCenter.IsAutomated("news@shop.invalid", list));
        Assert.True(MailCenter.IsAutomated("contact@shop.invalid", bulk));
        Assert.True(MailCenter.IsAutomated("lea@example.invalid", auto));
        Assert.True(MailCenter.IsAutomated("no-reply@bank.invalid", null));
        Assert.True(MailCenter.IsAutomated("notifications+abc@github.invalid", null));
        Assert.False(MailCenter.IsAutomated("lea@example.invalid", person));
        Assert.False(MailCenter.IsAutomated("newsroom.dupont@example.invalid", null));

        // A conversation we answered is never filed under « Autres ».
        var newsletter = Mail("a", "ionos", "inbox", "news@shop.invalid", "contact@ms3dprint.fr", "<1@x>", -30) with { Automated = true };
        Assert.True(Assert.Single(MailCenter.Group([newsletter], Own)).Automated);
        var answered = Mail("b", "ionos", "sent", "contact@ms3dprint.fr", "news@shop.invalid", "<2@x>", -20);
        Assert.False(Assert.Single(MailCenter.Group([newsletter, answered], Own)).Automated);
    }

    [Fact]
    public void ModelsTakeTheFirstNameAndTheReviewLink()
    {
        var values = new Dictionary<string, string> { ["prenom"] = "Léa", ["lien_avis"] = "https://g.page/r/x", ["client"] = "Garage <Dupont>" };
        Assert.Equal("Bonjour Léa,<br>Un avis : https://g.page/r/x", Pages.Discussions.Fill("Bonjour {prenom},<br>Un avis : {lien_avis}", values));
        // Without a value the variable leaves with its space; an unknown one stays as typed; values are encoded in HTML, not in a subject.
        Assert.Equal("Bonjour, réf. pour Garage &lt;Dupont&gt; {inconnue}", Pages.Discussions.Fill("Bonjour {prenom}, réf.{reference} pour {client} {inconnue}", new Dictionary<string, string> { ["prenom"] = "", ["reference"] = "", ["client"] = "Garage <Dupont>" }));
        Assert.Equal("Commande Garage <Dupont>", Pages.Discussions.Fill("Commande {client}", values, html: false));
    }

    [Fact]
    public void TheCopyKeepsOneYear()
    {
        var now = DateTimeOffset.Now;
        var box = new MailCenter.Box
        {
            Messages = [Mail("a", "ionos", "inbox", "lea@example.invalid", "contact@ms3dprint.fr", "<1@x>", 0) with { At = now.AddDays(-400) },
                Mail("b", "ionos", "inbox", "lea@example.invalid", "contact@ms3dprint.fr", "<2@x>", 0) with { At = now.AddDays(-10) }],
            Closed = new() { ["old@example.invalid"] = now.AddDays(-400), ["lea@example.invalid"] = now.AddDays(-5) }
        };
        Assert.True(MailCenter.Prune(box, now));
        Assert.Equal("<2@x>", Assert.Single(box.Messages).MessageId);
        Assert.Equal("lea@example.invalid", Assert.Single(box.Closed).Key);
        Assert.False(MailCenter.Prune(box, now));
    }

    [Fact]
    public void TheCopyIsReadCompressedOrAsWrittenBefore()
    {
        var json = System.Text.Encoding.UTF8.GetBytes("{\"messages\":[" + string.Join(",", Enumerable.Repeat("{\"html\":\"<p>Bonjour</p>\"}", 200)) + "]}");
        var packed = MailCenter.Pack(json);
        Assert.True(packed.Length < json.Length / 5);
        Assert.Equal(json, MailCenter.Unpack(packed));
        Assert.Equal(json, MailCenter.Unpack(json)); // a copy written before December 2026
    }

    [Fact]
    public void ConversationsAreGroupedOncePerCopy()
    {
        Directory.CreateDirectory(folder);
        var options = new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web);
        File.WriteAllBytes(Path.Combine(folder, "comptes"), System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(
            new[] { new MailCenter.Account("box", "ionos", "contact@ms3dprint.fr", "x") }, options));
        File.WriteAllBytes(Path.Combine(folder, "box.boite"), System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new MailCenter.Box
        {
            Messages = [Mail("a", "box", "inbox", "lea@example.invalid", "contact@ms3dprint.fr", "<1@x>", -5)]
        }, options));
        using var mail = new MailCenter(folder, b => b, b => b);

        Assert.Same(mail.Conversations(), mail.Conversations());
        Assert.Single(mail.Conversations());
        Assert.NotSame(mail.Conversations(), mail.Conversations("inbox", "box"));
    }

    [Fact]
    public async Task RequestsTakeTheirAnswersFromTheBoxesOfDiscussions()
    {
        // A box as Discussions keeps it: an answer to a request, a mail from its sender, a newsletter.
        Directory.CreateDirectory(folder);
        var options = new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web);
        File.WriteAllBytes(Path.Combine(folder, "comptes"), System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(
            new[] { new MailCenter.Account("box", "ionos", "contact@ms3dprint.fr", "x") }, options));
        var box = new MailCenter.Box { Messages = [
            Mail("a", "box", "inbox", "lea@example.invalid", "contact@ms3dprint.fr", "<1@x>", -30) with { Subject = "Re: [MS3-2412-001] Votre demande" },
            Mail("b", "box", "inbox", "lucas@example.invalid", "contact@ms3dprint.fr", "<2@x>", -20) with { Subject = "Une question" },
            Mail("c", "box", "inbox", "news@shop.invalid", "contact@ms3dprint.fr", "<3@x>", -10) with { Automated = true },
            Mail("d", "box", "sent", "contact@ms3dprint.fr", "lea@example.invalid", "<4@x>", -5) with { Subject = "[MS3-2412-001] La suite" } ] };
        File.WriteAllBytes(Path.Combine(folder, "box.boite"), System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(box, options));

        var root = Path.Combine(folder, "demandes");
        Directory.CreateDirectory(root);
        var state = new QuoteInbox.State();
        state.Items["MS3-2412-001"] = new(new("MS3-2412-001", DateTimeOffset.Now.ToUnixTimeSeconds(), "Figurine", "Léa Martin", "autre@example.invalid", "",
            "Une figurine", "", "devis_envoye", "", 0, "", 3, []), []);
        state.Items["MS3-2412-002"] = new(new("MS3-2412-002", DateTimeOffset.Now.ToUnixTimeSeconds(), "Support", "Lucas Petit", "lucas@example.invalid", "",
            "Un support", "", "nouveau", "", 0, "", 3, []), []);
        File.WriteAllBytes(Path.Combine(root, "demandes.json"), System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(state, MS3DPRINT.Manager.Core.Workshop.Requests.Json));
        using var quotes = new QuoteInbox(root, b => b, b => b) { Mailbox = new MailCenter(folder, b => b, b => b) };

        await quotes.SyncMailAsync();
        await quotes.SyncMailAsync(); // nothing taken twice

        // Only links: the answer and what was sent with the reference, never their text (it stays in Discussions).
        var mails = quotes.Current.Mail.Where(m => m.Ref is not null).ToArray();
        Assert.Equal(["<1@x>", "<4@x>"], mails.Select(m => m.Id).Order());
        Assert.All(mails, m => Assert.Equal("MS3-2412-001", m.Ref));
        Assert.All(mails, m => Assert.Equal("", m.Text));
        Assert.Equal("sent", mails.Single(m => m.Id == "<4@x>").State);
        Assert.Contains(quotes.Current.Items["MS3-2412-001"].Journal, j => j.Text.StartsWith("Réponse reçue"));
        Assert.Equal("contact@ms3dprint.fr", quotes.MailAddress);

        // The sender of a request in progress, without reference: only suggested; Discussions offers to join it, once.
        var lucas = quotes.Mailbox!.Find("<2@x>")!.Value.Conversation;
        Assert.Null(quotes.LinkedRequest(lucas.Messages));
        Assert.Equal("MS3-2412-002", quotes.SuggestionFor(lucas.Messages)?.Ref);
        Assert.Equal("MS3-2412-002", quotes.OpenRequest("Lucas@example.invalid")!.Data.Ref);
        await quotes.LinkAsync("MS3-2412-002", lucas.Messages);
        await quotes.LinkAsync("MS3-2412-001", lucas.Messages); // already joined: not taken by another request
        Assert.Equal("MS3-2412-002", quotes.LinkedRequest(lucas.Messages));
        Assert.Equal(3, quotes.Current.Mail.Count);
    }

    [Fact]
    public void AnHtmlMessageIsShownWithoutScriptRedirectOrDistantImages()
    {
        var html = "<meta http-equiv=\"refresh\" content=\"0;url=https://x.invalid\"><p>Bonjour</p><img src=\"https://x.invalid/a.png\">";
        var frame = Pages.Discussions.Frame(html, images: false);
        Assert.DoesNotContain("refresh", frame);
        Assert.Contains("default-src 'none'", frame);
        Assert.Contains("img-src data:\"", frame);
        Assert.Contains("<p>Bonjour</p>", frame);
        Assert.Contains("img-src data: https: http:", Pages.Discussions.Frame(html, images: true));
    }

    [Fact]
    public void ImagesOfTheMessageItselfArePutInAsDataAddresses()
    {
        var html = "<img src=\"cid:logo@ionos\"><img src='cid:logo@ionos10'><img src=\"cid:big\">";
        byte[] png = [1, 2, 3];
        var shown = MailCenter.WithImages(html, [("logo@ionos", "image/png", png), ("big", "image/jpeg", new byte[4000])], budget: 1000);
        Assert.Contains("src=\"data:image/png;base64,AQID\"", shown);
        // Another identifier that starts the same is left alone, and an image over the budget stays a cid: address.
        Assert.Contains("cid:logo@ionos10", shown);
        Assert.Contains("cid:big", shown);
        Assert.Equal(html, MailCenter.WithImages(html, [], 1000));
    }

    [Fact]
    public void QuotedHistoryIsFoldedAndPlainMailsTakeThePageColours()
    {
        var reply = "<div dir=\"ltr\">Merci !<br>-- <br>Yannick</div><div class=\"gmail_quote\"><table><tr><td>bannière</td></tr></table></div>";
        Assert.True(Pages.Discussions.IsPlain(reply));
        Assert.False(Pages.Discussions.IsPlain("<table><tr><td>Newsletter</td></tr></table>"));
        // A layout of coloured blocks without a table keeps its colours.
        Assert.False(Pages.Discussions.IsPlain("<div style=\"background-color:#0b3d91;color:#fff\">Votre commande</div>"));
        var folded = Pages.Discussions.Frame(reply, images: false, quotes: false);
        Assert.Contains(".gmail_quote,", folded);
        Assert.Contains("display:none!important", folded);
        Assert.DoesNotContain("-- <br>", folded);
        Assert.DoesNotContain("blockquote[type=cite]", Pages.Discussions.Frame(reply, images: false, quotes: true));
        Assert.Equal(-1, Pages.Discussions.QuoteStart("<p>Bonjour</p>"));

        var (own, cited) = Pages.Discussions.SplitText("Bonjour,\nC'est noté.\n-- \nYannick\n\nLe 8 déc. 2026 à 17:04, Maxime a écrit :\n> Voici le devis");
        Assert.Equal("Bonjour,\nC'est noté.\nYannick", own);
        Assert.StartsWith("\n\nLe 8 déc.", cited);
    }

    [Fact]
    public void TheSignatureFollowsTheText()
    {
        var center = Open();
        center.SaveWriting(MailCenter.DefaultWriting with { Signature = "<b>Maxime</b><br>MS3DPRINT" });
        Assert.Equal("Bonjour<br><br><div class=\"signature\" style=\"line-height:normal\"><b>Maxime</b><br>MS3DPRINT</div>", center.SignHtml("Bonjour"));
        // A signature typed as text before keeps its lines, as HTML.
        center.SaveWriting(MailCenter.DefaultWriting with { Signature = "Maxime\nMS3DPRINT & co" });
        Assert.Equal("Maxime<br>MS3DPRINT &amp; co", center.ReadWriting().Signature);
        center.SaveWriting(MailCenter.DefaultWriting with { Signature = "" });
        Assert.Equal("Bonjour", center.SignHtml("Bonjour"));
        // A logo alone is a signature; HTML code typed into the former formatted editor becomes code again.
        center.SaveWriting(MailCenter.DefaultWriting with { Signature = "<img src=\"https://ms3dprint.fr/logo.png\">" });
        Assert.Contains("logo.png", center.SignHtml("Bonjour"));
        center.SaveWriting(MailCenter.DefaultWriting with { Signature = "<div>&lt;table&gt;&lt;tr&gt;&lt;td&gt;Maxime&lt;/td&gt;&lt;/tr&gt;&lt;/table&gt;</div>" });
        Assert.Equal("<table><tr><td>Maxime</td></tr></table>", center.ReadWriting().Signature);
        // Thunderbird's signature is a whole page: only its styles and its body go into the message.
        Assert.Equal("<style>td{color:red}</style><table><tr><td>Maxime</td></tr></table>",
            MailCenter.Embeddable("<html>\n<head><style type=\"text/css\">\n</style><style>td{color:red}</style></head>\n<body>\n<table><tr><td>Maxime</td></tr></table>\n</body></html>"));
        Assert.Equal("<b>Maxime</b>", MailCenter.Embeddable("<b>Maxime</b>"));
    }

    public void Dispose() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
}
