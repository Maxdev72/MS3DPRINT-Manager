using MS3DPRINT.Manager.Core.Tasks;
using MS3DPRINT.Manager.Core.Workspace;

namespace MS3DPRINT.Manager.Core.Tests.Workspace;

public sealed class WorkspaceSignalTests
{
    [Fact]
    public void Writing_a_task_tells_the_other_windows_once_the_file_is_in_place()
    {
        var root = Path.Combine(Path.GetTempPath(), "signal-" + Guid.NewGuid().ToString("N"));
        var store = new TaskStore(new WorkspaceMetadataPaths(root));
        var seen = new List<bool>();
        var id = Guid.Empty;
        // Other tests write too, in parallel: only this test's file is looked at.
        void OnChanged() { if (id != Guid.Empty) lock (seen) seen.Add(store.Find(id) is not null); }
        WorkspaceSignal.Changed += OnChanged;
        try
        {
            var task = WorkTask.New("Signal", 1);
            id = task.Id;
            store.Create(task);
            lock (seen) Assert.Contains(true, seen);
        }
        finally
        {
            WorkspaceSignal.Changed -= OnChanged;
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }
}
