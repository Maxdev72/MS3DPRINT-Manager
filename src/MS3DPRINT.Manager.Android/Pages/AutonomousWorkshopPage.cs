using System.Globalization;
using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using MS3DPRINT.Manager.Companion.Ui;
using MS3DPRINT.Manager.Core.Clients;
using MS3DPRINT.Manager.Core.Mobile;
using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Tasks;
using MS3DPRINT.Manager.Core.Workshop;
using UiKit = MS3DPRINT.Manager.Companion.Ui.Ui;

namespace MS3DPRINT.Manager.Companion.Pages;

public sealed partial class AutonomousWorkshopPage : UserControl
{
    private static readonly string[] Sections = ["Clients", "Projets", "Tâches", "Documents", "Calendrier", "Journée", "Demandes"];
    private static readonly string[] SectionIds = ["Clients", "Projects", "Tasks", "Documents", "Calendar", "Today", "Requests"];
    private readonly Func<IWorkshopSession?> _session;
    private readonly Func<RequestBoard?> _requests;
    private readonly Action _openSettings;
    private readonly Action<string, string, Action> _confirm;
    private readonly Func<string, byte[], Task> _openDocument;
    private readonly ContentControl _content = new();
    private readonly StackPanel _status = new() { Spacing = 6 };
    private readonly StackPanel _results = new() { Spacing = 16, Margin = new Thickness(0, 0, 0, 88) }; // room for the + button over the last row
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
    private readonly Func<Uri, Task> _openLink;
    private readonly HashSet<Guid> _toggling = [];
    private bool _showDone;
    // The Agenda's + asks « Tâche ou événement ? » in a sheet over the list.
    private readonly Border _choice = new() { IsVisible = false, Background = Pal.Scrim };
    private bool _settle; // the section was just opened: its first rows enter one after the other
    private string? _taskProblem;
    private Action? _detailsBack;
    private IDisposable? _undoTimer;
    private readonly Border _undoBar = new()
    {
        IsVisible = false, Background = Pal.Raised, BorderBrush = Pal.Border, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12),
        Padding = new Thickness(16, 4, 4, 4), Margin = new Thickness(16, 16, 88, 16), MinHeight = 56, VerticalAlignment = VerticalAlignment.Bottom
    };

    /// <param name="pickFiles">true: one photo from the camera; false: files chosen by the user.</param>
    public AutonomousWorkshopPage(Func<IWorkshopSession?> session, Action openSettings, Action<string, string, Action> confirm,
        Func<string, byte[], Task> openDocument, Func<bool, Task<IReadOnlyList<(string Name, byte[] Content)>>> pickFiles,
        Func<Uri, Task>? openLink = null, IPhoneAgenda? agenda = null, Func<RequestBoard?>? requests = null)
    {
        _requests = requests ?? (() => null);
        _agenda = agenda;
        _month = new DateOnly(DateTime.Today.Year, DateTime.Today.Month, 1);
        _day = DateOnly.FromDateTime(DateTime.Today);
        _openLink = openLink ?? (_ => throw new IOException("Aucune application ne peut ouvrir ce lien."));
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
            Width = 56, Height = 56, MinWidth = 56, MinHeight = 56, Padding = new Thickness(0), CornerRadius = new CornerRadius(18),
            Background = Pal.Accent, Content = Glyph.Icon(Glyph.Plus, 26, Pal.OnAccent),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
            HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
            Margin = new Thickness(18)
        };
        WorkshopControls.Identify(_add, "WorkshopAdd");
        _add.Click += (_, _) => AddItem();
        // Pull the list down to fetch the latest from Nextcloud, as in any Android app.
        var pull = new RefreshContainer { Content = _browse };
        pull.RefreshRequested += async (_, e) =>
        {
            var deferral = e.GetDeferral();
            try { await SynchronizeAsync(); }
            finally { deferral.Complete(); }
        };
        _browseHost = new Grid { Children = { pull, _undoBar, _add, _choice } };
        Content = _content;
        AttachedToVisualTree += (_, _) => { _attached = true; Refresh(); };
        DetachedFromVisualTree += (_, _) => { _attached = false; ResetDocuments(); };
        ShowBrowse();
    }

    public bool CanGoBack => _choice.IsVisible || _back is not null || _section == 3 && _documentPath.Length > 0;
    public string SelectedSection => Sections[_section];
    public event Action? SectionChanged;
    /// <summary>A detail page or form opened or closed: it carries its own big title.</summary>
    public event Action? PageChanged;
    public bool ShowsPage => _back is not null;

    public void GoBack() => RequestBack();

    public void RequestBack()
    {
        if (_choice.IsVisible) _choice.IsVisible = false;
        else if (_back is { } back) ConfirmLeaveEditor(back);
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
            _showDone = false;
            HideUndo();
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
            _refreshError = null;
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
        _choice.IsVisible = false;
        _browse.ScrollToHome();
        _settle = true;
        Motion.Enter(_browse, 10);
        PageChanged?.Invoke();
        if (loadDocuments) Refresh();
    }

    private void Show(Control page, Action back, Func<bool>? hasDraft = null, Func<bool>? saving = null)
    {
        _back = back;
        _hasDraft = hasDraft;
        _saving = saving;
        _detailsProject = null;
        HideUndo();
        _content.Content = page;
        Motion.Enter(page, 18);
        PageChanged?.Invoke();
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
        _status.IsVisible = true;
        if (session is null)
        {
            _status.Children.Add(UiKit.Muted("Connectez Nextcloud pour accéder à l’atelier depuis ce téléphone."));
            _status.Children.Add(ActionButton("Connexion directe Nextcloud", Glyph.Settings, "WorkshopOpenSettings", _openSettings));
            return;
        }

        if (_taskProblem is not null) _status.Children.Add(UiKit.Banner(_taskProblem, BannerKind.Error));
        // The sync runs out of sight: what waits leaves on its own. A problem only shows while nothing could be loaded yet.
        if (session.State is null && (_refreshError ?? session.Problem) is { } problem)
            _status.Children.Add(UiKit.Banner(problem, BannerKind.Warning));
        if (session.State?.Issues.Count is int count && count > 0)
            _status.Children.Add(ActionButton(count == 1 ? "1 conflit à revoir" : $"{count} conflits à revoir", Glyph.Alert, "WorkshopIssues", ShowIssues));
        if (session.State is null && (session.IsBusy || _refreshing))
            _status.Children.Add(UiKit.Muted("Chargement de l’atelier…"));
        _status.IsVisible = _status.Children.Count > 0;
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
        var settle = _settle && _session()?.State is not null;
        if (settle) _settle = false;
        RenderSection();
        if (settle) Motion.Stagger(_results.Children.Take(6).Cast<Control>());
    }

    private void RenderSection()
    {
        var session = _session();
        _search.IsVisible = session?.State is not null && _section is not (4 or 5);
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
        if (_section == 4)
        {
            RenderCalendar(state);
            return;
        }
        if (_section == 5)
        {
            RenderJournee(state);
            return;
        }
        if (_section == RequestsSection)
        {
            RenderRequests();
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
            case 2 or 5: EditTask(null, null, BackToBrowse); break;
            case 4: AddOnDay(); break;
            case RequestsSection: StartRequest(); break;
        }
    }

    private static string StatusGroup(ProjectStatus status) => status switch
    {
        ProjectStatus.InProgress => "En cours",
        ProjectStatus.Quote => "Devis",
        _ => "Terminés"
    };

    private static int StatusRank(ProjectStatus status) => status switch { ProjectStatus.InProgress => 0, ProjectStatus.Quote => 1, _ => 2 };

    private static Border StatusPill(ProjectStatus status)
    {
        var (background, foreground) = status switch
        {
            ProjectStatus.InProgress => (Pal.AccentSoft, Pal.Accent),
            ProjectStatus.Quote => (Pal.WarningSoft, Pal.Warning),
            _ => (Pal.SuccessSoft, Pal.Success)
        };
        return UiKit.Pill(WorkshopProjectEditor.StatusLabel(status), background, foreground);
    }

    private Button ProjectRow(ProjectProfile project, string? client, DateOnly today, Action open, bool pill = false)
    {
        var late = project.Status != ProjectStatus.Completed && project.DueDate < today;
        return Row(project.ProjectName, Joined(project.Reference, client, DueLabel(project.DueDate, today)), "WorkshopProjectRow-" + project.Id, open,
            late ? Pal.Danger : null, trailing: pill ? StatusPill(project.Status) : null);
    }

    private int TaskRows(WorkshopState state, string query)
    {
        SetAdd("Nouvelle tâche", true);
        var projects = state.Projects.ToDictionary(project => project.Id);
        var clients = state.Clients.ToDictionary(client => client.Id, WorkshopControls.ClientName);
        var today = Today();
        var found = state.Tasks.Where(task => !task.IsDeleted && Matches(query, task.Title, task.Notes, task.List,
            task.ProjectId is { } id && projects.TryGetValue(id, out var owner) ? owner.ProjectName : null)).ToArray();
        // Same blocks as the PC page: one per project, the most urgent first; a task ticked today keeps its place, struck through.
        var (blocks, done) = TaskViews.ByProject(found, today);
        var shown = 0;
        foreach (var block in blocks)
        {
            var project = block.ProjectId is { } id ? projects.GetValueOrDefault(id) : null;
            if (block.Open == 0 && project?.Status == ProjectStatus.Completed) continue;
            _results.Children.Add(ProjectBlock(block, project, project is null ? null : clients.GetValueOrDefault(project.ClientId), today,
                block.Tasks.Select(task => TaskRow(task, null, today, Refresh, () => ShowTask(task), undo: true))));
            shown += block.Tasks.Count;
        }
        if (done.Count > 0)
            AddFolded("Terminées récemment", done.Count, done.Select(task =>
                TaskRow(task, projects.ToDictionary(pair => pair.Key, pair => pair.Value.ProjectName), today, Refresh, () => ShowTask(task), undo: true)),
                query.Length > 0);
        return shown + done.Count;
    }

    /// <summary>A project's heading over its tasks, like on the PC: name, client and reference, what is left, late or next date.</summary>
    private StackPanel ProjectBlock(TaskProjectBlock block, ProjectProfile? project, string? client, DateOnly today, IEnumerable<Control> rows)
    {
        var facts = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 6, LineSpacing = 6 };
        facts.Children.Add(UiKit.Pill(block.Open switch { 0 => "Tout est fait", 1 => "1 à faire", var open => $"{open} à faire" }, Pal.Neutral, Pal.Muted));
        if (block.Late)
        {
            var late = block.Tasks.Count(task => !task.IsCompleted && task.DueDate < today);
            facts.Children.Add(UiKit.Pill(late > 1 ? $"{late} en retard" : "En retard", Pal.DangerSoft, Pal.Danger));
        }
        else if (block.Next is { } next) facts.Children.Add(UiKit.Pill("Prochaine : " + DueLabel(next, today), Pal.Neutral, Pal.Muted));
        var text = new StackPanel { Spacing = 2, Children = { UiKit.Text(project?.ProjectName ?? "Sans projet", 17, block.Late ? Pal.Danger : Pal.Text, bold: true) } };
        if (project is not null) text.Children.Add(UiKit.Text(Joined(client, project.Reference), 13, Pal.Faint));
        text.Children.Add(facts);
        Control heading = text;
        if (project is not null)
        {
            var chevron = Glyph.Icon(Glyph.Forward, 18, Pal.Faint);
            chevron.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(chevron, 1);
            var open = WorkshopControls.Identify(new Button
            {
                Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(4, 4, 12, 4),
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Content = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { text, chevron } }
            }, "WorkshopTaskProjectHeading-" + project.Id, "Projet " + project.ProjectName);
            open.Click += (_, _) => ShowProject(project);
            heading = open;
        }
        else text.Margin = new Thickness(4, 4, 12, 4);
        var group = Group(null, rows);
        group.Children.Insert(0, heading);
        return group;
    }

    private static DateOnly Today() => DateOnly.FromDateTime(DateTime.Now);

    private static bool DoneSince(WorkTask task, DateOnly since) =>
        task.CompletedAt is { } at && DateOnly.FromDateTime(at.ToLocalTime().DateTime) > since;

    /// <summary>A task line: the round check on the left finishes or reopens it at once, the rest opens it.</summary>
    private Control TaskRow(WorkTask task, IReadOnlyDictionary<Guid, string>? projects, DateOnly today, Action after, Action open, bool undo = false)
    {
        var steps = task.Steps is { Count: > 0 } list ? $"{list.Count(step => step.IsCompleted)}/{list.Count} sous-tâches" : null;
        var meta = Joined(task.ProjectId is { } id ? projects?.GetValueOrDefault(id) : null, DueLabel(task.DueDate, today), steps);
        var urgency = task.IsCompleted ? null : task.DueDate < today ? Pal.Danger : task.DueDate == today ? Pal.Warning : null;
        var row = Row(task.Title, meta, "WorkshopTaskRow-" + task.Id, open, urgency, done: task.IsCompleted);
        row.Padding = new Thickness(0, 12, 12, 12);
        var done = !task.IsCompleted;
        var check = CheckButton("WorkshopTaskCheck-" + task.Id, task.IsCompleted, (done ? "Terminer " : "Rouvrir ") + task.Title,
            () => _ = SaveTaskAsync(task.Id, current => Completed(current, done), after, undo));
        Grid.SetColumn(row, 1);
        return new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Children = { check, row } };
    }

    private static WorkTask Completed(WorkTask task, bool done) =>
        task with { CompletedAt = done ? task.CompletedAt ?? DateTimeOffset.UtcNow : null };

    private Button CheckButton(string id, bool done, string name, Action click)
    {
        var mark = new Border
        {
            Width = 26, Height = 26, CornerRadius = new CornerRadius(13), BorderThickness = new Thickness(2),
            BorderBrush = done ? Pal.Success : Pal.Faint, Background = done ? Pal.Success : Brushes.Transparent
        };
        if (done)
        {
            var tick = Glyph.Icon(Glyph.Check, 18, Pal.Canvas);
            tick.HorizontalAlignment = HorizontalAlignment.Center;
            tick.VerticalAlignment = VerticalAlignment.Center;
            mark.Child = tick;
        }
        var button = WorkshopControls.Identify(new Button
        {
            Content = mark, Width = 56, MinHeight = 56, Padding = new Thickness(0), Background = Brushes.Transparent, BorderThickness = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center, VerticalAlignment = VerticalAlignment.Stretch
        }, id, name);
        button.Click += (_, _) =>
        {
            button.IsEnabled = false;
            if (done || !Motion.Enabled) { click(); return; }
            // The tick fills and bounces, then the row leaves the list.
            mark.Background = mark.BorderBrush = Pal.Success;
            var tick = Glyph.Icon(Glyph.Check, 18, Pal.Canvas);
            tick.HorizontalAlignment = HorizontalAlignment.Center; tick.VerticalAlignment = VerticalAlignment.Center;
            mark.Child = tick;
            Motion.Pop(mark);
            Motion.Haptic?.Invoke();
            Avalonia.Threading.DispatcherTimer.RunOnce(click, TimeSpan.FromMilliseconds(320));
        };
        return button;
    }

    /// <summary>Saves one change of a task through the same queue as the form, against the version shown now.</summary>
    private async Task SaveTaskAsync(Guid id, Func<WorkTask, WorkTask> change, Action after, bool undo = false)
    {
        if (!_toggling.Add(id)) return;
        _taskProblem = null;
        try
        {
            if (ObservedSession() is not { State: { } state } session || state.Tasks.FirstOrDefault(task => task.Id == id && !task.IsDeleted) is not { } current)
                return;
            var updated = change(current) with { UpdatedAt = DateTimeOffset.UtcNow };
            await SaveChecked(session, state.WorkspaceId, () => session.SaveTaskAsync(updated, current));
            if (undo && updated.IsCompleted != current.IsCompleted)
                ShowUndo(updated.IsCompleted ? "Tâche terminée" : "Tâche rouverte", id, current.CompletedAt);
        }
        catch (Exception exception) when (WorkshopControls.IsExpectedFailure(exception))
        {
            _taskProblem = "La tâche n’a pas été enregistrée. " + exception.Message;
        }
        finally
        {
            _toggling.Remove(id);
            after();
        }
    }

    private void ShowUndo(string text, Guid id, DateTimeOffset? previous)
    {
        HideUndo();
        var cancel = WorkshopControls.Identify(UiKit.Quiet("Annuler"), "WorkshopUndoTask", "Annuler : " + text);
        cancel.HorizontalAlignment = HorizontalAlignment.Right;
        cancel.Click += (_, _) =>
        {
            HideUndo();
            _ = SaveTaskAsync(id, task => task with { CompletedAt = previous }, Refresh);
        };
        var label = UiKit.Text(text, 15);
        label.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(cancel, 1);
        _undoBar.Child = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { label, cancel } };
        _undoBar.IsVisible = true;
        Motion.Enter(_undoBar, 24);
        _undoTimer = DispatcherTimer.RunOnce(HideUndo, TimeSpan.FromSeconds(6));
    }

    private void HideUndo()
    {
        _undoTimer?.Dispose();
        _undoTimer = null;
        _undoBar.IsVisible = false;
    }

    private void ShowClient(ClientProfile client, Action? back = null)
    {
        var to = back ?? BackToBrowse;
        var state = _session()?.State;
        client = state?.Clients.FirstOrDefault(item => item.Id == client.Id) ?? client;
        void Again() => ShowClient(client, to);
        var today = Today();
        var projects = (state?.Projects ?? []).Where(project => project.ClientId == client.Id)
            .OrderBy(project => StatusRank(project.Status)).ThenByDescending(project => project.UpdatedAt)
            .Select(project => (Control)ProjectRow(project, null, today, () => ShowProject(project, Again), pill: true)).ToArray();
        var message = new ContentControl();
        var actions = ContactActions(client, message);
        actions.Add(ActionTile("Modifier", Glyph.Edit, "WorkshopEditClient", () => EditClient(client, null, Again)));
        var parts = new List<Control>
        {
            UiKit.Text(Joined(client.Kind == ClientKind.Professional ? "Professionnel" : "Particulier", client.ClientCode, City(client.Address)), 14, Pal.Muted),
            ActionRow(actions), message
        };
        if (ClientDetails(client, page: true) is Panel { Children.Count: > 0 } details) parts.AddRange([UiKit.Overline("Coordonnées"), details]);
        parts.AddRange(ReviewBlock(client, Again));
        parts.Add(UiKit.Overline(projects.Length > 0 ? $"Projets · {projects.Length}" : "Projets"));
        parts.Add(projects.Length > 0 ? Group(null, projects) : UiKit.Muted("Aucun projet pour ce client."));
        ShowDetails(WorkshopControls.ClientName(client), to, [.. parts]);
    }

    /// <summary>Call, text, write or find the client with the phone's own apps; only for what the profile holds.</summary>
    private List<Button> ContactActions(ClientProfile client, ContentControl message)
    {
        var contact = client.PrimaryContact;
        var actions = new List<Button>();
        void Add(string label, string glyph, string id, string link)
        {
            if (Uri.TryCreate(link, UriKind.Absolute, out var address))
                actions.Add(ActionTile(label, glyph, id, () => _ = OpenLinkAsync(address, message)));
        }
        var number = new string((WorkshopControls.Clean(contact?.Mobile) ?? WorkshopControls.Clean(contact?.Phone) ?? "")
            .Where(character => char.IsDigit(character) || character == '+').ToArray());
        if (number.Length > 0)
        {
            Add("Appeler", Glyph.Phone, "WorkshopClientCall", "tel:" + number);
            Add("SMS", Glyph.Message, "WorkshopClientSms", "sms:" + number);
        }
        if (WorkshopControls.Clean(contact?.Email) is { } mail) Add("E-mail", Glyph.Mail, "WorkshopClientMail", "mailto:" + mail);
        if (WorkshopControls.Clean(client.Address) is { } address)
            Add("Itinéraire", Glyph.Pin, "WorkshopClientMap", "geo:0,0?q=" + Uri.EscapeDataString(address.ReplaceLineEndings(" ")));
        return actions;
    }

    /// <summary>A round action under a page's title: icon on a soft accent square, short label under it.</summary>
    private static Button ActionTile(string label, string glyph, string id, Action action)
    {
        var icon = Glyph.Icon(glyph, 22, Pal.Accent);
        icon.HorizontalAlignment = HorizontalAlignment.Center;
        icon.VerticalAlignment = VerticalAlignment.Center;
        var button = WorkshopControls.Identify(new Button
        {
            Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(2, 4), HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center, MinHeight = UiKit.Touch,
            Content = new StackPanel
            {
                Spacing = 6, HorizontalAlignment = HorizontalAlignment.Center,
                Children =
                {
                    new Border { Width = 52, Height = 52, CornerRadius = new CornerRadius(16), Background = Pal.AccentSoft, HorizontalAlignment = HorizontalAlignment.Center, Child = icon },
                    new TextBlock { Text = label, FontSize = 12.5, FontWeight = FontWeight.SemiBold, Foreground = Pal.Text, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap }
                }
            }
        }, id, label);
        button.Click += (_, _) => action();
        return button;
    }

    /// <summary>Up to four actions side by side, more go on a second line.</summary>
    private static Grid ActionRow(IReadOnlyList<Button> actions)
    {
        const int columns = 4;
        var grid = new Grid { Margin = new Thickness(-2, 4, -2, 4) };
        for (var column = 0; column < columns; column++) grid.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
        for (var index = 0; index < actions.Count; index++)
        {
            if (index % columns == 0) grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            Grid.SetColumn(actions[index], index % columns);
            Grid.SetRow(actions[index], index / columns);
            grid.Children.Add(actions[index]);
        }
        return grid;
    }

    private async Task OpenLinkAsync(Uri address, ContentControl message)
    {
        try
        {
            await _openLink(address);
            message.Content = null;
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException)
        {
            message.Content = UiKit.Banner(exception.Message, BannerKind.Error);
        }
    }

    private void ShowProject(ProjectProfile project, Action? back = null)
    {
        var to = back ?? BackToBrowse;
        var state = _session()?.State;
        project = state?.Projects.FirstOrDefault(item => item.Id == project.Id) ?? project;
        Control? shown = null;
        void Return() => ShowProject(project, to);
        void Again() { if (ReferenceEquals(_content.Content, shown)) Return(); }
        var today = Today();
        var owner = state?.Clients.FirstOrDefault(client => client.Id == project.ClientId);
        var heading = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 10, LineSpacing = 6, Children = { StatusPill(project.Status) } };
        var facts = UiKit.Text(Joined(project.Reference, DueLabel(project.DueDate, today) is { } due ? "échéance " + due : null), 14,
            project.Status != ProjectStatus.Completed && project.DueDate < today ? Pal.Danger : Pal.Muted);
        facts.VerticalAlignment = VerticalAlignment.Center;
        heading.Children.Add(facts);
        var actions = new List<Button>
        {
            ActionTile("Modifier", Glyph.Edit, "WorkshopEditProject", () => EditProject(project, null, Return)),
            ActionTile("Tâche", Glyph.Plus, "WorkshopProjectAddTask", () => EditTask(null, NewTask(project), Return, saved: Return))
        };
        if (AgendaButton(project.ProjectName, project.DueDate, Joined(project.Reference, owner is null ? null : WorkshopControls.ClientName(owner)), Return, tile: true) is { } agenda)
            actions.Add(agenda);
        var parts = new List<Control> { heading, ActionRow(actions) };
        if (owner is not null)
            parts.Add(Group(null, [Row(WorkshopControls.ClientName(owner), Joined("Client", owner.ClientCode), "WorkshopProjectClient", () => ShowClient(owner, Return),
                leading: Initials(owner))]));
        if (_taskProblem is not null) parts.Add(UiKit.Banner(_taskProblem, BannerKind.Error));
        var tasks = (state?.Tasks ?? []).Where(task => !task.IsDeleted && task.ProjectId == project.Id && (!task.IsCompleted || DoneSince(task, today.AddDays(-7))))
            .OrderBy(task => task.IsCompleted).ThenBy(task => task.DueDate is null).ThenBy(task => task.DueDate).ThenBy(task => task.Order).ToArray();
        var open = tasks.Count(task => !task.IsCompleted);
        parts.Add(UiKit.Overline(tasks.Length == 0 ? "Tâches" : open == 0 ? "Tâches · tout est fait" : $"Tâches · {open} à faire"));
        if (tasks.Length > 0) parts.Add(Group(null, tasks.Select(task => TaskRow(task, null, today, Again, () => ShowTask(task, Return)))));
        else parts.Add(UiKit.Muted("Aucune tâche en cours pour ce projet."));
        parts.Add(ProjectFiles(project, new StackPanel { Spacing = 12 }));
        parts.Add(ProjectFolder(project));
        if (ProjectDetails(project, page: true) is { Children.Count: > 0 } details)
        {
            parts.Add(UiKit.Overline("Informations"));
            parts.Add(details);
        }
        shown = ShowDetails(project.ProjectName, to, [.. parts]);
        _detailsProject = project.Id;
        _detailsBack = to;
    }

    private WorkTask NewTask(ProjectProfile project) =>
        WorkTask.New("", (_session()?.State?.Tasks ?? []).Select(task => task.Order).DefaultIfEmpty(-1).Max() + 1)
            with { ProjectId = project.Id, ClientId = project.ClientId };

    private StackPanel ProjectFiles(ProjectProfile project, StackPanel details)
    {
        details.Children.Add(UiKit.Overline("Photos et fichiers"));
        if (_fileMessage is { } message && message.Project == project.Id) details.Children.Add(UiKit.Banner(message.Text, message.Kind));
        var photo = ActionTile("Photo", Glyph.Camera, "WorkshopProjectPhoto", () => _ = AddFilesAsync(project, camera: true));
        var files = ActionTile("Fichiers", Glyph.Upload, "WorkshopProjectFiles", () => _ = AddFilesAsync(project, camera: false));
        photo.IsEnabled = files.IsEnabled = !_addingFiles;
        details.Children.Add(ActionRow([photo, files]));
        details.Children.Add(UiKit.Muted("Les photos vont dans « " + ReadableFolder(ProjectLocator.PhotosFolderName) + " », les autres fichiers dans « "
            + ReadableFolder(ClientFilesFolder) + " »."));
        foreach (var upload in (_session()?.Uploads ?? []).Where(upload => upload.ProjectId == project.Id))
            details.Children.Add(UiKit.Muted(upload.Problem is null ? upload.FileName : upload.FileName + " · " + upload.Problem));
        return details;
    }

    private const string ClientFilesFolder = "02_FICHIERS_CLIENT";

    /// <summary>
    /// The project's own folder on Nextcloud, browsed in place: sub-folders open below, a file opens in the phone's app.
    /// Same reading as the Documents tab, so a folder or file seen once stays available offline.
    /// </summary>
    private Control ProjectFolder(ProjectProfile project)
    {
        var box = new StackPanel { Spacing = 8 };
        box.Children.Add(UiKit.Overline("Fichiers du projet"));
        if (project.RelativePath is not { Length: > 0 } root || ObservedSession() is not { } session)
        {
            box.Children.Add(UiKit.Muted("Le dossier du projet sera créé par le PC à sa prochaine ouverture."));
            return box;
        }
        var body = new StackPanel { Spacing = 8 };
        box.Children.Add(body);
        string? opening = null;
        var first = true;

        async Task ListAsync(string folder)
        {
            body.Children.Clear();
            body.Children.Add(UiKit.Muted("Chargement des fichiers…"));
            IReadOnlyList<WorkshopRemoteEntry> entries;
            try { entries = await session.ListDocumentsAsync(folder); }
            catch (Exception exception) when (WorkshopControls.IsExpectedFailure(exception))
            {
                body.Children.Clear();
                body.Children.Add(UiKit.Banner("Impossible d’afficher les fichiers du projet. Vérifiez la connexion Nextcloud puis réessayez. "
                    + exception.Message, BannerKind.Warning));
                body.Children.Add(ActionButton("Réessayer", Glyph.Refresh, "WorkshopProjectFolderRetry", () => _ = ListAsync(folder)));
                return;
            }
            body.Children.Clear();
            if (folder != root)
            {
                body.Children.Add(UiKit.Muted(string.Join(" › ", folder[(root.Length + 1)..].Split('/').Select(ReadableFolder))));
                body.Children.Add(ActionButton("Dossier parent", Glyph.Back, "WorkshopProjectFolderParent", () => _ = ListAsync(ParentOf(folder)), quiet: true));
            }
            var rows = entries.OrderByDescending(entry => entry.IsDirectory).ThenBy(entry => NameOf(entry.Path), StringComparer.CurrentCultureIgnoreCase)
                .Select(entry => (Control)(entry.IsDirectory
                    ? Row(ReadableFolder(NameOf(entry.Path)), null, "WorkshopProjectFolder-" + entry.Path, () => _ = ListAsync(entry.Path), leading: EntryIcon(Glyph.Folder))
                    : Row(NameOf(entry.Path), Size(entry.Length), "WorkshopProjectFile-" + entry.Path, () => _ = OpenAsync(entry.Path, folder),
                        leading: EntryIcon(FileGlyph(NameOf(entry.Path)))))).ToArray();
            if (rows.Length == 0) body.Children.Add(UiKit.Muted("Ce dossier est vide."));
            else body.Children.Add(Group(null, rows));
            // A shorter folder would leave the list above the screen: keep it in sight after a move.
            if (!first) Dispatcher.UIThread.Post(() => box.BringIntoView(), DispatcherPriority.Background);
            first = false;
        }

        async Task OpenAsync(string path, string folder)
        {
            if (opening is not null) return;
            opening = path;
            var status = UiKit.Muted("Ouverture de " + NameOf(path) + "…");
            body.Children.Insert(0, status);
            try
            {
                var bytes = await session.ReadDocumentAsync(path);
                if (box.IsEffectivelyVisible) await _openDocument(path, bytes);
                body.Children.Remove(status);
            }
            catch (Exception exception) when (WorkshopControls.IsExpectedFailure(exception))
            {
                body.Children.Remove(status);
                body.Children.Insert(0, UiKit.Banner(exception is HttpRequestException { StatusCode: null } or TaskCanceledException
                    ? "Connexion Nextcloud indisponible. Ce fichier n’est pas disponible hors ligne."
                    : "Impossible d’ouvrir ce fichier. " + exception.Message, BannerKind.Error));
            }
            finally { opening = null; }
        }

        _ = ListAsync(root);
        return box;
    }

    private static string? Size(long length) => length switch
    {
        < 0 => null,
        < 1024 => $"{length} o",
        < 1024 * 1024 => $"{length / 1024.0:0} Ko",
        _ => $"{length / 1024.0 / 1024.0:0.#} Mo"
    };

    private async Task AddFilesAsync(ProjectProfile project, bool camera)
    {
        if (_addingFiles || ObservedSession() is not { } session) return;
        _addingFiles = true;
        _fileMessage = null;
        var back = _detailsBack;
        try
        {
            var files = await _pickFiles(camera);
            if (files.Count == 0) return;
            foreach (var (name, content) in files)
                await session.AddProjectFileAsync(project.Id, IsImage(name) ? ProjectLocator.PhotosFolderName : ClientFilesFolder, name, content);
        }
        catch (Exception exception) when (WorkshopControls.IsExpectedFailure(exception))
        {
            _fileMessage = (project.Id, "Ajout impossible. " + exception.Message, BannerKind.Error);
        }
        finally
        {
            _addingFiles = false;
            if (_detailsProject == project.Id) ShowProject(project, back);
        }
        await SynchronizeAsync();
        if (_detailsProject == project.Id) ShowProject(project, back);
    }

    private static bool IsImage(string name) =>
        Path.GetExtension(name).ToLowerInvariant() is ".jpg" or ".jpeg" or ".png" or ".webp" or ".heic" or ".heif";

    private void ShowTask(WorkTask task, Action? back = null)
    {
        var to = back ?? BackToBrowse;
        task = _session()?.State?.Tasks.FirstOrDefault(item => item.Id == task.Id && !item.IsDeleted) ?? task;
        Control? shown = null;
        void Return() => ShowTask(task, to);
        void Again() { if (ReferenceEquals(_content.Content, shown)) Return(); }
        var done = !task.IsCompleted;
        var toggle = done
            ? WorkshopControls.Identify(UiKit.Primary("Terminer la tâche", Glyph.Check), "WorkshopTaskToggle", "Terminer la tâche")
            : ActionButton("Rouvrir la tâche", Glyph.Refresh, "WorkshopTaskToggle", () => { });
        toggle.Click += (_, _) =>
        {
            toggle.IsEnabled = false;
            _ = SaveTaskAsync(task.Id, current => Completed(current, done), Again);
        };
        var parts = new List<Control>();
        // Where the task stands, at a glance: state, due day, priority.
        var tags = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 8, LineSpacing = 8 };
        var today = Today();
        if (task.IsCompleted) tags.Children.Add(UiKit.Pill("Terminée", Pal.SuccessSoft, Pal.Success));
        if (DueLabel(task.DueDate, today) is { } due)
            tags.Children.Add(task.IsCompleted ? UiKit.Pill("Échéance " + due, Pal.Neutral, Pal.Muted)
                : task.DueDate < today ? UiKit.Pill("En retard · " + due, Pal.DangerSoft, Pal.Danger)
                : task.DueDate == today ? UiKit.Pill("Pour aujourd’hui", Pal.WarningSoft, Pal.Warning)
                : UiKit.Pill("Échéance " + due, Pal.AccentSoft, Pal.Accent));
        if (task.Priority != ProjectPriority.None)
            tags.Children.Add(UiKit.Pill("Priorité " + WorkshopProjectEditor.PriorityLabel(task.Priority).ToLower(French), task.Priority == ProjectPriority.High ? Pal.DangerSoft : Pal.Neutral,
                task.Priority == ProjectPriority.High ? Pal.Danger : Pal.Muted));
        if (tags.Children.Count > 0) parts.Add(tags);
        if (_taskProblem is not null) parts.Add(UiKit.Banner(_taskProblem, BannerKind.Error));
        parts.Add(toggle);
        var actions = new List<Button> { ActionTile("Modifier", Glyph.Edit, "WorkshopEditTask", () => EditTask(task, null, Return)) };
        if (AgendaButton(task.Title, task.DueDate, ProjectName(task.ProjectId), Return, tile: true) is { } agenda) actions.Add(agenda);
        parts.Add(ActionRow(actions));
        parts.Add(TaskDetails(task, Return, Again));
        shown = ShowDetails(task.Title, to, [.. parts]);
    }

    /// <param name="page">On the client's own page, where type and code already sit under the name.</param>
    private Control ClientDetails(ClientProfile client, bool page = false) => Details(
        ("Type", page ? null : client.Kind == ClientKind.Professional ? "Professionnel" : "Particulier"),
        ("Code client", page ? null : client.ClientCode),
        ("Contact principal", (client.PrimaryContact?.FirstName + " " + client.PrimaryContact?.LastName).Trim()),
        ("Fonction", client.PrimaryContact?.Role),
        ("E-mail", client.PrimaryContact?.Email),
        ("Téléphone", client.PrimaryContact?.Phone),
        ("Mobile", client.PrimaryContact?.Mobile),
        ("Adresse", client.Address),
        ("Notes", client.Notes));

    /// <param name="page">On the project's own page, where reference and due date already sit under the title.</param>
    private StackPanel ProjectDetails(ProjectProfile project, bool page = false) => Details(
        ("Référence", page ? null : project.Reference),
        ("Échéance", page ? null : DateLabel(project.DueDate)),
        ("Priorité", project.Priority == ProjectPriority.None ? null : WorkshopProjectEditor.PriorityLabel(project.Priority)),
        ("Description", project.Description),
        ("Notes", project.Notes));

    /// <summary>Without <paramref name="again"/> (a conflict being compared) nothing can be ticked or opened.</summary>
    private Control TaskDetails(WorkTask task, Action? back = null, Action? again = null)
    {
        var state = _session()?.State;
        var body = new StackPanel { Spacing = 16 };
        var links = new List<Control>();
        if (state?.Projects.FirstOrDefault(project => project.Id == task.ProjectId) is { } project)
            links.Add(Row(project.ProjectName, Joined("Projet", project.Reference), "WorkshopTaskProject", () => ShowProject(project, back!)));
        if (state?.Clients.FirstOrDefault(client => client.Id == task.ClientId) is { } client)
            links.Add(Row(WorkshopControls.ClientName(client), "Client", "WorkshopTaskClient", () => ShowClient(client, back!)));
        if (links.Count > 0 && back is not null) body.Children.Add(Group(null, links));
        body.Children.Add(Details(
            ("Échéance", again is null ? DateLabel(task.DueDate) : null),
            ("Priorité", task.Priority == ProjectPriority.None || again is not null ? null : WorkshopProjectEditor.PriorityLabel(task.Priority)),
            ("Liste", task.List),
            ("Notes", task.Notes)));
        if (task.Steps is { Count: > 0 } readOnly && again is null)
        {
            body.Children.Add(UiKit.Section("Sous-tâches"));
            foreach (var step in readOnly) body.Children.Add(UiKit.Muted((step.IsCompleted ? "Terminée · " : "À faire · ") + step.Title));
        }
        else if (task.Steps is { Count: > 0 } steps && again is not null)
        {
            var rows = steps.Select(step =>
            {
                var title = UiKit.Text(step.Title, 16, step.IsCompleted ? Pal.Muted : Pal.Text);
                if (step.IsCompleted) title.TextDecorations = TextDecorations.Strikethrough;
                title.VerticalAlignment = VerticalAlignment.Center;
                title.Margin = new Thickness(0, 12, 12, 12);
                var check = CheckButton("WorkshopTaskStep-" + step.Id, step.IsCompleted, (step.IsCompleted ? "Rouvrir " : "Cocher ") + step.Title,
                    () => _ = SaveTaskAsync(task.Id, current => current with
                    {
                        Steps = current.Steps?.Select(item => item.Id == step.Id ? item with { IsCompleted = !step.IsCompleted } : item).ToArray()
                    }, again));
                Grid.SetColumn(title, 1);
                return (Control)new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Children = { check, title } };
            });
            body.Children.Add(Group($"Sous-tâches · {steps.Count(step => step.IsCompleted)}/{steps.Count}", rows));
        }
        return body;
    }

    private Control ShowDetails(string title, Action back, params Control[] parts)
    {
        var name = UiKit.Display(title, 30);
        name.Margin = new Thickness(0, 0, 0, -4);
        var page = Scroll(Panel([name, .. parts]));
        Show(page, back);
        return page;
    }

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

    private void EditTask(WorkTask? original, WorkTask? proposal, Action back, Action? saved = null)
    {
        if (ObservedSession() is not { State: { } state } session) return;
        var navigateBack = EditorBack(session, state.WorkspaceId, back);
        var projects = state.Projects.OrderBy(project => StatusRank(project.Status)).ThenBy(project => project.ProjectName, StringComparer.CurrentCultureIgnoreCase)
            .Select(project => new TaskEditor.ProjectChoice(project.Id, project.ProjectName + " · " + project.Reference, project.ClientId)).ToArray();
        var task = original is null ? null : new SnapshotTask(original.Id, original.Title, original.Notes, original.DueDate, original.Priority.ToString(),
            original.IsCompleted, state.Projects.FirstOrDefault(project => project.Id == original.ProjectId)?.Reference, ProjectName(original.ProjectId),
            ClientName(original.ClientId), original.List, original.Steps)
        { UpdatedAt = original.UpdatedAt, ProjectId = original.ProjectId, ClientId = original.ClientId };
        var retry = proposal is null ? null : new MobileTaskChange(Guid.NewGuid(), state.WorkspaceId, proposal.Id, original?.UpdatedAt,
            proposal.Title, proposal.Notes, proposal.DueDate, proposal.Priority, proposal.IsCompleted, proposal.ProjectId, proposal.ClientId, proposal.List, proposal.Steps);
        var saving = false;
        var done = false;
        var editor = new TaskEditor(state.WorkspaceId, projects, task, async change =>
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
                done = true;
            }
            catch (Exception exception) when (WorkshopControls.IsExpectedFailure(exception))
            {
                throw new IOException(exception.Message, exception);
            }
            finally { saving = false; }
        }, () => { if (done) (saved ?? Saved)(); else navigateBack(); }, _confirm, retry);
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
        ShowBrowse();
    }

    private void ShowIssues()
    {
        var issues = _session()?.State?.Issues ?? [];
        var body = Panel(UiKit.Title("Conflits à revoir"));
        if (issues.Count > 0)
            body.Children.Add(Group(null, issues.Select(issue =>
                (Control)Row(IssueLabel(issue.Change.Kind), issue.Message, "WorkshopIssueRow-" + issue.Change.Id, () => ShowIssue(issue)))));
        if (issues.Count == 0) body.Children.Add(UiKit.Muted("Aucun conflit en attente."));
        Show(Scroll(body), BackToBrowse);
    }

    private void ShowIssue(WorkshopIssue issue)
    {
        if (_session()?.State is not { } state || state.WorkspaceId != issue.Change.WorkspaceId) return;
        var body = Panel(UiKit.Title(IssueLabel(issue.Change.Kind)),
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
        _results.Children.Add(UiKit.Muted(_documentPath.Length == 0 ? "Atelier" : "Atelier › " + string.Join(" › ", _documentPath.Split('/').Select(ReadableFolder))));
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
        AddGroup(null, entries.Select(entry =>
        {
            var row = entry.IsDirectory
                ? Row(ReadableFolder(NameOf(entry.Path)), null, "WorkshopDocumentFolder-" + entry.Path, () => OpenFolder(entry.Path), leading: EntryIcon(Glyph.Folder))
                : Row(NameOf(entry.Path), Size(entry.Length) ?? "Document", "WorkshopDocumentFile-" + entry.Path, () => _ = OpenDocumentAsync(entry.Path),
                    leading: EntryIcon(FileGlyph(NameOf(entry.Path))));
            row.IsEnabled = entry.IsDirectory || _openingDocument is null;
            return (Control)row;
        }));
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
        PageChanged?.Invoke();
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

    private static Button ActionButton(string title, string glyph, string id, Action action, bool quiet = false)
    {
        var button = WorkshopControls.Identify(quiet ? UiKit.Quiet(title, glyph) : UiKit.Secondary(title, glyph), id, title);
        button.Click += (_, _) => action();
        return button;
    }

    /// <summary>A flat list line: bold title, one muted line under it, a chevron. Lines sit in a <see cref="Group"/>.</summary>
    private static Button Row(string title, string? metadata, string id, Action action, IBrush? metaBrush = null, bool done = false, Control? trailing = null,
        Control? leading = null)
    {
        var button = WorkshopControls.Identify(new Button
        {
            Background = Brushes.Transparent, BorderThickness = new Thickness(0), CornerRadius = new CornerRadius(0), Padding = new Thickness(16, 12, 12, 12),
            MinHeight = UiKit.Touch, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center
        }, id, Joined(title, metadata));
        var heading = UiKit.Text(title, 16, done ? Pal.Muted : Pal.Text, bold: !done);
        if (done) heading.TextDecorations = TextDecorations.Strikethrough;
        var text = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center, Children = { heading } };
        if (!string.IsNullOrWhiteSpace(metadata)) text.Children.Add(UiKit.Text(metadata, 14, metaBrush ?? Pal.Muted));
        var chevron = Glyph.Icon(Glyph.Forward, 18, Pal.Faint);
        chevron.VerticalAlignment = VerticalAlignment.Center;
        chevron.Margin = new Thickness(10, 0, 0, 0);
        var line = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"), Children = { text } };
        Grid.SetColumn(text, 1);
        if (leading is not null)
        {
            leading.Margin = new Thickness(0, 0, 12, 0);
            line.Children.Add(leading);
        }
        if (trailing is not null)
        {
            trailing.Margin = new Thickness(10, 0, 0, 0);
            Grid.SetColumn(trailing, 2);
            line.Children.Add(trailing);
        }
        Grid.SetColumn(chevron, 3);
        line.Children.Add(chevron);
        button.Content = line;
        button.Click += (_, _) => action();
        return button;
    }

    /// <summary>Lines in one rounded block, split by hairlines, under an optional small heading.</summary>
    private static StackPanel Group(string? title, IEnumerable<Control> rows, IBrush? titleBrush = null)
    {
        var list = new StackPanel();
        foreach (var row in rows)
        {
            if (list.Children.Count > 0) list.Children.Add(new Border { Height = 1, Background = Pal.Subtle, Margin = new Thickness(16, 0, 0, 0) });
            list.Children.Add(row);
        }
        var group = new StackPanel { Spacing = 8 };
        if (title is not null) group.Children.Add(Heading(title, titleBrush));
        group.Children.Add(new Border
        {
            Background = Pal.Surface, BorderBrush = Pal.Subtle, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), ClipToBounds = true, Child = list
        });
        return group;
    }

    private static TextBlock Heading(string text, IBrush? brush = null) => new()
    {
        Text = text, FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = brush ?? Pal.Faint, Margin = new Thickness(4, 0, 0, 0)
    };

    private void AddGroup(string? title, IEnumerable<Control> rows, IBrush? titleBrush = null)
    {
        var group = Group(title, rows, titleBrush);
        if (((Panel)((Border)group.Children[^1]).Child!).Children.Count > 0) _results.Children.Add(group);
    }

    /// <summary>A group closed by default (what is finished): its heading opens and closes it.</summary>
    private void AddFolded(string title, int count, IEnumerable<Control> rows, bool forceOpen)
    {
        var open = _showDone || forceOpen;
        var arrow = Glyph.Icon(open ? Glyph.Down : Glyph.Forward, 18, Pal.Faint);
        arrow.VerticalAlignment = VerticalAlignment.Center;
        var label = Heading($"{title} · {count}");
        label.VerticalAlignment = VerticalAlignment.Center;
        var header = WorkshopControls.Identify(new Button
        {
            Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0, 8), MinHeight = 48,
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left,
            Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { label, arrow } }
        }, "WorkshopShowDone", (open ? "Masquer : " : "Afficher : ") + title);
        header.Click += (_, _) =>
        {
            _showDone = !_showDone;
            RenderResults();
        };
        var block = new StackPanel { Spacing = 4, Children = { header } };
        if (open) block.Children.Add(Group(null, rows));
        _results.Children.Add(block);
    }

    private static string? DueLabel(DateOnly? date, DateOnly today) => date switch
    {
        null => null,
        { } day when day == today => "aujourd’hui",
        { } day when day == today.AddDays(1) => "demain",
        { } day when day == today.AddDays(-1) => "hier",
        { } day when day.Year == today.Year => day.ToString("d MMM", CultureInfo.GetCultureInfo("fr-FR")),
        { } day => day.ToString("d MMM yyyy", CultureInfo.GetCultureInfo("fr-FR"))
    };

    /// <summary>Label over value, in one card split by hairlines; empty fields are left out.</summary>
    private static StackPanel Details(params (string Label, string? Value)[] fields)
    {
        var body = new StackPanel();
        var list = new StackPanel();
        foreach (var (label, value) in fields)
        {
            if (string.IsNullOrWhiteSpace(value)) continue;
            if (list.Children.Count > 0) list.Children.Add(new Border { Height = 1, Background = Pal.Subtle, Margin = new Thickness(16, 0, 0, 0) });
            list.Children.Add(new StackPanel { Spacing = 3, Margin = new Thickness(16, 12), Children = { UiKit.Text(label, 13, Pal.Faint), UiKit.Text(value, 16) } });
        }
        if (list.Children.Count > 0)
            body.Children.Add(new Border { Background = Pal.Surface, BorderBrush = Pal.Subtle, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Child = list });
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
