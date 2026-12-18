using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;

namespace MS3DPRINT.Manager.Services;

public sealed partial class QuoteInbox(string root, Func<byte[], byte[]> protect, Func<byte[], byte[]> unprotect, string? workspace = null) : IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
    private readonly HttpClient http = new(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = Timeout.InfiniteTimeSpan };
    private readonly SemaphoreSlim gate = new(1);
    private readonly CancellationTokenSource stop = new();
    private string StatePath => Path.Combine(root, "demandes.json");
    private string SettingsPath => Path.Combine(root, "demandes-connexion");
    public State Current { get; private set; } = new();
    public string? Error { get; private set; }
    public event Action? Changed;

    public sealed record Settings(string Url, string Token);
    public sealed record QuoteFile(string Id, string Name, long Size, string Sha256, string Field);
    public sealed record Stage(string Status, string NextAction, long NextActionAt, string LostReason, int StageVersion);
    public sealed record Quote(string Ref, long CreatedAt, string ProjectType, string FullName, string Email, string Phone,
        string Details, string Suspect, string Status, string NextAction, long NextActionAt, string LostReason, int StageVersion, QuoteFile[] Files, long OfferAcceptedAt = 0,
        string Source = "")
    {
        /// <summary>Entered in Manager (phone call, e-mail, show…) rather than received from the site: kept in the workshop, never sent to the site.</summary>
        public bool Manual => Source.Length > 0;
    }

    /// <summary>Where a request entered by hand came from; the site's own requests have no source.</summary>
    public static readonly IReadOnlyDictionary<string, string> Sources = new Dictionary<string, string>
    {
        ["telephone"] = "Téléphone", ["mail"] = "E-mail", ["whatsapp"] = "WhatsApp", ["sms"] = "SMS", ["salon"] = "Salon", ["autre"] = "Autre"
    };
    public static string SourceLabel(Quote quote) => quote.Manual ? Sources.GetValueOrDefault(quote.Source, "Autre") : "Site";
    public sealed record StageUpdate(string Status, string NextAction, long NextActionAt, string LostReason, int ExpectedVersion);
    public sealed record Pending(string Key, StageUpdate Update);
    public sealed record Entry(DateTimeOffset At, string Text);
    public sealed record Conversion(string ProjectName, string? ClientPath);
    public sealed record LocalQuote(Quote Data, List<Entry> Journal, Pending? Pending = null, string? Conflict = null,
        DateOnly? Expires = null, DateOnly? Deposit = null, string? ProjectPath = null, Conversion? ToConvert = null,
        decimal? Amount = null,
        // The client sheet the request was attached to in Manager. Left out when empty: older files are written as before.
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? ClientPath = null);
    public sealed record State
    {
        public List<QuoteMail> Mail { get; init; } = [];
        public long Cursor { get; set; }
        public string? Source { get; set; }
        public DateTimeOffset? LastSync { get; set; }
        public Dictionary<string, LocalQuote> Items { get; init; } = [];
        /// <summary>Requests deleted here, kept whole (with their mail links) so the deletion can be undone and the site's copy is not taken in again.</summary>
        public Dictionary<string, Removed> Deleted { get; init; } = [];
        /// <summary>Mails detached from a request or whose suggestion was ignored: the automatic linking never takes their conversation again.</summary>
        public HashSet<string> Refused { get; init; } = [];
        /// <summary>When each request was last opened (Unix seconds): a client's answer after it, and after our last mail, is new.</summary>
        public Dictionary<string, long> Seen { get; init; } = [];
        /// <summary>Other addresses learned for a request (a colleague of the client): their mails are suggested for it.</summary>
        public Dictionary<string, List<string>> Addresses { get; init; } = [];
    }
    public sealed record Removed(DateTimeOffset At, LocalQuote Item, QuoteMail[] Mail);
    private sealed record Event(string Ref, string Type);
    private sealed record EventPage(Event[] Events, long Next, bool More);
    private sealed record Snapshot(Quote[] Submissions, long Next);

    public Settings? ReadSettings() => File.Exists(SettingsPath)
        ? JsonSerializer.Deserialize<Settings>(unprotect(File.ReadAllBytes(SettingsPath)), Json) : null;

    public async Task ConfigureAsync(string url, string token, bool save)
    {
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) || uri.UserInfo.Length != 0 ||
            uri.Query.Length != 0 || uri.Fragment.Length != 0 ||
            (uri.Scheme != "https" && !(uri.Scheme == "http" && uri.IsLoopback)))
            throw new ArgumentException("Indiquez une URL HTTPS valide.");
        var settings = new Settings(uri.AbsoluteUri.TrimEnd('/'), token.Trim());
        if (settings.Token.Length != 64 || !settings.Token.All(Uri.IsHexDigit))
            throw new ArgumentException("Le jeton doit contenir 64 caractères hexadécimaux.");
        await gate.WaitAsync();
        try
        {
            using var response = await Send(settings, HttpMethod.Get, "events?limit=1");
            response.EnsureSuccessStatusCode();
            if (save)
                Write(SettingsPath, protect(JsonSerializer.SerializeToUtf8Bytes(settings, Json)));
        }
        finally { gate.Release(); }
    }

    public async Task RunAsync()
    {
        var delay = TimeSpan.Zero;
        while (!stop.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(delay, stop.Token);
                await SyncAsync();
                await SyncMailAsync();
                delay = Error is null ? TimeSpan.FromMinutes(5) : TimeSpan.FromMinutes(Math.Min(30, Math.Max(1, delay.TotalMinutes * 2))) + TimeSpan.FromSeconds(Random.Shared.Next(20));
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                // An unexpected error must not end the sync for the rest of the day: logged, tried again later.
                Desktop.ErrorLog.Write(ex);
                Error = "La synchronisation s’est interrompue sur une erreur imprévue : " + ex.Message;
                Changed?.Invoke();
                delay = TimeSpan.FromMinutes(5);
            }
        }
    }

    public async Task SyncAsync()
    {
        await gate.WaitAsync(stop.Token);
        try
        {
            var state = Load();
            ApplyPhoneChanges(state);
            Current = state;
            var settings = ReadSettings();
            if (settings is null)
            {
                await ConvertAccepted(state, null);
                Current = state;
                return;
            }
            if (state.Source != settings.Url || state.LastSync is null)
                await Refresh(state, settings);
            foreach (var item in state.Items.Values.Where(x => x.Pending is not null).ToArray())
            {
                var pending = item.Pending!;
                using var result = await Send(settings, HttpMethod.Post, $"submissions/{item.Data.Ref}/stage", pending);
                if (result.StatusCode == HttpStatusCode.NotFound)
                {
                    Erase(state, item.Data.Ref);
                    Save(state);
                    continue;
                }
                var conflict = result.StatusCode == HttpStatusCode.Conflict;
                if (!conflict) result.EnsureSuccessStatusCode();
                var stage = await Read<Stage>(result);
                var data = item.Data with { Status = stage.Status, NextAction = stage.NextAction, NextActionAt = stage.NextActionAt,
                    LostReason = stage.LostReason, StageVersion = stage.StageVersion };
                state.Items[item.Data.Ref] = item with { Data = data, Pending = null,
                    Conflict = conflict ? "L’étape a changé sur le site. Vérifiez la fiche avant de réessayer." : null };
                Save(state);
            }
            while (true)
            {
                using var response = await Send(settings, HttpMethod.Get, $"events?after={state.Cursor}");
                if (response.StatusCode == HttpStatusCode.Gone)
                {
                    await Refresh(state, settings);
                    continue;
                }
                response.EnsureSuccessStatusCode();
                var page = await Read<EventPage>(response);
                var acknowledged = new List<string>();
                foreach (var entry in page.Events.GroupBy(e => e.Ref).Select(g => g.Last()))
                {
                    if (entry.Type == "erased") { Erase(state, entry.Ref); continue; }
                    using var detail = await Send(settings, HttpMethod.Get, $"submissions/{entry.Ref}");
                    if (detail.StatusCode == HttpStatusCode.NotFound) { Erase(state, entry.Ref); continue; }
                    detail.EnsureSuccessStatusCode();
                    Merge(state, await Read<Quote>(detail));
                    acknowledged.Add(entry.Ref);
                }
                state.Cursor = page.Next;
                Save(state);
                foreach (var reference in acknowledged)
                    using (await Send(settings, HttpMethod.Post, $"submissions/{reference}/ack")) { }
                if (!page.More) break;
            }
            state.LastSync = DateTimeOffset.Now;
            Save(state);
            await ConvertAccepted(state, settings);
            Save(state);
            Current = state;
            Error = null;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidDataException or JsonException or UnauthorizedAccessException or OperationCanceledException or InvalidOperationException or ArgumentException or CryptographicException)
        {
            try { Current = Load(); } catch (Exception e) when (e is IOException or JsonException or CryptographicException or UnauthorizedAccessException) { }
            Error = ex is OperationCanceledException ? "Le site n’a pas répondu à temps." : ex.Message;
        }
        finally { gate.Release(); Changed?.Invoke(); }
    }

    /// <summary>
    /// Creates the client and project asked for a request (from À chiffrer on), once the site accepted the stage (site files
    /// downloaded first). Only a request with <see cref="LocalQuote.ToConvert"/> set: an older request never gets one on its own.
    /// </summary>
    private async Task ConvertAccepted(State state, Settings? settings)
    {
        if (workspace is null) return;
        foreach (var pending in state.Items.Values.Where(item => item.ToConvert is not null && HasProjectStage(item.Data.Status)
            && item.Pending is null && item.Conflict is null && item.ProjectPath is null).ToArray())
        {
            var quote = pending.Data;
            if (quote.Files.Length > 0 && settings is null) continue;
            var conversion = pending.ToConvert!;
            var folder = quote.Files.Length == 0 ? Folder(quote.Ref) : await Download(pending, settings!);
            var project = new Desktop.Dashboard.QuoteProjectConversion().CreateProject(workspace, quote, conversion.ProjectName, conversion.ClientPath);
            Desktop.Dashboard.QuoteProjectConversion.MoveFiles(folder, project, quote.Ref);
            pending.Journal.Add(new(DateTimeOffset.Now, $"Projet créé : {conversion.ProjectName}"));
            state.Items[quote.Ref] = pending with { ProjectPath = project, ToConvert = null };
            Save(state);
        }
    }

    /// <summary>Records a request that did not come through the site; the conversation of Discussions it came from is joined to it.</summary>
    public async Task<string> CreateAsync(string source, string fullName, string email, string phone, string projectType, string details, IEnumerable<MailCenter.Message>? mails = null,
        string? clientPath = null)
    {
        if (workspace is null) throw new InvalidOperationException("Ouvrez un atelier pour enregistrer une demande.");
        if (!Sources.ContainsKey(source)) throw new ArgumentException("Choisissez d’où vient la demande.");
        if (string.IsNullOrWhiteSpace(fullName)) throw new ArgumentException("Indiquez le nom du demandeur.");
        email = email.Trim();
        if (email.Length > 0 && (email.IndexOf('@') is <= 0 || email.IndexOfAny([' ', '\r', '\n', ',', ';']) >= 0))
            throw new ArgumentException("L’adresse e-mail n’est pas valide.");
        await gate.WaitAsync(stop.Token);
        try
        {
            var state = Load();
            // shortcut: numbers are taken from the requests already in the workshop; two devices creating in the same minute could collide (only the PC creates today).
            var prefix = $"D-{DateTime.Now:yyMM}-";
            var next = state.Items.Keys.Where(x => x.StartsWith(prefix, StringComparison.Ordinal))
                .Select(x => int.TryParse(x[prefix.Length..], out var number) ? number : 0).DefaultIfEmpty(0).Max() + 1;
            var reference = prefix + next.ToString("D3");
            // Its first step is said and dated from the start: answering, today.
            var quote = new Quote(reference, DateTimeOffset.Now.ToUnixTimeSeconds(), projectType.Trim(), fullName.Trim(), email, phone.Trim(), details.Trim(), "",
                "nouveau", "Répondre à la demande", new DateTimeOffset(DateTime.Today).ToUnixTimeSeconds(), "", 1, [], Source: source);
            var item = new LocalQuote(quote, [new(DateTimeOffset.Now, $"Demande saisie · {Sources[source]}")], ClientPath: NullIfEmpty(clientPath));
            state.Items[reference] = item;
            var linked = (mails ?? []).Where(m => m.Folder is not ("drafts" or "junk" or "trash")).Count(m => Link(state, reference, m, null));
            if (linked > 0) item.Journal.Add(new(DateTimeOffset.Now, linked == 1 ? "1 e-mail rattaché depuis Email" : $"{linked} e-mails rattachés depuis Email"));
            Save(state);
            Current = state;
            return reference;
        }
        finally { gate.Release(); Changed?.Invoke(); }
    }

    /// <summary>Attaches any request, of the site or entered by hand, to a client sheet of the workshop; null or empty detaches it.</summary>
    public async Task SetClientAsync(string reference, string? clientPath, string journal)
    {
        await gate.WaitAsync(stop.Token);
        try
        {
            var state = Load();
            if (!state.Items.TryGetValue(reference, out var item)) throw new InvalidOperationException("Cette demande n’existe plus.");
            item.Journal.Add(new(DateTimeOffset.Now, journal));
            state.Items[reference] = item with { ClientPath = NullIfEmpty(clientPath) };
            Save(state);
            Current = state;
        }
        finally { gate.Release(); Changed?.Invoke(); }
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    /// <summary>Corrects a request entered by hand (name, address, phone, type, text); a request of the site stays as the client sent it.</summary>
    public async Task UpdateManualAsync(string reference, string source, string fullName, string email, string phone, string projectType, string details, string? clientPath)
    {
        if (!Sources.ContainsKey(source)) throw new ArgumentException("Choisissez d’où vient la demande.");
        if (string.IsNullOrWhiteSpace(fullName)) throw new ArgumentException("Indiquez le nom du demandeur.");
        email = email.Trim();
        if (email.Length > 0 && (email.IndexOf('@') is <= 0 || email.IndexOfAny([' ', '\r', '\n', ',', ';']) >= 0))
            throw new ArgumentException("L’adresse e-mail n’est pas valide.");
        await gate.WaitAsync(stop.Token);
        try
        {
            var state = Load();
            if (!state.Items.TryGetValue(reference, out var item)) throw new InvalidOperationException("Cette demande n’existe plus.");
            if (!item.Data.Manual) throw new InvalidOperationException("Une demande du site ne se modifie pas : elle reste telle que le client l’a envoyée.");
            item.Journal.Add(new(DateTimeOffset.Now, "Demande corrigée"));
            state.Items[reference] = item with { Data = item.Data with { Source = source, FullName = fullName.Trim(), Email = email, Phone = phone.Trim(),
                ProjectType = projectType.Trim(), Details = details.Trim() }, ClientPath = NullIfEmpty(clientPath) };
            Save(state);
            Current = state;
        }
        finally { gate.Release(); Changed?.Invoke(); }
    }

    /// <summary>
    /// Deletes a request from the workshop and the phone: one entered by hand loses its file, one of the site stays on the site
    /// but is no longer taken in. Its project and its mails are untouched; the request is kept whole for <see cref="RestoreAsync"/>.
    /// </summary>
    public async Task DeleteAsync(string reference)
    {
        await gate.WaitAsync(stop.Token);
        try
        {
            var state = Load();
            if (!state.Items.TryGetValue(reference, out var item)) throw new InvalidOperationException("Cette demande n’existe plus.");
            item.Journal.Add(new(DateTimeOffset.Now, "Demande supprimée"));
            state.Deleted[reference] = new(DateTimeOffset.Now, item with { Pending = null, Conflict = null }, [.. state.Mail.Where(m => m.Ref == reference)]);
            Erase(state, reference);
            // Save never deletes a request entered by hand (its file may come from the phone): done here, once.
            if (item.Data.Manual && ManualFolder is { } folder) File.Delete(Path.Combine(folder, reference + ".json"));
            Save(state);
            Current = state;
        }
        finally { gate.Release(); Changed?.Invoke(); }
    }

    /// <summary>Puts back a deleted request as it was, with its mail links.</summary>
    public async Task RestoreAsync(string reference)
    {
        await gate.WaitAsync(stop.Token);
        try
        {
            var state = Load();
            if (!state.Deleted.Remove(reference, out var removed)) throw new InvalidOperationException("Cette demande n’est plus dans les demandes supprimées.");
            removed.Item.Journal.Add(new(DateTimeOffset.Now, "Suppression annulée"));
            state.Items[reference] = removed.Item;
            foreach (var mail in removed.Mail)
            {
                // Taken by another request meanwhile: it stays there.
                if (state.Mail.Any(x => x.Id == mail.Id && x.Ref is not null)) continue;
                state.Mail.RemoveAll(x => x.Id == mail.Id);
                state.Mail.Add(mail);
            }
            Save(state);
            Current = state;
        }
        finally { gate.Release(); Changed?.Invoke(); }
    }

    /// <summary>The request has been looked at: the client's answers so far are no longer new.</summary>
    /// <summary>Drops a stage change not yet sent to the site (« Annuler » right after it); the journal says so.</summary>
    public async Task DropPendingAsync(string reference, string journal)
    {
        await gate.WaitAsync(stop.Token);
        try
        {
            var state = Load();
            if (!state.Items.TryGetValue(reference, out var item) || item.Pending is null) return;
            item.Journal.Add(new(DateTimeOffset.Now, journal));
            state.Items[reference] = item with { Pending = null, Conflict = null };
            Save(state);
            Current = state;
        }
        finally { gate.Release(); Changed?.Invoke(); }
    }

    /// <summary>
    /// A mail sent to the client of a request waiting on them (information asked, quote sent) whose reminder is due: the reminder is
    /// noted and the next one planned, as « Relance faite » would. The last step, closing, is never taken here.
    /// </summary>
    public async Task MailSentAsync(IReadOnlyCollection<string> to)
    {
        var changed = false;
        await gate.WaitAsync();
        try
        {
            var state = Load();
            var today = DateTime.Today;
            foreach (var (reference, item) in state.Items.ToArray())
            {
                var data = item.Data;
                var update = item.Pending?.Update;
                var status = update?.Status ?? data.Status;
                var due = update?.NextActionAt ?? data.NextActionAt;
                var addresses = state.Addresses.GetValueOrDefault(reference) ?? [];
                if (!Core.Workshop.Requests.IsWaiting(status) || item.Conflict is not null
                    || !to.Any(x => x.Equals(data.Email, StringComparison.OrdinalIgnoreCase) || addresses.Contains(x, StringComparer.OrdinalIgnoreCase))
                    || due <= 0 || DateTimeOffset.FromUnixTimeSeconds(due).LocalDateTime.Date > today
                    || Core.Workshop.Requests.NextReminder(status, update?.NextAction ?? data.NextAction, today) is not { } next) continue;
                item.Journal.Add(new(DateTimeOffset.Now, "Relance faite · mail envoyé"));
                state.Items[reference] = WithStage(item, new(status, next.Action, new DateTimeOffset(next.Due).ToUnixTimeSeconds(),
                    update?.LostReason ?? data.LostReason, data.StageVersion));
                changed = true;
            }
            if (changed) { Save(state); Current = state; }
        }
        finally { gate.Release(); if (changed) Changed?.Invoke(); }
    }

    public async Task MarkSeenAsync(string reference)
    {
        await gate.WaitAsync(stop.Token);
        try
        {
            var state = Load();
            if (!state.Items.ContainsKey(reference)) return;
            state.Seen[reference] = DateTimeOffset.Now.ToUnixTimeSeconds();
            Save(state);
            Current = state;
        }
        finally { gate.Release(); Changed?.Invoke(); }
    }

    /// <summary>
    /// The client wrote since we last answered and since the request was last opened. Before <see cref="State.Seen"/> existed,
    /// only the answer to our last mail counts: an old request does not light up for answers already dealt with.
    /// </summary>
    public bool HasNewAnswer(string reference)
    {
        var mails = Current.Mail.Where(m => m.Ref == reference).ToArray();
        var lastIn = mails.Where(m => m.State == "received").Select(m => m.At.ToUnixTimeSeconds()).DefaultIfEmpty(0).Max();
        var lastOut = mails.Where(m => m.State is "sent" or "sent_pending_copy").Select(m => m.At.ToUnixTimeSeconds()).DefaultIfEmpty(0).Max();
        return lastIn > 0 && lastIn > lastOut && lastIn > Current.Seen.GetValueOrDefault(reference);
    }

    private async Task Refresh(State state, Settings settings)
    {
        using var response = await Send(settings, HttpMethod.Get, "submissions");
        response.EnsureSuccessStatusCode();
        var snapshot = await Read<Snapshot>(response);
        var refs = snapshot.Submissions.Select(x => x.Ref).ToHashSet();
        foreach (var reference in state.Items.Where(x => !x.Value.Data.Manual && (!refs.Contains(x.Key) || state.Source != settings.Url)).Select(x => x.Key).ToArray())
            Erase(state, reference);
        foreach (var item in snapshot.Submissions) Merge(state, item);
        state.Cursor = snapshot.Next;
        state.Source = settings.Url;
        state.LastSync = DateTimeOffset.Now;
        Save(state);
        foreach (var item in snapshot.Submissions)
            using (await Send(settings, HttpMethod.Post, $"submissions/{item.Ref}/ack")) { }
    }

    private sealed record OfferDraft(string Label, string PaymentUrl, long ExpiresAt);
    private sealed record OfferLink(string Path);

    public async Task<string> CreateOfferAsync(string reference, string label, string paymentUrl, DateTimeOffset expires)
    {
        await gate.WaitAsync(stop.Token);
        try
        {
            _ = Folder(reference);
            var settings = ReadSettings() ?? throw new InvalidOperationException("Connexion non configurée.");
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            using var request = Request(settings, HttpMethod.Post, $"submissions/{reference}/offer");
            request.Content = JsonContent.Create(new OfferDraft(label.Trim(), paymentUrl.Trim(), expires.ToUnixTimeSeconds()), options: Json);
            using var response = await http.SendAsync(request, timeout.Token);
            if (response.StatusCode == HttpStatusCode.UnprocessableEntity)
                throw new InvalidOperationException("Vérifiez que le devis est à l’étape Devis envoyé, sa date et le lien de paiement.");
            if (response.StatusCode == HttpStatusCode.Conflict)
                throw new InvalidOperationException("Ce devis est déjà accepté ou clôturé.");
            response.EnsureSuccessStatusCode();
            var link = await Read<OfferLink>(response);
            const string prefix = "/accord-devis?t=";
            if (!link.Path.StartsWith(prefix, StringComparison.Ordinal) || link.Path.Length != prefix.Length + 64 ||
                !link.Path[prefix.Length..].All(Uri.IsHexDigit)) throw new InvalidDataException("Lien d’accord invalide.");
            return settings.Url + link.Path;
        }
        finally { gate.Release(); }
    }

    /// <param name="amount">The amount of the quote sent (kept on this PC only); null keeps the one noted.</param>
    public async Task EditAsync(string reference, string note, StageUpdate? update, DateOnly? expires, DateOnly? deposit, string? projectPath, Conversion? conversion = null, decimal? amount = null)
    {
        await gate.WaitAsync();
        try
        {
            var state = Load();
            var item = state.Items[reference];
            if (update is not null && item.Data.StageVersion != update.ExpectedVersion)
                throw new InvalidOperationException("La fiche a changé. Rouvrez-la avant de modifier l’étape.");
            if (!string.IsNullOrWhiteSpace(note)) item.Journal.Add(new(DateTimeOffset.Now, note.Trim()));
            if (update is not null) item = WithStage(item, update);
            state.Items[reference] = item with { Expires = expires, Deposit = deposit, ProjectPath = projectPath, ToConvert = conversion, Amount = amount ?? item.Amount };
            Save(state);
            Current = state;
        }
        finally { gate.Release(); Changed?.Invoke(); }
    }

    /// <summary>A request entered by hand takes its new stage at once (no site to ask); a site request waits for the site to accept it.</summary>
    private static LocalQuote WithStage(LocalQuote item, StageUpdate update)
    {
        if (item.Data.Manual)
        {
            item.Journal.Add(new(DateTimeOffset.Now, $"Étape : {StageLabel(update.Status)}"));
            return item with { Data = item.Data with { Status = update.Status, NextAction = update.NextAction, NextActionAt = update.NextActionAt,
                LostReason = update.LostReason, StageVersion = item.Data.StageVersion + 1 } };
        }
        item.Journal.Add(new(DateTimeOffset.Now, $"Étape demandée : {StageLabel(update.Status)}"));
        return item with { Pending = new(Guid.NewGuid().ToString(), update), Conflict = null };
    }

    /// <summary>
    /// Takes in the stage changes and notes the phone left in the workshop, oldest first, then deletes them. A change made on a
    /// request that moved since is not applied: it is written in the journal so nothing proposed is lost.
    /// </summary>
    private void ApplyPhoneChanges(State state)
    {
        if (ManualFolder is not { } folder || !Directory.Exists(Path.Combine(folder, "intentions"))) return;
        var changes = new List<(string Path, Core.Workshop.RequestChange Change)>();
        foreach (var path in Directory.EnumerateFiles(Path.Combine(folder, "intentions"), "*.json"))
        {
            try
            {
                if (JsonSerializer.Deserialize<Core.Workshop.RequestChange>(File.ReadAllBytes(path), Core.Workshop.Requests.Json) is { Ref: not null, Note: not null } change)
                    changes.Add((path, change));
            }
            catch (JsonException) { } // half-synced: read at the next pass
        }
        var applied = false;
        foreach (var (path, change) in changes.OrderBy(x => x.Change.At))
        {
            // Deleted on the PC meanwhile: what the phone wrote goes to the request kept for « Annuler », nothing is recreated.
            if (state.Deleted.TryGetValue(change.Ref, out var removed))
            {
                if (change.Note.Length > 0) removed.Item.Journal.Add(new(change.At, $"{change.Note.Trim()} (téléphone, après la suppression)"));
                File.Delete(path);
                applied = true;
                continue;
            }
            // The request itself may not have arrived from the phone yet: the change waits for it.
            if (!state.Items.TryGetValue(change.Ref, out var item)) continue;
            if (change.Note.Length > 0) item.Journal.Add(new(change.At, $"{change.Note.Trim()} (téléphone)"));
            if (change.Status is { } status && Core.Workshop.Requests.Stages.ContainsKey(status))
            {
                if (change.ExpectedVersion == item.Data.StageVersion && item.Pending is null)
                    item = WithStage(item, new(status, change.NextAction ?? "", change.NextActionAt, change.LostReason ?? "", change.ExpectedVersion));
                else
                    item.Journal.Add(new(change.At, $"Étape « {StageLabel(status)} » proposée depuis le téléphone, non appliquée : la demande avait changé entre-temps."));
            }
            state.Items[change.Ref] = item;
            File.Delete(path);
            applied = true;
        }
        if (applied) Save(state);
    }

    public string Folder(string reference)
    {
        if (reference.Length == 0 || !reference.All(c => char.IsAsciiLetterOrDigit(c) || c == '-'))
            throw new InvalidDataException("Référence invalide.");
        return Path.Combine(root, "Demandes", reference);
    }

    public async Task<string> DownloadAsync(string reference)
    {
        await gate.WaitAsync();
        try
        {
            var item = Load().Items[reference];
            var settings = ReadSettings() ?? throw new InvalidOperationException("Connexion non configurée.");
            return await Download(item, settings);
        }
        finally { gate.Release(); }
    }

    private async Task<string> Download(LocalQuote item, Settings settings)
    {
        var folder = Folder(item.Data.Ref);
        Directory.CreateDirectory(folder);
        foreach (var file in item.Data.Files)
        {
            if (file.Id.Length != 48 || !file.Id.All(Uri.IsHexDigit)) throw new InvalidDataException("Identifiant de fichier invalide.");
            var safeName = string.Concat(Path.GetFileName(file.Name).Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).TrimEnd('.', ' ');
            var target = Path.Combine(folder, $"{file.Id[..12]}-{safeName}");
            if (await Valid(target, file)) continue;
            var partial = target + ".part";
            var offset = File.Exists(partial) && file.Sha256.Length == 64 ? new FileInfo(partial).Length : 0;
            if (offset >= file.Size)
            {
                if (await Valid(partial, file)) { File.Move(partial, target, true); continue; }
                offset = 0;
            }
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
            timeout.CancelAfter(TimeSpan.FromMinutes(15));
            using var request = Request(settings, HttpMethod.Get, $"submissions/{item.Data.Ref}/files/{file.Id}");
            if (offset > 0)
            {
                request.Headers.Range = new(offset, null);
                request.Headers.IfRange = new(new EntityTagHeaderValue($"\"{file.Sha256}\""));
            }
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            response.EnsureSuccessStatusCode();
            bool append = response.StatusCode == HttpStatusCode.PartialContent;
            if (append && response.Content.Headers.ContentRange?.From != offset) throw new InvalidDataException("Plage de fichier incorrecte.");
            await using (var output = new FileStream(partial, append ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None))
                await response.Content.CopyToAsync(output, timeout.Token);
            var verified = file.Sha256.Length == 0 && response.Headers.ETag is { } etag
                ? file with { Sha256 = etag.Tag.Trim('"') } : file;
            if (!await Valid(partial, verified))
            {
                File.Delete(partial);
                throw new InvalidDataException($"Le fichier {file.Name} ne correspond pas à son empreinte.");
            }
            File.Move(partial, target, true);
        }
        return folder;
    }

    private static async Task<bool> Valid(string path, QuoteFile file)
    {
        if (!File.Exists(path) || new FileInfo(path).Length != file.Size || file.Sha256.Length != 64) return false;
        await using var stream = File.OpenRead(path);
        return Convert.ToHexString(await SHA256.HashDataAsync(stream)).Equals(file.Sha256, StringComparison.OrdinalIgnoreCase);
    }

    private static void Merge(State state, Quote quote)
    {
        // Deleted here: the site still has it, the workshop no longer takes it in.
        if (state.Deleted.ContainsKey(quote.Ref)) return;
        if (state.Items.TryGetValue(quote.Ref, out var item))
        {
            if (item.Data.StageVersion != quote.StageVersion)
                item.Journal.Add(new(DateTimeOffset.Now, $"Étape synchronisée : {quote.Status}"));
            state.Items[quote.Ref] = item with { Data = quote };
        }
        else state.Items[quote.Ref] = new(quote, [new(DateTimeOffset.FromUnixTimeSeconds(quote.CreatedAt), "Demande reçue")]);
    }

    private void Erase(State state, string reference)
    {
        var path = Folder(reference);
        if (Directory.Exists(path)) Directory.Delete(path, true);
        state.Items.Remove(reference);
        state.Mail.RemoveAll(mail => mail.Ref == reference || mail.SuggestedRef == reference);
    }

    private static string StageLabel(string status) => Core.Workshop.Requests.MoveLabel(status);

    /// <summary>The stages at which the request has its project in the workshop: created from À chiffrer on, kept after.</summary>
    public static bool HasProjectStage(string status) => status is "a_chiffrer" or "devis_envoye" or "gagne";

    /// <summary>
    /// Every request has a copy in the workshop (one file each) so Nextcloud brings it to the phone. Those entered by hand live
    /// there; the site's are only mirrored, their reference staying the PC's private state.
    /// </summary>
    private string? ManualFolder => workspace is null ? null : Path.Combine(workspace, ".ms3dprint-manager", "demandes");

    private State Load()
    {
        var state = File.Exists(StatePath)
            ? JsonSerializer.Deserialize<State>(unprotect(File.ReadAllBytes(StatePath)), Json) ?? new()
            : new();
        if (ManualFolder is { } folder && Directory.Exists(folder))
            foreach (var path in Directory.EnumerateFiles(folder, "D-*.json"))
            {
                LocalQuote? item;
                // An unreadable file (half-synced, edited by hand) is left untouched on disk rather than blocking every request.
                try { item = JsonSerializer.Deserialize<LocalQuote>(File.ReadAllBytes(path), Json); }
                catch (JsonException) { continue; }
                if (item?.Data is { Manual: true } data && Path.GetFileNameWithoutExtension(path) == data.Ref && !state.Items.ContainsKey(data.Ref) && !state.Deleted.ContainsKey(data.Ref))
                    state.Items[data.Ref] = item with { Journal = item.Journal ?? [] };
            }
        return state;
    }

    private void Save(State state)
    {
        var own = state with { Items = state.Items.Where(x => !x.Value.Data.Manual).ToDictionary() };
        Write(StatePath, protect(JsonSerializer.SerializeToUtf8Bytes(own, Json)));
        if (ManualFolder is not { } folder) return;
        // Copies of site requests erased since (the site deleted them) go too; requests entered by hand are never deleted here.
        if (Directory.Exists(folder))
            foreach (var path in Directory.EnumerateFiles(folder, "*.json"))
                if (!Path.GetFileName(path).StartsWith("D-", StringComparison.Ordinal) && !state.Items.ContainsKey(Path.GetFileNameWithoutExtension(path)))
                    File.Delete(path);
        foreach (var item in state.Items.Values)
        {
            // The reference becomes a file name: a strange one from the site is not mirrored rather than blocking the save.
            if (!Core.Workshop.Requests.ValidReference(item.Data.Ref)) { if (item.Data.Manual) throw new InvalidDataException("Référence invalide."); continue; }
            var path = Path.Combine(folder, item.Data.Ref + ".json");
            var bytes = JsonSerializer.SerializeToUtf8Bytes(item with { Pending = null, Conflict = null }, Json);
            // Unchanged requests are not rewritten, so Nextcloud only uploads what moved.
            if (!File.Exists(path) || !File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes)) Write(path, bytes);
        }
    }

    private static void Write(string path, byte[] bytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path + ".tmp", bytes);
        File.Move(path + ".tmp", path, true);
    }

    private async Task<HttpResponseMessage> Send(Settings settings, HttpMethod method, string path, Pending? pending = null)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        using var request = Request(settings, method, path);
        if (pending is not null)
        {
            request.Headers.Add("Idempotency-Key", pending.Key);
            request.Content = JsonContent.Create(pending.Update, options: Json);
        }
        return await http.SendAsync(request, deadline.Token);
    }

    private static HttpRequestMessage Request(Settings settings, HttpMethod method, string path)
    {
        var request = new HttpRequestMessage(method, $"{settings.Url}/api/manager/v1/{path}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.Token);
        return request;
    }

    private static async Task<T> Read<T>(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<T>(Json) ?? throw new InvalidDataException("Réponse du site vide.");

    public void Dispose()
    {
        stop.Cancel();
        http.Dispose();
    }
}
