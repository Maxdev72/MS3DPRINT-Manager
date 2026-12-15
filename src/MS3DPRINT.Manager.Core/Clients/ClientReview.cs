using MS3DPRINT.Manager.Core.Projects;

namespace MS3DPRINT.Manager.Core.Clients;

public enum ReviewState { Asked, Left, Declined }

/// <summary>The client's Google review: asked (when, for which project, reminded once), left, or not to ask. A client leaves one review only.</summary>
public sealed record ClientReview(ReviewState State, DateTimeOffset At, Guid? ProjectId = null, bool Reminded = false);

/// <summary>Who to ask and who to remind (docs/plans/2026-12-15-suivi-avis-google.md).</summary>
public static class ReviewFollowUp
{
    public static readonly TimeSpan Recent = TimeSpan.FromDays(30), RemindAfter = TimeSpan.FromDays(15);

    /// <summary>The filters of the client list: key, label.</summary>
    public static readonly (string Key, string Label)[] Filters =
        [("", "Tous"), ("demander", "À demander"), ("relancer", "À relancer"), ("demande", "Demandés"), ("laisse", "Laissés"), ("non", "Ne pas demander")];

    /// <summary>Never asked and a project delivered in the last 30 days: the project that brings it up, else null.
    /// shortcut: a project has no delivery date, its last change stands for it; add one if a later edit brings old clients back.</summary>
    public static ProjectProfile? ToAsk(ClientProfile client, IEnumerable<ProjectProfile> projects, DateTimeOffset now) =>
        client.Review is not null ? null
            : projects.Where(p => p.ClientId == client.Id && p.Status == ProjectStatus.Completed && now - p.UpdatedAt <= Recent)
                .OrderByDescending(p => p.UpdatedAt).FirstOrDefault();

    public static bool ToRemind(ClientProfile client, DateTimeOffset now) =>
        client.Review is { State: ReviewState.Asked, Reminded: false } r && now - r.At >= RemindAfter;

    public static bool Matches(string filter, ClientProfile? client, IEnumerable<ProjectProfile> projects, DateTimeOffset now) => filter switch
    {
        "" => true,
        _ when client is null => false,
        "demander" => ToAsk(client, projects, now) is not null,
        "relancer" => ToRemind(client, now),
        "demande" => client.Review?.State == ReviewState.Asked,
        "laisse" => client.Review?.State == ReviewState.Left,
        "non" => client.Review?.State == ReviewState.Declined,
        _ => true
    };

    /// <summary>« Avis laissé », « Avis demandé le 12/12 », … ; null when never asked.</summary>
    public static string? Label(ClientReview? review) => review switch
    {
        null => null,
        { State: ReviewState.Left } => "Avis laissé",
        { State: ReviewState.Declined } => "Avis : ne pas demander",
        { Reminded: true } r => $"Avis relancé le {r.At.ToLocalTime():dd/MM}",
        var r => $"Avis demandé le {r.At.ToLocalTime():dd/MM}"
    };

    public static ClientReview Asked(DateTimeOffset now, Guid? projectId) => new(ReviewState.Asked, now, projectId);
    public static ClientReview Reminder(ClientReview asked, DateTimeOffset now) => asked with { At = now, Reminded = true };
}
