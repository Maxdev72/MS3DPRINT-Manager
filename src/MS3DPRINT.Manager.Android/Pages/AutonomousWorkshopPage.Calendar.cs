using System.Globalization;
using Avalonia;
using Avalonia.Controls;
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
/// The Calendrier: the month with a dot per thing planned, then the chosen day with the phone's agenda events (the Google Agenda
/// Android synchronises), project deadlines and tasks. Events are added, changed and deleted here; recurring ones in the Agenda app.
/// </summary>
public sealed partial class AutonomousWorkshopPage
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");
    private readonly IPhoneAgenda? _agenda;
    private DateOnly _month;
    private DateOnly _day;
    private string? _agendaProblem;

    private bool AgendaReady => _agenda?.Allowed == true;

    private void RenderCalendar(WorkshopState state)
    {
        SetAdd(AgendaReady ? "Ajouter ce jour" : "Nouvelle tâche ce jour", true);
        var grid = MobileCalendar.MonthGrid(_month);
        IReadOnlyList<AgendaEvent> events = [];
        var problem = _agendaProblem;
        if (AgendaReady)
        {
            try { events = _agenda!.Events(grid[0].ToDateTime(TimeOnly.MinValue), grid[^1].ToDateTime(TimeOnly.MinValue).AddDays(1)); }
            catch (IOException exception) { problem = exception.Message; }
        }
        var days = MobileCalendar.ByDay(grid[0], grid[^1], events, state.Projects, state.Tasks);
        var today = Today();

        _results.Children.Add(MonthHeader());
        _results.Children.Add(MonthView(grid, days, today));
        if (_agenda is not null && !AgendaReady)
        {
            var allow = ActionButton("Afficher mon Google Agenda", Glyph.Calendar, "WorkshopAgendaAllow", () => _ = AskAgendaAsync());
            _results.Children.Add(UiKit.Card(new StackPanel
            {
                Spacing = 10, Children =
                {
                    UiKit.Text("Votre Google Agenda dans le calendrier", 16, bold: true),
                    UiKit.Muted("Le Compagnon lit et modifie l’agenda du téléphone, qu’Android synchronise avec Google Agenda. Android demande l’autorisation une seule fois."),
                    allow
                }
            }));
        }
        if (problem is not null) _results.Children.Add(UiKit.Banner(problem, BannerKind.Warning));

        var clients = state.Clients.ToDictionary(client => client.Id, WorkshopControls.ClientName);
        var projects = state.Projects.ToDictionary(project => project.Id, project => project.ProjectName);
        var day = _day.ToString("dddd d MMMM", French);
        var title = char.ToUpper(day[0], French) + day[1..] +(_day == today ? " · aujourd’hui" : "");
        var items = days[_day].ToArray();
        if (items.Length == 0)
        {
            _results.Children.Add(new StackPanel { Spacing = 8, Children = { Heading(title), UiKit.Muted("Rien de prévu ce jour.") } });
        }
        else AddGroup(title, items.Select(item => item.Kind switch
        {
            CalendarItemKind.Event => EventRow(item.Event!),
            CalendarItemKind.Project => ProjectRow(item.Project!, clients.GetValueOrDefault(item.Project!.ClientId), today, () => ShowProject(item.Project!)),
            _ => TaskRow(item.Task!, projects, today, Refresh, () => ShowTask(item.Task!), undo: true)
        }));
    }

    private Control MonthHeader()
    {
        Button Arrow(string glyph, string id, string name, int months)
        {
            var button = WorkshopControls.Identify(new Button
            {
                Content = Glyph.Icon(glyph, 22, Pal.Muted), Background = Brushes.Transparent, MinWidth = 48, MinHeight = 48, Padding = new Thickness(0),
                HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center
            }, id, name);
            button.Click += (_, _) =>
            {
                _month = _month.AddMonths(months);
                _day = _month.Year == DateTime.Today.Year && _month.Month == DateTime.Today.Month ? Today() : _month;
                RenderResults();
            };
            return button;
        }
        var label = UiKit.Display(French.TextInfo.ToTitleCase(_month.ToString("MMMM yyyy", French)), 22);
        label.VerticalAlignment = VerticalAlignment.Center;
        var today = WorkshopControls.Identify(UiKit.Quiet("Aujourd’hui"), "WorkshopCalendarToday", "Aujourd’hui");
        today.HorizontalAlignment = HorizontalAlignment.Right;
        today.Click += (_, _) =>
        {
            _day = Today();
            _month = new DateOnly(_day.Year, _day.Month, 1);
            RenderResults();
        };
        var previous = Arrow(Glyph.Back, "WorkshopCalendarPrevious", "Mois précédent", -1);
        var next = Arrow(Glyph.Forward, "WorkshopCalendarNext", "Mois suivant", 1);
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"), Children = { previous, label, next, today } };
        Grid.SetColumn(label, 1);
        Grid.SetColumn(next, 2);
        Grid.SetColumn(today, 3);
        label.Margin = new Thickness(4, 0);
        return row;
    }

    private Control MonthView(IReadOnlyList<DateOnly> grid, ILookup<DateOnly, CalendarItem> days, DateOnly today)
    {
        var view = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*,*,*,*"), ColumnSpacing = 2, RowSpacing = 2 };
        string[] weekdays = ["L", "M", "M", "J", "V", "S", "D"];
        view.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        for (var column = 0; column < 7; column++)
        {
            var weekday = new TextBlock { Text = weekdays[column], FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = Pal.Faint, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 6) };
            Grid.SetColumn(weekday, column);
            view.Children.Add(weekday);
        }
        for (var index = 0; index < grid.Count; index++)
        {
            if (index % 7 == 0) view.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var date = grid[index];
            var items = days[date].ToArray();
            var selected = date == _day;
            var number = new TextBlock
            {
                Text = date.Day.ToString(CultureInfo.InvariantCulture), FontSize = 15, HorizontalAlignment = HorizontalAlignment.Center,
                FontWeight = date == today || selected ? FontWeight.Bold : FontWeight.Normal,
                Foreground = selected ? Pal.OnAccent : date == today ? Pal.Accent : date.Month != _month.Month ? Pal.Faint : Pal.Text
            };
            var dots = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3, HorizontalAlignment = HorizontalAlignment.Center, Height = 6 };
            foreach (var brush in items.Select(Dot).Distinct().Take(3))
                dots.Children.Add(new Border { Width = 6, Height = 6, CornerRadius = new CornerRadius(3), Background = brush });
            var cell = WorkshopControls.Identify(new Button
            {
                Content = new StackPanel { Spacing = 3, Children = { number, dots } }, MinHeight = 48, Padding = new Thickness(0, 6),
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, CornerRadius = new CornerRadius(14),
                Background = selected ? Pal.Accent : date == today ? Pal.AccentSoft : Brushes.Transparent, BorderThickness = new Thickness(0)
            }, "WorkshopCalendarDay-" + date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                date.ToString("dddd d MMMM", French) + (items.Length == 0 ? " · rien de prévu" : $" · {items.Length} élément" + (items.Length > 1 ? "s" : "")));
            cell.Click += (_, _) =>
            {
                _day = date;
                if (date.Month != _month.Month) _month = new DateOnly(date.Year, date.Month, 1);
                RenderResults();
            };
            Grid.SetColumn(cell, index % 7);
            Grid.SetRow(cell, index / 7 + 1);
            view.Children.Add(cell);
        }
        return new Border
        {
            Background = Pal.Surface, BorderBrush = Pal.Subtle, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(18), Padding = new Thickness(8, 10), Child = view
        };
    }

    private static IBrush Dot(CalendarItem item) => item.Kind switch
    {
        CalendarItemKind.Event => EventBrush(item.Event!),
        CalendarItemKind.Project => Pal.Warning,
        _ => Pal.Success
    };

    private static IBrush EventBrush(AgendaEvent value) => value.Color == 0 ? Pal.Accent : new SolidColorBrush(Color.FromUInt32(0xFF000000 | (uint)value.Color));

    private Control EventRow(AgendaEvent value)
    {
        var when = value.AllDay ? "Toute la journée" : value.Start.ToString("HH:mm", French) + " – " + value.End.ToString("HH:mm", French);
        var mark = new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(5), Background = EventBrush(value), VerticalAlignment = VerticalAlignment.Center };
        return Row(value.Title, Joined(when, value.Location, value.Recurring ? "répété · s’ouvre dans Agenda" : null), "WorkshopAgendaEvent-" + value.Id,
            () => OpenEvent(value), trailing: mark);
    }

    private void OpenEvent(AgendaEvent value)
    {
        if (_agenda is not { } agenda) return;
        if (!value.Recurring)
        {
            EditEvent(value, value, BackToBrowse);
            return;
        }
        try { agenda.Open(value.Id); }
        catch (IOException exception)
        {
            _agendaProblem = exception.Message;
            Refresh();
        }
    }

    private static AgendaEvent NewEvent(DateOnly day, string title = "", string? notes = null, bool allDay = false)
    {
        var start = day.ToDateTime(allDay ? TimeOnly.MinValue : new TimeOnly(9, 0));
        return new AgendaEvent(0, 0, title, start, allDay ? start.AddDays(1) : start.AddHours(1), allDay, Notes: notes);
    }

    /// <summary>Opens the event form; <paramref name="original"/> null adds a new event from <paramref name="draft"/>.</summary>
    private void EditEvent(AgendaEvent? original, AgendaEvent draft, Action back)
    {
        if (_agenda is not { } agenda) return;
        IReadOnlyList<AgendaCalendar> calendars;
        try { calendars = agenda.Calendars(); }
        catch (IOException exception)
        {
            _agendaProblem = exception.Message;
            Refresh();
            return;
        }
        _agendaProblem = null;
        AgendaEventEditor? editor = null;
        void Saved(AgendaEvent value)
        {
            _day = DateOnly.FromDateTime(value.Start);
            _month = new DateOnly(_day.Year, _day.Month, 1);
        }
        editor = new AgendaEventEditor(original, draft, calendars,
            value =>
            {
                if (original is null) agenda.Add(value);
                else agenda.Update(value);
                Saved(value);
                return Task.CompletedTask;
            },
            original is null ? null : () =>
            {
                agenda.Delete(original.Id);
                return Task.CompletedTask;
            },
            back, _confirm);
        Show(editor, back, () => editor.HasChanges, () => editor.IsSaving);
    }

    private async Task AskAgendaAsync()
    {
        if (_agenda is null) return;
        _agendaProblem = await _agenda.AskAsync() ? null
            : "Accès à l’agenda refusé. Pour l’autoriser plus tard : réglages Android → Applications → MS3DPRINT Compagnon → Autorisations → Agenda.";
        Refresh();
    }

    /// <summary>With Google Agenda the + asks what to add on the chosen day; without it, a task.</summary>
    private void AddOnDay()
    {
        if (!AgendaReady) { AddTaskOnDay(); return; }
        var day = _day.ToString("dddd d MMMM", French);
        var eventButton = ActionButton("Événement", Glyph.Calendar, "WorkshopAgendaAdd", () => { _choice.IsVisible = false; EditEvent(null, NewEvent(_day), BackToBrowse); });
        var taskButton = ActionButton("Tâche", Glyph.Check, "WorkshopCalendarAddTask", () => { _choice.IsVisible = false; AddTaskOnDay(); });
        var cancel = UiKit.Quiet("Annuler");
        cancel.Click += (_, _) => _choice.IsVisible = false;
        var sheet = new Border
        {
            Background = Pal.Surface, BorderBrush = Pal.Border, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(18, 18, 0, 0),
            Padding = new Thickness(20, 22, 20, 16), VerticalAlignment = VerticalAlignment.Bottom,
            Child = new StackPanel { Spacing = 12, Children = { UiKit.Text("Ajouter le " + day, 20, Pal.Text, bold: true), eventButton, taskButton, cancel } }
        };
        _choice.Child = sheet;
        _choice.IsVisible = true;
        Motion.Enter(_choice, 0, duration: 160);
        Motion.Enter(sheet, 120, duration: 240);
    }

    private void AddTaskOnDay() =>
        EditTask(null, WorkTask.New("", (_session()?.State?.Tasks ?? []).Select(task => task.Order).DefaultIfEmpty(-1).Max() + 1) with { DueDate = _day },
            BackToBrowse, saved: BackToBrowse);

    /// <summary>« Ajouter à Google Agenda » on a project or task: the form opens filled in, the user checks and saves.</summary>
    private Button? AgendaButton(string title, DateOnly? day, string? notes, Action back, bool tile = false)
    {
        if (_agenda is null) return null;
        Func<string, string, string, Action, Button> make = tile ? ActionTile : (label, glyph, id, act) => ActionButton(label, glyph, id, act, quiet: true);
        return make(tile ? "Agenda" : "Ajouter à Google Agenda", Glyph.Calendar, "WorkshopAddToAgenda", async () =>
        {
            if (!AgendaReady && !await _agenda.AskAsync())
            {
                _agendaProblem = "Accès à l’agenda refusé. Autorisez-le dans les réglages Android du Compagnon.";
                return;
            }
            EditEvent(null, NewEvent(day ?? Today(), title, notes, allDay: day is not null), back);
        });
    }
}
