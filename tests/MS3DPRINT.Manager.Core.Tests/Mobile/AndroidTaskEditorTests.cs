using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using MS3DPRINT.Manager.Companion.Pages;
using MS3DPRINT.Manager.Core.Mobile;
using MS3DPRINT.Manager.Core.Tests.Estimates;

namespace MS3DPRINT.Manager.Core.Tests.Mobile;

[Collection("WorkspaceEnvironment")]
public sealed class AndroidTaskEditorTests
{
    private static PcSnapshot Snapshot() => new(DateTimeOffset.Now, "Atelier fictif", [], [], new(2026, 0, 0, 0, [], 0, [], 0), [])
    { WorkspaceId = Guid.NewGuid(), TaskChangesVersion = 1 };

    [Fact]
    public async Task The_editor_keeps_its_text_and_expected_version_when_the_local_save_fails()
    {
        await using var session = HeadlessUnitTestSession.StartNew(typeof(EstimateTestApplication));
        await session.Dispatch(async () =>
        {
            var version = DateTimeOffset.UtcNow;
            var task = new SnapshotTask(Guid.NewGuid(), "Avant", "Note", null, "None", false, null, null, null, null, []) { UpdatedAt = version };
            MobileTaskChange? submitted = null;
            var closed = false;
            var editor = new TaskEditor(Snapshot(), task, change => { submitted = change; throw new IOException("Écriture refusée"); }, () => closed = true, (_, _, action) => action());
            var window = new Window { Content = editor }; window.Show();
            try
            {
                editor.GetVisualDescendants().OfType<TextBox>().Single(b => b.Name == "MobileTaskTitle").Text = "Ma proposition";
                editor.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "MobileTaskSave").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                for (var i = 0; i < 500 && submitted is null; i++) await Task.Delay(10);
                Assert.NotNull(submitted);
                Assert.Equal(version, submitted.ExpectedVersion);
                Assert.False(closed);
                Assert.True(editor.HasChanges);
                Assert.Contains(editor.GetVisualDescendants().OfType<TextBlock>(), b => b.Text?.Contains("Écriture refusée") == true);
            }
            finally { window.Close(); }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task Leaving_a_changed_editor_requires_confirmation_and_cancel_keeps_the_draft()
    {
        await using var session = HeadlessUnitTestSession.StartNew(typeof(EstimateTestApplication));
        await session.Dispatch(() =>
        {
            Action? confirm = null;
            var closed = false;
            var editor = new TaskEditor(Snapshot(), null, _ => Task.CompletedTask, () => closed = true, (_, _, action) => confirm = action);
            var window = new Window { Content = editor }; window.Show();
            try
            {
                editor.GetVisualDescendants().OfType<TextBox>().Single(b => b.Name == "MobileTaskTitle").Text = "À conserver";
                editor.RequestBack();
                Assert.NotNull(confirm);
                Assert.False(closed);
                Assert.True(editor.HasChanges);
                confirm();
                Assert.True(closed);
            }
            finally { window.Close(); }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task A_typed_step_counts_as_a_change_and_is_included_when_saving()
    {
        await using var session = HeadlessUnitTestSession.StartNew(typeof(EstimateTestApplication));
        await session.Dispatch(async () =>
        {
            var task = new SnapshotTask(Guid.NewGuid(), "Tâche", null, null, "None", false, null, null, null, null, []) { UpdatedAt = DateTimeOffset.UtcNow };
            MobileTaskChange? submitted = null;
            var editor = new TaskEditor(Snapshot(), task, change => { submitted = change; return Task.CompletedTask; }, () => { }, (_, _, action) => action());
            var window = new Window { Content = editor }; window.Show();
            try
            {
                editor.GetVisualDescendants().OfType<TextBox>().Single(b => b.PlaceholderText == "Nouvelle sous-tâche").Text = "Emballer";
                Assert.True(editor.HasChanges);
                editor.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "MobileTaskSave").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                for (var i = 0; i < 500 && submitted is null; i++) await Task.Delay(10);
                Assert.Equal("Emballer", Assert.Single(submitted!.Steps!).Title);
            }
            finally { window.Close(); }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task Reviewing_a_conflict_keeps_the_intention_to_clear_notes_and_steps()
    {
        await using var session = HeadlessUnitTestSession.StartNew(typeof(EstimateTestApplication));
        await session.Dispatch(async () =>
        {
            var snapshot = Snapshot();
            var task = new SnapshotTask(Guid.NewGuid(), "PC", "Note PC", null, "None", false, null, null, null, null,
                [new(Guid.NewGuid(), "Étape PC")]) { UpdatedAt = DateTimeOffset.UtcNow };
            var proposal = new MobileTaskChange(Guid.NewGuid(), snapshot.WorkspaceId!.Value, task.Id, task.UpdatedAt,
                "Proposition", null, null, MS3DPRINT.Manager.Core.Projects.ProjectPriority.None, false);
            MobileTaskChange? submitted = null;
            var editor = new TaskEditor(snapshot, task, change => { submitted = change; return Task.CompletedTask; }, () => { }, (_, _, action) => action(), proposal);
            var window = new Window { Content = editor }; window.Show();
            try
            {
                Assert.True(string.IsNullOrEmpty(editor.GetVisualDescendants().OfType<TextBox>().Single(b => b.AcceptsReturn).Text));
                editor.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "MobileTaskSave").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                for (var i = 0; i < 500 && submitted is null; i++) await Task.Delay(10);
                Assert.Null(submitted!.Notes);
                Assert.Empty(submitted.Steps!);
            }
            finally { window.Close(); }
            return true;
        }, CancellationToken.None);
    }
}
