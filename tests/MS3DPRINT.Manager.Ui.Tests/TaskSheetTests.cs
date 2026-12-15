using MS3DPRINT.Manager.Core.Tasks;
using MS3DPRINT.Manager.Desktop.Tasks;

namespace MS3DPRINT.Manager.Ui.Tests;

public sealed class TaskSheetTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ms3dprint-tasks-" + Guid.NewGuid().ToString("N"));

    public TaskSheetTests() => Directory.CreateDirectory(_root);
    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Theory]
    [InlineData("   ", "Saisissez le texte de la tâche.")]
    [InlineData(null, "Le texte de la tâche est limité à 500 caractères.")]
    public async Task Adding_checks_the_text(string? title, string message)
    {
        var sheet = new TaskSheet(_root);
        await sheet.LoadAsync();

        Assert.Equal(message, await sheet.AddAsync(title ?? new string('x', 501), null, null));
        Assert.Empty(sheet.Tasks);
    }

    [Fact]
    public async Task Added_task_is_saved_trimmed_with_its_date_and_read_back()
    {
        var sheet = new TaskSheet(_root);
        await sheet.LoadAsync();
        var today = DateOnly.FromDateTime(DateTime.Today);

        Assert.Null(await sheet.AddAsync("  Poncer la pièce  ", today, null));

        var task = Assert.Single(sheet.Tasks);
        Assert.Equal("Poncer la pièce", task.Title);
        Assert.Equal(today, task.DueDate);
        Assert.Equal(task.Id, sheet.LastAdded);
        var reread = new TaskSheet(_root);
        await reread.LoadAsync();
        Assert.Equal("Poncer la pièce", Assert.Single(reread.Tasks).Title);
    }

    [Fact]
    public async Task Duplicate_lands_right_below_still_to_do_with_fresh_steps()
    {
        var sheet = new TaskSheet(_root);
        await sheet.LoadAsync();
        await sheet.AddAsync("A", null, null);
        await sheet.AddAsync("B", null, null);
        var a = sheet.Tasks.Single(t => t.Title == "A");
        await sheet.ChangeAsync(a.Id, t => t with { Notes = "n", CompletedAt = DateTimeOffset.UtcNow, Steps = [new TaskStep(Guid.NewGuid(), "s", true)] });

        Assert.Null(await sheet.DuplicateAsync(a.Id));

        var copy = sheet.Tasks.Single(t => t.Id == sheet.LastAdded);
        Assert.Equal(["A", "A", "B"], sheet.Tasks.OrderBy(t => t.Order).Select(t => t.Title));
        Assert.Equal("n", copy.Notes);
        Assert.False(copy.IsCompleted);
        Assert.False(Assert.Single(copy.Steps!).IsCompleted);
        Assert.NotEqual(a.Steps?.FirstOrDefault()?.Id, copy.Steps![0].Id);
    }

    [Fact]
    public async Task Changes_apply_to_the_saved_copy_and_removal_keeps_a_trace()
    {
        var sheet = new TaskSheet(_root);
        await sheet.LoadAsync();
        await sheet.AddAsync("A", null, null);
        var id = sheet.Tasks[0].Id;

        Assert.Null(await sheet.ChangeAsync(id, t => t with { CompletedAt = DateTimeOffset.UtcNow }));
        Assert.True(sheet.Tasks[0].IsCompleted);
        Assert.Null(await sheet.RemoveAsync(id));
        Assert.True(Assert.Single(sheet.Tasks).IsDeleted);
    }

    [Fact]
    public async Task Missing_task_reports_a_message_instead_of_failing()
    {
        var sheet = new TaskSheet(_root);
        await sheet.LoadAsync();

        Assert.Equal("La tâche est introuvable. Actualisez la liste.", await sheet.ChangeAsync(Guid.NewGuid(), t => t));
    }

    [Fact]
    public async Task Moving_reorders_among_the_shown_tasks()
    {
        var sheet = new TaskSheet(_root);
        await sheet.LoadAsync();
        foreach (var title in new[] { "A", "B", "C" }) await sheet.AddAsync(title, null, null);
        var shown = sheet.Tasks.OrderBy(t => t.Order).ToArray();

        Assert.Null(await sheet.MoveAsync(shown, shown[2].Id, 0));

        Assert.Equal(["C", "A", "B"], sheet.Tasks.Where(t => !t.IsDeleted).OrderBy(t => t.Order).Select(t => t.Title));
    }
}
