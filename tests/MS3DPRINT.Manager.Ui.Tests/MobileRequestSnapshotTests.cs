using System.Text.Json;
using MS3DPRINT.Manager.Core.Mobile;
using MS3DPRINT.Manager.Services;

namespace MS3DPRINT.Manager.Ui.Tests;

public sealed class MobileRequestSnapshotTests
{
    [Fact]
    public async Task Mobile_publication_uses_pending_followup_and_does_not_export_mail_credentials()
    {
        var root = Path.Combine(Path.GetTempPath(), "mobile-request-" + Guid.NewGuid());
        Directory.CreateDirectory(root);
        try
        {
            using var inbox = new QuoteInbox(root, bytes => bytes, bytes => bytes);
            var quote = new QuoteInbox.Quote("MS3-TEST", 1700000000, "Impression", "Client Test", "client@example.invalid", "0600000000",
                "Une pièce", "", "nouveau", "Répondre", 0, "", 1, []);
            var state = new QuoteInbox.State();
            state.Items.Add(quote.Ref, new(quote, [], new("clé-privée", new("devis_envoye", "Relancer", 1800000000, "", 1))));
            File.WriteAllBytes(Path.Combine(root, "demandes.json"), JsonSerializer.SerializeToUtf8Bytes(state,
                new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower }));
            var exported = Assert.Single(await inbox.ExportMobileAsync());
            Assert.Equal("devis_envoye", exported.Status);
            Assert.Equal(1800000000, exported.NextActionAt);
            Assert.True(exported.PendingSync);
            Assert.DoesNotContain("clé-privée", JsonSerializer.Serialize(exported));
        }
        finally { Directory.Delete(root, true); }
    }
}
