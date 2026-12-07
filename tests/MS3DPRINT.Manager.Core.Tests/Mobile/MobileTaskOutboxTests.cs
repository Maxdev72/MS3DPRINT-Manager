using MS3DPRINT.Manager.Core.Mobile;
using MS3DPRINT.Manager.Core.Projects;

namespace MS3DPRINT.Manager.Core.Tests.Mobile;

public sealed class MobileTaskOutboxTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "mobile-task-outbox-" + Guid.NewGuid());
    private static MobileTaskChange Change() => new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null,
        "Nouvelle tâche", "Notes conservées", null, ProjectPriority.High, false);

    [Fact]
    public void The_intention_and_sent_state_survive_a_restart_until_the_pc_receipt_arrives()
    {
        var change = Change();
        new MobileTaskOutbox(root).Enqueue(change);
        var restored = new MobileTaskOutbox(root);
        var pending = Assert.Single(restored.Load());
        Assert.Equal(change, pending.Change);
        Assert.False(pending.Sent);
        restored.MarkSent(change.Id);
        Assert.True(Assert.Single(new MobileTaskOutbox(root).Load()).Sent);
        restored.AcceptReceipt(new(change.Id, change.WorkspaceId, MobileTaskProtocol.Hash(change), "Applied", "Appliquée", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow), change.Id);
        Assert.Equal("Applied", Assert.Single(new MobileTaskOutbox(root).Load()).Receipt!.Status);
    }

    [Fact]
    public void A_receipt_with_different_contents_or_workshop_cannot_complete_the_intention()
    {
        var change = Change();
        var box = new MobileTaskOutbox(root);
        box.Enqueue(change);
        var receipt = new MobileTaskReceipt(change.Id, change.WorkspaceId, new string('A', 64), "Applied", "Appliquée", null, DateTimeOffset.UtcNow);
        Assert.Throws<InvalidDataException>(() => box.AcceptReceipt(receipt, change.Id));
        Assert.Throws<InvalidDataException>(() => box.AcceptReceipt(receipt with { CommandHash = MobileTaskProtocol.Hash(change), WorkspaceId = Guid.NewGuid() }, change.Id));
        Assert.Null(Assert.Single(box.Load()).Receipt);
    }

    [Fact]
    public void A_second_change_to_the_same_task_waits_for_the_first_receipt()
    {
        var change = Change();
        var box = new MobileTaskOutbox(root);
        box.Enqueue(change);
        Assert.Throws<InvalidOperationException>(() => box.Enqueue(change with { Id = Guid.NewGuid(), Title = "Trop tôt" }));
        Assert.Single(box.Load());
    }

    [Fact]
    public void A_valid_receipt_for_another_pending_change_cannot_resolve_the_requested_file()
    {
        var first = Change();
        var second = Change() with { WorkspaceId = first.WorkspaceId };
        var box = new MobileTaskOutbox(root);
        box.Enqueue(first); box.Enqueue(second);
        var receipt = new MobileTaskReceipt(second.Id, second.WorkspaceId, MobileTaskProtocol.Hash(second), "Applied", "Appliquée", null, DateTimeOffset.UtcNow);
        Assert.Throws<InvalidDataException>(() => box.AcceptReceipt(receipt, first.Id));
        Assert.All(box.Load(), item => Assert.Null(item.Receipt));
    }

    public void Dispose() { if (Directory.Exists(root)) Directory.Delete(root, true); }
}
