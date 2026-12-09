using System.Text.Json;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using MS3DPRINT.Manager.Companion.Pages;
using MS3DPRINT.Manager.Core.Clients;
using MS3DPRINT.Manager.Core.Mobile;
using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Tasks;
using MS3DPRINT.Manager.Core.Tests.Estimates;
using MS3DPRINT.Manager.Core.Workshop;

namespace MS3DPRINT.Manager.Core.Tests.Workshop;

[Collection("WorkspaceEnvironment")]
public sealed class AutonomousWorkshopUiTests
{
    [Fact]
    public Task Local_lists_stay_visible_after_network_failure_and_support_search() => WithPage(async (page, session, _) =>
    {
        Assert.True(HasText(page, session.Client.CompanyName!));
        session.Problem = "Atelier indisponible";
        session.PendingCount = 2;
        page.Refresh();
        Assert.True(HasText(page, session.Client.CompanyName!));
        // The sync stays out of sight: no banner nor waiting count once the workshop is loaded.
        Assert.False(HasText(page, "Atelier indisponible"));
        Assert.False(HasText(page, "2 modifications"));
        Find<TextBox>(page, "WorkshopSearch").Text = "introuvable";
        await WaitFor(() => !HasText(page, session.Client.CompanyName!));
        page.SelectSection("Projets");
        Assert.True(HasText(page, session.Project.ProjectName));
        page.SelectSection("Tâches");
        Assert.True(HasText(page, session.Task.Title));
    });

    [Fact]
    public Task Client_edit_preserves_the_original_profile_and_technical_identity() => WithPage(async (page, session, _) =>
    {
        Click(page, "WorkshopClientRow");
        Click(page, "WorkshopEditClient");
        Find<TextBox>(page, "WorkshopClientCompany").Text = "Raison sociale mise à jour";
        Click(page, "WorkshopSaveClient");
        await WaitFor(() => session.SavedClient is not null);
        Assert.Equal(session.Client, session.OriginalClient);
        Assert.Equal(session.Client with { CompanyName = "Raison sociale mise à jour", UpdatedAt = session.SavedClient!.UpdatedAt },
            session.SavedClient);
    });

    [Fact]
    public Task Failed_project_save_and_cancel_keep_the_draft_until_abandon_is_confirmed() => WithPage(async (page, session, confirmation) =>
    {
        session.SaveError = new IOException("Écriture refusée");
        page.SelectSection("Projets");
        Click(page, "WorkshopProjectRow");
        Click(page, "WorkshopEditProject");
        Find<TextBox>(page, "WorkshopProjectTitle").Text = "Mon brouillon";
        Click(page, "WorkshopSaveProject");
        await WaitFor(() => HasText(page, "Écriture refusée"));
        page.Refresh();
        Assert.Equal("Mon brouillon", Find<TextBox>(page, "WorkshopProjectTitle").Text);
        page.RequestBack();
        Assert.NotNull(confirmation.Abandon);
        Assert.Equal("Mon brouillon", Find<TextBox>(page, "WorkshopProjectTitle").Text);
        confirmation.Abandon();
        Assert.False(HasText(page, "Mon brouillon"));
        Assert.True(HasText(page, session.Project.ProjectName));
    });

    [Fact]
    public Task New_project_gets_the_next_reference_without_changing_the_existing_project() => WithPage(async (page, session, _) =>
    {
        page.SelectSection("Projets");
        Click(page, "WorkshopAdd");
        Find<ComboBox>(page, "WorkshopProjectClient").SelectedIndex = 0;
        Find<TextBox>(page, "WorkshopProjectTitle").Text = "Pièce neuve";
        Click(page, "WorkshopSaveProject");
        await WaitFor(() => session.SavedProject is not null);
        Assert.Null(session.OriginalProject);
        Assert.Equal(session.Client.Id, session.SavedProject!.ClientId);
        Assert.Equal($"AC-{DateTime.Now.Year}-002", session.SavedProject.Reference);
        Assert.Equal($"01_CLIENTS/SITE/{session.SavedProject.Reference}_PIECE_NEUVE", session.SavedProject.RelativePath);
    });

    [Fact]
    public Task Retrying_a_conflicted_project_creation_skips_its_reserved_reference() => WithPage(async (page, session, _) =>
    {
        var proposal = session.Project;
        var issue = new WorkshopIssue(new(Guid.NewGuid(), session.State.WorkspaceId, WorkshopEntityKind.Project,
            proposal.Id, null, JsonSerializer.SerializeToElement(proposal), DateTimeOffset.UtcNow),
            "Cette référence correspond déjà à un dossier de l’atelier.");
        session.State = session.State with { Projects = [], Issues = [issue] };
        page.Refresh();

        Click(page, "WorkshopIssues");
        Click(page, "WorkshopIssueRow");
        Assert.True(HasText(page, proposal.Reference));
        Click(page, "WorkshopRetryIssue");
        Assert.Equal(proposal.ProjectName, Find<TextBox>(page, "WorkshopProjectTitle").Text);
        Click(page, "WorkshopSaveProject");
        await WaitFor(() => session.SavedProject is not null);

        var saved = session.SavedProject!;
        Assert.Null(session.OriginalProject);
        Assert.Equal(proposal.Id, saved.Id);
        Assert.Equal(proposal.Notes, saved.Notes);
        Assert.Equal($"AC-{DateTime.Now.Year}-002", saved.Reference);
        Assert.Equal($"01_CLIENTS/SITE/{saved.Reference}_PROJET_DE_TEST", saved.RelativePath);
        Assert.Equal(issue, Assert.Single(session.State.Issues));
    });

    [Fact]
    public Task Completing_a_task_uses_the_local_session_and_preserves_unedited_fields() => WithPage(async (page, session, _) =>
    {
        page.SelectSection("Tâches");
        Click(page, "WorkshopTaskRow");
        Click(page, "WorkshopEditTask");
        Find<CheckBox>(page, "MobileTaskCompleted").IsChecked = true;
        Click(page, "MobileTaskSave");
        await WaitFor(() => session.SavedTask is not null);
        Assert.Equal(session.Task, session.OriginalTask);
        Assert.NotNull(session.SavedTask!.CompletedAt);
        var saved = session.SavedTask;
        Assert.Equal(session.Task with { CompletedAt = saved.CompletedAt, UpdatedAt = saved.UpdatedAt, Steps = saved.Steps }, saved);
        Assert.Equal<TaskStep>(session.Task.Steps!, saved.Steps!);
    });

    [Fact]
    public Task Conflict_shows_the_proposal_and_retries_against_the_current_profile() => WithPage(async (page, session, _) =>
    {
        var proposal = session.Client with { CompanyName = "Nouvelle raison sociale", Notes = null };
        session.State = session.State with
        {
            Issues = [new(new(Guid.NewGuid(), session.State.WorkspaceId, WorkshopEntityKind.Client,
                session.Client.Id, "ancienne-version", JsonSerializer.SerializeToElement(proposal), DateTimeOffset.UtcNow),
                "La fiche a été modifiée.")]
        };
        page.Refresh();
        Click(page, "WorkshopIssues");
        Click(page, "WorkshopIssueRow");
        Assert.True(HasText(page, proposal.CompanyName!));
        var current = session.Client with { Notes = "Fiche actualisée pendant la consultation" };
        session.State = session.State with { Clients = [current] };
        Click(page, "WorkshopRetryIssue");
        Assert.Equal(proposal.CompanyName, Find<TextBox>(page, "WorkshopClientCompany").Text);
        Click(page, "WorkshopSaveClient");
        await WaitFor(() => session.SavedClient is not null);
        Assert.Equal(current, session.OriginalClient);
        Assert.Null(session.SavedClient!.Notes);
    });

    [Fact]
    public Task Documents_browse_download_and_return_to_the_parent() => WithPage(async (page, session, _) =>
    {
        page.SelectSection("Documents");
        await WaitFor(() => HasText(page, "Papiers"));
        Click(page, "WorkshopDocumentFolder");
        await WaitFor(() => HasText(page, "Bon.pdf"));
        Click(page, "WorkshopDocumentFile");
        await WaitFor(() => session.OpenedDocument is not null);
        Assert.Equal("Papiers/Bon.pdf", session.OpenedDocument);
        Assert.Equal(new byte[] { 1, 2 }, session.OpenedBytes);
        session.OpenedDocument = null;
        session.DocumentError = new HttpRequestException("Pas de connexion");
        Click(page, "WorkshopDocumentFile");
        await WaitFor(() => HasText(page, "Ce document n’est pas disponible hors ligne."));
        Assert.Null(session.OpenedDocument);
        Assert.True(page.CanGoBack);
        page.GoBack();
        await WaitFor(() => HasText(page, "Papiers") && !HasText(page, "Bon.pdf"));
    });

    [Fact]
    public Task Project_photo_and_file_go_to_their_project_folders_and_show_as_waiting() => WithPage(async (page, session, _) =>
    {
        page.SelectSection("Projets");
        Click(page, "WorkshopProjectRow");
        Click(page, "WorkshopProjectPhoto");
        await WaitFor(() => HasText(page, "photo.jpg"));
        Assert.Equal((session.Project.Id, "06_PHOTOS_RENDUS", "photo.jpg"), (session.Added!.Value.Project, session.Added.Value.Folder, session.Added.Value.Name));
        Click(page, "WorkshopProjectFiles");
        await WaitFor(() => HasText(page, "devis.pdf"));
        Assert.Equal("02_FICHIERS_CLIENT", session.Added!.Value.Folder);
        Assert.False(HasText(page, "enregistré sur le téléphone"));
        page.GoBack();
        Assert.False(HasText(page, "en attente"));
    });

    [Fact]
    public Task Tasks_are_grouped_under_their_project_like_on_the_pc() => WithPage((page, session, _) =>
    {
        page.SelectSection("Tâches");
        Assert.True(HasText(page, session.Project.ProjectName));
        Assert.True(HasText(page, "1 à faire"));
        Click(page, "WorkshopTaskProjectHeading");
        Assert.True(HasText(page, "PHOTOS ET FICHIERS"));
        return System.Threading.Tasks.Task.CompletedTask;
    });

    [Fact]
    public Task Tasks_without_project_come_late_first() => WithPage((page, session, _) =>
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        WorkTask Make(string title, DateOnly? due) => WorkTask.New(title, 0) with { DueDate = due };
        session.State = session.State with
        {
            Tasks = [Make("Tâche sans date", null), Make("Tâche du jour", today), Make("Tâche d’hier", today.AddDays(-1))]
        };
        page.Refresh();
        page.SelectSection("Tâches");
        string[] expected = ["Tâche d’hier", "Tâche du jour", "Tâche sans date"];
        var titles = VisibleControls<TextBlock>(page).Select(block => block.Text!).Where(expected.Contains).ToArray();
        Assert.Equal(expected, titles);
        return System.Threading.Tasks.Task.CompletedTask;
    });

    [Fact]
    public Task Ticking_a_task_in_the_list_finishes_it_and_undo_reopens_it() => WithPage(async (page, session, _) =>
    {
        page.SelectSection("Tâches");
        Click(page, "WorkshopTaskCheck");
        await WaitFor(() => session.SavedTask is not null);
        Assert.Equal(session.Task, session.OriginalTask);
        Assert.Equal(session.Task with { CompletedAt = session.SavedTask!.CompletedAt, UpdatedAt = session.SavedTask.UpdatedAt }, session.SavedTask);
        Assert.NotNull(session.SavedTask.CompletedAt);

        var finished = session.SavedTask;
        session.State = session.State with { Tasks = [finished] };
        Click(page, "WorkshopUndoTask");
        await WaitFor(() => session.SavedTask!.CompletedAt is null);
        Assert.Equal(finished, session.OriginalTask);
    });

    [Fact]
    public Task Journee_counts_what_is_late_today_and_under_way_and_ticks_in_place() => WithPage(async (page, session, _) =>
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var project = session.Project with { Status = ProjectStatus.InProgress, DueDate = today.AddDays(3) };
        var late = session.Task with { DueDate = today.AddDays(-1) };
        session.State = session.State with
        {
            Projects = [project],
            Tasks = [late, WorkTask.New("Tâche du jour", 1) with { DueDate = today }, WorkTask.New("Tâche finie", 2) with { CompletedAt = DateTimeOffset.UtcNow }]
        };
        page.Refresh();
        page.SelectSection("Journée");
        Assert.Equal("1 en retard", AutomationProperties.GetName(Find<Button>(page, "WorkshopTodayLate")));
        Assert.Equal("1 pour aujourd’hui", AutomationProperties.GetName(Find<Button>(page, "WorkshopTodayDue")));
        Assert.Equal("1 projet en cours", AutomationProperties.GetName(Find<Button>(page, "WorkshopTodayActive")));
        Assert.Equal("1 à rendre cette semaine", AutomationProperties.GetName(Find<Button>(page, "WorkshopTodayWeek")));
        Assert.True(HasText(page, project.ProjectName));
        Assert.False(HasText(page, "Tâche finie"));

        Click(page, "WorkshopTaskCheck-" + late.Id);
        await WaitFor(() => session.SavedTask is not null);
        Assert.NotNull(session.SavedTask!.CompletedAt);
        Assert.Equal(late, session.OriginalTask);

        Click(page, "WorkshopTodayAllTasks");
        Assert.Equal("Tâches", page.SelectedSection);
    });

    [Theory]
    [InlineData("06_PHOTOS_RENDUS", "Photos et rendus")]
    [InlineData("02_FICHIERS_CLIENT", "Fichiers client")]
    [InlineData("08_COMPTABILITE", "Comptabilité")]
    [InlineData("05_DOCUMENTATION", "Documentation")]
    [InlineData("04_IMPRESSION_3D", "Impression 3D")]
    [InlineData("AC-2026-001_Support", "AC-2026-001_Support")]
    public void Numbered_folders_read_as_words(string folder, string shown) => Assert.Equal(shown, AutonomousWorkshopPage.ReadableFolder(folder));

    [Theory]
    [InlineData("12 rue des Lilas\n72000 Le Mans", "Le Mans")]
    [InlineData("3 place du Marché, 75011 Paris", "Paris")]
    [InlineData("Quelque part", null)]
    [InlineData(null, null)]
    public void Client_city_comes_from_the_postcode_line(string? address, string? city) => Assert.Equal(city, AutonomousWorkshopPage.City(address));

    [Fact]
    public Task Project_filters_show_one_status_at_a_time() => WithPage((page, session, _) =>
    {
        session.State = session.State with { Projects = [session.Project, session.Project with { Id = Guid.NewGuid(), ProjectName = "Devis à faire", Status = ProjectStatus.Quote }] };
        page.Refresh();
        page.SelectSection("Projets");
        Assert.True(HasText(page, session.Project.ProjectName));
        Assert.False(HasText(page, "Devis à faire"));
        Click(page, "WorkshopProjectFilter-Quote");
        Assert.True(HasText(page, "Devis à faire"));
        Assert.False(HasText(page, session.Project.ProjectName));
        return System.Threading.Tasks.Task.CompletedTask;
    });

    [Fact]
    public Task Finished_tasks_are_folded_until_asked() => WithPage((page, session, _) =>
    {
        session.State = session.State with { Tasks = [session.Task with { CompletedAt = DateTimeOffset.UtcNow.AddDays(-2) }] };
        page.SelectSection("Tâches");
        Assert.False(HasText(page, session.Task.Title));
        Click(page, "WorkshopShowDone");
        Assert.True(HasText(page, session.Task.Title));
        return System.Threading.Tasks.Task.CompletedTask;
    });

    [Fact]
    public Task A_subtask_is_ticked_from_the_task_page() => WithPage(async (page, session, _) =>
    {
        page.SelectSection("Tâches");
        Click(page, "WorkshopTaskRow");
        var step = session.Task.Steps![0];
        Click(page, "WorkshopTaskStep-" + step.Id);
        await WaitFor(() => session.SavedTask is not null);
        Assert.False(Assert.Single(session.SavedTask!.Steps!).IsCompleted);
        Assert.Null(session.SavedTask.CompletedAt);
    });

    [Fact]
    public Task Client_page_calls_and_lists_its_projects() => WithPage((page, session, _) =>
    {
        Click(page, "WorkshopClientRow");
        Click(page, "WorkshopClientCall");
        Assert.Equal("tel:0612345678", session.OpenedLink?.OriginalString);
        Click(page, "WorkshopClientMail");
        Assert.Equal("mailto:lea@example.test", session.OpenedLink?.OriginalString);
        Click(page, "WorkshopProjectRow");
        Assert.True(HasText(page, session.Task.Title));
        return System.Threading.Tasks.Task.CompletedTask;
    });

    [Fact]
    public Task Project_page_browses_its_folder_and_opens_a_file() => WithPage(async (page, session, _) =>
    {
        page.SelectSection("Projets");
        Click(page, "WorkshopProjectRow");
        await WaitFor(() => HasText(page, "Fichiers client"));
        Click(page, "WorkshopProjectFolder");
        await WaitFor(() => HasText(page, "plan.pdf"));
        Assert.True(HasText(page, "2 Ko"));
        Click(page, "WorkshopProjectFile");
        await WaitFor(() => session.OpenedDocument is not null);
        Assert.Equal(session.Project.RelativePath + "/02_FICHIERS_CLIENT/plan.pdf", session.OpenedDocument);
        Click(page, "WorkshopProjectFolderParent");
        await WaitFor(() => !HasText(page, "plan.pdf"));
    });

    [Fact]
    public Task Task_added_from_a_project_is_linked_to_it() => WithPage(async (page, session, _) =>
    {
        page.SelectSection("Projets");
        Click(page, "WorkshopProjectRow");
        Click(page, "WorkshopProjectAddTask");
        Find<TextBox>(page, "MobileTaskTitle").Text = "Poncer";
        Click(page, "MobileTaskSave");
        await WaitFor(() => session.SavedTask is not null);
        Assert.Null(session.OriginalTask);
        Assert.Equal((session.Project.Id, (Guid?)session.Client.Id, "Poncer"), (session.SavedTask!.ProjectId!.Value, session.SavedTask.ClientId, session.SavedTask.Title));
        Assert.True(HasText(page, "PHOTOS ET FICHIERS"));
    });

    private static readonly DateTime TodayAt = DateTime.Today;

    [Fact]
    public Task Calendar_asks_once_then_shows_agenda_events_project_deadlines_and_tasks()
    {
        var agenda = new FakeAgenda { Allowed = false };
        agenda.Items.Add(new(7, 1, "Rendez-vous client", TodayAt.AddHours(14), TodayAt.AddHours(15), false));
        return WithPage((page, session, _) =>
        {
            var today = DateOnly.FromDateTime(TodayAt);
            session.State = session.State with
            {
                Projects = [session.Project with { DueDate = today }], Tasks = [session.Task with { DueDate = today }]
            };
            page.SelectSection("Calendrier");
            Assert.False(HasText(page, "Rendez-vous client"));
            Click(page, "WorkshopAgendaAllow");
            Assert.True(HasText(page, "Rendez-vous client"));
            Assert.True(HasText(page, "14:00 – 15:00"));
            Assert.True(HasText(page, session.Project.ProjectName));
            Assert.True(HasText(page, session.Task.Title));
            return System.Threading.Tasks.Task.CompletedTask;
        }, agenda);
    }

    [Fact]
    public Task New_event_goes_to_the_writable_agenda_of_the_chosen_day()
    {
        var agenda = new FakeAgenda();
        return WithPage(async (page, _, _) =>
        {
            page.SelectSection("Calendrier");
            Click(page, "WorkshopAdd"); // the + asks « Tâche ou événement ? »
            Click(page, "WorkshopAgendaAdd");
            Find<TextBox>(page, "AgendaTitle").Text = "Livraison Euro 3";
            Click(page, "AgendaSave");
            await WaitFor(() => agenda.Added is not null);
            Assert.Equal(("Livraison Euro 3", 2L, TodayAt.AddHours(9), TodayAt.AddHours(10), false),
                (agenda.Added!.Title, agenda.Added.CalendarId, agenda.Added.Start, agenda.Added.End, agenda.Added.AllDay));
        }, agenda);
    }

    [Fact]
    public Task An_event_is_changed_and_deleted_after_confirmation()
    {
        var agenda = new FakeAgenda();
        agenda.Items.Add(new(7, 2, "Atelier", TodayAt.AddHours(10), TodayAt.AddHours(11), false, "Garage"));
        return WithPage(async (page, _, confirmation) =>
        {
            page.SelectSection("Calendrier");
            Click(page, "WorkshopAgendaEvent");
            Find<TextBox>(page, "AgendaTitle").Text = "Atelier déplacé";
            Click(page, "AgendaSave");
            await WaitFor(() => agenda.Updated is not null);
            Assert.Equal(agenda.Items[0] with { Title = "Atelier déplacé" }, agenda.Updated);

            Click(page, "WorkshopAgendaEvent");
            Click(page, "AgendaDelete");
            Assert.Null(agenda.Deleted);
            confirmation.Abandon!();
            await WaitFor(() => agenda.Deleted == 7);
        }, agenda);
    }

    [Fact]
    public Task A_recurring_event_opens_in_the_agenda_app_instead_of_the_form()
    {
        var agenda = new FakeAgenda();
        agenda.Items.Add(new(9, 2, "Réunion hebdo", TodayAt.AddHours(8), TodayAt.AddHours(9), false, Recurring: true));
        return WithPage((page, _, _) =>
        {
            page.SelectSection("Calendrier");
            Click(page, "WorkshopAgendaEvent");
            Assert.Equal(9, agenda.Opened);
            Assert.Empty(VisibleControls<TextBox>(page).Where(box => AutomationProperties.GetAutomationId(box) == "AgendaTitle"));
            return System.Threading.Tasks.Task.CompletedTask;
        }, agenda);
    }

    [Fact]
    public Task Project_is_added_to_google_agenda_on_its_due_date()
    {
        var agenda = new FakeAgenda();
        return WithPage(async (page, session, _) =>
        {
            var due = DateOnly.FromDateTime(TodayAt).AddDays(3);
            session.State = session.State with { Projects = [session.Project with { DueDate = due }] };
            page.SelectSection("Projets");
            Click(page, "WorkshopProjectRow");
            Click(page, "WorkshopAddToAgenda");
            await WaitFor(() => VisibleControls<TextBox>(page).Any(box => AutomationProperties.GetAutomationId(box) == "AgendaTitle"));
            Assert.Equal(session.Project.ProjectName, Find<TextBox>(page, "AgendaTitle").Text);
            Click(page, "AgendaSave");
            await WaitFor(() => agenda.Added is not null);
            Assert.True(agenda.Added!.AllDay);
            Assert.Equal(due.ToDateTime(TimeOnly.MinValue), agenda.Added.Start);
            Assert.Contains(session.Project.Reference, agenda.Added.Notes);
        }, agenda);
    }

    [Theory]
    [InlineData("Clients", "WorkshopClientCompany")]
    [InlineData("Projets", "WorkshopProjectTitle")]
    [InlineData("Tâches", "MobileTaskTitle")]
    public Task Add_button_opens_the_form_of_the_current_section(string section, string field) => WithPage((page, _, _) =>
    {
        page.SelectSection(section);
        Click(page, "WorkshopAdd");
        Find<TextBox>(page, field);
        return System.Threading.Tasks.Task.CompletedTask;
    });

    [Fact]
    public Task Add_button_is_hidden_in_documents() => WithPage((page, _, _) =>
    {
        page.SelectSection("Documents");
        Assert.Empty(VisibleControls<Button>(page).Where(button => AutomationProperties.GetAutomationId(button) == "WorkshopAdd"));
        return System.Threading.Tasks.Task.CompletedTask;
    });

    private static async Task WithPage(Func<AutonomousWorkshopPage, FakeSession, Confirmation, Task> test, FakeAgenda? agenda = null)
    {
        await using var headless = HeadlessUnitTestSession.StartNew(typeof(EstimateTestApplication));
        await headless.Dispatch(async () =>
        {
            var session = new FakeSession();
            var confirmation = new Confirmation();
            var page = new AutonomousWorkshopPage(() => session, () => { }, (_, _, abandon) => confirmation.Abandon = abandon,
                (path, bytes) =>
                {
                    session.OpenedDocument = path;
                    session.OpenedBytes = bytes;
                    return System.Threading.Tasks.Task.CompletedTask;
                },
                camera => System.Threading.Tasks.Task.FromResult<IReadOnlyList<(string, byte[])>>(
                    camera ? [("photo.jpg", new byte[] { 7 })] : [("devis.pdf", new byte[] { 8 })]),
                link =>
                {
                    session.OpenedLink = link;
                    return System.Threading.Tasks.Task.CompletedTask;
                }, agenda);
            var window = new Window { Content = page };
            window.Show();
            try { await test(page, session, confirmation); }
            finally { window.Close(); }
            return true;
        }, CancellationToken.None);
    }

    private static T Find<T>(Control page, string id) where T : Control =>
        VisibleControls<T>(page).Single(control =>
            AutomationProperties.GetAutomationId(control) is { } actual && (actual == id || actual.StartsWith(id + "-", StringComparison.Ordinal)));

    private static void Click(Control page, string id) => Find<Button>(page, id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    private static bool HasText(Control page, string text) => VisibleControls<TextBlock>(page)
        .Any(block => block.Text?.Contains(text, StringComparison.Ordinal) == true);

    private static IEnumerable<T> VisibleControls<T>(Control page) where T : Control
    {
        // Content presenters apply their templates during layout after a navigation or list refresh.
        TopLevel.GetTopLevel(page)?.UpdateLayout();
        return page.GetVisualDescendants().OfType<T>().Where(control => control.IsEffectivelyVisible);
    }

    private static async Task WaitFor(Func<bool> condition)
    {
        for (var attempt = 0; attempt < 500 && !condition(); attempt++)
            await System.Threading.Tasks.Task.Delay(10);
        Assert.True(condition());
    }

    private sealed class FakeAgenda : IPhoneAgenda
    {
        public bool Allowed { get; set; } = true;
        public List<AgendaEvent> Items { get; } = [];
        public AgendaEvent? Added { get; private set; }
        public AgendaEvent? Updated { get; private set; }
        public long? Deleted { get; private set; }
        public long? Opened { get; private set; }

        public Task<bool> AskAsync()
        {
            Allowed = true;
            return System.Threading.Tasks.Task.FromResult(true);
        }

        public IReadOnlyList<AgendaCalendar> Calendars() => [new(1, "Jours fériés", "Google", 0, false), new(2, "Atelier", "atelier@example.test", 0x3366FF, true)];
        public IReadOnlyList<AgendaEvent> Events(DateTime from, DateTime to) => Items.Where(item => item.End > from && item.Start < to).ToArray();
        public long Add(AgendaEvent value) { Added = value; return 99; }
        public void Update(AgendaEvent value) => Updated = value;
        public void Delete(long eventId) => Deleted = eventId;
        public void Open(long eventId) => Opened = eventId;
    }

    private sealed class Confirmation
    {
        public Action? Abandon { get; set; }
    }

    private sealed class FakeSession : IWorkshopSession
    {
        public FakeSession()
        {
            var now = DateTimeOffset.UtcNow;
            Client = new(Guid.NewGuid(), ClientKind.Professional, "SITE", "AC", "Atelier client", null, null,
                "Rue de la Tour", "Note d’origine", new("Léa", "Martin", "Direction", "0123456789", "lea@example.test", "0612345678"),
                now.AddDays(-20), now, "12345678901234", "01_CLIENTS/SITE");
            var reference = $"AC-{DateTime.Now.Year}-001";
            Project = new(Guid.NewGuid(), Client.Id, Client.ClientCode, reference, reference + "_TEST", "Projet de test",
                ProjectStatus.InProgress, now.AddDays(-10), null, "Préparer", "Note du projet", now, "01_CLIENTS/SITE/" + reference + "_TEST",
                ProjectPriority.High, []);
            Task = new(Guid.NewGuid(), "Vérifier la pièce", "Contrôler les cotes", ProjectPriority.Medium, null,
                "Fabrication", Project.Id, Client.Id, 17.5, now.AddDays(-4), now, Steps: [new(Guid.NewGuid(), "Mesurer", true)]);
            State = new(Guid.NewGuid(), [Client], [Project], [Task], [], now);
        }

        public ClientProfile Client { get; }
        public ProjectProfile Project { get; }
        public WorkTask Task { get; }
        public WorkshopState State { get; set; }
        public string? Problem { get; set; }
        public bool IsBusy => false;
        public int PendingCount { get; set; }
        public event Action? Changed;
        public IOException? SaveError { get; set; }
        public HttpRequestException? DocumentError { get; set; }
        public ClientProfile? SavedClient { get; private set; }
        public ClientProfile? OriginalClient { get; private set; }
        public ProjectProfile? SavedProject { get; private set; }
        public ProjectProfile? OriginalProject { get; private set; }
        public WorkTask? SavedTask { get; private set; }
        public WorkTask? OriginalTask { get; private set; }
        public string? OpenedDocument { get; set; }
        public byte[]? OpenedBytes { get; set; }
        public Uri? OpenedLink { get; set; }

        public Task RefreshAsync(CancellationToken cancellationToken = default)
        {
            Changed?.Invoke();
            return System.Threading.Tasks.Task.CompletedTask;
        }

        public Task SaveClientAsync(ClientProfile value, ClientProfile? original, CancellationToken cancellationToken = default)
        {
            SavedClient = value;
            OriginalClient = original;
            return CompleteSave();
        }

        public Task SaveProjectAsync(ProjectProfile value, ProjectProfile? original, CancellationToken cancellationToken = default)
        {
            SavedProject = value;
            OriginalProject = original;
            return CompleteSave();
        }

        public Task SaveTaskAsync(WorkTask value, WorkTask? original, CancellationToken cancellationToken = default)
        {
            SavedTask = value;
            OriginalTask = original;
            return CompleteSave();
        }

        private Task CompleteSave() => SaveError is { } error
            ? System.Threading.Tasks.Task.FromException(error)
            : System.Threading.Tasks.Task.CompletedTask;

        public Task<IReadOnlyList<WorkshopRemoteEntry>> ListDocumentsAsync(string relativePath, CancellationToken cancellationToken = default) =>
            System.Threading.Tasks.Task.FromResult<IReadOnlyList<WorkshopRemoteEntry>>(relativePath switch
            {
                "" => [new("Papiers", true, 0, null)],
                "Papiers" => [new("Papiers/Bon.pdf", false, 2, null)],
                _ when relativePath == Project.RelativePath => [new(relativePath + "/02_FICHIERS_CLIENT", true, 0, null)],
                _ when relativePath == Project.RelativePath + "/02_FICHIERS_CLIENT" => [new(relativePath + "/plan.pdf", false, 2048, null)],
                _ => []
            });

        public IReadOnlyList<WorkshopUpload> Uploads { get; set; } = [];
        public (Guid Project, string Folder, string Name, byte[] Content)? Added { get; private set; }

        public Task AddProjectFileAsync(Guid projectId, string folder, string fileName, byte[] content, CancellationToken cancellationToken = default)
        {
            Added = (projectId, folder, fileName, content);
            Uploads = [.. Uploads, new(Guid.NewGuid(), projectId, folder, fileName, content.Length, "", DateTimeOffset.UtcNow)];
            return System.Threading.Tasks.Task.CompletedTask;
        }

        public Task<byte[]> ReadDocumentAsync(string relativePath, CancellationToken cancellationToken = default) =>
            DocumentError is { } error
                ? System.Threading.Tasks.Task.FromException<byte[]>(error)
                : System.Threading.Tasks.Task.FromResult<byte[]>([1, 2]);
    }
}
