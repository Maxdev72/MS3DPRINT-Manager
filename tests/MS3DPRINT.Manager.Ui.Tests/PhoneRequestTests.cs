using System.Security.Cryptography;
using System.Text.Json;
using MS3DPRINT.Manager.Core.Workshop;
using MS3DPRINT.Manager.Services;

namespace MS3DPRINT.Manager.Ui.Tests;

/// <summary>The PC and the phone share the requests through the workshop folder (Nextcloud): here a plain folder stands in for it.</summary>
public sealed class PhoneRequestTests : IDisposable
{
    private readonly string workshop = Path.Combine(Path.GetTempPath(), "manager-phone-" + Guid.NewGuid());
    private string Root => Path.Combine(workshop, "data", "quote-inbox");
    private string Phone => Path.Combine(workshop, "telephone");
    private QuoteInbox OpenPc() => new(Root, bytes => bytes, bytes => bytes, workshop);
    private RequestBoard OpenPhone() => new(Phone, new FolderRemote(workshop));

    private void SiteRequest(string reference)
    {
        Directory.CreateDirectory(Root);
        var state = new QuoteInbox.State();
        state.Items[reference] = new(new(reference, DateTimeOffset.Now.ToUnixTimeSeconds(), "Figurine", "Lucas Petit", "lucas@example.invalid", "", "Une figurine",
            "", "nouveau", "", 0, "", 3, []), [new(DateTimeOffset.Now, "Demande reçue")]);
        state.LastSync = DateTimeOffset.Now;
        File.WriteAllBytes(Path.Combine(Root, "demandes.json"), JsonSerializer.SerializeToUtf8Bytes(state, Requests.Json));
    }

    [Fact]
    public async Task PhoneSeesEveryRequestAndItsChangesReachThePc()
    {
        SiteRequest("MS3-2412-001");
        using var pc = OpenPc();
        await pc.EditAsync("MS3-2412-001", "Vu", null, null, null, null);
        var manual = await pc.CreateAsync("telephone", "Camille Durand", "", "06 00 00 00 00", "Pièce", "Support de lampe");

        var phone = OpenPhone();
        await phone.RefreshAsync();
        Assert.Null(phone.Problem);
        Assert.Equal(new[] { "MS3-2412-001", manual }.Order(), phone.Items.Select(x => x.Data.Ref).Order());
        Assert.Equal("Site", Requests.SourceLabel(phone.Items.Single(x => x.Data.Ref == "MS3-2412-001").Data));

        var created = await phone.CreateAsync("whatsapp", "Jean Martin", "", "", "", "Bonjour, une pièce ?");
        Assert.Matches(@"^D-\d{4}-T001$", created);
        await phone.ChangeAsync(manual, "Rappelée", "a_chiffrer", "Préparer le devis", DateTimeOffset.Now);
        await phone.ChangeAsync("MS3-2412-001", "", "infos_demandees", "Relancer pour les informations", DateTimeOffset.Now);
        Assert.Equal(3, phone.PendingCount);
        Assert.All(phone.Items, x => Assert.True(x.Waiting));
        Assert.Equal("a_chiffrer", phone.Items.Single(x => x.Data.Ref == manual).Data.Status);

        // Offline, nothing is lost: a new board on the same phone still has them.
        Assert.Equal(3, OpenPhone().PendingCount);
        await phone.RefreshAsync();
        Assert.Equal(0, phone.PendingCount);

        await pc.SyncAsync();
        var item = pc.Current.Items[manual];
        Assert.Equal("a_chiffrer", item.Data.Status);
        Assert.Contains(item.Journal, x => x.Text == "Rappelée (téléphone)");
        Assert.Equal("infos_demandees", pc.Current.Items["MS3-2412-001"].Pending?.Update.Status);
        Assert.Equal("whatsapp", pc.Current.Items[created].Data.Source);
        Assert.Empty(Directory.EnumerateFiles(Path.Combine(workshop, ".ms3dprint-manager", "demandes", "intentions")));

        await phone.RefreshAsync();
        var seen = phone.Items.Single(x => x.Data.Ref == manual);
        Assert.False(seen.Waiting);
        Assert.Equal("a_chiffrer", seen.Data.Status);
    }

    [Fact]
    public async Task StaleChangeIsKeptInTheJournalInsteadOfApplied()
    {
        using var pc = OpenPc();
        var manual = await pc.CreateAsync("salon", "Atelier Moreau", "", "", "", "");
        var phone = OpenPhone();
        await phone.RefreshAsync();
        await phone.ChangeAsync(manual, "", "perdu", lostReason: "prix");
        await pc.EditAsync(manual, "", new("a_chiffrer", "Préparer le devis", 1, "", 1), null, null, null);
        await phone.RefreshAsync();
        await pc.SyncAsync();
        var item = pc.Current.Items[manual];
        Assert.Equal("a_chiffrer", item.Data.Status);
        Assert.Contains(item.Journal, x => x.Text.Contains("« Perdue » proposée depuis le téléphone, non appliquée"));
    }

    [Fact]
    public async Task ErasedSiteRequestLeavesTheWorkshopButHandEnteredOnesStay()
    {
        SiteRequest("MS3-2412-002");
        using var pc = OpenPc();
        await pc.EditAsync("MS3-2412-002", "Vu", null, null, null, null);
        var folder = Path.Combine(workshop, ".ms3dprint-manager", "demandes");
        Assert.True(File.Exists(Path.Combine(folder, "MS3-2412-002.json")));
        File.Delete(Path.Combine(Root, "demandes.json"));
        var manual = await pc.CreateAsync("autre", "Client", "", "", "", "");
        Assert.False(File.Exists(Path.Combine(folder, "MS3-2412-002.json")));
        Assert.True(File.Exists(Path.Combine(folder, manual + ".json")));
    }

    [Fact]
    public async Task NumberTakenElsewhereStaysOnThePhoneWithoutBlockingTheRest()
    {
        using var pc = OpenPc();
        var manual = await pc.CreateAsync("salon", "Atelier Moreau", "", "", "", "");
        var phone = OpenPhone();
        await phone.RefreshAsync();
        var created = await phone.CreateAsync("sms", "Jean Martin", "", "", "", "");
        var folder = Path.Combine(workshop, ".ms3dprint-manager", "demandes");
        File.WriteAllText(Path.Combine(folder, created + ".json"), File.ReadAllText(Path.Combine(folder, manual + ".json")).Replace(manual, created));
        await phone.ChangeAsync(manual, "Rappelé", null);
        await phone.RefreshAsync();
        Assert.Contains(created, phone.Problem);
        Assert.Equal(1, phone.PendingCount);
        Assert.Single(Directory.EnumerateFiles(Path.Combine(folder, "intentions")));
    }

    public void Dispose() { if (Directory.Exists(workshop)) Directory.Delete(workshop, true); }

    private sealed class FolderRemote(string root) : IWorkshopRemote
    {
        public string Identity => "test/" + root;
        private string Full(string path) => Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar));
        public Task<IReadOnlyList<WorkshopRemoteEntry>> ListAsync(string path, CancellationToken token = default) =>
            Task.FromResult<IReadOnlyList<WorkshopRemoteEntry>>(!Directory.Exists(Full(path)) ? [] : [.. Directory.EnumerateFiles(Full(path))
                .Select(file => new WorkshopRemoteEntry(path + "/" + Path.GetFileName(file), false, new FileInfo(file).Length,
                    Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)))[..16]))]);
        public Task<WorkshopRemoteFile?> ReadAsync(string path, int max, CancellationToken token = default) =>
            Task.FromResult(File.Exists(Full(path)) ? new WorkshopRemoteFile(File.ReadAllBytes(Full(path)), null) : null);
        public Task CreateAsync(string path, byte[] content, CancellationToken token = default)
        {
            if (File.Exists(Full(path)) && !File.ReadAllBytes(Full(path)).SequenceEqual(content)) throw new IOException("Déjà pris.");
            File.WriteAllBytes(Full(path), content);
            return Task.CompletedTask;
        }
        public Task EnsureDirectoryAsync(string path, CancellationToken token = default) { Directory.CreateDirectory(Full(path)); return Task.CompletedTask; }
    }
}
