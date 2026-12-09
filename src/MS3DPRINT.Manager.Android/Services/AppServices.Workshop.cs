using System.Security.Cryptography;
using System.Text.Json;
using Avalonia.Threading;
using MS3DPRINT.Manager.Core.Workshop;

namespace MS3DPRINT.Manager.Companion.Services;

public sealed partial class AppServices
{
    private WebDavWorkshopRemote? _workshopRemote;
    private CancellationTokenSource? _workshopLifetime;
    private NextcloudConnectionStore ConnectionStore => new(Path.Combine(Store.WorkshopDirectory, "connection.dat"),
        AndroidKeystoreProtection.Seal, AndroidKeystoreProtection.Open);
    public IWorkshopSession? Workshop { get; private set; }
    /// <summary>The workshop's requests, read from the same Nextcloud folder; changes made here wait on the phone until sent.</summary>
    public RequestBoard? Requests { get; private set; }
    public NextcloudConnection? WorkshopConnection { get; private set; }
    public string? WorkshopConnectionProblem { get; private set; }

    private void LoadWorkshopConnection()
    {
        try
        {
            var connection = ConnectionStore.Load();
            if (connection is null) return;
            var remote = new WebDavWorkshopRemote(connection.ValidateAndGetUri(), connection.Username, connection.AppPassword, AndroidNetwork.Handler());
            try { AdoptWorkshop(connection, remote, NewWorkshopSession(remote)); }
            catch { remote.Dispose(); throw; }
        }
        catch (Exception exception) when (exception is IOException or ArgumentException or InvalidOperationException or UnauthorizedAccessException
            or JsonException or CryptographicException or Java.Lang.Exception)
        { WorkshopConnectionProblem = "La connexion Nextcloud mémorisée est illisible. Reconnectez-vous ; les copies et intentions locales sont conservées."; }
    }

    private WorkshopSession NewWorkshopSession(IWorkshopRemote remote)
    {
        var identity = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(remote.Identity)));
        return new WorkshopSession(Path.Combine(Store.WorkshopDirectory, identity), remote);
    }

    private void AdoptWorkshop(NextcloudConnection connection, WebDavWorkshopRemote remote, IWorkshopSession session)
    {
        _workshopLifetime?.Cancel(); _workshopLifetime?.Dispose(); _workshopRemote?.Dispose();
        _workshopLifetime = new CancellationTokenSource();
        _workshopRemote = remote; Workshop = session; WorkshopConnection = connection; WorkshopConnectionProblem = null;
        var identity = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(remote.Identity)));
        var requests = Requests = new RequestBoard(Path.Combine(Store.WorkshopDirectory, identity, "demandes"), remote);
        requests.Changed += () => Dispatcher.UIThread.Post(() => { if (ReferenceEquals(Requests, requests)) RaiseChanged(); });
        var previousPending = session.PendingCount;
        var refreshQueued = false;
        session.Changed += () =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (!ReferenceEquals(Workshop, session)) return;
                var pending = session.PendingCount;
                if (pending > previousPending) refreshQueued = true;
                previousPending = pending;
                RaiseChanged();
                if (refreshQueued && !session.IsBusy) { refreshQueued = false; _ = RefreshWorkshopAsync(); }
            });
        };
        RaiseChanged();
    }

    public async Task ConnectWorkshopAsync(NextcloudConnection connection)
    {
        if (!_storageReady) throw new IOException(StorageProblem ?? "Le stockage du téléphone est indisponible.");
        var remote = new WebDavWorkshopRemote(connection.ValidateAndGetUri(), connection.Username, connection.AppPassword, AndroidNetwork.Handler());
        var adopted = false;
        try
        {
            var candidate = NewWorkshopSession(remote);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            await candidate.RefreshAsync(timeout.Token);
            if (candidate.State is null || candidate.Problem is not null)
                throw new IOException("Impossible de charger l’atelier Nextcloud. Vérifiez la connexion et les droits sur le dossier.");
            ConnectionStore.Save(connection);
            AdoptWorkshop(connection, remote, candidate); adopted = true;
        }
        catch (Exception exception) when (exception is OperationCanceledException or Java.Lang.Exception)
        { throw new IOException("La connexion n’a pas abouti. Vérifiez le réseau et réessayez.", exception); }
        finally { if (!adopted) remote.Dispose(); }
    }

    public Task DisconnectWorkshopAsync()
    {
        ConnectionStore.Forget();
        _workshopLifetime?.Cancel(); _workshopLifetime?.Dispose(); _workshopLifetime = null;
        _workshopRemote?.Dispose(); _workshopRemote = null;
        Workshop = null; Requests = null; WorkshopConnection = null; WorkshopConnectionProblem = null;
        RaiseChanged();
        return Task.CompletedTask;
    }

    public async Task RefreshWorkshopAsync()
    {
        var session = Workshop; var lifetime = _workshopLifetime;
        if (session is null || lifetime is null || session.IsBusy) return;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            // Long enough for a 32 Mio file on a slow uplink; each request is also bounded by the HTTP timeout.
            timeout.CancelAfter(TimeSpan.FromMinutes(15));
            await session.RefreshAsync(timeout.Token);
            if (ReferenceEquals(session, Workshop)) WorkshopConnectionProblem = null;
            // Its own problems (offline, a file half-synced) stay on the Demandes tab.
            if (ReferenceEquals(session, Workshop) && Requests is { } requests) await requests.RefreshAsync(timeout.Token);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or HttpRequestException or JsonException
            or InvalidOperationException or OperationCanceledException or ArgumentException)
        {
            if (ReferenceEquals(session, Workshop) && !lifetime.IsCancellationRequested)
                WorkshopConnectionProblem = "Synchronisation Nextcloud interrompue. Votre travail reste conservé sur le téléphone.";
        }
        finally { if (ReferenceEquals(session, Workshop)) Dispatcher.UIThread.Post(RaiseChanged); }
    }
}
