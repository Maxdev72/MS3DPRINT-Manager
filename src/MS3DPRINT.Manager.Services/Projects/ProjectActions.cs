using MS3DPRINT.Manager.Core.Clients;
using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Workspace;
using MS3DPRINT.Manager.Desktop.Dashboard;

namespace MS3DPRINT.Manager.Desktop.Projects;

/// <summary>
/// The writes of the Projets page, as in MainWindow.Projects*.cs. Each method runs off the interface thread and returns the
/// message to show; errors are thrown (IOException, UnauthorizedAccessException, ArgumentException, InvalidOperationException).
/// </summary>
public sealed class ProjectActions(string root)
{
    /// <summary>Raised when a project from before the sheets needs its client's sheet first.</summary>
    public const string ClientSheetMissing = "Complétez d’abord la fiche du client de ce projet (page Clients).";

    public Task<string> CreateAsync(ClientSummary client, string name, ProjectPriority priority, DateOnly? due) => Task.Run(() =>
    {
        // Priority and due date live in the project sheet, which needs a client sheet.
        if (client.Profile is null && (priority != ProjectPriority.None || due is not null)) throw new InvalidOperationException(ClientSheetMissing);
        new WorkspaceProjectCreator().CreateTracked(root, client, DateTime.Today.Year, name, priority, due);
        return "Projet créé.";
    });

    /// <summary>The sheet of a project, created first (named after its folder) for a project from before the sheets.</summary>
    public ProjectProfile SheetOf(ProjectSummary project, string? name = null)
    {
        if (project.Profile is { } profile) return profile;
        var client = new WorkspaceClientReader().Load(root)
            .FirstOrDefault(candidate => string.Equals(candidate.ClientPath, project.ClientPath, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException("Client introuvable pour ce projet.");
        if (client.Profile is null) throw new InvalidOperationException(ClientSheetMissing);
        return new WorkspaceProjectCreator().CompleteExisting(root, project, client.Profile, name ?? DisplayNames.Format(project.ProjectName));
    }

    public Task<string> CompleteSheetAsync(ProjectSummary project, string name) => Task.Run(() =>
    {
        SheetOf(project, name);
        return "Fiche projet historique complétée.";
    });

    /// <summary>A finished project goes to the 99_ARCHIVES of its client, any other status brings it back. A failed move keeps the saved status and says so.</summary>
    private string SyncArchive(ProjectSummary project, ProjectStatus status)
    {
        var archive = status == ProjectStatus.Completed;
        if (archive == project.IsArchived) return "";
        try
        {
            var service = new EntityManagementService(root);
            _ = archive ? service.ArchiveProject(project) : service.RestoreProject(project);
            return archive ? " Dossier archivé." : " Dossier sorti des archives.";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            return $" Le statut est enregistré, mais le dossier n’a pas été {(archive ? "archivé" : "restauré")} : {exception.Message}";
        }
    }

    public Task<string> SetStatusAsync(ProjectSummary project, ProjectStatus status) => Task.Run(() =>
    {
        var profile = SheetOf(project);
        if (profile.Status == status && project.IsArchived == (status == ProjectStatus.Completed)) return "";
        var updated = new WorkspaceProfileEditor().UpdateProject(root, profile, status, profile.DueDate, profile.Description, profile.Notes);
        var note = SyncArchive(project with { Profile = updated }, status);
        return (status switch { ProjectStatus.Completed => "Projet terminé.", ProjectStatus.InProgress => "Projet en cours.", _ => "Projet à faire." }) + note;
    });

    public Task<string> EditAsync(ProjectSummary project, ProjectStatus status, DateOnly? due, string? description, string? notes, string? name, ProjectPriority priority) => Task.Run(() =>
    {
        var profile = SheetOf(project);
        var updated = new WorkspaceProfileEditor().UpdateProject(root, profile, status, due, description, notes, name, priority);
        return "Fiche projet enregistrée." + SyncArchive(project with { Profile = updated }, status);
    });

    /// <summary>One change to the sheet (priority, note, due date), applied to the copy read when the change started.</summary>
    public Task<string> ChangeAsync(ProjectSummary project, Func<ProjectProfile, ProjectProfile> change, string message) => Task.Run(() =>
    {
        var profile = SheetOf(project);
        new ProjectProfileStore(new WorkspaceMetadataPaths(root)).Update(change(profile), profile.UpdatedAt);
        return message;
    });

    public Task<string> TrashAsync(ProjectSummary project) => Task.Run(() =>
    {
        new EntityManagementService(root).TrashProject(project);
        return "Projet envoyé dans la corbeille.";
    });

    public Task<string> RenameAsync(ProjectSummary project, string name) => Task.Run(() =>
    {
        new EntityManagementService(root).RenameProject(project, name);
        return "Projet renommé.";
    });

    public Task<string> MoveAsync(ProjectSummary project, ClientSummary destination) => Task.Run(() =>
    {
        new EntityManagementService(root).MoveProject(project, destination);
        return "Projet déplacé.";
    });

    public Task<ProjectSummary> DuplicateAsync(ProjectSummary source, string name, bool includeFiles) => Task.Run(() =>
    {
        var client = new WorkspaceClientReader().Load(root).FirstOrDefault(c => string.Equals(c.ClientPath, source.ClientPath, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException("Le client de ce projet est introuvable.");
        if (client.Profile is null) throw new InvalidOperationException(ClientSheetMissing);
        return new ProjectDuplicationService().Duplicate(root, source, client, name, includeFiles);
    });
}
