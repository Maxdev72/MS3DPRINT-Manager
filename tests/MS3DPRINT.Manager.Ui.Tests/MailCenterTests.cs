using MS3DPRINT.Manager.Services;

namespace MS3DPRINT.Manager.Ui.Tests;

/// <summary>Discussions: the boxes shown as one conversation per correspondent (no server here, only the local copy).</summary>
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
        Assert.Equal("Bonjour Léa,\nUn avis : https://g.page/r/x", Pages.Discussions.Fill("Bonjour {prenom},\nUn avis : {lien_avis}", "Léa", "https://g.page/r/x"));
        Assert.Equal("Bonjour,\nUn avis : {lien_avis}", Pages.Discussions.Fill("Bonjour {prenom},\nUn avis : {lien_avis}", "", " "));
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
        MailCenter.Prune(box, now);
        Assert.Equal("<2@x>", Assert.Single(box.Messages).MessageId);
        Assert.Equal("lea@example.invalid", Assert.Single(box.Closed).Key);
    }

    public void Dispose() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
}
