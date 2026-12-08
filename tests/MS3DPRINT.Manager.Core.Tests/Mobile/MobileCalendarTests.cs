using MS3DPRINT.Manager.Core.Mobile;
using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Tasks;

namespace MS3DPRINT.Manager.Core.Tests.Mobile;

public sealed class MobileCalendarTests
{
    private static readonly DateOnly Day = new(2026, 12, 9);

    [Fact]
    public void Month_grid_starts_on_monday_and_covers_six_weeks()
    {
        var grid = MobileCalendar.MonthGrid(new DateOnly(2026, 12, 1));
        Assert.Equal(42, grid.Count);
        Assert.Equal(new DateOnly(2026, 11, 30), grid[0]);
        Assert.Equal(DayOfWeek.Monday, grid[0].DayOfWeek);
        Assert.Contains(new DateOnly(2026, 12, 31), grid);
    }

    [Fact]
    public void Day_lists_events_by_hour_then_open_projects_then_open_tasks()
    {
        var at = Day.ToDateTime(TimeOnly.MinValue);
        AgendaEvent Timed(string title, int hour) => new(hour, 1, title, at.AddHours(hour), at.AddHours(hour + 1), false);
        var allDay = new AgendaEvent(9, 1, "Salon", at, at.AddDays(2), true);
        var project = Project("Pièce", ProjectStatus.InProgress, Day);
        var done = Project("Fini", ProjectStatus.Completed, Day);
        var task = WorkTask.New("Imprimer", 0) with { DueDate = Day };
        var ticked = WorkTask.New("Déjà fait", 0) with { DueDate = Day, CompletedAt = DateTimeOffset.UtcNow };

        var days = MobileCalendar.ByDay(Day, Day.AddDays(5), [Timed("Client 14 h", 14), Timed("Client 9 h", 9), allDay], [project, done], [task, ticked]);

        Assert.Equal(["Salon", "Client 9 h", "Client 14 h", "Pièce", "Imprimer"], days[Day].Select(item => item.Title));
        Assert.Equal("09:00", days[Day].ElementAt(1).Time);
        // The all-day event covers two days, not the third (its end is midnight of the day after).
        Assert.Equal("Salon", Assert.Single(days[Day.AddDays(1)]).Title);
        Assert.Empty(days[Day.AddDays(2)]);
    }

    [Fact]
    public void Event_validation_refuses_an_end_before_the_start_or_an_empty_title()
    {
        var at = Day.ToDateTime(new TimeOnly(10, 0));
        Assert.Throws<ArgumentException>(() => AgendaEvent.Validate(new(0, 1, "  ", at, at.AddHours(1), false)));
        Assert.Throws<ArgumentException>(() => AgendaEvent.Validate(new(0, 1, "Rendez-vous", at, at, false)));
        Assert.Throws<ArgumentException>(() => AgendaEvent.Validate(new(0, 1, "Journée", at, at.AddDays(1), true)));
        AgendaEvent.Validate(new(0, 1, "Rendez-vous", at, at.AddMinutes(30), false));
    }

    private static ProjectProfile Project(string name, ProjectStatus status, DateOnly due) => new(Guid.NewGuid(), Guid.NewGuid(), "AC", "AC-2026-001",
        "AC-2026-001_X", name, status, DateTimeOffset.UtcNow, due, null, null, DateTimeOffset.UtcNow, null, ProjectPriority.None, []);
}
