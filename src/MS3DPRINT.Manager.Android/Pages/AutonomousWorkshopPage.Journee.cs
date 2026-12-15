using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using MS3DPRINT.Manager.Companion.Ui;
using MS3DPRINT.Manager.Core.Mobile;
using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Tasks;
using MS3DPRINT.Manager.Core.Workshop;
using UiKit = MS3DPRINT.Manager.Companion.Ui.Ui;

namespace MS3DPRINT.Manager.Companion.Pages;

/// <summary>
/// The Journée, the app's home: four numbers that open their list, the next things to do (ticked in place),
/// the projects under way side by side, and a way to the full task list.
/// </summary>
public sealed partial class AutonomousWorkshopPage
{
    private const int NextActions = 5;

    private void RenderJournee(WorkshopState state)
    {
        SetAdd("Nouvelle tâche", true);
        var today = Today();
        var open = state.Tasks.Where(task => !task.IsDeleted && !task.IsCompleted).ToArray();
        IReadOnlyList<AgendaEvent> events = [];
        if (AgendaReady)
        {
            try { events = _agenda!.Events(today.ToDateTime(TimeOnly.MinValue), today.AddDays(1).ToDateTime(TimeOnly.MinValue)); }
            catch (IOException exception) { _results.Children.Add(UiKit.Banner(exception.Message, BannerKind.Warning)); }
        }
        var active = state.Projects.Where(project => project.Status == ProjectStatus.InProgress)
            .OrderBy(project => project.DueDate is null).ThenBy(project => project.DueDate).ThenByDescending(project => project.UpdatedAt).ToArray();
        var late = open.Count(task => task.DueDate < today);
        var dueWeek = state.Projects.Count(project => project.Status != ProjectStatus.Completed
            && project.DueDate >= today && project.DueDate <= today.AddDays(7));

        var date = today.ToString("dddd d MMMM", French);
        _results.Children.Add(UiKit.Text(char.ToUpper(date[0], French) + date[1..], 15, Pal.Muted));
        var tiles = new UniformGrid { Columns = 2, Margin = new Thickness(-5, 0) };
        tiles.Children.Add(Tile(late, "en retard", late > 0 ? Pal.Danger : Pal.Text, "WorkshopTodayLate", () => SelectSection("Tâches")));
        tiles.Children.Add(Tile(open.Count(task => task.DueDate == today) + events.Count, "pour aujourd’hui", Pal.Text, "WorkshopTodayDue", ShowToday));
        tiles.Children.Add(Tile(active.Length, active.Length == 1 ? "projet en cours" : "projets en cours", Pal.Accent, "WorkshopTodayActive", () => SelectSection("Projets")));
        tiles.Children.Add(Tile(dueWeek, "à rendre cette semaine", dueWeek > 0 ? Pal.Success : Pal.Text, "WorkshopTodayWeek", () => SelectSection("Projets")));
        _results.Children.Add(tiles);

        // Late first, then by date (undated last), in the user's own order.
        var next = open.OrderBy(task => task.DueDate is null).ThenBy(task => task.DueDate).ThenBy(task => task.Order).Take(NextActions).ToArray();
        var projects = state.Projects.ToDictionary(project => project.Id, project => project.ProjectName);
        var rows = events.Select(EventRow)
            .Concat(next.Select(task => TaskRow(task, projects, today, Refresh, () => ShowTask(task), undo: true))).ToArray();
        if (RequestsDue() is > 0 and var requests)
        {
            var inbox = ActionButton(requests == 1 ? "1 demande à traiter" : $"{requests} demandes à traiter", Glyph.Inbox, "WorkshopTodayRequests",
                () => SelectSection("Demandes"));
            inbox.HorizontalAlignment = HorizontalAlignment.Left;
            _results.Children.Add(inbox);
        }
        if (ReviewsDue(state).Length is > 0 and var reviews)
        {
            var ask = ActionButton(reviews == 1 ? "1 avis Google à demander" : $"{reviews} avis Google à demander", Glyph.Users, "WorkshopTodayReviews",
                () => SelectSection("Clients"));
            ask.HorizontalAlignment = HorizontalAlignment.Left;
            _results.Children.Add(ask);
        }
        _results.Children.Add(UiKit.Overline("Prochaines actions"));
        if (rows.Length == 0) _results.Children.Add(AllDone());
        else _results.Children.Add(Group(null, rows));
        var all = ActionButton(open.Length > next.Length ? $"Toutes les tâches · {open.Length}" : "Toutes les tâches", Glyph.Check, "WorkshopTodayAllTasks",
            () => SelectSection("Tâches"), quiet: true);
        all.HorizontalAlignment = HorizontalAlignment.Left;
        _results.Children.Add(all);

        if (active.Length == 0) return;
        _results.Children.Add(UiKit.Overline("Projets actifs"));
        var band = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        foreach (var project in active) band.Children.Add(ProjectCard(project, state, today));
        _results.Children.Add(new ScrollViewer
        {
            Content = band, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled
        });
    }

    /// <summary>Today in the agenda: its events, deadlines and tasks.</summary>
    private void ShowToday()
    {
        _day = Today();
        _month = new DateOnly(_day.Year, _day.Month, 1);
        SelectSection("Calendrier");
    }

    /// <summary>No task waiting: a calm card instead of an empty list.</summary>
    private static Control AllDone()
    {
        var mark = new Border { Width = 44, Height = 44, CornerRadius = new CornerRadius(22), Background = Pal.SuccessSoft, VerticalAlignment = VerticalAlignment.Center, Child = Glyph.Icon(Glyph.Check, 24, Pal.Success) };
        ((Control)mark.Child).HorizontalAlignment = HorizontalAlignment.Center; ((Control)mark.Child).VerticalAlignment = VerticalAlignment.Center;
        var text = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center, Children = { UiKit.Text("Tout est à jour", 16, bold: true), UiKit.Muted("Aucune action en attente pour le moment.") } };
        Grid.SetColumn(text, 1);
        var card = UiKit.Card(new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 14, Children = { mark, text } });
        Motion.Pop(mark);
        return card;
    }

    private static Button Tile(int value, string label, IBrush brush, string id, Action open)
    {
        var tile = WorkshopControls.Identify(new Button
        {
            Background = Pal.Surface, BorderBrush = Pal.Subtle, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(18),
            Padding = new Thickness(16, 14, 16, 16), Margin = new Thickness(5), HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left, VerticalContentAlignment = VerticalAlignment.Top,
            Content = new StackPanel
            {
                Spacing = 6,
                Children =
                {
                    UiKit.Display(value.ToString(French), 44, value == 0 ? Pal.Faint : brush), // nothing to see: the zero steps back
                    UiKit.Text(label, 14, Pal.Muted)
                }
            }
        }, id, $"{value} {label}");
        tile.Click += (_, _) => open();
        return tile;
    }

    /// <summary>A project under way: name, how much of its tasks is done, when it is due; opens its page.</summary>
    private Button ProjectCard(ProjectProfile project, WorkshopState state, DateOnly today)
    {
        var tasks = state.Tasks.Where(task => !task.IsDeleted && task.ProjectId == project.Id).ToArray();
        var ratio = tasks.Length == 0 ? 0 : tasks.Count(task => task.IsCompleted) / (double)tasks.Length;
        var due = DueLabel(project.DueDate, today);
        var late = project.DueDate < today;
        var facts = new TextBlock { FontSize = 13, Foreground = Pal.Muted, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis };
        facts.Inlines!.Add(new Avalonia.Controls.Documents.Run(tasks.Length == 0 ? "Aucune tâche" : ratio.ToString("P0", French)));
        if (due is not null)
        {
            facts.Inlines.Add(new Avalonia.Controls.Documents.Run(" · "));
            facts.Inlines.Add(new Avalonia.Controls.Documents.Run(due) { Foreground = late ? Pal.Danger : Pal.Muted });
        }
        var progress = UiKit.Progress(ratio);
        progress.Margin = new Thickness(0, 8, 0, 0);
        var card = WorkshopControls.Identify(new Button
        {
            Width = 200, Background = Pal.Surface, BorderBrush = Pal.Subtle, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(18),
            Padding = new Thickness(14), HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Top,
            Content = new StackPanel
            {
                Spacing = 3,
                Children =
                {
                    new TextBlock { Text = project.ProjectName, FontSize = 15, FontWeight = FontWeight.SemiBold, Foreground = Pal.Text, TextTrimming = TextTrimming.CharacterEllipsis },
                    facts,
                    progress
                }
            }
        }, "WorkshopTodayProject-" + project.Id, Joined(project.ProjectName, due));
        card.Click += (_, _) => ShowProject(project);
        return card;
    }
}
