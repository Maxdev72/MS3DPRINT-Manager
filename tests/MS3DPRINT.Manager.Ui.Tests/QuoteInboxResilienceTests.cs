using MS3DPRINT.Manager.Services;

namespace MS3DPRINT.Manager.Ui.Tests;

/// <summary>The requests' sync never stops for good on an unreadable local copy: it says so and tries again later.</summary>
public sealed class QuoteInboxResilienceTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "manager-demandes-" + Guid.NewGuid());

    [Fact]
    public async Task AnUnreadableCopyIsReportedNotThrown()
    {
        Directory.CreateDirectory(root);
        File.WriteAllBytes(Path.Combine(root, "demandes.json"), [1, 2, 3]);
        using var inbox = new QuoteInbox(root, b => b, _ => throw new System.Security.Cryptography.CryptographicException("clé d’un autre compte"));

        await inbox.SyncAsync();

        Assert.Contains("clé d’un autre compte", inbox.Error);
    }

    public void Dispose() { if (Directory.Exists(root)) Directory.Delete(root, true); }
}
