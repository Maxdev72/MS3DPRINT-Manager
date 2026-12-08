using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Tasks;

namespace MS3DPRINT.Manager.Core.Mobile;

/// <summary>One agenda of the phone (a Google Agenda calendar synchronised by Android, or a local one).</summary>
public sealed record AgendaCalendar(long Id, string Name, string Account, int Color, bool Writable);

/// <summary>
/// One event of the phone's agenda. All-day events cover <see cref="Start"/> to <see cref="End"/> excluded, both at midnight.
/// <see cref="Recurring"/> events are shown but changed in the phone's Agenda app (one occurrence of a series is not safe to rewrite).
/// </summary>
public sealed record AgendaEvent(long Id, long CalendarId, string Title, DateTime Start, DateTime End, bool AllDay,
    string? Location = null, string? Notes = null, bool Recurring = false, int Color = 0)
{
    public static void Validate(AgendaEvent value)
    {
        if (string.IsNullOrWhiteSpace(value.Title) || value.Title.Length > 500) throw new ArgumentException("Indiquez le titre de l’événement (500 caractères maximum).");
        if (value.End <= value.Start) throw new ArgumentException("La fin de l’événement doit venir après son début.");
        if (value.AllDay && (value.Start.TimeOfDay != TimeSpan.Zero || value.End.TimeOfDay != TimeSpan.Zero))
            throw new ArgumentException("Un événement sur la journée commence et finit à minuit.");
        if (value.Notes?.Length > 10000) throw new ArgumentException("Les notes sont limitées à 10 000 caractères.");
    }
}

/// <summary>The phone's agenda, read and written through Android (which synchronises it with Google Agenda).</summary>
public interface IPhoneAgenda
{
    bool Allowed { get; }
    Task<bool> AskAsync();
    IReadOnlyList<AgendaCalendar> Calendars();
    IReadOnlyList<AgendaEvent> Events(DateTime from, DateTime to);
    long Add(AgendaEvent value);
    void Update(AgendaEvent value);
    void Delete(long eventId);
    void Open(long eventId);
}

public enum CalendarItemKind { Event, Project, Task }

public sealed record CalendarItem(CalendarItemKind Kind, string Title, string? Time, AgendaEvent? Event = null, ProjectProfile? Project = null, WorkTask? Task = null);

/// <summary>What the phone's Calendrier shows: a Monday-first month grid and, per day, events, project deadlines and tasks.</summary>
public static class MobileCalendar
{
    public static IReadOnlyList<DateOnly> MonthGrid(DateOnly month)
    {
        var first = new DateOnly(month.Year, month.Month, 1);
        var start = first.AddDays(-(((int)first.DayOfWeek + 6) % 7));
        return Enumerable.Range(0, 42).Select(start.AddDays).ToArray();
    }

    /// <summary>
    /// Events first (all-day, then by hour), then open projects due that day, then open tasks. An event spanning several days
    /// shows on each of them; finished projects and tasks are left out, like on the PC.
    /// </summary>
    public static ILookup<DateOnly, CalendarItem> ByDay(DateOnly from, DateOnly to, IEnumerable<AgendaEvent> events,
        IEnumerable<ProjectProfile> projects, IEnumerable<WorkTask> tasks)
    {
        var items = new List<(DateOnly Day, int Rank, string Sort, CalendarItem Item)>();
        foreach (var e in events)
        {
            var first = DateOnly.FromDateTime(e.Start);
            // An all-day event ends at midnight of the next day; a timed one ending at midnight ends the day before.
            var last = DateOnly.FromDateTime(e.End.AddTicks(-1));
            if (last < first) last = first;
            for (var day = first < from ? from : first; day <= last && day <= to; day = day.AddDays(1))
            {
                var time = e.AllDay ? null : day == first ? e.Start.ToString("HH:mm") : "suite";
                items.Add((day, 0, e.AllDay ? "" : day == first ? e.Start.ToString("HH:mm") : "", new(CalendarItemKind.Event, e.Title, time, Event: e)));
            }
        }
        foreach (var p in projects.Where(p => p.Status != ProjectStatus.Completed && p.DueDate is { } d && d >= from && d <= to))
            items.Add((p.DueDate!.Value, 1, p.ProjectName, new(CalendarItemKind.Project, p.ProjectName, null, Project: p)));
        foreach (var t in tasks.Where(t => !t.IsDeleted && !t.IsCompleted && t.DueDate is { } d && d >= from && d <= to))
            items.Add((t.DueDate!.Value, 2, t.Title, new(CalendarItemKind.Task, t.Title, null, Task: t)));
        return items.OrderBy(i => i.Rank).ThenBy(i => i.Sort, StringComparer.CurrentCultureIgnoreCase).ToLookup(i => i.Day, i => i.Item);
    }
}
