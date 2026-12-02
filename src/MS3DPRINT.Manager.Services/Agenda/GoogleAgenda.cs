using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Core.Storage;

namespace MS3DPRINT.Manager.Desktop.Agenda;

/// <summary>An event of the user's main Google calendar, shown beside the workshop's dates (never changed).</summary>
public sealed record AgendaEvent(string Title, DateTime Start, DateTime End, bool AllDay);

/// <summary>A project due date as it should appear in the « MS3DPRINT » Google calendar; Key is the project's id.</summary>
public sealed record DueEntry(string Key, string Title, DateOnly Date, string Detail);

/// <summary>A due date already in the « MS3DPRINT » calendar, written by an earlier sync.</summary>
public sealed record RemoteDue(string EventId, string Key, string Title, DateOnly Date, string Detail);

public sealed record DuePlan(IReadOnlyList<DueEntry> Add, IReadOnlyList<(string EventId, DueEntry Entry)> Change, IReadOnlyList<string> Remove);

/// <summary>What to write so that the « MS3DPRINT » calendar shows exactly the active projects' due dates.</summary>
public static class DueSync
{
    public static DuePlan Plan(IEnumerable<DueEntry> wanted, IEnumerable<RemoteDue> existing)
    {
        var add = new List<DueEntry>();
        var change = new List<(string, DueEntry)>();
        var remove = new List<string>();
        var remote = new Dictionary<string, RemoteDue>();
        foreach (var due in existing)
        {
            // Two events for one project (a sync cut short): the extra one goes.
            if (!remote.TryAdd(due.Key, due)) remove.Add(due.EventId);
        }
        foreach (var entry in wanted.DistinctBy(e => e.Key))
        {
            if (!remote.Remove(entry.Key, out var current)) add.Add(entry);
            else if (current.Title != entry.Title || current.Date != entry.Date || current.Detail != entry.Detail) change.Add((current.EventId, entry));
        }
        remove.AddRange(remote.Values.Select(r => r.EventId));
        return new DuePlan(add, change, remove);
    }

    /// <summary>Active projects with a due date: finished and archived ones leave the Google calendar.</summary>
    public static IReadOnlyList<DueEntry> Wanted(IEnumerable<ProjectSummary> projects) =>
        projects.Where(p => !p.IsArchived && p.Status != ProjectStatus.Completed && p.Profile?.DueDate is not null)
            .Select(p => new DueEntry(p.Profile!.Id.ToString("N"), $"{p.Title()} ({p.Reference})", p.Profile.DueDate!.Value,
                $"Échéance du projet {p.Reference} · client : {p.ClientTitle()}\nTenu à jour par MS3DPRINT Manager."))
            .ToArray();
}

/// <summary>
/// Google Agenda, both ways: reads the user's main calendar (read only) and keeps a « MS3DPRINT » calendar of the projects'
/// due dates. Sign-in through Google's own page in the browser (OAuth, loopback and PKCE): the application never sees the
/// password. The Google client (created by the user in Google Cloud) and the refresh token stay on this PC, encrypted with
/// the Windows account (<see cref="LocalProtection"/>), never in the workshop or on the server.
/// </summary>
public sealed class GoogleAgenda
{
    // Reading every calendar, and writing only to the calendars this application created.
    private const string Scopes = "https://www.googleapis.com/auth/calendar.readonly https://www.googleapis.com/auth/calendar.app.created";
    private const string Api = "https://www.googleapis.com/calendar/v3/";
    private const string KeyProperty = "ms3dprint";

    public sealed record Account(string ClientId, string ClientSecret, string? RefreshToken = null, string? CalendarId = null);

    private readonly string _path;
    private readonly HttpClient _http;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private Account? _account;
    private (string Token, DateTimeOffset Expires)? _access;

    public GoogleAgenda() : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify), "MS3DPRINT Manager", "google-agenda.json"), new HttpClient { Timeout = TimeSpan.FromSeconds(30) }) { }

    public GoogleAgenda(string path, HttpClient http)
    {
        _path = path;
        _http = http;
        _account = Load();
    }

    public bool IsConfigured => _account is { ClientId.Length: > 0 };
    public bool IsConnected => _account?.RefreshToken is { Length: > 0 };
    public DateTimeOffset? LastSync { get; private set; }
    public string? LastError { get; private set; }
    public event Action? Changed;

    /// <summary>The client created in Google Cloud (type « Application de bureau »); a new client asks to sign in again.</summary>
    public void SetClient(string clientId, string clientSecret)
    {
        clientId = clientId.Trim(); clientSecret = clientSecret.Trim();
        if (!clientId.EndsWith(".apps.googleusercontent.com", StringComparison.Ordinal) || clientSecret.Length == 0)
            throw new ArgumentException("L’ID client se termine par « .apps.googleusercontent.com » et le code secret est requis.");
        Save(new Account(clientId, clientSecret));
    }

    /// <summary>Opens Google's sign-in page and waits (5 minutes at most) for the browser to come back to this PC.</summary>
    public async Task ConnectAsync(Func<string, bool> openBrowser, CancellationToken cancel = default)
    {
        var account = _account ?? throw new InvalidOperationException("Renseignez d’abord l’ID client Google.");
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            var redirect = $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/";
            var verifier = Base64Url(RandomNumberGenerator.GetBytes(32));
            var state = Base64Url(RandomNumberGenerator.GetBytes(16));
            var url = "https://accounts.google.com/o/oauth2/v2/auth?response_type=code&access_type=offline&prompt=consent"
                + $"&client_id={Uri.EscapeDataString(account.ClientId)}&redirect_uri={Uri.EscapeDataString(redirect)}&scope={Uri.EscapeDataString(Scopes)}"
                + $"&code_challenge={Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)))}&code_challenge_method=S256&state={state}";
            if (!openBrowser(url)) throw new InvalidOperationException("Le navigateur n’a pas pu s’ouvrir.");

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            timeout.CancelAfter(TimeSpan.FromMinutes(5));
            var code = await WaitForCode(listener, state, timeout.Token);
            var tokens = await Token(new()
            {
                ["grant_type"] = "authorization_code", ["code"] = code, ["redirect_uri"] = redirect, ["code_verifier"] = verifier,
                ["client_id"] = account.ClientId, ["client_secret"] = account.ClientSecret
            });
            var refresh = tokens["refresh_token"]?.GetValue<string>() ?? throw new InvalidOperationException("Google n’a pas donné d’autorisation durable. Réessayez.");
            _access = (tokens["access_token"]!.GetValue<string>(), DateTimeOffset.UtcNow.AddSeconds(tokens["expires_in"]?.GetValue<int>() - 60 ?? 600));
            Save(account with { RefreshToken = refresh, CalendarId = null });
            LastError = null;
        }
        finally { listener.Stop(); }
    }

    /// <summary>Forgets the sign-in on this PC and withdraws it at Google; the « MS3DPRINT » calendar stays in the Google account.</summary>
    public async Task DisconnectAsync()
    {
        if (_account?.RefreshToken is { } refresh)
        {
            try { using var _ = await _http.PostAsync("https://oauth2.googleapis.com/revoke", new FormUrlEncodedContent(new Dictionary<string, string> { ["token"] = refresh })); }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { }
        }
        _access = null;
        LastSync = null; LastError = null;
        if (_account is { } account) Save(account with { RefreshToken = null, CalendarId = null });
    }

    /// <summary>Events of the user's main calendar between two dates, cancelled ones left out.</summary>
    public async Task<IReadOnlyList<AgendaEvent>> EventsAsync(DateOnly from, DateOnly to, CancellationToken cancel = default)
    {
        var events = new List<AgendaEvent>();
        var query = $"calendars/primary/events?singleEvents=true&orderBy=startTime&maxResults=2500&timeMin={Uri.EscapeDataString(Instant(from))}&timeMax={Uri.EscapeDataString(Instant(to))}";
        foreach (var item in await Items(query, cancel))
        {
            if (item["status"]?.GetValue<string>() == "cancelled") continue;
            if (When(item["start"]) is not { } start) continue;
            var end = When(item["end"]) ?? start;
            events.Add(new AgendaEvent(item["summary"]?.GetValue<string>() ?? "(Sans titre)", start.Time, end.Time, start.AllDay));
        }
        return events;
    }

    /// <summary>Makes the « MS3DPRINT » calendar match the projects; returns what changed.</summary>
    public async Task<DuePlan> SyncAsync(IReadOnlyList<DueEntry> wanted, CancellationToken cancel = default)
    {
        await _gate.WaitAsync(cancel);
        try
        {
            var calendar = await CalendarId(cancel);
            var existing = new List<RemoteDue>();
            foreach (var item in await Items($"calendars/{Uri.EscapeDataString(calendar)}/events?maxResults=2500&showDeleted=false", cancel))
            {
                // Events the user added by hand to this calendar have no key: they are left alone.
                if (item["extendedProperties"]?["private"]?[KeyProperty]?.GetValue<string>() is not { } key) continue;
                if (item["start"]?["date"]?.GetValue<string>() is not { } date) continue;
                existing.Add(new RemoteDue(item["id"]!.GetValue<string>(), key, item["summary"]?.GetValue<string>() ?? "", DateOnly.Parse(date), item["description"]?.GetValue<string>() ?? ""));
            }
            var plan = DueSync.Plan(wanted, existing);
            var events = $"calendars/{Uri.EscapeDataString(calendar)}/events";
            foreach (var entry in plan.Add) await Send(HttpMethod.Post, events, Body(entry), cancel);
            foreach (var (id, entry) in plan.Change) await Send(HttpMethod.Patch, $"{events}/{Uri.EscapeDataString(id)}", Body(entry), cancel);
            foreach (var id in plan.Remove) await Send(HttpMethod.Delete, $"{events}/{Uri.EscapeDataString(id)}", null, cancel, allowMissing: true);
            LastSync = DateTimeOffset.Now;
            LastError = null;
            Changed?.Invoke();
            return plan;
        }
        catch (Exception e) when (e is HttpRequestException or InvalidOperationException or JsonException or TaskCanceledException && !cancel.IsCancellationRequested)
        {
            LastError = e.Message;
            Changed?.Invoke();
            throw;
        }
        finally { _gate.Release(); }
    }

    /// <summary>Syncs the workshop's projects now and then every 5 minutes while connected; a failure waits for the next turn.</summary>
    public void StartAutoSync(Func<string> workspace)
    {
        if (_autoSync) return;
        _autoSync = true;
        _ = Task.Run(async () =>
        {
            using var timer = new PeriodicTimer(TimeSpan.FromMinutes(5));
            do
            {
                if (!IsConnected) continue;
                try { await SyncWorkspaceAsync(workspace()); }
                catch (Exception e) when (e is HttpRequestException or InvalidOperationException or JsonException or TaskCanceledException or IOException or UnauthorizedAccessException or ArgumentException) { }
            } while (await timer.WaitForNextTickAsync());
        });
    }

    private bool _autoSync;

    public Task<DuePlan> SyncWorkspaceAsync(string root, CancellationToken cancel = default) =>
        SyncAsync(DueSync.Wanted(new MS3DPRINT.Manager.Desktop.Dashboard.WorkspaceProjectReader().Load(root)), cancel);

    private static JsonObject Body(DueEntry entry) => new()
    {
        ["summary"] = entry.Title,
        ["description"] = entry.Detail,
        ["start"] = new JsonObject { ["date"] = entry.Date.ToString("yyyy-MM-dd") },
        ["end"] = new JsonObject { ["date"] = entry.Date.AddDays(1).ToString("yyyy-MM-dd") },
        // A due date does not make the day busy.
        ["transparency"] = "transparent",
        ["extendedProperties"] = new JsonObject { ["private"] = new JsonObject { [KeyProperty] = entry.Key } },
    };

    private async Task<string> CalendarId(CancellationToken cancel)
    {
        var account = _account!;
        if (account.CalendarId is { } known)
        {
            using var check = await Request(HttpMethod.Get, $"calendars/{Uri.EscapeDataString(known)}", null, cancel);
            if (check.IsSuccessStatusCode) return known;
            if (check.StatusCode is not (HttpStatusCode.NotFound or HttpStatusCode.Gone)) throw await Failure(check);
        }
        // Deleted in Google, or first sync: a new one.
        var created = await Send(HttpMethod.Post, "calendars", new JsonObject
        {
            ["summary"] = "MS3DPRINT",
            ["description"] = "Échéances des projets, tenues à jour par MS3DPRINT Manager.",
        }, cancel);
        var id = created!["id"]!.GetValue<string>();
        Save(_account! with { CalendarId = id });
        return id;
    }

    private async Task<List<JsonNode>> Items(string query, CancellationToken cancel)
    {
        var items = new List<JsonNode>();
        string? page = null;
        do
        {
            var result = await Send(HttpMethod.Get, page is null ? query : $"{query}&pageToken={Uri.EscapeDataString(page)}", null, cancel);
            if (result?["items"] is JsonArray array) items.AddRange(array.OfType<JsonNode>());
            page = result?["nextPageToken"]?.GetValue<string>();
        } while (page is not null && items.Count < 10_000);
        return items;
    }

    private async Task<JsonNode?> Send(HttpMethod method, string path, JsonObject? body, CancellationToken cancel, bool allowMissing = false)
    {
        using var response = await Request(method, path, body, cancel);
        if (allowMissing && response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone) return null;
        if (!response.IsSuccessStatusCode) throw await Failure(response);
        var text = await response.Content.ReadAsStringAsync(cancel);
        return text.Length == 0 ? null : JsonNode.Parse(text);
    }

    private async Task<HttpResponseMessage> Request(HttpMethod method, string path, JsonObject? body, CancellationToken cancel)
    {
        using var request = new HttpRequestMessage(method, Api + path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await AccessToken(cancel));
        if (body is not null) request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        return await _http.SendAsync(request, cancel);
    }

    private static async Task<Exception> Failure(HttpResponseMessage response)
    {
        var detail = "";
        try { detail = JsonNode.Parse(await response.Content.ReadAsStringAsync())?["error"]?["message"]?.GetValue<string>() ?? ""; }
        catch (JsonException) { }
        return new HttpRequestException($"Google Agenda a refusé la demande ({(int)response.StatusCode}){(detail.Length > 0 ? " : " + detail : "")}.", null, response.StatusCode);
    }

    private async Task<string> AccessToken(CancellationToken cancel)
    {
        if (_access is { } access && access.Expires > DateTimeOffset.UtcNow) return access.Token;
        var account = _account is { RefreshToken: not null } a ? a : throw new InvalidOperationException("Google Agenda n’est pas connecté.");
        JsonNode tokens;
        try
        {
            tokens = await Token(new()
            {
                ["grant_type"] = "refresh_token", ["refresh_token"] = account.RefreshToken!,
                ["client_id"] = account.ClientId, ["client_secret"] = account.ClientSecret
            }, cancel);
        }
        catch (InvalidOperationException e) when (e.Data["invalid_grant"] is true)
        {
            // Withdrawn from the Google account, or expired (7 days while the Google client is in test mode).
            Save(account with { RefreshToken = null });
            throw new InvalidOperationException("L’autorisation Google a expiré ou a été retirée. Reconnectez Google Agenda.");
        }
        var token = tokens["access_token"]!.GetValue<string>();
        _access = (token, DateTimeOffset.UtcNow.AddSeconds(tokens["expires_in"]?.GetValue<int>() - 60 ?? 600));
        return token;
    }

    private async Task<JsonNode> Token(Dictionary<string, string> form, CancellationToken cancel = default)
    {
        using var response = await _http.PostAsync("https://oauth2.googleapis.com/token", new FormUrlEncodedContent(form), cancel);
        var text = await response.Content.ReadAsStringAsync(cancel);
        JsonNode? json = null;
        try { json = JsonNode.Parse(text); } catch (JsonException) { }
        if (response.IsSuccessStatusCode && json?["access_token"] is not null) return json;
        var error = json?["error"]?.GetValue<string>();
        var failure = new InvalidOperationException(error switch
        {
            "invalid_client" => "Google ne reconnaît pas cet ID client ou ce code secret.",
            "invalid_grant" => "L’autorisation Google n’est plus valable.",
            _ => $"Connexion à Google refusée ({(int)response.StatusCode})."
        });
        failure.Data["invalid_grant"] = error == "invalid_grant";
        throw failure;
    }

    /// <summary>The single answer of the browser on the loopback address: Google's code, or the refusal.</summary>
    private static async Task<string> WaitForCode(TcpListener listener, string state, CancellationToken cancel)
    {
        while (true)
        {
            using var client = await listener.AcceptTcpClientAsync(cancel);
            await using var stream = client.GetStream();
            using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
            var line = await reader.ReadLineAsync(cancel) ?? "";
            var target = line.Split(' ') is [_, var t, ..] ? t : "/";
            var query = System.Web.HttpUtility.ParseQueryString(new Uri("http://127.0.0.1" + target).Query);
            var found = query["state"] == state && (query["code"] is not null || query["error"] is not null);
            var page = !found ? "" : query["code"] is not null
                ? "Google Agenda est connecté. Vous pouvez fermer cet onglet et revenir à MS3DPRINT Manager."
                : "Connexion annulée. Vous pouvez fermer cet onglet.";
            var html = Encoding.UTF8.GetBytes($"<!doctype html><meta charset=utf-8><title>MS3DPRINT Manager</title><body style=\"font:16px system-ui;margin:4em\"><p>{page}</p>");
            await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {(found ? "200 OK" : "404 Not Found")}\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {html.Length}\r\nConnection: close\r\n\r\n"), cancel);
            await stream.WriteAsync(html, cancel);
            if (!found) continue;
            return query["code"] ?? throw new OperationCanceledException("Connexion Google annulée.");
        }
    }

    private static (DateTime Time, bool AllDay)? When(JsonNode? node)
    {
        if (node?["date"]?.GetValue<string>() is { } date) return (DateOnly.Parse(date).ToDateTime(TimeOnly.MinValue), true);
        if (node?["dateTime"]?.GetValue<string>() is { } time) return (DateTimeOffset.Parse(time).LocalDateTime, false);
        return null;
    }

    private static string Instant(DateOnly day) => new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue)).ToString("yyyy-MM-ddTHH:mm:sszzz");
    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private Account? Load()
    {
        try { return File.Exists(_path) ? JsonSerializer.Deserialize<Account>(LocalProtection.Open(File.ReadAllBytes(_path))) : null; }
        // Encrypted by another Windows account, or damaged: the user connects again.
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidDataException) { return null; }
    }

    private void Save(Account account)
    {
        _account = account;
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var temporary = _path + ".tmp";
        File.WriteAllBytes(temporary, LocalProtection.Seal(JsonSerializer.SerializeToUtf8Bytes(account)));
        File.Move(temporary, _path, overwrite: true);
        Changed?.Invoke();
    }
}
