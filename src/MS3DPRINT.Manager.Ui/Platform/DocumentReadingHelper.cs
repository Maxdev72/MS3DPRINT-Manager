using System.Globalization;
using Microsoft.JSInterop;
using MS3DPRINT.Manager.Core.Recognition;
using MS3DPRINT.Manager.Core.Revenues;

namespace MS3DPRINT.Manager.Ui.Platform;

/// <summary>What the entry forms share to read an invoice, a receipt or a screenshot (DocumentReadingUi of the current version).</summary>
public static class DocumentReadingHelper
{
    public const string Filter = "Facture, ticket ou capture (PDF ou image)|*.pdf;*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff;*.webp";
    private static readonly string[] Extensions = [".pdf", ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff", ".webp"];
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    public static bool IsReadable(string path) => Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    /// <summary>Who the user is, so the reader tells a purchase from a revenue and never takes the user for the other party.</summary>
    public static AnalysisContext Context(string root, IReadOnlyList<string> clients, IReadOnlyList<string> suppliers)
    {
        RevenueHeader header;
        try { header = new RevenueHeaderStore(root).Load(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or System.Text.Json.JsonException) { header = new(); }
        return new AnalysisContext
        {
            OwnBusinessName = header.BusinessName, OwnOwnerName = header.OwnerName, OwnSiret = header.Siret,
            KnownClients = clients, KnownSuppliers = suppliers, Today = DateOnly.FromDateTime(DateTime.Today)
        };
    }

    /// <summary>The screenshot on the clipboard saved as a temporary PNG, kept afterwards as the supporting document; null when there is none.</summary>
    public static async Task<string?> PasteAsync(IJSRuntime js)
    {
        if (await js.InvokeAsync<string?>("ms3d.clipboardImage") is not { Length: > 0 } base64) return null;
        var folder = Path.Combine(Path.GetTempPath(), "MS3DPRINT-captures");
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, $"capture-{DateTime.Now:yyyyMMdd-HHmmss}.png");
        await File.WriteAllBytesAsync(path, Convert.FromBase64String(base64));
        return path;
    }

    public static string Describe(DocumentReading reading, DocumentDirection expected)
        => ReadingSummary.Describe(reading, expected).Replace("dans les achats", "dans la page Achats").Replace("dans les recettes", "dans la page Recettes");

    public static string Money(decimal value) => value.ToString("0.00", French);
}
