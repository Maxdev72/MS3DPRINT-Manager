using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Tasks;
using MS3DPRINT.Manager.Core.Workspace;
using MS3DPRINT.Manager.Desktop.Dashboard;

namespace MS3DPRINT.Manager.Desktop.Tasks;

/// <summary>
/// Reading and writing of the « Tâches » page, as in MainWindow.Tasks.cs: one write at a time, off the interface thread,
/// each change applied to the latest saved copy so two quick edits never overwrite each other, then the tasks read again.
/// </summary>
public sealed class TaskSheet(string root)
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    public string Root { get; } = root;
    public IReadOnlyList<WorkTask> Tasks { get; private set; } = [];
    /// <summary>Projects with a sheet: the ones a task can belong to.</summary>
    public IReadOnlyList<ProjectSummary> Projects { get; private set; } = [];

    private TaskStore Store => new(new WorkspaceMetadataPaths(Root));

    public async Task LoadAsync()
    {
        var (tasks, projects) = await Task.Run(() =>
        {
            TaskMigration.FromProjects(Root);
            return (Store.LoadAll(), new WorkspaceProjectReader().Load(Root));
        });
        Tasks = tasks;
        Projects = projects.Where(p => p.Profile is not null).ToArray();
    }

    public ProjectSummary? Project(Guid? id) => id is null ? null : Projects.FirstOrDefault(p => p.Profile!.Id == id);

    /// <returns>The message to show, or null when saved.</returns>
    public Task<string?> AddAsync(string title, DateOnly? due, Guid? projectId)
    {
        title = title.Trim();
        if (title.Length == 0) return Task.FromResult<string?>("Saisissez le texte de la tâche.");
        if (title.Length > 500) return Task.FromResult<string?>("Le texte de la tâche est limité à 500 caractères.");
        var project = Project(projectId);
        var task = WorkTask.New(title, Tasks.Count == 0 ? 0 : Tasks.Max(t => t.Order) + 1) with
        {
            DueDate = due, ProjectId = project?.Profile!.Id, ClientId = project?.Profile!.ClientId
        };
        LastAdded = task.Id;
        return WriteAsync(store => store.Create(task));
    }

    /// <summary>A copy of the task (text, notes, flag, date, project, steps unticked), placed just below it, still to do.</summary>
    public Task<string?> DuplicateAsync(Guid id)
    {
        if (Tasks.FirstOrDefault(t => t.Id == id && !t.IsDeleted) is not { } source) return Task.FromResult<string?>("La tâche est introuvable. Actualisez la liste.");
        // Between the task and the next one of its project, so the copy lands right under it.
        var next = Tasks.Where(t => !t.IsDeleted && t.ProjectId == source.ProjectId && t.Order > source.Order).Select(t => (double?)t.Order).Min();
        var now = DateTimeOffset.UtcNow;
        var copy = source with
        {
            Id = Guid.NewGuid(), Order = next is { } n ? (source.Order + n) / 2 : source.Order + 1,
            CreatedAt = now, UpdatedAt = now, CompletedAt = null, DeletedAt = null,
            Steps = source.Steps?.Select(s => new TaskStep(Guid.NewGuid(), s.Title)).ToArray()
        };
        LastAdded = copy.Id;
        return WriteAsync(store => store.Create(copy));
    }

    /// <summary>The task created by the last <see cref="AddAsync"/> or <see cref="DuplicateAsync"/>: shown highlighted once.</summary>
    public Guid? LastAdded { get; private set; }

    public Task<string?> ChangeAsync(Guid id, Func<WorkTask, WorkTask> change) => WriteAsync(store =>
    {
        var current = store.Find(id) ?? throw new InvalidOperationException("La tâche est introuvable. Actualisez la liste.");
        store.Update(change(current));
    });

    /// <summary>Attaches to a project, with that project's client.</summary>
    public Task<string?> AttachAsync(Guid id, Guid? projectId) =>
        ChangeAsync(id, t => t with { ProjectId = projectId, ClientId = projectId is null ? t.ClientId : Project(projectId)?.Profile!.ClientId ?? t.ClientId });

    public Task<string?> RemoveAsync(Guid id) => WriteAsync(store =>
    {
        if (store.Find(id) is { IsDeleted: false } current) store.Remove(current);
    });

    public Task<string?> MoveAsync(IReadOnlyList<WorkTask> shown, Guid id, int target)
    {
        var changes = TaskViews.Move(shown, id, target);
        if (changes.Count == 0) return Task.FromResult<string?>(null);
        return WriteAsync(store =>
        {
            foreach (var (taskId, order) in changes)
                if (store.Find(taskId) is { } current) store.Update(current with { Order = order });
        });
    }

    /// <summary>Same change as « Terminé » on the project sheet: status saved, then the folder moved to the client's archives.</summary>
    /// <returns>The message to show and whether it is an error.</returns>
    public async Task<(string Message, bool Error)> ArchiveProjectAsync(ProjectSummary project)
    {
        try
        {
            var profile = project.Profile!;
            var updated = await Task.Run(() => new WorkspaceProfileEditor().UpdateProject(Root, profile, ProjectStatus.Completed, profile.DueDate, profile.Description, profile.Notes));
            var note = "";
            if (!project.IsArchived)
            {
                try
                {
                    var service = new EntityManagementService(Root);
                    await Task.Run(() => service.ArchiveProject(project with { Profile = updated }));
                    note = " Dossier archivé.";
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
                { note = " Le statut est enregistré, mais le dossier n’a pas été archivé : " + exception.Message; }
            }
            await LoadAsync();
            return ($"« {project.Title()} » terminé." + note, false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            return (exception.Message, true);
        }
    }

    private async Task<string?> WriteAsync(Action<TaskStore> write)
    {
        await _gate.WaitAsync();
        try
        {
            Tasks = await Task.Run(() =>
            {
                var store = Store;
                write(store);
                return store.LoadAll();
            });
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException) { return e.Message; }
        finally { _gate.Release(); }
    }
}
