using MS3DPRINT.Manager.Core.Remote;
using MS3DPRINT.Manager.Core.Storage;
using MS3DPRINT.Manager.Desktop;

namespace MS3DPRINT.Manager.Ui.Platform;

/// <summary>
/// The online workshop MS3DForge (MainWindow.Remote.cs): the mode chosen (workspace-mode.txt), the connection and its remembered
/// session, and every 10 s a read of the server then the alignment of the client and project sheets and tasks of this PC with
/// the server's (most recent wins). The PC workspace stays the place where clients and projects are created.
/// </summary>
public sealed class ServerWorkspace : IDisposable
{
    /// <summary>Set by the Windows host: the sessions are protected with the user's Windows account (DPAPI).</summary>
    public static Func<IRemoteSessionStore>? SessionStoreFactory { get; set; }

    private static readonly string Directory_ = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify), "MS3DPRINT Manager");
    private readonly string _modePath;
#pragma warning disable CA1416 // the pages run in a desktop WebView, never in a browser
    private readonly HttpClient _http = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(20) };
#pragma warning restore CA1416
    private readonly Notifications _notifications;
    private Timer? _timer;
    private RemoteProfileSync? _sync;
    private string? _syncRoot;
    private int _busy;

    public ServerWorkspace(Notifications notifications, string? modeFile = null)
    {
        _notifications = notifications;
        _modePath = modeFile ?? Path.Combine(Directory_, "workspace-mode.txt");
        // The PC no longer opens the online workshop: a saved "server" choice goes back to local, once, and is logged.
        // Only this flag changes; the workshop, the offline intents and the server's data are never touched.
        try
        {
            if (File.Exists(_modePath) && File.ReadAllText(_modePath).Trim() == "server")
            {
                AtomicFile.WriteAllText(_modePath, "local");
                ErrorLog.Write(new InvalidOperationException("Mode serveur abandonné : le PC démarre sur l’atelier local (" + new WorkspaceLocation().Resolve() + ")."));
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { ErrorLog.Write(e); }
    }

    /// <summary>Always false: the PC only opens the local workshop (kept for the pages that still read it).</summary>
    public bool IsServer => false;
    public RemoteWorkspaceConnection? Connection { get; private set; }
    public string? LastError { get; private set; }
    public bool Busy => _busy != 0;

    /// <summary>The connection state changed (signed in, out, offline…).</summary>
    public event Action? Changed;
    /// <summary>The sync brought or sent sheets or tasks: the lists on screen reload.</summary>
    public event Action? DataChanged;

    public void Start()
    {
        if (!IsServer || Connection is not null) return;
        try { Connection = new RemoteWorkspaceConnection(_http, new RemoteWorkspaceCache(Path.Combine(Directory_, "remote", "copy.json")), SessionStoreFactory?.Invoke()); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException) { LastError = "Copie indisponible : " + e.Message; return; }
        _ = Run(c => c.RestoreAsync());
        _timer = new Timer(_ => _ = Synchronize(), null, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(10));
    }

    public string Status
    {
        get
        {
            var c = Connection;
            var state = WorkspaceStartupPolicy.Resolve(new(c?.IsAuthenticated == true, c?.IsOnline == true, c?.Copy is not null, c?.Workspace is not null, false, false, c?.Copy?.PendingCommand is not null));
            var label = state switch
            {
                WorkspaceStartupState.RecoveryRequired => "à vérifier",
                WorkspaceStartupState.ReadyOfflineReadOnly => "hors connexion · consultation seule",
                WorkspaceStartupState.NeedsSignIn => c?.Copy is null ? "connexion requise" : "hors connexion · consultation seule",
                WorkspaceStartupState.NeedsWorkspaceSelection => "connecté · atelier non identifié (serveur à mettre à jour)",
                _ => "connecté · " + (c?.Revision?.Verified == true ? "données à jour" : "données à vérifier")
            };
            return (c?.Workspace?.Name ?? "Atelier") + " · " + label + (c?.Copy?.PendingCommand is not null ? " · vérifiez le reçu" : "");
        }
    }

    public Task Login(Uri server, string account, string password, bool remember) => Run(c => c.LoginAsync(server, account, password, remember));
    public Task Logout() => Run(c => c.LogoutAsync());
    public Task CheckReceipt() => Run(async c => { await c.CheckReceiptAsync(); await c.RefreshAsync(); });

    /// <summary>Reads the server, then aligns the sheets and tasks of this PC with it.</summary>
    public async Task Synchronize()
    {
        ProfileSyncResult? result = null;
        await Run(async connection =>
        {
            await connection.RefreshAsync();
            result = await SyncProfiles(connection);
            if (result is { Pushed: > 0 }) await connection.RefreshAsync();
        });
        if (result is { Changed: true }) DataChanged?.Invoke();
    }

    private async Task<ProfileSyncResult?> SyncProfiles(RemoteWorkspaceConnection connection)
    {
        var root = new WorkspaceLocation().Resolve();
        if (!connection.CanWrite || connection.Copy is not { } copy || !Directory.Exists(root)) return null;
        if (_syncRoot != root) { _sync = new(root); _syncRoot = root; }
        var sync = _sync!;
        var profiles = await Task.Run(() => sync.RunAsync(copy.Clients, copy.Projects,
            (id, command) => connection.ExecuteAsync(command.CommandId, client => client.UpdateClientAsync(id, command)),
            (id, command) => connection.ExecuteAsync(command.CommandId, client => client.UpdateProjectAsync(id, command)),
            command => connection.ExecuteAsync(command.CommandId, client => client.CreateClientAsync(command)),
            command => connection.ExecuteAsync(command.CommandId, client => client.CreateProjectAsync(command))));
        IReadOnlyList<Core.Tasks.WorkTask> server;
        // An older server has no task list yet: tasks simply stay on this PC until it is updated.
        try { server = await connection.ReadAsync(client => client.GetTasksAsync()); }
        catch (RemoteWorkspaceException) { return profiles; }
        var tasks = await Task.Run(() => Core.Tasks.RemoteTaskSync.RunAsync(root, server, task => connection.ReadAsync(client => client.PutTaskAsync(task))));
        var total = new ProfileSyncResult(profiles.Pulled + tasks.Pulled, profiles.Pushed + tasks.Pushed, profiles.Failed + tasks.Failed);
        IReadOnlyList<Core.Tasks.TaskListEntry> lists;
        try { lists = await connection.ReadAsync(client => client.GetTaskListsAsync()); }
        catch (RemoteWorkspaceException) { return total; }
        var listed = await Task.Run(() => Core.Tasks.RemoteTaskSync.RunListsAsync(root, lists, all => connection.ReadAsync(client => client.PutTaskListsAsync(all))));
        return new(total.Pulled + listed.Pulled, total.Pushed + listed.Pushed, total.Failed + listed.Failed);
    }

    private async Task Run(Func<RemoteWorkspaceConnection, Task> action)
    {
        if (Connection is not { } connection || Interlocked.Exchange(ref _busy, 1) == 1) return;
        Changed?.Invoke();
        try { await action(connection); LastError = null; }
        catch (Exception e) when (e is RemoteWorkspaceException or IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or OperationCanceledException or HttpRequestException)
        {
            LastError = e is RemoteWorkspaceException { Kind: RemoteFailure.Unauthorized } ? "Identifiant ou mot de passe incorrect."
                : e is RemoteWorkspaceException { Kind: RemoteFailure.Network } ? "Serveur injoignable : vérifiez la connexion Internet." : e.Message;
        }
        finally { Interlocked.Exchange(ref _busy, 0); Changed?.Invoke(); }
    }

    /// <summary>Writes the chosen mode; the application then starts again on it.</summary>
    public void SaveMode(bool server)
    {
        Directory.CreateDirectory(Directory_);
        AtomicFile.WriteAllText(_modePath, server ? "server" : "local");
    }

    public void Dispose()
    {
        _timer?.Dispose();
        Connection?.Dispose();
    }
}
