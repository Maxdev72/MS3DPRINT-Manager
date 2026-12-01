using System.Windows;
using Microsoft.Win32;
using MS3DPRINT.Manager.Ui.Platform;

namespace MS3DPRINT.Manager.Windows.Blazor;

/// <summary>Windows side of <see cref="IDesktop"/>: native file dialogs, dropped files and extra windows.</summary>
internal sealed class WpfDesktop : IDesktop
{
    private readonly Dictionary<string, MainWindow> _windows = [];

    public IServiceProvider? Services { get; set; }

    public event Action<string, IReadOnlyList<string>>? FilesDropped;

    public void Dropped(string zone, IReadOnlyList<string> paths) => FilesDropped?.Invoke(zone, paths);

    public Task<string?> PickFile(string title, string filter)
    {
        var dialog = new OpenFileDialog { Title = title, Filter = filter, CheckFileExists = true };
        return Task.FromResult(dialog.ShowDialog(Application.Current.MainWindow) == true ? dialog.FileName : null);
    }

    public void OpenWindow(string path, string title)
    {
        // One window per page: asking again brings the open one to the front.
        if (_windows.TryGetValue(path, out var open)) { open.Activate(); return; }
        var window = new MainWindow(Services!, path, title) { Owner = null };
        _windows[path] = window;
        window.Closed += (_, _) => _windows.Remove(path);
        window.Show();
    }
}
