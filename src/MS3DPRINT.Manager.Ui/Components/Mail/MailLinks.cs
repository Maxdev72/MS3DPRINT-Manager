using System.Globalization;
using MS3DPRINT.Manager.Core.Clients;
using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Services;

namespace MS3DPRINT.Manager.Ui.Components.Mail;

/// <summary>What the workshop knows of a correspondent (its client, request, projects) and the {variables} of the models.</summary>
public static class MailLinks
{
    private static readonly CultureInfo French = new("fr-FR");

    public static QuoteInbox.LocalQuote? RequestOf(QuoteInbox? inbox, string address) => inbox?.Current.Items.Values
        .Where(x => x.Data.Email.Equals(address, StringComparison.OrdinalIgnoreCase)).MaxBy(x => x.Data.CreatedAt);

    public static ClientSummary? ClientOf(IEnumerable<ClientSummary> clients, string address) => clients.FirstOrDefault(c =>
        c.Profile?.PrimaryContact?.Email is { } email && email.Trim().Equals(address, StringComparison.OrdinalIgnoreCase));

    public static IReadOnlyList<ProjectSummary> ProjectsOf(IEnumerable<ProjectSummary> projects, ClientSummary client) =>
        [.. projects.Where(p => p.ClientPath.Equals(client.ClientPath, StringComparison.OrdinalIgnoreCase)).OrderByDescending(p => p.FolderName, StringComparer.OrdinalIgnoreCase)];

    /// <summary>What the variables become for a correspondent (an address): first name, client, reference of its request or last project, today, review page.</summary>
    public static Dictionary<string, string> Values(string address, string name, IEnumerable<ClientSummary> clients, IEnumerable<ProjectSummary> projects,
        QuoteInbox? inbox, MailCenter.Writing writing)
    {
        var client = ClientOf(clients, address);
        var firstName = client?.Profile?.PrimaryContact?.FirstName?.Trim() is { Length: > 0 } contact ? contact
            : client is not null || name.Length == 0 || name.Equals(address, StringComparison.OrdinalIgnoreCase) ? "" : name.Split(' ')[0];
        var reference = RequestOf(inbox, address)?.Data.Ref ?? (client is null ? null : ProjectsOf(projects, client).FirstOrDefault()?.Reference) ?? "";
        var values = new Dictionary<string, string>
        {
            ["prenom"] = firstName,
            ["client"] = client?.DisplayName ?? (name.Equals(address, StringComparison.OrdinalIgnoreCase) ? "" : name),
            ["reference"] = reference,
            ["date"] = DateTime.Today.ToString("d MMMM yyyy", French)
        };
        // Without a page set, {lien_avis} stays visible so the message is not sent with a hole.
        if (writing.ReviewLink.Contains("http")) values["lien_avis"] = writing.ReviewLink.Trim();
        return values;
    }
}
