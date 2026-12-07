using MS3DPRINT.Manager.Core.Clients;
using MS3DPRINT.Manager.Core.Estimates;
using MS3DPRINT.Manager.Core.Mobile;
using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Workspace;
using MS3DPRINT.Manager.Core.Tasks;
using MS3DPRINT.Manager.Desktop.Dashboard;

namespace MS3DPRINT.Manager.Desktop;

/// <summary>Builds and publishes the read-only picture of the workshop that the phone consults. Names are shown as in the software.</summary>
public static class MobileSnapshotPublisher
{
    public static PcSnapshot Build(string workspaceRoot, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workspaceRoot);
        var root = Path.GetFullPath(workspaceRoot);
        var year = now.Year;

        var clients = SafeList(() => new ClientCatalog(new ClientProfileStore(new WorkspaceMetadataPaths(root))).Load(root));
        var projects = SafeList(() => new WorkspaceProjectReader().Load(root));
        var estimates = SafeList(() => new EstimateStore(root).LoadReadable());

        var quotes = estimates.Where(e => !string.IsNullOrWhiteSpace(e.ProjectReference))
            .GroupBy(e => e.ProjectReference!.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(e => e.CreatedAt).First().Result.FinalPrice, StringComparer.OrdinalIgnoreCase);

        var snapshotProjects = projects.Select(p => new SnapshotProject(p.Reference, p.Title(), p.ClientTitle(), (p.Status ?? ProjectStatus.Quote).ToString(), p.Profile?.DueDate,
            p.Priority.ToString(), p.IsArchived, quotes.TryGetValue(p.Reference, out var q) ? q : null, 0, 0)
            { Id = p.Profile?.Id, ClientId = p.Profile?.ClientId })
            .OrderBy(p => p.Archived).ThenByDescending(p => p.Reference, StringComparer.OrdinalIgnoreCase).ToArray();

        var tasks = SafeList(() => new TaskStore(new WorkspaceMetadataPaths(root)).LoadAll())
            .Concat(projects.Where(p => p.Profile is not null).SelectMany(p => TaskMigration.Legacy(p.Profile!)))
            .DistinctBy(t => t.Id).Where(t => !t.IsDeleted).OrderBy(t => t.Order)
            .Select(t =>
            {
                var project = t.ProjectId is { } id ? projects.FirstOrDefault(p => p.Profile?.Id == id) : null;
                var client = t.ClientId is { } clientId ? clients.FirstOrDefault(c => c.Profile?.Id == clientId) : null;
                return new SnapshotTask(t.Id, t.Title, t.Notes, t.DueDate, t.Priority.ToString(), t.IsCompleted,
                    project?.Reference, project?.Title(), client?.Title(), t.List, t.Steps)
                { UpdatedAt = t.UpdatedAt, ProjectId = t.ProjectId, ClientId = t.ClientId };
            }).ToArray();

        // Accounting left the software (Indy is the reference): the activity block and suppliers stay empty for format compatibility.
        return new PcSnapshot(now, "Mon atelier",
            clients.Select(c => new SnapshotClient(c.Title(), string.IsNullOrWhiteSpace(c.ClientCode) ? null : c.ClientCode)
            {
                Email = c.Profile?.PrimaryContact.Email,
                Phone = c.Profile?.PrimaryContact.Mobile ?? c.Profile?.PrimaryContact.Phone,
                Address = c.Profile?.Address
            }).ToArray(), snapshotProjects,
            new SnapshotActivity(year, 0, 0, 0, new decimal[12], 0, [], 0), [])
        { DetailsVersion = 1, Tasks = tasks };
    }

    /// <summary>Writes the picture into the exchange folder of the workspace.</summary>
    public static PcSnapshot Publish(string workspaceRoot)
    {
        var snapshot = Build(workspaceRoot, DateTimeOffset.Now);
        PcSnapshotFile.Write(workspaceRoot, snapshot);
        return snapshot;
    }

    // A damaged file must never stop the publication: the phone then simply sees fewer details.
    private static IReadOnlyList<T> SafeList<T>(Func<IReadOnlyList<T>> read)
    {
        try { return read(); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or System.Text.Json.JsonException) { return []; }
    }
}
