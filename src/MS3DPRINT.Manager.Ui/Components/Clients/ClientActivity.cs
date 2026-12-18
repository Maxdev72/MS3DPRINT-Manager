using MS3DPRINT.Manager.Core.Clients;
using MS3DPRINT.Manager.Core.Estimates;
using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Tasks;
using MS3DPRINT.Manager.Services;

namespace MS3DPRINT.Manager.Ui.Components.Clients;

/// <summary>What the workshop holds for one client, found from what is already stored: its projects, the requests
/// with its address (or turned into one of its projects), the mails with those addresses, the estimates of its projects and its open tasks.</summary>
public sealed record ClientActivity(
    IReadOnlyList<MailCenter.Conversation> Mails,
    IReadOnlyList<QuoteInbox.LocalQuote> Requests,
    IReadOnlyList<EstimateProfile> Estimates,
    IReadOnlyList<WorkTask> Tasks)
{
    /// <summary>The sources that could not be read ("mails", "devis", "taches"): their tab says so instead of « aucun ».</summary>
    public IReadOnlySet<string> Unreadable { get; init; } = new HashSet<string>();

    public static ClientActivity For(ClientSummary client, IReadOnlyList<ProjectSummary> projects,
        IEnumerable<QuoteInbox.LocalQuote> requests, IEnumerable<MailCenter.Conversation> conversations,
        IEnumerable<EstimateProfile> estimates, IEnumerable<WorkTask> tasks)
    {
        var ignoreCase = StringComparer.OrdinalIgnoreCase;
        var paths = projects.Select(p => p.ProjectPath).ToHashSet(ignoreCase);
        var references = projects.Select(p => p.Reference).ToHashSet(ignoreCase);
        var projectIds = projects.Select(p => p.Profile?.Id).OfType<Guid>().ToHashSet();
        var email = Address(client.Profile?.PrimaryContact?.Email);

        var asked = requests.Where(r => r.Data.Status != "spam" && (
                (email.Length > 0 && Address(r.Data.Email) == email)
                || (r.ProjectPath is { } path && paths.Contains(path))
                || ignoreCase.Equals(r.ToConvert?.ClientPath, client.ClientPath)
                || ignoreCase.Equals(r.ClientPath, client.ClientPath)))
            .OrderByDescending(r => r.Data.CreatedAt).ToArray();
        var addresses = asked.Select(r => Address(r.Data.Email)).Append(email).Where(a => a.Length > 0).ToHashSet(ignoreCase);

        return new(
            conversations.Where(c => !c.Automated && addresses.Contains(Address(c.Address))).OrderByDescending(c => c.Last.At).ToArray(),
            asked,
            estimates.Where(e => e.ProjectReference is { } r && references.Contains(r)).OrderByDescending(e => e.CreatedAt).ToArray(),
            tasks.Where(t => !t.IsCompleted && !t.IsDeleted && ((client.Profile is { } p && t.ClientId == p.Id) || (t.ProjectId is { } id && projectIds.Contains(id))))
                .OrderBy(t => t.DueDate ?? DateOnly.MaxValue).ThenBy(t => t.Order).ToArray());
    }

    private static string Address(string? value) => (value ?? "").Trim().ToLowerInvariant();
}
