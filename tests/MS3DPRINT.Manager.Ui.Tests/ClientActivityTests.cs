using MS3DPRINT.Manager.Core.Clients;
using MS3DPRINT.Manager.Core.Estimates;
using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Tasks;
using MS3DPRINT.Manager.Services;
using MS3DPRINT.Manager.Ui.Components.Clients;

namespace MS3DPRINT.Manager.Ui.Tests;

public sealed class ClientActivityTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void TheSheetGathersWhatBelongsToTheClientAndNothingElse()
    {
        var profile = new ClientProfile(Guid.NewGuid(), ClientKind.Professional, "ESSAI", "ESSAI", "Atelier Essai", null, null, null, null,
            new PrimaryContact("Léa", null, null, null, " Lea@Example.invalid "), At, At);
        var client = new ClientSummary(@"C:\atelier\ESSAI", "ESSAI", "Atelier Essai", "ESSAI", ClientKind.Professional, profile, 1);
        var projectId = Guid.NewGuid();
        var project = new ProjectSummary("ESSAI", client.ClientPath, @"C:\atelier\ESSAI\ESSAI-2026-001", "ESSAI-2026-001", "ESSAI-2026-001",
            new ProjectProfile(projectId, profile.Id, "ESSAI", "ESSAI-2026-001", "ESSAI-2026-001", "Vase", ProjectStatus.InProgress, At, null, null, null, At));

        QuoteInbox.LocalQuote Request(string reference, string email, string status = "nouveau", string? projectPath = null) =>
            new(new(reference, At.ToUnixTimeSeconds(), "Figurine", "Léa", email, "", "", "", status, "", 0, "", 0, []), [], ProjectPath: projectPath);
        var requests = new[]
        {
            Request("D-1", "lea@example.invalid"),
            Request("D-2", "autre@example.invalid", projectPath: project.ProjectPath), // turned into one of its projects
            Request("D-3", "lea@example.invalid", "spam"),
            Request("D-4", "inconnu@example.invalid"),
        };
        MailCenter.Conversation Talk(string address, bool automated = false) => new(address, address, address,
            [new("k-" + address, "a", "inbox", 1, "m-" + address, address, address, [], "Objet", "Texte", At, true, [], [], automated)]);
        var conversations = new[] { Talk("LEA@example.invalid"), Talk("autre@example.invalid"), Talk("inconnu@example.invalid"), Talk("lea@example.invalid", automated: true) };
        var estimates = new[]
        {
            new EstimateProfile(Guid.NewGuid(), "Vase", "", "", null!, null!, At, ProjectReference: "ESSAI-2026-001"),
            new EstimateProfile(Guid.NewGuid(), "Autre", "", "", null!, null!, At, ProjectReference: "AUTRE-2026-001"),
        };
        var tasks = new[]
        {
            WorkTask.New("Du projet", 1) with { ProjectId = projectId },
            WorkTask.New("Du client", 2) with { ClientId = profile.Id },
            WorkTask.New("Faite", 3) with { ClientId = profile.Id, CompletedAt = At },
            WorkTask.New("D'un autre", 4) with { ClientId = Guid.NewGuid() },
        };

        var found = ClientActivity.For(client, [project], requests, conversations, estimates, tasks);

        Assert.Equal(["D-1", "D-2"], found.Requests.Select(r => r.Data.Ref).Order());
        // The address of a request linked to its project counts as the client's too; newsletters stay out.
        Assert.Equal(["LEA@example.invalid", "autre@example.invalid"], found.Mails.Select(c => c.Address).Order(StringComparer.Ordinal));
        Assert.Equal("Vase", Assert.Single(found.Estimates).Name);
        Assert.Equal(["Du client", "Du projet"], found.Tasks.Select(t => t.Title).Order());
    }
}
