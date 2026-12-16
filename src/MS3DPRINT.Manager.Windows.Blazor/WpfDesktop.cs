using System.IO;
using System.Windows;
using Microsoft.Win32;
using MS3DPRINT.Manager.Ui.Platform;

namespace MS3DPRINT.Manager.Windows.Blazor;

/// <summary>Windows side of <see cref="IDesktop"/>: native file dialogs, dropped files and extra windows.</summary>
internal sealed class WpfDesktop : IDesktop
{
    private readonly Dictionary<string, MainWindow> _windows = [];
    private readonly Dictionary<int, MainWindow> _full = [];
    private const int FirstSlot = 2, Slots = 20;

    public IServiceProvider? Services { get; set; }

    /// <summary>The main window's view of the desktop; the window that last opened the model browser gets the downloads.</summary>
    public WindowDesktop? Main { get; set; }
    public WindowDesktop? ModelsOwner { get; set; }

    /// <summary>The main window is closing for good: the other windows close with it and stay listed for the next start.</summary>
    private bool _ending;

    public void EndSession()
    {
        _ending = true;
        // WPF raises no Closing on the other windows when the application ends.
        foreach (var window in _full.Values.Concat(_windows.Values)) window.SavePlacement();
    }

    /// <summary>One more full window on a page; window-2.json, window-3.json… keep each one's place and page.</summary>
    public void NewWindow(string path)
    {
        var slot = FirstSlot;
        while (_full.ContainsKey(slot)) slot++;
        OpenFull(slot, path.TrimStart('/'));
    }

    /// <summary>At start-up: the full windows open when the application last closed come back on their page and screen.</summary>
    public void RestoreWindows()
    {
        for (var slot = FirstSlot; slot < FirstSlot + Slots; slot++)
            if (new WindowPlacementFile($"window-{slot}.json") is { Open: true, Page: { } page }) OpenFull(slot, page);
    }

    private void OpenFull(int slot, string path)
    {
        var placement = new WindowPlacementFile($"window-{slot}.json") { Page = path, Open = true };
        var window = new MainWindow(Services!, "/" + path, "MS3DPRINT Manager", main: false, placement) { Owner = null };
        _full[slot] = window;
        window.Closed += (_, _) => { _full.Remove(slot); if (!_ending) placement.Open = false; };
        window.Show();
    }

    // Dropped files belong to a window: each window's WindowDesktop raises them.
    public event Action<string, IReadOnlyList<string>>? FilesDropped { add { } remove { } }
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

    public bool OpenBrowser(string url)
    {
        // Only https pages, given whole to the shell: never a program or a file.
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps) return false;
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true })?.Dispose(); return true; }
        catch (System.ComponentModel.Win32Exception) { return false; }
    }

    public bool OpenMail(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeMailto) return false;
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true })?.Dispose(); return true; }
        catch (System.ComponentModel.Win32Exception) { return false; }
    }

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

    /// <summary>True once the user asked to quit: the main window then really closes.</summary>
    public bool Quitting { get; private set; }

    public event Action? CloseRequested;
    public void RaiseCloseRequested() => CloseRequested?.Invoke();

    private System.Windows.Forms.NotifyIcon? _tray;
    private static readonly WindowPlacementFile MainPlacement = new("window.json");

    public void Quit()
    {
        Quitting = true;
        if (_tray is not null) _tray.Visible = false;
        Application.Current.MainWindow?.Close();
    }

    /// <summary>Starts the application again (after a change of workshop mode): the new instance waits for this one to close.</summary>
    public void Restart()
    {
        if (Environment.ProcessPath is { } exe) System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe) { ArgumentList = { "--after-restart" }, UseShellExecute = false })?.Dispose();
        Quit();
    }

    public void CloseWith(bool quit)
    {
        MainPlacement.CloseAction = quit ? "quit" : "tray";
        if (quit) Quit(); else MinimizeToTray(Application.Current.MainWindow);
    }

    public void ResetCloseChoice() => MainPlacement.CloseAction = null;

    /// <summary>Hides the window behind an icon of the notification area (bottom right of the taskbar).</summary>
    public void MinimizeToTray(Window window)
    {
        EnsureTray();
        _tray!.Visible = true;
        window.Hide();
    }

    private string? _alertPage;

    public void Alert(string title, string text, string page) => Application.Current.Dispatcher.BeginInvoke(() =>
    {
        var main = Application.Current.MainWindow;
        if (main is null || (main.IsVisible && main.IsActive && main.WindowState != WindowState.Minimized)) return;
        EnsureTray();
        _alertPage = page;
        // The icon is only needed for the notification while the window is shown: it leaves with it.
        _tray!.Visible = true;
        _tray.ShowBalloonTip(8000, title, text, System.Windows.Forms.ToolTipIcon.None);
    });

    private void EnsureTray()
    {
        if (_tray is null)
        {
            var menu = new System.Windows.Forms.ContextMenuStrip();
            menu.Items.Add("Ouvrir MS3DPRINT Manager", null, (_, _) => RestoreFromTray());
            menu.Items.Add("Fenêtre de surveillance", null, (_, _) => OpenWindow("fenetre/surveillance", "Surveillance · MS3DPRINT Manager"));
            menu.Items.Add("Quitter", null, (_, _) => { RestoreFromTray(); Quit(); });
            var icon = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "app-icon.ico");
            _tray = new System.Windows.Forms.NotifyIcon
            {
                Icon = File.Exists(icon) ? new System.Drawing.Icon(icon) : System.Drawing.SystemIcons.Application,
                Text = "MS3DPRINT Manager", ContextMenuStrip = menu
            };
            _tray.MouseClick += (_, e) => { if (e.Button == System.Windows.Forms.MouseButtons.Left) RestoreFromTray(); };
            _tray.BalloonTipClicked += (_, _) =>
            {
                RestoreFromTray();
                if (_alertPage is { } page) PageRequested?.Invoke(page);
            };
            _tray.BalloonTipClosed += (_, _) => { if (Application.Current.MainWindow?.IsVisible == true) _tray.Visible = false; };
        }
    }

    private void RestoreFromTray()
    {
        if (_tray is not null) _tray.Visible = false;
        var main = Application.Current.MainWindow;
        main.Show();
        if (main.WindowState == WindowState.Minimized) main.WindowState = WindowState.Normal;
        main.Activate();
    }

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
        var window = new MainWindow(Services!, path, title, main: false,
            path.Contains("surveillance", StringComparison.Ordinal) ? new WindowPlacementFile("surveillance-window.json")
            : path == "fenetre/ecrire" ? new WindowPlacementFile("compose-window.json") : null) { Owner = null };
        _windows[path] = window;
        window.Closed += (_, _) => { _windows.Remove(path); WindowsChanged?.Invoke(); };
        window.Show();
        WindowsChanged?.Invoke();
    }

    public event Action? WindowsChanged;

    public bool IsWindowOpen(string path) => _windows.ContainsKey(path);

    public void CloseWindow(string path)
    {
        if (_windows.TryGetValue(path, out var window)) window.Close();
    }
}
