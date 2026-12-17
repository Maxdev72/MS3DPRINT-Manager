using System.Text.Json;
using System.Text.Json.Serialization;

namespace MS3DPRINT.Manager.Core.Workshop;

// Same JSON as the PC's QuoteInbox.LocalQuote (snake_case): the PC writes one file per request in the workshop.
public sealed record RequestFile(string Id, string Name, long Size, string Sha256, string Field);
public sealed record RequestData(string Ref, long CreatedAt, string ProjectType, string FullName, string Email, string Phone,
    string Details, string Suspect, string Status, string NextAction, long NextActionAt, string LostReason, int StageVersion,
    RequestFile[] Files, long OfferAcceptedAt = 0, string Source = "");
public sealed record RequestEntry(DateTimeOffset At, string Text);
public sealed record WorkshopRequest(RequestData Data, List<RequestEntry> Journal, string? ProjectPath = null)
{
    /// <summary>Changed on this phone and not yet taken in by the PC.</summary>
    [JsonIgnore] public bool Waiting { get; init; }
}

/// <summary>A stage change or a note proposed by the phone; the PC applies it (and tells the site) then deletes the file.</summary>
public sealed record RequestChange(Guid Id, string Ref, DateTimeOffset At, string Note, string? Status, string NextAction,
    long NextActionAt, string LostReason, int ExpectedVersion);

public static class Requests
{
    public const string Directory = ".ms3dprint-manager/demandes";
    public const string ChangeDirectory = Directory + "/intentions";
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    public static readonly IReadOnlyDictionary<string, string> Sources = new Dictionary<string, string>
    {
        ["telephone"] = "Téléphone", ["mail"] = "E-mail", ["whatsapp"] = "WhatsApp", ["sms"] = "SMS", ["salon"] = "Salon", ["autre"] = "Autre"
    };
    public static readonly IReadOnlyDictionary<string, string> Stages = new Dictionary<string, string>
    {
        ["nouveau"] = "Nouvelle", ["infos_demandees"] = "En attente du client", ["a_chiffrer"] = "À chiffrer",
        ["devis_envoye"] = "En attente du client", ["gagne"] = "Gagnée", ["perdu"] = "Perdue", ["spam"] = "Spam"
    };
    /// <summary>
    /// The site and the files keep both stages; the workshop sees one, « En attente du client », and tells them apart by the next
    /// action (informations or quote). The gesture that leads to each keeps its own name.
    /// </summary>
    public static string MoveLabel(string status) => status switch
    {
        "infos_demandees" => "Infos demandées", "devis_envoye" => "Devis envoyé", _ => StageLabel(status)
    };
    public static bool IsWaiting(string status) => status is "infos_demandees" or "devis_envoye";
    public static readonly IReadOnlyDictionary<string, string> Losses = new Dictionary<string, string>
    {
        ["prix"] = "Tarif jugé trop élevé", ["delai"] = "Délai de réalisation incompatible", ["concurrent"] = "Choix d’un autre prestataire", ["sans_reponse"] = "Sans réponse du client",
        ["budget_reporte"] = "Projet reporté par le client", ["infaisable"] = "Réalisation techniquement impossible", ["refus_atelier"] = "Demande déclinée par l’atelier", ["autre"] = "Autre motif"
    };
    public static readonly string[] OpenStages = ["nouveau", "infos_demandees", "a_chiffrer", "devis_envoye"];
    public static string SourceLabel(RequestData data) => data.Source.Length > 0 ? Sources.GetValueOrDefault(data.Source, "Autre") : "Site";
    public static string StageLabel(string status) => Stages.GetValueOrDefault(status, status);

    /// <summary>The usual follow-up of a stage, as on the PC: what to do next and in how many days.</summary>
    public static (string Action, int Days) Followup(string status) => status switch
    {
        "nouveau" => ("Répondre à la demande", 0), "infos_demandees" => ("Relancer pour les informations", 3),
        "a_chiffrer" => ("Préparer le devis", 0), "devis_envoye" => ("Première relance du devis", 3), _ => ("", 0)
    };

    public const string CloseAction = "Clôturer si le client n’a pas répondu";

    /// <summary>
    /// The three columns of the PC's Demandes (17 December 2026): « traiter » (new, information asked, to price), « devis », then
    /// « gagne », « perdu » or « spam ». Display only: the site and the files keep the seven stages.
    /// </summary>
    public static string Lane(string status) => status switch
    {
        "nouveau" or "infos_demandees" or "a_chiffrer" => "traiter", "devis_envoye" => "devis", _ => status
    };

    /// <summary>
    /// The reminder after one made, counted from <paramref name="from"/>: information asked again in 3 days; a quote reminded a second
    /// time 4 days after the first (D+7), then « clôturer » 7 days later. Null after that: closing a request stays the user's gesture.
    /// </summary>
    public static (string Action, DateTime Due)? NextReminder(string status, string action, DateTime from) => status switch
    {
        "infos_demandees" => (Followup(status).Action, from.AddDays(3)),
        "devis_envoye" => action switch
        {
            "Deuxième relance du devis" => (CloseAction, from.AddDays(7)),
            CloseAction => null,
            _ => ("Deuxième relance du devis", from.AddDays(4))
        },
        _ => null
    };

    public static bool ValidReference(string reference) =>
        reference.Length is > 0 and <= 40 && reference.All(c => char.IsAsciiLetterOrDigit(c) || c == '-');
    public static string Path(string reference) => ValidReference(reference)
        ? $"{Directory}/{reference}.json" : throw new InvalidDataException("Référence invalide.");
}

/// <summary>
/// The workshop's requests as the phone sees them. Reads the files the PC keeps in <see cref="Requests.Directory"/>;
/// writes only new files (a new request, or a <see cref="RequestChange"/>), kept on the phone until Nextcloud has them.
/// </summary>
public sealed class RequestBoard
{
    private sealed record Cache(WorkshopRequest[] Items, RequestChange[] Changes, Dictionary<string, string> ETags);
    private sealed record Outgoing(string Path, byte[] Content);

    private readonly string _directory;
    private readonly IWorkshopRemote _remote;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private Cache _cache = new([], [], []);
    private Dictionary<string, Outgoing> _outbox = [];
    public IReadOnlyList<WorkshopRequest> Items { get; private set; } = [];
    public int PendingCount => _outbox.Count;
    public string? Problem { get; private set; }
    public event Action? Changed;

    private string CachePath => System.IO.Path.Combine(_directory, "cache.json");
    private string OutboxDirectory => System.IO.Path.Combine(_directory, "envois");

    public RequestBoard(string privateDirectory, IWorkshopRemote remote)
    {
        _directory = privateDirectory;
        _remote = remote;
        try
        {
            if (File.Exists(CachePath)) _cache = JsonSerializer.Deserialize<Cache>(File.ReadAllBytes(CachePath), Requests.Json) ?? _cache;
            if (System.IO.Directory.Exists(OutboxDirectory))
                foreach (var file in System.IO.Directory.EnumerateFiles(OutboxDirectory, "*.json"))
                    _outbox[file] = JsonSerializer.Deserialize<Outgoing>(File.ReadAllBytes(file), Requests.Json)!;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { Problem = "La copie des demandes sur le téléphone est illisible."; }
        Project();
    }

    public async Task RefreshAsync(CancellationToken token = default)
    {
        await _gate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            // What waits on the phone goes first, in the order it was made.
            string? refused = null;
            foreach (var (file, outgoing) in _outbox.OrderBy(x => File.GetCreationTimeUtc(x.Key)).ToArray())
            {
                await _remote.EnsureDirectoryAsync(System.IO.Path.GetDirectoryName(outgoing.Path)!.Replace('\\', '/'), token).ConfigureAwait(false);
                // shortcut: a number already taken by another phone stays here with an error, without blocking the rest; renumber if several phones ever create requests.
                try { await _remote.CreateAsync(outgoing.Path, outgoing.Content, token).ConfigureAwait(false); }
                catch (IOException)
                {
                    refused = $"« {System.IO.Path.GetFileNameWithoutExtension(outgoing.Path)} » existe déjà dans l’atelier : cette saisie reste sur le téléphone.";
                    continue;
                }
                File.Delete(file);
                _outbox.Remove(file);
            }
            var items = await Read(Requests.Directory, bytes => JsonSerializer.Deserialize<WorkshopRequest>(bytes, Requests.Json),
                _cache.Items.ToDictionary(x => Requests.Path(x.Data.Ref)), token).ConfigureAwait(false);
            var changes = await Read(Requests.ChangeDirectory, bytes => JsonSerializer.Deserialize<RequestChange>(bytes, Requests.Json),
                _cache.Changes.ToDictionary(x => $"{Requests.ChangeDirectory}/{x.Id:N}.json"), token).ConfigureAwait(false);
            var tags = new Dictionary<string, string>(items.Tags);
            foreach (var tag in changes.Tags) tags[tag.Key] = tag.Value;
            _cache = new([.. items.Values.Where(x => x.Data?.Ref is { } r && Requests.ValidReference(r) && x.Data.Files is not null)],
                [.. changes.Values.Where(x => x.Ref is not null)], tags);
            System.IO.Directory.CreateDirectory(_directory);
            Write(CachePath, JsonSerializer.SerializeToUtf8Bytes(_cache, Requests.Json));
            Problem = refused;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (Exception ex) when (ex is IOException or HttpRequestException or InvalidDataException or UnauthorizedAccessException or OperationCanceledException)
        {
            Problem = ex is HttpRequestException { StatusCode: { } status }
                ? $"Nextcloud a refusé la synchronisation des demandes ({(int)status}). Les demandes affichées sont celles de la dernière synchronisation."
                : ex is HttpRequestException or OperationCanceledException
                ? "Hors ligne : les demandes affichées sont celles de la dernière synchronisation."
                : $"Synchronisation des demandes impossible : {ex.Message}";
        }
        finally
        {
            Project();
            _gate.Release();
            Changed?.Invoke();
        }
    }

    // A file whose ETag did not move is taken from the last copy; an unreadable one (half-synced) is skipped.
    private async Task<(List<T> Values, Dictionary<string, string> Tags)> Read<T>(string directory, Func<byte[], T?> parse,
        Dictionary<string, T> known, CancellationToken token) where T : class
    {
        var values = new List<T>();
        var tags = new Dictionary<string, string>();
        var entries = await _remote.ListAsync(directory, token).ConfigureAwait(false);
        if (entries.Count > WorkshopCodec.EntryLimit) throw new InvalidDataException("Trop de demandes dans l’atelier.");
        foreach (var entry in entries.Where(e => !e.IsDirectory && e.Path.EndsWith(".json", StringComparison.OrdinalIgnoreCase)))
        {
            var path = $"{directory}/{entry.Path.Split('/')[^1]}";
            if (entry.ETag is { Length: > 0 } tag && _cache.ETags.GetValueOrDefault(path) == tag && known.TryGetValue(path, out var copy))
            {
                values.Add(copy);
                tags[path] = tag;
                continue;
            }
            var file = await _remote.ReadAsync(path, WorkshopCodec.MetadataLimit, token).ConfigureAwait(false);
            if (file is null) continue;
            T? value;
            try { value = parse(file.Content); }
            catch (JsonException) { continue; }
            if (value is null) continue;
            values.Add(value);
            if (entry.ETag is { Length: > 0 } etag) tags[path] = etag;
        }
        return (values, tags);
    }

    /// <summary>Records a request taken on the phone; its number ends in T so it never meets one given by the PC.</summary>
    public async Task<string> CreateAsync(string source, string fullName, string email, string phone, string projectType, string details, DateTimeOffset? now = null)
    {
        if (!Requests.Sources.ContainsKey(source)) throw new ArgumentException("Choisissez d’où vient la demande.");
        if (string.IsNullOrWhiteSpace(fullName)) throw new ArgumentException("Indiquez le nom du demandeur.");
        email = email.Trim();
        if (email.Length > 0 && (email.IndexOf('@') is <= 0 || email.IndexOfAny([' ', '\r', '\n', ',', ';']) >= 0))
            throw new ArgumentException("L’adresse e-mail n’est pas valide.");
        var at = now ?? DateTimeOffset.Now;
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            var prefix = $"D-{at:yyMM}-T";
            var next = Items.Select(x => x.Data.Ref).Where(x => x.StartsWith(prefix, StringComparison.Ordinal))
                .Select(x => int.TryParse(x[prefix.Length..], out var n) ? n : 0).DefaultIfEmpty(0).Max() + 1;
            var reference = prefix + next.ToString("D3");
            var (action, _) = Requests.Followup("nouveau");
            var request = new WorkshopRequest(new RequestData(reference, at.ToUnixTimeSeconds(), projectType.Trim(), fullName.Trim(), email,
                phone.Trim(), details.Trim(), "", "nouveau", action, at.ToUnixTimeSeconds(), "", 1, [], Source: source),
                [new(at, $"Demande saisie sur le téléphone · {Requests.Sources[source]}")]);
            Queue(Requests.Path(reference), JsonSerializer.SerializeToUtf8Bytes(request, Requests.Json));
            return reference;
        }
        finally { Project(); _gate.Release(); Changed?.Invoke(); }
    }

    /// <summary>Proposes a stage (with its next action) and/or a note; shown at once, applied by the PC at its next pass.</summary>
    public async Task ChangeAsync(string reference, string note, string? status, string nextAction = "", DateTimeOffset? nextActionAt = null, string lostReason = "")
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            var current = Items.FirstOrDefault(x => x.Data.Ref == reference) ?? throw new InvalidOperationException("Cette demande n’existe plus.");
            if (status is not null && !Requests.Stages.ContainsKey(status)) throw new ArgumentException("Étape inconnue.");
            if (status is null && string.IsNullOrWhiteSpace(note)) return;
            var change = new RequestChange(Guid.NewGuid(), reference, DateTimeOffset.Now, note.Trim(), status, nextAction.Trim(),
                nextActionAt?.ToUnixTimeSeconds() ?? 0, lostReason, current.Data.StageVersion);
            Queue($"{Requests.ChangeDirectory}/{change.Id:N}.json", JsonSerializer.SerializeToUtf8Bytes(change, Requests.Json));
        }
        finally { Project(); _gate.Release(); Changed?.Invoke(); }
    }

    private void Queue(string path, byte[] content)
    {
        System.IO.Directory.CreateDirectory(OutboxDirectory);
        var file = System.IO.Path.Combine(OutboxDirectory, Guid.NewGuid().ToString("N") + ".json");
        Write(file, JsonSerializer.SerializeToUtf8Bytes(new Outgoing(path, content), Requests.Json));
        _outbox[file] = new(path, content);
    }

    private static void Write(string path, byte[] bytes)
    {
        File.WriteAllBytes(path + ".tmp", bytes);
        File.Move(path + ".tmp", path, true);
    }

    /// <summary>The PC's files, plus what the phone created or changed and the PC has not taken in yet.</summary>
    private void Project()
    {
        var items = _cache.Items.ToDictionary(x => x.Data.Ref);
        var changes = _cache.Changes.ToList();
        foreach (var outgoing in _outbox.Values)
        {
            if (outgoing.Path.StartsWith(Requests.ChangeDirectory + "/", StringComparison.Ordinal))
                changes.Add(JsonSerializer.Deserialize<RequestChange>(outgoing.Content, Requests.Json)!);
            else if (JsonSerializer.Deserialize<WorkshopRequest>(outgoing.Content, Requests.Json) is { } created && !items.ContainsKey(created.Data.Ref))
                items[created.Data.Ref] = created with { Waiting = true };
        }
        foreach (var change in changes.DistinctBy(x => x.Id).OrderBy(x => x.At))
        {
            if (!items.TryGetValue(change.Ref, out var item)) continue;
            var journal = new List<RequestEntry>(item.Journal ?? []);
            var data = item.Data;
            if (change.Note.Length > 0) journal.Add(new(change.At, change.Note));
            if (change.Status is { } status && change.ExpectedVersion == data.StageVersion)
            {
                journal.Add(new(change.At, $"Étape : {Requests.MoveLabel(status)}"));
                data = data with { Status = status, NextAction = change.NextAction, NextActionAt = change.NextActionAt,
                    LostReason = change.LostReason, StageVersion = data.StageVersion + 1 };
            }
            items[change.Ref] = item with { Data = data, Journal = journal, Waiting = true };
        }
        Items = [.. items.Values.OrderByDescending(x => x.Data.CreatedAt)];
    }
}
