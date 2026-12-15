using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Tasks;
using MS3DPRINT.Manager.Desktop;
using MS3DPRINT.Manager.Desktop.Printers;
using MS3DPRINT.Manager.Services;
using UiDashTile = MS3DPRINT.Manager.Ui.Platform.DashTile;

namespace MS3DPRINT.Manager.Ui.Components.Home;

/// <summary>
/// What the home page shows, computed from data the application already has (design 13 décembre 2026,
/// docs/maquettes/2026-12-13-tableau-de-bord-v3.html): the one thing to do now, the day, the week, the requests.
/// </summary>
public static class Dashboard
{
    /// <summary>Something waiting for someone; <paramref name="Rank"/> is the fixed order of « Maintenant ».</summary>
    public sealed record Action(int Rank, string Title, string Detail, string Href, string Button);
    public sealed record DayEvent(string Time, string Title, string Detail, string Href, string Kind, bool Past);
    public sealed record WeekDay(DateOnly Date, IReadOnlyList<(string Text, bool Due)> Lines);
    public sealed record Stage(string Key, string Label, int Count, bool Attention);

    /// <summary>The open requests as the Demandes page groups them: the first two wait for the workshop, « attente » for the client
    /// (infos asked or quote sent).</summary>
    public static readonly (string Key, string Label)[] OpenStages =
        [("nouveau", "Nouvelles"), ("a_chiffrer", "À chiffrer"), ("attente", "En attente du client")];

    public static string Status(QuoteInbox.LocalQuote quote) => quote.Pending?.Update.Status ?? quote.Data.Status;

    /// <summary>
    /// Everything waiting, in a fixed order so the page never reshuffles: a stopped machine, a task late, a request to
    /// answer or price, a project late, sheets to complete. The first is « Maintenant », the next two « Ensuite ».
    /// </summary>
    public static IReadOnlyList<Action> Actions(IReadOnlyList<WatchedPrinter> printers, IEnumerable<WorkTask> tasks,
        IEnumerable<QuoteInbox.LocalQuote> requests, IEnumerable<ProjectSummary> lateProjects, int incompleteProjects, int incompleteClients,
        DateTime now, int reviewsToAsk = 0, int reviewsToRemind = 0)
    {
        var today = DateOnly.FromDateTime(now);
        var list = new List<Action>();
        foreach (var p in printers.Where(p => p.Offline is null && p.Status?.State is "PAUSE" or "FAILED").OrderBy(p => p.StoppedAt ?? now))
        {
            var paused = p.Status!.State == "PAUSE";
            var since = p.StoppedAt is { } at ? " depuis " + Duration(now - at) : "";
            list.Add(new(0, $"{Article(p.Printer.Name)} est {(paused ? "en pause" : "arrêtée sur une erreur")}{since}",
                Join(p.Status.JobName, p.Status.Percent is { } pc ? $"à {pc} %" : null) + ". Elle attend quelqu’un à l’atelier : la reprise se fait sur la machine.",
                "surveillance", "Voir sur Surveillance"));
        }
        foreach (var t in tasks.Where(t => !t.IsDeleted && !t.IsCompleted && t.DueDate < today).OrderBy(t => t.DueDate))
            list.Add(new(1, t.Title, $"tâche en retard depuis le {t.DueDate:dd/MM}", $"taches?tache={t.Id}", "Ouvrir la tâche"));
        foreach (var r in requests.Where(r => Status(r) is "nouveau" or "a_chiffrer").OrderBy(r => r.Data.CreatedAt))
        {
            var name = r.Data.ProjectType.Length > 0 ? $"« {r.Data.ProjectType} »" : r.Data.Ref;
            var received = DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeSeconds(r.Data.CreatedAt).LocalDateTime);
            list.Add(new(2, (Status(r) == "nouveau" ? "Répondre à " : "Chiffrer ") + name,
                $"demande {Ago(received, today)}{(r.Data.FullName.Length > 0 ? " · " + r.Data.FullName : "")}", $"demandes?ref={Uri.EscapeDataString(r.Data.Ref)}", "Ouvrir la demande"));
        }
        foreach (var p in lateProjects)
            list.Add(new(3, $"{p.Title()} est en retard", $"échéance dépassée depuis le {p.Profile!.DueDate:dd/MM}", Projects.ProjectVisuals.SheetUrl(p), "Ouvrir le projet"));
        if (incompleteProjects > 0)
            list.Add(new(4, $"Compléter {incompleteProjects} fiche{(incompleteProjects > 1 ? "s" : "")} de projet", "dossiers sans fiche", "projets?statut=TODO", "Voir les projets"));
        if (incompleteClients > 0)
            list.Add(new(4, $"Compléter {incompleteClients} fiche{(incompleteClients > 1 ? "s" : "")} client", "dossiers sans fiche", $"clients?type={Uri.EscapeDataString("Fiche à compléter")}", "Voir les clients"));
        if (reviewsToAsk > 0)
            list.Add(new(4, reviewsToAsk == 1 ? "Demander un avis Google à 1 client" : $"Demander un avis Google à {reviewsToAsk} clients", "livré ces 30 derniers jours", "clients?avis=demander", "Voir les clients"));
        if (reviewsToRemind > 0)
            list.Add(new(4, reviewsToRemind == 1 ? "Relancer 1 demande d’avis" : $"Relancer {reviewsToRemind} demandes d’avis", "demandé il y a plus de 15 jours, une seule relance", "clients?avis=relancer", "Voir les clients"));
        return list;
    }

    /// <summary>The day: what finished, then what frees up from now until tomorrow morning, and the deadlines of today.</summary>
    public static IReadOnlyList<DayEvent> Day(IReadOnlyList<WatchedPrinter> printers, IEnumerable<ProjectSummary> dueToday, DateTime now)
    {
        var events = new List<(DateTime At, DayEvent Event)>();
        foreach (var p in printers.Where(p => p.Offline is null))
        {
            var name = Article(p.Printer.Name);
            if (p.Status is { State: "FINISH" } && p.FinishedAt is { } done && done.Date == now.Date)
                events.Add((done, new(done.ToString("HH:mm"), $"{p.Printer.Name} a terminé", p.Status.JobName ?? "", "surveillance", "done", true)));
            else if (p.Status is { IsPrinting: true, RemainingMinutes: > 0, State: not ("PAUSE" or "FAILED") } s)
            {
                var end = now.AddMinutes(s.RemainingMinutes!.Value);
                if (end.Date == now.Date) events.Add((end, new(end.ToString("HH:mm"), $"{name} se libère", s.JobName ?? "", "surveillance", "print", false)));
                else if (end.Date == now.Date.AddDays(1))
                    events.Add((now.Date.AddDays(1), new("nuit", $"{name} tourne cette nuit", $"fin demain à {end:HH:mm}", "surveillance", "print", false)));
            }
        }
        foreach (var p in dueToday)
            events.Add((now.Date.AddHours(23), new("—", $"Échéance : {p.Title()}", p.Reference, Projects.ProjectVisuals.SheetUrl(p), "due", false)));
        return events.OrderBy(e => e.At).Select(e => e.Event).ToArray();
    }

    /// <summary>The next six days that hold something: project deadlines (named) and open tasks (named when alone).</summary>
    public static IReadOnlyList<WeekDay> Week(IEnumerable<ProjectSummary> projects, IEnumerable<WorkTask> tasks, DateOnly today)
    {
        var days = new List<WeekDay>();
        for (var date = today.AddDays(1); date <= today.AddDays(6); date = date.AddDays(1))
        {
            var lines = new List<(string, bool)>();
            lines.AddRange(projects.Where(p => p.Profile?.DueDate == date).Select(p => ($"Échéance {p.Title()}", true)));
            var open = tasks.Where(t => !t.IsDeleted && !t.IsCompleted && t.DueDate == date).ToArray();
            if (open.Length == 1) lines.Add((open[0].Title, false));
            else if (open.Length > 1) lines.Add(($"{open.Length} tâches", false));
            if (lines.Count > 0) days.Add(new(date, lines));
        }
        return days;
    }

    public static IReadOnlyList<Stage> Stages(IEnumerable<QuoteInbox.LocalQuote> requests)
    {
        var counts = requests.GroupBy(r => Core.Workshop.Requests.IsWaiting(Status(r)) ? "attente" : Status(r)).ToDictionary(g => g.Key, g => g.Count());
        return OpenStages.Select(s => new Stage(s.Key, s.Label, counts.GetValueOrDefault(s.Key), s.Key != "attente" && counts.GetValueOrDefault(s.Key) > 0)).ToArray();
    }

    /// <summary>« Bonsoir. 3 impressions tournent, 2 continueront cette nuit. » — the greeting follows the hour, the blocks never move.</summary>
    public static (string Hello, string Sentence) Greeting(IReadOnlyList<WatchedPrinter> printers, int waiting, DateTime now)
    {
        var hello = now.Hour < 18 ? "Bonjour." : "Bonsoir.";
        var printing = printers.Where(p => p.Offline is null && p.Status?.IsPrinting == true && p.Status.State is not ("PAUSE" or "FAILED")).ToArray();
        var night = printing.Count(p => p.Status!.RemainingMinutes is { } m && now.AddMinutes(m).Date > now.Date);
        if (printing.Length == 0) return (hello, waiting == 0 ? "Rien d’urgent aujourd’hui." : $"{waiting} chose{(waiting > 1 ? "s" : "")} à faire, aucune impression en cours.");
        var running = printing.Length == 1 ? "1 impression tourne" : $"{printing.Length} impressions tournent";
        return (hello, running + (night == 0 ? "." : now.Hour >= 17 ? $", {night} continuer{(night > 1 ? "ont" : "a")} cette nuit." : $", {night} jusqu’à demain."));
    }

    /// <summary>
    /// The boxes of the home page, in reading order, with the sizes each is drawn for (width in thirds, height in bands
    /// of the 3 × 6 grid). Measured on 13 December 2026 (docs/maquettes/2026-12-13-tableau-de-bord-v6-tailles.html): a
    /// fixed content (« Maintenant », the figures, the requests) has a fixed height, never cut and never half empty;
    /// the lists and the cameras grow.
    /// </summary>
    public static readonly (string Id, string Label, (int W, int H)[] Sizes)[] Tiles =
    [
        ("now", "Maintenant", [(1, 2), (2, 1), (2, 2), (3, 1), (3, 2)]),
        ("kpis", "Chiffres", [(1, 2), (2, 1), (3, 1)]),
        ("atelier", "À l’atelier", Sizes(1..3, 2..6)),
        ("journee", "La journée", Sizes(1..2, 1..6)),
        ("semaine", "Cette semaine", Sizes(1..2, 1..6)),
        ("taches", "Tâches", Sizes(1..2, 2..6)),
        ("demandes", "Demandes du site", [(1, 1), (2, 1), (3, 1)]),
        ("recents", "Fichiers récents", Sizes(1..2, 1..6))
    ];

    public const int Columns = 3, Bands = 6;

    /// <summary>The layout it ships with: « Maintenant » and the figures on top, then the machines, the day and the week, the tasks, the requests and the files.</summary>
    public static readonly IReadOnlyList<UiDashTile> DefaultLayout =
    [
        new("now", 1, 1, 2, 2), new("kpis", 3, 1, 1, 2),
        new("atelier", 1, 3, 1, 4), new("journee", 2, 3, 1, 2), new("semaine", 2, 5, 1, 2),
        new("taches", 3, 3, 1, 2), new("demandes", 3, 5, 1, 1), new("recents", 3, 6, 1, 1)
    ];

    /// <summary>
    /// A layout the page can show: every box once, at one of its sizes, inside the grid, none over another.
    /// Anything else (an older file, a box added since, a hand-edited file) gives null, and the page keeps its layout.
    /// </summary>
    public static IReadOnlyList<UiDashTile>? Valid(IReadOnlyList<UiDashTile>? layout)
    {
        if (layout is null || layout.Count != Tiles.Length) return null;
        var taken = new bool[Columns, Bands];
        foreach (var (id, _, sizes) in Tiles)
        {
            if (layout.Count(t => t.Id == id) != 1) return null;
            var t = layout.First(t => t.Id == id);
            if (!sizes.Contains((t.W, t.H)) || t.C < 1 || t.R < 1 || t.C + t.W - 1 > Columns || t.R + t.H - 1 > Bands) return null;
            for (var c = t.C - 1; c < t.C - 1 + t.W; c++)
                for (var r = t.R - 1; r < t.R - 1 + t.H; r++)
                {
                    if (taken[c, r]) return null;
                    taken[c, r] = true;
                }
        }
        return Tiles.Select(tile => layout.First(t => t.Id == tile.Id)).ToArray();
    }

    private static (int W, int H)[] Sizes(Range widths, Range heights) =>
        [.. from w in Enumerable.Range(widths.Start.Value, widths.End.Value - widths.Start.Value + 1)
            from h in Enumerable.Range(heights.Start.Value, heights.End.Value - heights.Start.Value + 1) select (w, h)];

    public static string Duration(TimeSpan span) => span.TotalMinutes < 60 ? $"{Math.Max(0, (int)span.TotalMinutes)} min" : $"{(int)span.TotalHours} h {span.Minutes:00}";
    private static string Ago(DateOnly day, DateOnly today) => (today.DayNumber - day.DayNumber) switch { <= 0 => "arrivée aujourd’hui", 1 => "arrivée hier", var d => $"arrivée il y a {d} j" };
    private static string Article(string name) => "AEIOUHÉaeiouhé".Contains(name[0]) ? "L’" + name : "La " + name;
    private static string Join(params string?[] parts) => string.Join(", ", parts.Where(p => !string.IsNullOrEmpty(p)));
}
