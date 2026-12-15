using System.Text.Json;
using MS3DPRINT.Manager.Core.Clients;
using MS3DPRINT.Manager.Core.Projects;

namespace MS3DPRINT.Manager.Core.Tests.Clients;

public sealed class ClientReviewTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);

    private static ClientProfile Client(ClientReview? review = null) => new(Guid.NewGuid(), ClientKind.Individual, "DURAND Jeanne", "DUR", null, "Jeanne", "Durand",
        null, null, new PrimaryContact(null, null, null, null, "jeanne@example.fr"), Now.AddYears(-1), Now.AddYears(-1)) { Review = review };

    private static ProjectProfile Project(ClientProfile client, ProjectStatus status, DateTimeOffset updated) =>
        new(Guid.NewGuid(), client.Id, client.ClientCode, "DUR-001", "DUR-001 Vase", "Vase", status, Now.AddMonths(-2), null, null, null, updated);

    [Fact]
    public void ASheetNeverAskedIsWrittenAsBefore()
    {
        var json = JsonSerializer.Serialize(Client());
        Assert.DoesNotContain("Review", json);
        Assert.Null(JsonSerializer.Deserialize<ClientProfile>(json)!.Review);
    }

    [Fact]
    public void TheReviewSurvivesAReadAndAnEdit()
    {
        var asked = Client(ReviewFollowUp.Asked(Now, Guid.NewGuid()));
        var read = JsonSerializer.Deserialize<ClientProfile>(JsonSerializer.Serialize(asked))!;
        Assert.Equal(asked.Review, (read with { Notes = "x" }).Review);
    }

    [Fact]
    public void OnlyARecentDeliveryOfAClientNeverAskedBringsItUp()
    {
        var client = Client();
        var delivered = Project(client, ProjectStatus.Completed, Now.AddDays(-3));
        Assert.Same(delivered, ReviewFollowUp.ToAsk(client, [delivered, Project(client, ProjectStatus.InProgress, Now)], Now));
        Assert.Null(ReviewFollowUp.ToAsk(client, [Project(client, ProjectStatus.Completed, Now.AddDays(-60))], Now));
        Assert.Null(ReviewFollowUp.ToAsk(client, [Project(client, ProjectStatus.InProgress, Now)], Now));
        // A regular client asked once, or who left a review, is never brought up again.
        foreach (var review in new[] { ReviewFollowUp.Asked(Now.AddYears(-1), null), new ClientReview(ReviewState.Left, Now), new ClientReview(ReviewState.Declined, Now) })
        {
            var known = client with { Review = review };
            Assert.Null(ReviewFollowUp.ToAsk(known, [Project(known, ProjectStatus.Completed, Now)], Now));
        }
    }

    [Fact]
    public void AReminderComesOnceAfterFifteenDays()
    {
        Assert.False(ReviewFollowUp.ToRemind(Client(ReviewFollowUp.Asked(Now.AddDays(-14), null)), Now));
        var asked = ReviewFollowUp.Asked(Now.AddDays(-15), null);
        Assert.True(ReviewFollowUp.ToRemind(Client(asked), Now));
        Assert.False(ReviewFollowUp.ToRemind(Client(ReviewFollowUp.Reminder(asked, Now.AddDays(-30))), Now));
        Assert.False(ReviewFollowUp.ToRemind(Client(new ClientReview(ReviewState.Left, Now.AddDays(-30))), Now));
    }

    [Fact]
    public void TheListFiltersByState()
    {
        var left = Client(new ClientReview(ReviewState.Left, Now));
        Assert.True(ReviewFollowUp.Matches("laisse", left, [], Now));
        Assert.False(ReviewFollowUp.Matches("demande", left, [], Now));
        Assert.False(ReviewFollowUp.Matches("laisse", null, [], Now));
        Assert.True(ReviewFollowUp.Matches("", null, [], Now));
    }
}
