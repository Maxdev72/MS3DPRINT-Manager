using System.IO;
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
    public event Action? Activated;
    public event Action<string>? PageRequested;

    public void RaiseActivated() => Activated?.Invoke();

    /// <summary>Brings the main window to the front on its page; called from any thread.</summary>
    public void ShowPage(string path) => Application.Current.Dispatcher.BeginInvoke(() =>
    {
        var main = Application.Current.MainWindow;
        if (main.WindowState == WindowState.Minimized) main.WindowState = WindowState.Normal;
        main.Activate();
        PageRequested?.Invoke(path);
    });

    public void OpenFolder(string path)
    {
        // Only an existing folder, given as one argument: never a command line built from text.
        if (!System.IO.Directory.Exists(path)) return;
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe") { ArgumentList = { path }, UseShellExecute = false });
    }

    public event Action<IReadOnlyList<string>, string?>? ModelsDownloaded;
    private ModelBrowserWindow? _browser;
    private Core.ModelSearch.DownloadBuffer? _buffer;
    private static readonly TimeSpan BufferKeeps = TimeSpan.FromDays(2);
    private const long BufferMaxBytes = 1L * 1024 * 1024 * 1024;

    public void OpenModelBrowser(IReadOnlyList<(string Title, string Url)> pages)
    {
        if (_buffer is null)
        {
            try
            {
                _buffer = new Core.ModelSearch.DownloadBuffer(Core.ModelSearch.DownloadBuffer.DefaultFolder);
                _buffer.FileReady += file => Application.Current.Dispatcher.BeginInvoke(() => ModelsDownloaded?.Invoke([file.Path], null));
                _buffer.BatchReady += batch => Application.Current.Dispatcher.BeginInvoke(() => ModelsDownloaded?.Invoke(batch.Files.Select(f => f.Path).ToArray(), batch.Problem));
                _buffer.StartWatching();
                _ = Task.Run(() => { try { _buffer.Maintain(BufferKeeps, BufferMaxBytes); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } });
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { MS3DPRINT.Manager.Desktop.ErrorLog.Write(e); }
        }
        if (_browser is null)
        {
            _browser = new ModelBrowserWindow(_buffer?.Folder ?? Core.ModelSearch.DownloadBuffer.DefaultFolder);
            _browser.Closed += (_, _) => _browser = null;
            _browser.Show();
        }
        _browser.Open(pages);
    }

    public void ReleaseDownloads(IReadOnlyList<string> paths)
    {
        if (_buffer is not { } buffer) return;
        _ = Task.Run(() =>
        {
            try { buffer.ReleaseOffered(paths); buffer.Maintain(BufferKeeps, BufferMaxBytes); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        });
    }

    public void Quit() => Application.Current.MainWindow?.Close();

    public void Dropped(string zone, IReadOnlyList<string> paths) => FilesDropped?.Invoke(zone, paths);

    public Task<string?> PickFile(string title, string filter)
    {
        var dialog = new OpenFileDialog { Title = title, Filter = filter, CheckFileExists = true };
        return Task.FromResult(dialog.ShowDialog(Application.Current.MainWindow) == true ? dialog.FileName : null);
    }

    public Task<string?> PickFolder(string title)
    {
        var dialog = new OpenFolderDialog { Title = title };
        return Task.FromResult(dialog.ShowDialog(Application.Current.MainWindow) == true ? dialog.FolderName : null);
    }

    public Task<string?> PickSaveFile(string title, string suggestedName, string filter)
    {
        var dialog = new SaveFileDialog { Title = title, FileName = suggestedName, Filter = filter, OverwritePrompt = true, AddExtension = true };
        return Task.FromResult(dialog.ShowDialog(Application.Current.MainWindow) == true ? dialog.FileName : null);
    }

    public Task<IReadOnlyList<string>> PickFiles(string title)
    {
        var dialog = new OpenFileDialog { Title = title, Multiselect = true, CheckFileExists = true };
        IReadOnlyList<string> files = dialog.ShowDialog(Application.Current.MainWindow) == true
            ? dialog.FileNames.Distinct(StringComparer.OrdinalIgnoreCase).ToArray() : [];
        return Task.FromResult(files);
    }

    public bool OpenFile(string path)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
            return true;
        }
        catch (System.ComponentModel.Win32Exception) { return false; } // no application for this type of file
    }

    public string? OpenWith(string path)
    {
        try { OpenWithDialog.Show(path, new System.Windows.Interop.WindowInteropHelper(Application.Current.MainWindow).Handle); return null; }
        catch (InvalidOperationException exception) { return exception.Message; }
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
