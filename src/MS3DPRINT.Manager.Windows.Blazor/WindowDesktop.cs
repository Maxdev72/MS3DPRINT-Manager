using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using MS3DPRINT.Manager.Core.Workspace;
using MS3DPRINT.Manager.Ui.Platform;

namespace MS3DPRINT.Manager.Windows.Blazor;

/// <summary>
/// <see cref="IDesktop"/> as one window sees it. Everything goes to the shared <see cref="WpfDesktop"/>, except the events
/// that belong to a window: files dropped on it, and the main window's own (front, close, page asked by a notification).
/// </summary>
internal sealed class WindowDesktop : IDesktop, IDisposable
{
    private readonly WpfDesktop _app;
    private readonly Window _window;
    private readonly DispatcherTimer _reload;
    private bool _stale;

    public WindowDesktop(WpfDesktop app, Window window, bool main)
    {
        _app = app;
        _window = window;
        IsMainWindow = main;
        // Several sheets are often written in a row (a project and its tasks): one reload for all of them.
        _reload = new DispatcherTimer(TimeSpan.FromMilliseconds(400), DispatcherPriority.Background, (_, _) => Reload(), window.Dispatcher) { IsEnabled = false };
        WorkspaceSignal.Changed += OnWorkspaceWritten;
        _app.WindowsChanged += OnWindowsChanged;
        _app.ModelsDownloaded += OnModelsDownloaded;
        if (!main) return;
        _app.Activated += OnActivated;
        _app.PageRequested += OnPageRequested;
        _app.CloseRequested += OnCloseRequested;
    }

    public bool IsMainWindow { get; }

    public event Action<string, IReadOnlyList<string>>? FilesDropped;
    public void Dropped(string zone, IReadOnlyList<string> paths) => FilesDropped?.Invoke(zone, paths);

    public event Action? WorkspaceChanged;
    private bool Shown => _window.IsVisible && _window.WindowState != WindowState.Minimized;

    // Any thread. The window in use is left alone: it already shows what it wrote, and a form being filled stays as it is.
    private void OnWorkspaceWritten() => _window.Dispatcher.BeginInvoke(() =>
    {
        if (_window.IsActive && Shown) return;
        _stale = true;
        if (Shown) { _reload.Stop(); _reload.Start(); }
    });

    /// <summary>The window is on screen again: a change made while it was hidden is shown now.</summary>
    public void OnShown()
    {
        if (_stale && !_reload.IsEnabled) _reload.Start();
    }

    private void Reload()
    {
        _reload.Stop();
        if (!_stale || !Shown) return;
        _stale = false;
        WorkspaceChanged?.Invoke();
    }

    public event Action? Activated;
    public event Action<string>? PageRequested;
    public event Action? CloseRequested;
    public event Action? WindowsChanged;
    public event Action<IReadOnlyList<string>, string?>? ModelsDownloaded;
    private void OnActivated() => Activated?.Invoke();
    private void OnPageRequested(string path) => PageRequested?.Invoke(path);
    private void OnCloseRequested() => CloseRequested?.Invoke();
    private void OnWindowsChanged() => WindowsChanged?.Invoke();
    // The downloads go to the window that opened the model browser.
    private void OnModelsDownloaded(IReadOnlyList<string> files, string? problem)
    {
        if (ReferenceEquals(_app.ModelsOwner ?? _app.Main, this)) ModelsDownloaded?.Invoke(files, problem);
    }

    public void OpenModelBrowser(IReadOnlyList<(string Title, string Url)> pages)
    {
        _app.ModelsOwner = this;
        _app.OpenModelBrowser(pages);
    }

    public void NewWindow(string path) => _app.NewWindow(path);
    public Task<string?> PickFile(string title, string filter) => _app.PickFile(title, filter);
    public Task<string?> PickFolder(string title) => _app.PickFolder(title);
    public Task<string?> PickSaveFile(string title, string suggestedName, string filter) => _app.PickSaveFile(title, suggestedName, filter);
    public Task<IReadOnlyList<string>> PickFiles(string title) => _app.PickFiles(title);
    public bool OpenFile(string path) => _app.OpenFile(path);
    public string? OpenWith(string path) => _app.OpenWith(path);
    public void OpenWindow(string path, string title) => _app.OpenWindow(path, title);
    public bool IsWindowOpen(string path) => _app.IsWindowOpen(path);
    public void CloseWindow(string path) => _app.CloseWindow(path);
    public bool OpenBrowser(string url) => _app.OpenBrowser(url);
    public bool OpenMail(string url) => _app.OpenMail(url);
    public void Alert(string title, string text, string page) => _app.Alert(title, text, page);
    public void OpenFolder(string path) => _app.OpenFolder(path);
    public void ReleaseDownloads(IReadOnlyList<string> paths) => _app.ReleaseDownloads(paths);
    public void CloseWith(bool quit) => _app.CloseWith(quit);
    public void Restart() => _app.Restart();
    public void ResetCloseChoice() => _app.ResetCloseChoice();
    public void Quit() => _app.Quit();

    public void Dispose()
    {
        _reload.Stop();
        WorkspaceSignal.Changed -= OnWorkspaceWritten;
        _app.WindowsChanged -= OnWindowsChanged;
        _app.ModelsDownloaded -= OnModelsDownloaded;
        _app.Activated -= OnActivated;
        _app.PageRequested -= OnPageRequested;
        _app.CloseRequested -= OnCloseRequested;
        if (ReferenceEquals(_app.ModelsOwner, this)) _app.ModelsOwner = null;
    }
}

/// <summary>
/// The application's services seen from one window: the same ones (the shared singletons, a scope per page load as
/// BlazorWebView asks), except <see cref="IDesktop"/>, which is this window's.
/// </summary>
internal sealed class WindowServices : IServiceProvider, IServiceScopeFactory
{
    private readonly IServiceProvider _inner;
    private readonly IDesktop _desktop;

    public WindowServices(IServiceProvider inner, IDesktop desktop) { _inner = inner; _desktop = desktop; }

    public object? GetService(Type serviceType) =>
        serviceType == typeof(IDesktop) ? _desktop
        : serviceType == typeof(IServiceProvider) || serviceType == typeof(IServiceScopeFactory) ? this
        : _inner.GetService(serviceType);

    public IServiceScope CreateScope() => new Scope(_inner.GetRequiredService<IServiceScopeFactory>().CreateScope(), _desktop);

    private sealed class Scope : IServiceScope, IAsyncDisposable
    {
        private readonly IServiceScope _scope;
        public Scope(IServiceScope scope, IDesktop desktop) { _scope = scope; ServiceProvider = new WindowServices(scope.ServiceProvider, desktop); }
        public IServiceProvider ServiceProvider { get; }
        public void Dispose() => _scope.Dispose();
        public ValueTask DisposeAsync() => _scope is IAsyncDisposable asynchronous ? asynchronous.DisposeAsync() : Done();
        private ValueTask Done() { _scope.Dispose(); return ValueTask.CompletedTask; }
    }
}
