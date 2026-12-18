using MS3DPRINT.Manager.Core.Clients;
using MS3DPRINT.Manager.Services;
using MS3DPRINT.Manager.Ui.Pages;

namespace MS3DPRINT.Manager.Ui.Tests;

/// <summary>A request entered by hand is attached to a client of the workshop: proposed from its address or name, kept on the request.</summary>
public sealed class ClientAttachTests : IDisposable
{
    private static readonly DateTimeOffset At = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);
    private readonly string workshop = Path.Combine(Path.GetTempPath(), "manager-attach-" + Guid.NewGuid());

    private static ClientSummary Client(string code, string name, string? email) => new(@"C:\atelier\" + code, code, name, code, ClientKind.Professional,
        new ClientProfile(Guid.NewGuid(), ClientKind.Professional, code, code, name, null, null, null, null, new PrimaryContact(null, null, null, null, email), At, At), 0);

    private static readonly ClientSummary Mpo = Client("MPO", "MPO", "contact@mpo.fr"), Durand = Client("DUR", "Camille Durand", "camille@gmail.com"),
        Other = Client("AUT", "Autre Société", "info@autre.fr");

    [Fact]
    public void TheLikelyClientComesFromTheAddressTheDomainOrTheName()
    {
        ClientSummary[] all = [Durand, Mpo, Other];
        Assert.Equal([Mpo], Demandes.Likely(all, "Jérôme Mezière", "j.meziere@mpo.fr"));
        Assert.Equal([Durand], Demandes.Likely(all, "", "Camille@Gmail.com"));
        // A public domain says nothing of the company.
        Assert.Empty(Demandes.Likely(all, "Quelqu’un", "autre.personne@gmail.com"));
        Assert.Equal([Mpo], Demandes.Likely(all, " mpo ", ""));
        Assert.Equal([Other], Demandes.Likely(all, "Autre societe", ""));
    }

    [Fact]
    public async Task TheClientIsKeptOnTheRequestAndCanBeChanged()
    {
        string reference;
        using (var inbox = new QuoteInbox(Path.Combine(workshop, "data"), b => b, b => b, workshop))
            reference = await inbox.CreateAsync("mail", "MPO", "j.meziere@mpo.fr", "", "Outil", "Avec les fichiers", clientPath: Mpo.ClientPath);
        using var again = new QuoteInbox(Path.Combine(workshop, "data"), b => b, b => b, workshop);
        await again.SyncAsync();
        Assert.Equal(Mpo.ClientPath, again.Current.Items[reference].ClientPath);
        await again.UpdateManualAsync(reference, "mail", "MPO", "j.meziere@mpo.fr", "", "Outil", "Avec les fichiers", "");
        Assert.Null(again.Current.Items[reference].ClientPath);
        // Not attached: the field is left out of the file, which stays as before.
        Assert.DoesNotContain("client_path", File.ReadAllText(Path.Combine(workshop, ".ms3dprint-manager", "demandes", reference + ".json")));
    }

    [Fact]
    public async Task AnyRequestIsAttachedFromItsSheetAndTheJournalSaysSo()
    {
        using var inbox = new QuoteInbox(Path.Combine(workshop, "data"), b => b, b => b, workshop);
        var reference = await inbox.CreateAsync("telephone", "Jérôme", "", "", "", "");
        await inbox.SetClientAsync(reference, Mpo.ClientPath, "Rattachée au client MPO");
        Assert.Equal(Mpo.ClientPath, inbox.Current.Items[reference].ClientPath);
        await inbox.SetClientAsync(reference, null, "Détachée de son client");
        Assert.Null(inbox.Current.Items[reference].ClientPath);
        Assert.Equal(["Rattachée au client MPO", "Détachée de son client"], inbox.Current.Items[reference].Journal.Skip(1).Select(e => e.Text));
    }

    [Fact]
    public void TheClientSheetShowsTheRequestsAttachedToIt()
    {
        var request = new QuoteInbox.LocalQuote(new("D-2612-001", At.ToUnixTimeSeconds(), "", "MPO", "j.meziere@mpo.fr", "", "", "", "nouveau", "", 0, "", 1, [], Source: "mail"),
            [], ClientPath: Mpo.ClientPath);
        Assert.Single(Components.Clients.ClientActivity.For(Mpo, [], [request], [], [], []).Requests);
    }

    public void Dispose() { if (Directory.Exists(workshop)) Directory.Delete(workshop, true); }
}
