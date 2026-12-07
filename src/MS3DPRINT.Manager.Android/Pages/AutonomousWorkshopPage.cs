using System.Globalization;
using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using MS3DPRINT.Manager.Companion.Ui;
using MS3DPRINT.Manager.Core.Clients;
using MS3DPRINT.Manager.Core.Mobile;
using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Tasks;
using MS3DPRINT.Manager.Core.Workshop;
using UiKit = MS3DPRINT.Manager.Companion.Ui.Ui;

namespace MS3DPRINT.Manager.Companion.Pages;

public sealed class AutonomousWorkshopPage : UserControl
{
    private static readonly string[] Sections = ["Clients", "Projets", "Tâches", "Documents"];
    private static readonly string[] SectionIds = ["Clients", "Projects", "Tasks", "Documents"];
    private readonly Func<IWorkshopSession?> _session;
    private readonly Action _openSettings;
    private readonly Action<string, string, Action> _confirm;
    private readonly Func<string, byte[], Task> _openDocument;
    private readonly ContentControl _content = new();
    private readonly StackPanel _status = new() { Spacing = 6 };
    private readonly StackPanel _results = new() { Spacing = 8, Margin = new Thickness(0, 0, 0, 88) }; // room for the + button over the last row
    private readonly TextBox _search = WorkshopControls.Identify(UiKit.Input(new TextBox()), "WorkshopSearch", "Rechercher dans l’atelier");
    private readonly ScrollViewer _browse;
    private readonly Grid _browseHost;
    private readonly Button _add;
    private readonly Action<int> _selectTab;
    private readonly Button _sync;
    private IWorkshopSession? _observedSession;
    private Guid? _observedWorkspace;
    private int _section;
    private Action? _back;
    private Func<bool>? _hasDraft;
    private Func<bool>? _saving;
    private string? _localMessage;
    private string? _refreshError;
    private bool _refreshing;
    private bool _attached;
    private string _documentPath = "";
    private IReadOnlyList<WorkshopRemoteEntry>? _documents;
    private string? _documentError;
    private CancellationTokenSource? _documentOperation;
    private string? _openingDocument;
    private readonly Func<bool, Task<IReadOnlyList<(string Name, byte[] Content)>>> _pickFiles;
    private Guid? _detailsProject;
    private (Guid Project, string Text, BannerKind Kind)? _fileMessage;
    private bool _addingFiles;

    /// <param name="pickFiles">true: one photo from the camera; false: files chosen by the user.</param>
    public AutonomousWorkshopPage(Func<IWorkshopSession?> session, Action openSettings, Action<string, string, Action> confirm,
        Func<string, byte[], Task> openDocument, Func<bool, Task<IReadOnlyList<(string Name, byte[] Content)>>> pickFiles)
    {
        _session = session;
        _openSettings = openSettings;
        _confirm = confirm;
        _openDocument = openDocument;
        _pickFiles = pickFiles;
        _sync = WorkshopControls.Identify(UiKit.Quiet("Synchroniser", Glyph.Refresh), "WorkshopSynchronize");
        _sync.Click += async (_, _) => await SynchronizeAsync();

        var tabs = UiKit.Segmented(Sections, index => SelectSection(Sections[index]));
        _selectTab = tabs.Select;
        var buttons = ((Grid)tabs.View).Children.OfType<Button>().ToArray();
        for (var index = 0; index < Sections.Length; index++)
            WorkshopControls.Identify(buttons[index], "WorkshopSection" + SectionIds[index], Sections[index]);
        var columns = ((Grid)tabs.View).ColumnDefinitions;
        columns[3].Width = new GridLength(1.3, GridUnitType.Star);
        _search.TextChanged += (_, _) => RenderResults();
        // The app's bottom bar selects the section; the segmented control only keeps the page's own state.
        tabs.View.IsVisible = false;
        _browse = Scroll(Panel(_status, tabs.View, _search, _results));
        _add = new Button
        {
            Width = 56, Height = 56, MinWidth = 56, MinHeight = 56, Padding = new Thickness(0), CornerRadius = new CornerRadius(28),
            Background = Pal.Accent, Content = Glyph.Icon(Glyph.Plus, 26, Pal.Canvas),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
            HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
            Margin = new Thickness(16)
        };
        WorkshopControls.Identify(_add, "WorkshopAdd");
        _add.Click += (_, _) => AddItem();
        _browseHost = new Grid { Children = { _browse, _add } };
        Content = _content;
        AttachedToVisualTree += (_, _) => { _attached = true; Refresh(); };
        DetachedFromVisualTree += (_, _) => { _attached = false; ResetDocuments(); };
        ShowBrowse();
    }

    public bool CanGoBack => _back is not null || _section == 3 && _documentPath.Length > 0;
    public string SelectedSection => Sections[_section];
    public event Action? SectionChanged;

    public void GoBack() => RequestBack();

    public void RequestBack()
    {
        if (_back is { } back) ConfirmLeaveEditor(back);
        else if (_section == 3 && _documentPath.Length > 0) OpenFolder(ParentOf(_documentPath));
    }

    public void RequestLeave(Action navigate) => ConfirmLeaveEditor(() =>
    {
        ResetDocuments();
        ShowBrowse(loadDocuments: false);
        navigate();
    });

    public void SelectSection(string section)
    {
        var index = Array.IndexOf(Sections, section);
        if (index < 0) return;
        if (index == _section && _back is null)
        {
            Refresh();
            return;
        }

        ConfirmLeaveEditor(() =>
        {
            var changed = index != _section;
            _section = index;
            _selectTab(index);
            _search.Text = "";
            ShowBrowse();
            if (changed) SectionChanged?.Invoke();
        });
    }

    public void Refresh()
    {
        var session = _session();
        var workspace = session?.State?.WorkspaceId;
        if (!ReferenceEquals(session, _observedSession) || workspace != _observedWorkspace)
        {
            _observedSession = session;
            _observedWorkspace = workspace;
            _localMessage = _refreshError = null;
            ResetDocuments();
            if (_back is not null && _hasDraft is null) ShowBrowse(loadDocuments: false);
        }
        RenderStatus(session);
        RenderResults();
        if (_attached && IsEffectivelyVisible && _content.Content == _browseHost && _section == 3 && session?.State is not null
            && _documents is null && _documentError is null && _documentOperation is null)
            OpenFolder(_documentPath);
    }

    private void ShowBrowse(bool loadDocuments = true)
    {
        _back = null;
        _hasDraft = _saving = null;
        _detailsProject = null;
        _fileMessage = null;
        _content.Content = _browseHost;
        _browse.ScrollToHome();
        if (loadDocuments) Refresh();
    }

    private void Show(Control page, Action back, Func<bool>? hasDraft = null, Func<bool>? saving = null)
    {
        _back = back;
        _hasDraft = hasDraft;
        _saving = saving;
        _detailsProject = null;
        _content.Content = page;
    }

    private void ConfirmLeaveEditor(Action navigate)
    {
        if (_saving?.Invoke() == true) return;
        if (_hasDraft?.Invoke() != true)
        {
            navigate();
            return;
        }

        var active = _content.Content;
        _confirm("Quitter sans enregistrer ?", "Les modifications saisies dans ce formulaire seront perdues.", () =>
        {
            if (ReferenceEquals(_content.Content, active) && _saving?.Invoke() != true) navigate();
        });
    }

    private void RenderStatus(IWorkshopSession? session)
    {
        _status.Children.Clear();
        if (session is null)
        {
            _status.Children.Add(UiKit.Muted("Connectez Nextcloud pour accéder à l’atelier depuis ce téléphone."));
            _status.Children.Add(ActionButton("Connexion directe Nextcloud", Glyph.Settings, "WorkshopOpenSettings", _openSettings));
            return;
        }

        if (_localMessage is not null) _status.Children.Add(UiKit.Banner(_localMessage, BannerKind.Success));
        // The last synchronisation is in the app's title bar; only what waits is repeated here.
        if (session.PendingCount is var pending and > 0)
            _status.Children.Add(UiKit.Muted(pending == 1 ? "1 modification en attente d’envoi" : $"{pending} modifications en attente d’envoi"));
        if (session.Uploads.Count is var files and > 0)
            _status.Children.Add(UiKit.Muted(files == 1 ? "1 fichier en attente d’envoi" : $"{files} fichiers en attente d’envoi"));
        if ((_refreshError ?? session.Problem) is { } problem)
            _status.Children.Add(UiKit.Banner(problem, BannerKind.Warning));
        if (session.State?.Issues.Count is int count && count > 0)
            _status.Children.Add(ActionButton(count == 1 ? "1 conflit à revoir" : $"{count} conflits à revoir", Glyph.Alert, "WorkshopIssues", ShowIssues));
        if (session.IsBusy || _refreshing)
            _status.Children.Add(UiKit.Muted("Synchronisation en cours…"));
    }

    private async Task SynchronizeAsync()
    {
        if (_session() is not { IsBusy: false } session || _refreshing) return;
        _refreshing = true;
        _refreshError = null;
        RenderStatus(session);
        try { await session.RefreshAsync(); }
        catch (Exception exception) when (WorkshopControls.IsExpectedFailure(exception))
        {
            if (ReferenceEquals(_session(), session)) _refreshError = "Synchronisation impossible. " + exception.Message;
        }
        finally
        {
            _refreshing = false;
            Refresh();
        }
    }

    private void RenderResults()
    {
        var session = _session();
        _search.IsVisible = session?.State is not null;
        _search.PlaceholderText = "Rechercher · " + Sections[_section];
        _results.Children.Clear();
        _add.IsVisible = session?.State is not null && _section != 3;
        if (session is null) return;
        if (session.State is not { } state)
        {
            _results.Children.Add(UiKit.EmptyState("Atelier en attente", "Synchronisez pour charger les fiches Nextcloud sur ce téléphone."));
            return;
        }
        if (_section == 3)
        {
            RenderDocuments();
            return;
        }

        var query = _search.Text?.Trim() ?? "";
        var rows = _section switch
        {
            0 => ClientRows(state, query),
            1 => ProjectRows(state, query),
            _ => TaskRows(state, query)
        };
        if (rows == 0)
            _results.Children.Add(query.Length > 0 ? UiKit.Muted("Aucun résultat pour cette recherche.") : UiKit.Muted("Aucune fiche dans cette section."));
    }

    private void SetAdd(string name, bool enabled)
    {
        AutomationProperties.SetName(_add, name);
        _add.IsEnabled = enabled;
    }

    private void AddItem()
    {
        switch (_section)
        {
            case 0: EditClient(null, null, BackToBrowse); break;
            case 1: EditProject(null, null, BackToBrowse); break;
            case 2: EditTask(null, null, BackToBrowse); break;
        }
    }

    private int ClientRows(WorkshopState state, string query)
    {
        SetAdd("Nouveau client", true);
        var clients = state.Clients.Where(client => Matches(query, WorkshopControls.ClientName(client), client.ClientCode,
            client.PrimaryContact?.Email)).OrderBy(WorkshopControls.ClientName, StringComparer.CurrentCultureIgnoreCase).ToArray();
        foreach (var client in clients)
            _results.Children.Add(Row(WorkshopControls.ClientName(client), client.ClientCode, "WorkshopClientRow-" + client.Id,
                () => ShowClient(client)));
        return clients.Length;
    }

    private int ProjectRows(WorkshopState state, string query)
    {
        SetAdd("Nouveau projet", state.Clients.Count > 0);
        if (state.Clients.Count == 0) _results.Children.Add(UiKit.Muted("Créez un client pour lui rattacher un projet."));
        var clients = state.Clients.ToDictionary(client => client.Id, WorkshopControls.ClientName);
        var projects = state.Projects.Where(project => Matches(query, project.ProjectName, project.Reference, clients.GetValueOrDefault(project.ClientId)))
            .OrderByDescending(project => project.UpdatedAt).ToArray();
        foreach (var project in projects)
            _results.Children.Add(Row(project.ProjectName, Joined(project.Reference, WorkshopProjectEditor.StatusLabel(project.Status)),
                "WorkshopProjectRow-" + project.Id, () => ShowProject(project)));
        return projects.Length;
    }

    private int TaskRows(WorkshopState state, string query)
    {
        SetAdd("Nouvelle tâche", true);
        var projects = state.Projects.ToDictionary(project => project.Id, project => project.ProjectName);
        var found = state.Tasks.Where(task => !task.IsDeleted && Matches(query, task.Title, task.Notes, task.List,
            task.ProjectId is { } id ? projects.GetValueOrDefault(id) : null)).ToArray();
        // Same order as the PC page: its project blocks, then the tasks done in the last days.
        var (blocks, done) = TaskViews.ByProject(found, DateOnly.FromDateTime(DateTime.Now));
        var tasks = blocks.SelectMany(block => block.Tasks).Concat(done).ToArray();
        foreach (var task in tasks)
            _results.Children.Add(Row(task.Title, Joined(task.IsCompleted ? "Terminée" : "À faire", DateLabel(task.DueDate), task.List),
                "WorkshopTaskRow-" + task.Id, () => ShowTask(task)));
        return tasks.Length;
    }

    private void ShowClient(ClientProfile client) => ShowDetails(WorkshopControls.ClientName(client),
        ActionButton("Modifier le client", Glyph.Edit, "WorkshopEditClient", () => EditClient(client, null, () => ShowClient(client))),
        BackToBrowse, ClientDetails(client));

    private void ShowProject(ProjectProfile project)
    {
        ShowDetails(project.ProjectName,
            ActionButton("Modifier le projet", Glyph.Edit, "WorkshopEditProject", () => EditProject(project, null, () => ShowProject(project))),
            BackToBrowse, ProjectFiles(project, ProjectDetails(project)));
        _detailsProject = project.Id;
    }

    private StackPanel ProjectFiles(ProjectProfile project, StackPanel details)
    {
        details.Children.Add(UiKit.Section("Photos et fichiers"));
        if (_fileMessage is { } message && message.Project == project.Id) details.Children.Add(UiKit.Banner(message.Text, message.Kind));
        var photo = ActionButton("Photographier", Glyph.Camera, "WorkshopProjectPhoto", () => _ = AddFilesAsync(project, camera: true));
        var files = ActionButton("Ajouter des fichiers", Glyph.Plus, "WorkshopProjectFiles", () => _ = AddFilesAsync(project, camera: false));
        photo.IsEnabled = files.IsEnabled = !_addingFiles;
        details.Children.Add(photo);
        details.Children.Add(files);
        details.Children.Add(UiKit.Muted("Photos dans " + ProjectLocator.PhotosFolderName + ", autres fichiers dans " + ClientFilesFolder + "."));
        foreach (var upload in (_session()?.Uploads ?? []).Where(upload => upload.ProjectId == project.Id))
            details.Children.Add(UiKit.Muted(upload.FileName + " · " + (upload.Problem ?? "en attente de synchronisation")));
        return details;
    }

    private const string ClientFilesFolder = "02_FICHIERS_CLIENT";

    private async Task AddFilesAsync(ProjectProfile project, bool camera)
    {
        if (_addingFiles || ObservedSession() is not { } session) return;
        _addingFiles = true;
        _fileMessage = null;
        try
        {
            var files = await _pickFiles(camera);
            if (files.Count == 0) return;
            foreach (var (name, content) in files)
                await session.AddProjectFileAsync(project.Id, IsImage(name) ? ProjectLocator.PhotosFolderName : ClientFilesFolder, name, content);
            _fileMessage = (project.Id, files.Count == 1 ? "Fichier enregistré sur le téléphone." : $"{files.Count} fichiers enregistrés sur le téléphone.", BannerKind.Success);
        }
        catch (Exception exception) when (WorkshopControls.IsExpectedFailure(exception))
        {
            _fileMessage = (project.Id, "Ajout impossible. " + exception.Message, BannerKind.Error);
        }
        finally
        {
            _addingFiles = false;
            if (_detailsProject == project.Id) ShowProject(project);
        }
        await SynchronizeAsync();
        if (_detailsProject == project.Id) ShowProject(project);
    }

    private static bool IsImage(string name) =>
        Path.GetExtension(name).ToLowerInvariant() is ".jpg" or ".jpeg" or ".png" or ".webp" or ".heic" or ".heif";

    private void ShowTask(WorkTask task) => ShowDetails(task.Title,
        ActionButton("Modifier la tâche", Glyph.Edit, "WorkshopEditTask", () => EditTask(task, null, () => ShowTask(task))),
        BackToBrowse, TaskDetails(task));

    private Control ClientDetails(ClientProfile client) => Details(
        ("Type", client.Kind == ClientKind.Professional ? "Professionnel" : "Particulier"),
        ("Code client", client.ClientCode),
        ("Contact principal", (client.PrimaryContact?.FirstName + " " + client.PrimaryContact?.LastName).Trim()),
        ("Fonction", client.PrimaryContact?.Role),
        ("E-mail", client.PrimaryContact?.Email),
        ("Téléphone", client.PrimaryContact?.Phone),
        ("Mobile", client.PrimaryContact?.Mobile),
        ("Adresse", client.Address),
        ("Notes", client.Notes));

    private StackPanel ProjectDetails(ProjectProfile project) => Details(
        ("Référence", project.Reference),
        ("Client", ClientName(project.ClientId) ?? project.ClientCode),
        ("Statut", WorkshopProjectEditor.StatusLabel(project.Status)),
        ("Priorité", WorkshopProjectEditor.PriorityLabel(project.Priority)),
        ("Échéance", DateLabel(project.DueDate)),
        ("Description", project.Description),
        ("Notes", project.Notes));

    private Control TaskDetails(WorkTask task)
    {
        var details = Details(
            ("Statut", task.IsCompleted ? "Terminée" : "À faire"),
            ("Projet", ProjectName(task.ProjectId)),
            ("Client", ClientName(task.ClientId)),
            ("Liste", task.List),
            ("Priorité", WorkshopProjectEditor.PriorityLabel(task.Priority)),
            ("Échéance", DateLabel(task.DueDate)),
            ("Notes", task.Notes));
        if (task.Steps is { Count: > 0 })
        {
            details.Children.Add(UiKit.Section("Sous-tâches"));
            foreach (var step in task.Steps)
                details.Children.Add(UiKit.Muted((step.IsCompleted ? "Terminée · " : "À faire · ") + step.Title));
        }
        return details;
    }

    private void ShowDetails(string title, Button edit, Action back, Control details) =>
        Show(Scroll(Panel(BackButton(back), UiKit.Title(title), edit, details)), back);

    private void BackToBrowse() => ShowBrowse();

    private string? ProjectName(Guid? id) => _session()?.State?.Projects.FirstOrDefault(project => project.Id == id)?.ProjectName;
    private string? ClientName(Guid? id) => _session()?.State?.Clients.FirstOrDefault(client => client.Id == id) is { } client
        ? WorkshopControls.ClientName(client) : null;

    private void EditClient(ClientProfile? original, ClientProfile? proposal, Action back)
    {
        if (ObservedSession() is not { State: { } state } session) return;
        var editor = new WorkshopClientEditor(original, proposal, () => session.State?.Clients ?? [],
            value => SaveChecked(session, state.WorkspaceId, () => session.SaveClientAsync(value, original)), RequestBack, Saved);
        Show(editor, EditorBack(session, state.WorkspaceId, back), () => editor.HasChanges, () => editor.IsSaving);
    }

    private void EditProject(ProjectProfile? original, ProjectProfile? proposal, Action back)
    {
        if (ObservedSession() is not { State: { } state } session) return;
        var editor = new WorkshopProjectEditor(original, proposal, state.Clients, () => session.State?.Projects ?? [],
            value => SaveChecked(session, state.WorkspaceId, () => session.SaveProjectAsync(value, original)), RequestBack, Saved, _confirm,
            () => (session.State?.Issues ?? []).Where(issue => issue.Change.Kind == WorkshopEntityKind.Project && issue.Change.BaseHash is null)
                .Select(issue => WorkshopCodec.ReadValue<ProjectProfile>(issue.Change.Value).Reference).ToArray());
        Show(editor, EditorBack(session, state.WorkspaceId, back), () => editor.HasChanges, () => editor.IsSaving);
    }

    private void EditTask(WorkTask? original, WorkTask? proposal, Action back)
    {
        if (ObservedSession() is not { State: { } state } session) return;
        var navigateBack = EditorBack(session, state.WorkspaceId, back);
        // TaskEditor only needs the project choices and workspace identity from this adapter.
        var projects = state.Projects.Select(project => new SnapshotProject(project.Reference, project.ProjectName, ClientName(project.ClientId) ?? project.ClientCode,
            project.Status.ToString(), project.DueDate, project.Priority.ToString(), false, null, 0, 0)
        { Id = project.Id, ClientId = project.ClientId }).ToArray();
        var snapshot = new PcSnapshot(state.RefreshedAt, "Atelier Nextcloud", [], projects, new(DateTime.Now.Year, 0, 0, 0, [], 0, [], 0), [])
        { WorkspaceId = state.WorkspaceId, TaskChangesVersion = 1 };
        var task = original is null ? null : new SnapshotTask(original.Id, original.Title, original.Notes, original.DueDate, original.Priority.ToString(),
            original.IsCompleted, projects.FirstOrDefault(project => project.Id == original.ProjectId)?.Reference, ProjectName(original.ProjectId),
            ClientName(original.ClientId), original.List, original.Steps)
        { UpdatedAt = original.UpdatedAt, ProjectId = original.ProjectId, ClientId = original.ClientId };
        var retry = proposal is null ? null : new MobileTaskChange(Guid.NewGuid(), state.WorkspaceId, proposal.Id, original?.UpdatedAt,
            proposal.Title, proposal.Notes, proposal.DueDate, proposal.Priority, proposal.IsCompleted, proposal.ProjectId, proposal.ClientId, proposal.List, proposal.Steps);
        var saving = false;
        var saved = false;
        var editor = new TaskEditor(snapshot, task, async change =>
        {
            saving = true;
            try
            {
                var now = DateTimeOffset.UtcNow;
                var seed = proposal ?? original;
                var value = original ?? proposal ?? WorkTask.New(change.Title, (session.State?.Tasks ?? []).Select(item => item.Order).DefaultIfEmpty(-1).Max() + 1)
                    with { Id = change.TaskId };
                var updated = value with
                {
                    Title = seed is not null && seed.Title.Trim() == change.Title ? seed.Title : change.Title,
                    Notes = WorkshopControls.Clean(seed?.Notes) == change.Notes ? seed?.Notes : change.Notes,
                    DueDate = change.DueDate,
                    Priority = change.Priority,
                    ProjectId = change.ProjectId,
                    ClientId = proposal is not null && change.ProjectId is null && proposal.ProjectId is null ? proposal.ClientId : change.ClientId,
                    Steps = change.Steps is not { Count: > 0 } && seed?.Steps is null ? null : change.Steps,
                    CompletedAt = change.IsCompleted ? value.CompletedAt ?? proposal?.CompletedAt ?? now : null,
                    UpdatedAt = now
                };
                await SaveChecked(session, state.WorkspaceId, () => session.SaveTaskAsync(updated, original));
                saved = true;
            }
            catch (Exception exception) when (WorkshopControls.IsExpectedFailure(exception))
            {
                throw new IOException(exception.Message, exception);
            }
            finally { saving = false; }
        }, () => { if (saved) Saved(); else navigateBack(); }, _confirm, retry);
        Show(editor, navigateBack, () => editor.HasChanges, () => saving);
    }

    private IWorkshopSession? ObservedSession() =>
        StillCurrent(_observedSession, _observedWorkspace) ? _observedSession : null;

    private bool StillCurrent(IWorkshopSession? session, Guid? workspaceId) =>
        ReferenceEquals(_session(), session) && session?.State?.WorkspaceId == workspaceId;

    private Action EditorBack(IWorkshopSession session, Guid workspaceId, Action back) => () =>
    {
        if (StillCurrent(session, workspaceId)) back();
        else ShowBrowse();
    };

    private Task SaveChecked(IWorkshopSession session, Guid workspaceId, Func<Task> save)
    {
        if (!StillCurrent(session, workspaceId))
            throw new InvalidOperationException("La connexion à l’atelier a changé. Retrouvez l’atelier d’origine pour enregistrer ce brouillon.");
        return save();
    }

    private void Saved()
    {
        _localMessage = "Enregistré sur le téléphone.";
        ShowBrowse();
    }

    private void ShowIssues()
    {
        var issues = _session()?.State?.Issues ?? [];
        var body = Panel(BackButton(BackToBrowse), UiKit.Title("Conflits à revoir"));
        foreach (var issue in issues)
        {
            var title = IssueLabel(issue.Change.Kind);
            body.Children.Add(Row(title, issue.Message, "WorkshopIssueRow-" + issue.Change.Id, () => ShowIssue(issue)));
        }
        if (issues.Count == 0) body.Children.Add(UiKit.Muted("Aucun conflit en attente."));
        Show(Scroll(body), BackToBrowse);
    }

    private void ShowIssue(WorkshopIssue issue)
    {
        if (_session()?.State is not { } state || state.WorkspaceId != issue.Change.WorkspaceId) return;
        var body = Panel(BackButton(ShowIssues), UiKit.Title(IssueLabel(issue.Change.Kind)),
            UiKit.Banner(issue.Message, BannerKind.Warning), UiKit.Section("Proposition conservée"));
        var id = issue.Change.EntityId;
        var fromExisting = issue.Change.BaseHash is not null;
        Action? retry = null;
        Control? currentDetails = null;
        string? currentTitle = null;
        Action back = () => ShowIssue(issue);

        if (issue.Change.Kind == WorkshopEntityKind.Client && ReadProposal<ClientProfile>(issue) is { } client)
        {
            AddProposal(WorkshopControls.ClientName(client), ClientDetails(client));
            var current = state.Clients.FirstOrDefault(item => item.Id == id);
            if (current is not null)
            {
                currentTitle = WorkshopControls.ClientName(current);
                currentDetails = ClientDetails(current);
            }
            if (current is not null || !fromExisting)
                retry = Retry(latest => latest.Clients.FirstOrDefault(item => item.Id == id), client, EditClient);
        }
        else if (issue.Change.Kind == WorkshopEntityKind.Project && ReadProposal<ProjectProfile>(issue) is { } project)
        {
            AddProposal(project.ProjectName, ProjectDetails(project));
            var current = state.Projects.FirstOrDefault(item => item.Id == id);
            if (current is not null)
            {
                currentTitle = current.ProjectName;
                currentDetails = ProjectDetails(current);
            }
            if (current is not null || !fromExisting)
                retry = Retry(latest => latest.Projects.FirstOrDefault(item => item.Id == id), project, EditProject);
        }
        else if (issue.Change.Kind == WorkshopEntityKind.Task && ReadProposal<WorkTask>(issue) is { } task)
        {
            AddProposal(task.Title, TaskDetails(task));
            var current = state.Tasks.FirstOrDefault(item => item.Id == id);
            if (current is { IsDeleted: false })
            {
                currentTitle = current.Title;
                currentDetails = TaskDetails(current);
            }
            if (current is { IsDeleted: false } || current is null && !fromExisting) retry = () =>
            {
                if (_session()?.State is not { } latest || latest.WorkspaceId != issue.Change.WorkspaceId) return;
                var match = latest.Tasks.FirstOrDefault(item => item.Id == id);
                if (match is { IsDeleted: true } || match is null && fromExisting) ShowIssue(issue);
                else EditTask(match, task, back);
            };
        }
        else body.Children.Add(UiKit.Muted("La proposition est illisible."));

        if (currentDetails is not null)
            body.Children.Add(new Expander
            {
                Header = "Comparer avec la version actuelle",
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Content = new StackPanel { Spacing = 8, Children = { UiKit.Section(currentTitle!), currentDetails } }
            });
        if (retry is { } edit)
            body.Children.Add(ActionButton("Reprendre la modification", Glyph.Edit, "WorkshopRetryIssue", edit));
        else if (fromExisting && currentDetails is null)
            body.Children.Add(UiKit.Muted("La fiche d’origine n’est plus disponible dans cet atelier."));

        Show(Scroll(body), ShowIssues);
        return;

        void AddProposal(string title, Control details)
        {
            body.Children.Add(UiKit.Text(title, 18, bold: true));
            body.Children.Add(details);
        }

        Action Retry<T>(Func<WorkshopState, T?> find, T proposal, Action<T?, T?, Action> edit) where T : class => () =>
        {
            if (_session()?.State is not { } latest || latest.WorkspaceId != issue.Change.WorkspaceId) return;
            var match = find(latest);
            if (match is null && fromExisting) ShowIssue(issue);
            else edit(match, proposal, back);
        };
    }

    private static string IssueLabel(WorkshopEntityKind kind) => kind switch
    {
        WorkshopEntityKind.Client => "Conflit de fiche client",
        WorkshopEntityKind.Project => "Conflit de projet",
        _ => "Conflit de tâche"
    };

    private static T? ReadProposal<T>(WorkshopIssue issue) where T : class
    {
        try { return WorkshopCodec.ReadValue<T>(issue.Change.Value); }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or InvalidDataException) { return null; }
    }

    private void RenderDocuments()
    {
        _results.Children.Add(UiKit.Section("Dossier en cours"));
        _results.Children.Add(UiKit.Muted(_documentPath.Length == 0 ? "Racine de l’atelier" : _documentPath));
        if (_documentPath.Length > 0)
            _results.Children.Add(ActionButton("Dossier parent", Glyph.Back, "WorkshopDocumentParent", () => OpenFolder(ParentOf(_documentPath))));
        if (_documentError is not null)
        {
            _results.Children.Add(UiKit.Banner(_documentError, BannerKind.Warning));
            if (_documents is null && _documentOperation is null)
                _results.Children.Add(ActionButton("Réessayer le listage", Glyph.Refresh, "WorkshopDocumentRetry", () => OpenFolder(_documentPath)));
        }
        if (_openingDocument is not null) _results.Children.Add(UiKit.Muted("Ouverture de " + NameOf(_openingDocument) + "…"));
        if (_documents is null)
        {
            if (_documentError is null) _results.Children.Add(UiKit.Muted("Chargement des documents…"));
            return;
        }

        var query = _search.Text?.Trim() ?? "";
        var entries = _documents.Where(entry => Matches(query, NameOf(entry.Path)))
            .OrderByDescending(entry => entry.IsDirectory).ThenBy(entry => NameOf(entry.Path), StringComparer.CurrentCultureIgnoreCase).ToArray();
        foreach (var entry in entries)
        {
            var row = entry.IsDirectory
                ? Row(NameOf(entry.Path), "Dossier", "WorkshopDocumentFolder-" + entry.Path, () => OpenFolder(entry.Path))
                : Row(NameOf(entry.Path), "Document", "WorkshopDocumentFile-" + entry.Path, () => _ = OpenDocumentAsync(entry.Path));
            row.IsEnabled = entry.IsDirectory || _openingDocument is null;
            _results.Children.Add(row);
        }
        if (entries.Length == 0)
            _results.Children.Add(UiKit.Muted(query.Length > 0 ? "Aucun document ne correspond à la recherche." : "Ce dossier est vide."));
    }

    private void OpenFolder(string path) => _ = LoadFolderAsync(path);

    private async Task LoadFolderAsync(string path)
    {
        if (_session() is not { } session) return;
        _documentOperation?.Cancel();
        using var operation = new CancellationTokenSource();
        _documentOperation = operation;
        _documentPath = path;
        _documentError = _openingDocument = null;
        _documents = null;
        _search.Text = "";
        RenderResults();
        try
        {
            var entries = await session.ListDocumentsAsync(path, operation.Token);
            if (IsCurrent(operation, session)) _documents = entries;
        }
        catch (Exception exception) when (WorkshopControls.IsExpectedFailure(exception))
        {
            if (IsCurrent(operation, session))
                _documentError = "Impossible d’afficher ce dossier. Vérifiez la connexion Nextcloud puis réessayez. " + exception.Message;
        }
        finally
        {
            if (ReferenceEquals(_documentOperation, operation))
            {
                _documentOperation = null;
                RenderResults();
            }
        }
    }

    private async Task OpenDocumentAsync(string path)
    {
        if (_session() is not { } session || _documentOperation is not null) return;
        using var operation = new CancellationTokenSource();
        _documentOperation = operation;
        _documentError = null;
        _openingDocument = path;
        RenderResults();
        try
        {
            var bytes = await session.ReadDocumentAsync(path, operation.Token);
            if (IsCurrent(operation, session) && IsEffectivelyVisible && _section == 3 && _content.Content == _browseHost)
                await _openDocument(path, bytes);
        }
        catch (Exception exception) when (WorkshopControls.IsExpectedFailure(exception))
        {
            if (IsCurrent(operation, session))
                _documentError = exception is HttpRequestException { StatusCode: null } or TaskCanceledException
                    ? "Connexion Nextcloud indisponible. Ce document n’est pas disponible hors ligne."
                    : "Impossible d’ouvrir ce document. " + exception.Message;
        }
        finally
        {
            if (ReferenceEquals(_documentOperation, operation))
            {
                _documentOperation = null;
                _openingDocument = null;
                RenderResults();
            }
        }
    }

    private bool IsCurrent(CancellationTokenSource operation, IWorkshopSession session) =>
        ReferenceEquals(_documentOperation, operation) && ReferenceEquals(_session(), session) && !operation.IsCancellationRequested;

    private void ResetDocuments()
    {
        var previous = _documentOperation;
        _documentOperation = null;
        previous?.Cancel();
        _documentPath = "";
        _documents = null;
        _documentError = _openingDocument = null;
    }

    private static string NameOf(string path) => path[(path.LastIndexOf('/') + 1)..];
    private static string ParentOf(string path) => path[..Math.Max(0, path.LastIndexOf('/'))];

    private static string? DateLabel(DateOnly? date) => date?.ToString("dd/MM/yyyy");
    private static string Joined(params string?[] values) => string.Join(" · ", values.Where(value => !string.IsNullOrWhiteSpace(value)));
    private static bool Matches(string query, params string?[] values) => query.Length == 0 || values.Any(value => value is not null &&
        CultureInfo.CurrentCulture.CompareInfo.IndexOf(value, query, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0);

    private static Button BackButton(Action back) => ActionButton("Retour", Glyph.Back, "WorkshopBack", back, quiet: true);

    private static Button ActionButton(string title, string glyph, string id, Action action, bool quiet = false)
    {
        var button = WorkshopControls.Identify(quiet ? UiKit.Quiet(title, glyph) : UiKit.Secondary(title, glyph), id, title);
        button.Click += (_, _) => action();
        return button;
    }

    private static Button Row(string title, string metadata, string id, Action action)
    {
        var button = WorkshopControls.Identify(UiKit.Secondary(title), id, Joined(title, metadata));
        var stack = new StackPanel { Spacing = 2, Children = { UiKit.Text(title, 16, bold: true) } };
        if (!string.IsNullOrWhiteSpace(metadata)) stack.Children.Add(UiKit.Muted(metadata));
        button.Content = stack;
        button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        button.Click += (_, _) => action();
        return button;
    }

    private static StackPanel Details(params (string Label, string? Value)[] fields)
    {
        var body = new StackPanel { Spacing = 12 };
        foreach (var (label, value) in fields)
        {
            if (string.IsNullOrWhiteSpace(value)) continue;
            body.Children.Add(new StackPanel { Spacing = 2, Children = { UiKit.Muted(label), UiKit.Text(value) } });
        }
        return body;
    }

    private static StackPanel Panel(params Control[] controls)
    {
        var panel = new StackPanel { Margin = new Thickness(16, 12, 16, 24), Spacing = 12 };
        foreach (var control in controls) panel.Children.Add(control);
        return panel;
    }

    private static ScrollViewer Scroll(Control content) =>
        new() { Content = content, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
}
