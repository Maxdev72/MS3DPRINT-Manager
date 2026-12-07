namespace MS3DPRINT.Manager.Core.Mobile;

public sealed record MobileAgendaItem(DateOnly Date, string Kind, string Title, string? Detail);

public static class MobileAgenda
{
    public static IReadOnlyList<MobileAgendaItem> Between(PcSnapshot snapshot, DateOnly from, DateOnly to)
    {
        var projects = snapshot.Projects.Where(p => !p.Archived && p.Status != "Completed" && p.DueDate is not null)
            .Select(p => new MobileAgendaItem(p.DueDate!.Value, "Projet", p.Title, p.ClientName + " · " + p.Reference));
        var tasks = (snapshot.Tasks ?? []).Where(t => !t.IsCompleted && t.DueDate is not null)
            .Select(t => new MobileAgendaItem(t.DueDate!.Value, "Tâche", t.Title, t.ProjectTitle ?? t.List));
        var requests = (snapshot.Requests ?? []).Where(r => r.Status is not ("gagne" or "perdu" or "spam") && r.NextActionAt > 0)
            .Select(r => new MobileAgendaItem(DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeSeconds(r.NextActionAt).LocalDateTime),
                "Relance", r.Name, r.NextAction + " · " + r.Reference));
        return projects.Concat(tasks).Concat(requests).Where(e => e.Date >= from && e.Date <= to)
            .OrderBy(e => e.Date).ThenBy(e => e.Kind).ThenBy(e => e.Title, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }
}
