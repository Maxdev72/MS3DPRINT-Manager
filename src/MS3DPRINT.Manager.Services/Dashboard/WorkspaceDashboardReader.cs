using MS3DPRINT.Manager.Core.Clients;
using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Tasks;
using MS3DPRINT.Manager.Core.Workspace;

namespace MS3DPRINT.Manager.Desktop.Dashboard;

public sealed record WorkspaceDashboard(
    int ClientCount,
    int ProjectCount,
    int QuoteCount,
    IReadOnlyList<ProjectSummary> RecentProjects,
    IReadOnlyList<ProjectSummary> Deadlines,
    int IncompleteProjects,
    int IncompleteClients)
{
    public IReadOnlyList<ProjectSummary> WorkQueue { get; init; } = [];
    public IReadOnlyList<WorkTask> Tasks { get; init; } = [];
    /// <summary>Projects neither completed nor archived: the work queue only lists the first ones.</summary>
    public int ActiveCount { get; init; }
    /// <summary>Active projects past their due date.</summary>
    public int LateCount { get; init; }
    /// <summary>Active projects due from today to six days ahead, then the late ones (the home page's day, week and « Maintenant »).</summary>
    public IReadOnlyList<ProjectSummary> Dated { get; init; } = [];
}

/// <summary>Reads the existing workspace without changing its files or metadata.</summary>
public sealed class WorkspaceDashboardReader
{
    public WorkspaceDashboard Load(string workspaceRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workspaceRoot);

        var paths = new WorkspaceMetadataPaths(workspaceRoot);
        var clients = new ClientCatalog(new ClientProfileStore(paths)).Load(paths.RootPath);
        var projects = new ProjectCatalog(new ProjectProfileStore(paths)).Load(paths.RootPath);
        var recent = projects
            .OrderByDescending(project => project.Profile?.UpdatedAt ?? DateTimeOffset.MinValue)
            .Take(5)
            .ToArray();
        var today = DateOnly.FromDateTime(DateTime.Today);
        var workQueue = projects
            .Where(project => !project.IsArchived && project.Status != ProjectStatus.Completed)
            .OrderBy(project => project.Profile?.DueDate is { } due && due <= today.AddDays(7)
                ? due < today ? 0 : due == today ? 1 : 2
                : project.Priority == ProjectPriority.High ? 3 : project.Status == ProjectStatus.InProgress ? 4 : 5)
            .ThenBy(project => project.Profile?.DueDate ?? DateOnly.MaxValue)
            .ThenByDescending(project => project.Priority)
            .ThenBy(project => project.Status == ProjectStatus.InProgress ? 0 : 1)
            .ThenByDescending(project => project.Profile?.UpdatedAt ?? DateTimeOffset.MinValue)
            .Take(7).ToArray();

        var deadlines = projects
            .Where(project => !project.IsArchived && project.Profile is { DueDate: not null } profile && profile.Status != ProjectStatus.Completed)
            .OrderBy(project => project.Profile!.DueDate)
            .ThenByDescending(project => project.Priority)
            .Take(4)
            .ToArray();

        return new WorkspaceDashboard(
            clients.Count,
            projects.Count,
            // Counted as the Projets list they open counts them (projets?statut=A_FAIRE, TODO).
            projects.Count(project => project.Matches("A_FAIRE")),
            recent,
            deadlines,
            projects.Count(project => project.Matches("TODO")),
            clients.Count(client => client.Profile is null))
        {
            WorkQueue = workQueue,
            ActiveCount = projects.Count(project => !project.IsArchived && project.Status != ProjectStatus.Completed),
            LateCount = projects.Count(project => !project.IsArchived && project.Status != ProjectStatus.Completed && project.Profile?.DueDate < today),
            Dated = projects.Where(project => !project.IsArchived && project.Status != ProjectStatus.Completed && project.Profile?.DueDate <= today.AddDays(6))
                .OrderBy(project => project.Profile!.DueDate).ToArray(),
            // Checklists not yet moved out of their project sheet still count until the « Tâches » page moves them.
            Tasks = new TaskStore(paths).LoadActive().Concat(projects.Where(p => p.Profile is not null).SelectMany(p => TaskMigration.Legacy(p.Profile!))).DistinctBy(t => t.Id).ToArray()
        };
    }
}
