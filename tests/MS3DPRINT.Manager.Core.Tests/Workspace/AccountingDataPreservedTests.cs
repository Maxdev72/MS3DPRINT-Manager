using MS3DPRINT.Manager.Core.Clients;
using MS3DPRINT.Manager.Core.Files;
using MS3DPRINT.Manager.Core.Mobile;
using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Search;
using MS3DPRINT.Manager.Core.Storage;
using MS3DPRINT.Manager.Core.Workspace;
using MS3DPRINT.Manager.Desktop;

namespace MS3DPRINT.Manager.Core.Tests.Workspace;

/// <summary>
/// Accounting left the software (Indy is the reference), but the files it wrote stay in the workshop:
/// nothing that walks the workshop may delete, move or rewrite them, and moving a workshop still carries them.
/// </summary>
public sealed class AccountingDataPreservedTests : IDisposable
{
    private readonly string _base = Path.Combine(Path.GetTempPath(), "accounting-kept-" + Guid.NewGuid().ToString("N"));
    private string Root => Path.Combine(_base, "atelier");

    private const string PurchaseLine = """{"Type":"entry","Entry":{"Id":"11111111-1111-1111-1111-111111111111","PurchasedOn":"2026-03-02","Supplier":"Bambu Lab","Label":"Bobines","Amount":40.0,"PaymentMethod":"Carte","Reference":"F-1","DocumentPath":".ms3dprint-manager/purchases/pieces/2026/ticket.pdf","ProjectRef":null,"RecordedAt":"2026-03-02T10:00:00+00:00"}}""";
    private const string RevenueLine = """{"Type":"entry","Entry":{"Id":"22222222-2222-2222-2222-222222222222","ReceivedOn":"2026-03-05","Label":"Support","Amount":120.0,"InvoicePdfPath":"06_FOURNISSEURS/Bambu Lab/04_FACTURES/2026/facture.pdf","RecordedAt":"2026-03-05T10:00:00+00:00"}}""";

    // The former accounting files, with the paths the removed code wrote (inventory, section 8).
    private static readonly string[] Metadata =
    [
        ".ms3dprint-manager/purchases/2026.jsonl",
        ".ms3dprint-manager/purchases/pieces/2026/ticket.pdf",
        ".ms3dprint-manager/revenues/2026.jsonl",
        ".ms3dprint-manager/revenues/pieces/2026/recu.pdf",
        ".ms3dprint-manager/expense-plans/33333333-3333-3333-3333-333333333333.json",
        ".ms3dprint-manager/activity-thresholds.json",
        ".ms3dprint-manager/revenue-header.json",
        "06_FOURNISSEURS/Bambu Lab/04_FACTURES/2026/facture.pdf",
        "08_COMPTABILITE/releve.pdf",
    ];
    private static readonly string[] Exchange =
    [
        "Echanges mobile/achat-2026-03-02-11111111.json",
        "Echanges mobile/achat-2026-03-02-11111111.jpg",
        "Echanges mobile/recette-2026-03-05-22222222.json",
        "Echanges mobile/recette-2026-03-05-22222222.pdf",
    ];

    private Dictionary<string, byte[]> Seed(bool withExchange)
    {
        var files = withExchange ? Metadata.Concat(Exchange) : Metadata;
        foreach (var file in files)
        {
            var path = Path.Combine(Root, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var text = file.EndsWith("purchases/2026.jsonl", StringComparison.Ordinal) ? PurchaseLine + "\n"
                : file.EndsWith("revenues/2026.jsonl", StringComparison.Ordinal) ? RevenueLine + "\n"
                : file.EndsWith("revenue-header.json", StringComparison.Ordinal) ? """{"BusinessName":"Atelier fictif","Siret":"00000000000000"}"""
                : file.EndsWith(".json", StringComparison.Ordinal) ? "{\"kept\":true}" : "%PDF-1.4 kept " + file;
            File.WriteAllText(path, text);
        }
        Directory.CreateDirectory(Path.Combine(Root, "07_ADMINISTRATIF"));
        File.WriteAllText(Path.Combine(Root, "07_ADMINISTRATIF", "a-jeter.txt"), "x");
        return files.ToDictionary(f => f, f => File.ReadAllBytes(Path.Combine(Root, f)));
    }

    private void AssertUnchanged(Dictionary<string, byte[]> before, string? root = null)
    {
        foreach (var (file, bytes) in before)
        {
            var path = Path.Combine(root ?? Root, file);
            Assert.True(File.Exists(path), file + " a disparu");
            Assert.Equal(bytes, File.ReadAllBytes(path));
        }
    }

    [Fact]
    public void Services_that_walk_the_workshop_never_touch_former_accounting_files()
    {
        var before = Seed(withExchange: true);

        // Exchange folder: task changes are processed next to the old achat-*/recette-* files.
        _ = new MobileTaskProcessor(Root).Process();
        Assert.False(Directory.Exists(Path.Combine(MobileInbox.FolderFor(Root), MobileExchange.ProcessedFolderName)));

        // File catalog and search.
        Assert.Contains(new ProjectFileBrowser().List(Root, Path.Combine(Root, "08_COMPTABILITE")), e => e.Name == "releve.pdf");
        var paths = new WorkspaceMetadataPaths(Root);
        _ = new GlobalSearchService(new ClientCatalog(new ClientProfileStore(paths)), new ProjectCatalog(new ProjectProfileStore(paths))).Search(Root, "facture");

        // Trash: another document goes to the trash and comes back.
        var files = new ManagedFileService(Root);
        var trashed = files.Trash(Path.Combine(Root, "07_ADMINISTRATIF", "a-jeter.txt"));
        Assert.Single(files.ListTrash());
        files.Restore(trashed.Id);

        AssertUnchanged(before);
    }

    public void Dispose() { if (Directory.Exists(_base)) Directory.Delete(_base, recursive: true); }
}
