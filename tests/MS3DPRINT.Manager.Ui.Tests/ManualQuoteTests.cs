using MS3DPRINT.Manager.Services;

namespace MS3DPRINT.Manager.Ui.Tests;

/// <summary>Requests entered by hand: kept in the workshop, outside the site's private state, and never sent to the site.</summary>
public sealed class ManualQuoteTests : IDisposable
{
    private readonly string workshop = Path.Combine(Path.GetTempPath(), "manager-manual-" + Guid.NewGuid());
    private string Root => Path.Combine(workshop, "data", "quote-inbox");
    private string Folder => Path.Combine(workshop, ".ms3dprint-manager", "demandes");
    private QuoteInbox Open() => new(Root, bytes => bytes, bytes => bytes, workshop);

    [Fact]
    public async Task CreatedRequestLivesInTheWorkshopAndComesBack()
    {
        string reference;
        using (var inbox = Open())
            reference = await inbox.CreateAsync("telephone", "  Camille Durand ", "camille@example.invalid", "06 00 00 00 00", "Pièce", "Support de lampe");
        Assert.Matches(@"^D-\d{4}-001$", reference);
        Assert.True(File.Exists(Path.Combine(Folder, reference + ".json")));
        Assert.DoesNotContain(reference, File.ReadAllText(Path.Combine(Root, "demandes.json")));
        using var again = Open();
        await again.SyncAsync();
        var item = again.Current.Items[reference];
        Assert.Equal("Camille Durand", item.Data.FullName);
        Assert.Equal("Téléphone", QuoteInbox.SourceLabel(item.Data));
        Assert.Equal("nouveau", item.Data.Status);
        Assert.Equal(reference[..^3] + "002", await again.CreateAsync("salon", "Atelier Moreau", "", "", "", ""));
    }

    [Fact]
    public async Task StageChangeAppliesAtOnceWithoutWaitingForTheSite()
    {
        using var inbox = Open();
        var reference = await inbox.CreateAsync("mail", "Lucas Petit", "", "", "", "");
        await inbox.EditAsync(reference, "Rappelé", new("devis_envoye", "Première relance du devis", 1, "", 1), null, null, null);
        var item = inbox.Current.Items[reference];
        Assert.Null(item.Pending);
        Assert.Equal("devis_envoye", item.Data.Status);
        Assert.Equal(2, item.Data.StageVersion);
        Assert.Contains(item.Journal, entry => entry.Text == "Étape : Devis envoyé");
        Assert.Contains(item.Journal, entry => entry.Text == "Rappelé");
    }

    [Fact]
    public async Task PricingCreatesTheProjectButAnOlderRequestGetsNoneOnItsOwn()
    {
        using var inbox = Open();
        var priced = await inbox.CreateAsync("telephone", "Camille Durand", "camille@example.invalid", "", "Support", "Support de lampe");
        await inbox.EditAsync(priced, "", new("a_chiffrer", "Préparer le devis", 1, "", 1), null, null, null, new("Support de lampe", null));
        var older = await inbox.CreateAsync("salon", "Atelier Moreau", "", "", "", "");
        await inbox.EditAsync(older, "", new("a_chiffrer", "Préparer le devis", 1, "", 1), null, null, null);
        await inbox.SyncAsync();
        var item = inbox.Current.Items[priced];
        Assert.NotNull(item.ProjectPath);
        Assert.True(Directory.Exists(item.ProjectPath));
        Assert.Null(item.ToConvert);
        Assert.Contains(item.Journal, entry => entry.Text == "Projet créé : Support de lampe");
        Assert.Null(inbox.Current.Items[older].ProjectPath);
    }

    [Fact]
    public async Task WaitingMailCanStartARequest()
    {
        Directory.CreateDirectory(Root);
        using var inbox = Open();
        MailCenter.Message[] conversation = [new("k1", "box", "inbox", 1, "m1", "client@example.invalid", "Client", ["contact@ms3dprint.fr"], "Ma pièce", "Bonjour", DateTimeOffset.Now, true, [], [])];
        var reference = await inbox.CreateAsync("mail", "Client", "client@example.invalid", "", "", "Bonjour", conversation);
        Assert.Equal(reference, inbox.Current.Mail.Single().Ref);
        Assert.Equal(reference, inbox.LinkedRequest(conversation));
        Assert.Equal(reference, QuoteInbox.MatchMail(inbox.Current, $"Re: [{reference}] Ma pièce", []));
    }

    [Fact]
    public async Task InvalidEntriesAreRefusedAndBrokenFilesSkipped()
    {
        using var inbox = Open();
        await Assert.ThrowsAsync<ArgumentException>(() => inbox.CreateAsync("telephone", " ", "", "", "", ""));
        await Assert.ThrowsAsync<ArgumentException>(() => inbox.CreateAsync("pigeon", "Nom", "", "", "", ""));
        await Assert.ThrowsAsync<ArgumentException>(() => inbox.CreateAsync("telephone", "Nom", "pas-une-adresse", "", "", ""));
        Directory.CreateDirectory(Folder);
        File.WriteAllText(Path.Combine(Folder, "D-0000-001.json"), "{ à moitié");
        await inbox.SyncAsync();
        Assert.Empty(inbox.Current.Items);
        Assert.Equal("{ à moitié", File.ReadAllText(Path.Combine(Folder, "D-0000-001.json")));
    }

    public void Dispose()
    {
        if (Directory.Exists(workshop)) Directory.Delete(workshop, true);
    }
}
