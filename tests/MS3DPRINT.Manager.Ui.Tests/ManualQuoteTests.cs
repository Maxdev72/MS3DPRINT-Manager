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
    public async Task WaitingMailCanStartARequest()
    {
        Directory.CreateDirectory(Root);
        var state = new QuoteInbox.State();
        state.Mail.Add(new("m1", null, "client@example.invalid", "Ma pièce", "Bonjour", DateTimeOffset.Now, "received"));
        File.WriteAllBytes(Path.Combine(Root, "demandes.json"), System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(state,
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web) { PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.SnakeCaseLower }));
        using var inbox = Open();
        var reference = await inbox.CreateAsync("mail", "Client", "client@example.invalid", "", "", "Bonjour", "m1");
        Assert.Equal(reference, inbox.Current.Mail.Single().Ref);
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
