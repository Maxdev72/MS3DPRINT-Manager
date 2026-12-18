using System.Collections.Concurrent;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Net.Smtp;
using MailKit.Search;
using MailKit.Security;
using MimeKit;

namespace MS3DPRINT.Manager.Services;

/// <summary>
/// The workshop's mailboxes (IONOS, Gmail) read and answered from Manager, shown as conversations with each correspondent.
/// The servers stay the reference: what is read, archived or deleted here is done there too. The copy kept on the PC
/// (headers, text, names of attachments) is encrypted for the Windows user and never goes into the workshop folder.
/// </summary>
public sealed partial class MailCenter(string directory, Func<byte[], byte[]> protect, Func<byte[], byte[]> unprotect) : IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    // shortcut: an HTML body over 200 Ko is shown as text only (huge newsletters), raise HtmlLimit if real mails need it.
    private const int FirstDays = 90, BatchSize = 200, TextLimit = 20_000, KeptDays = 365, HtmlLimit = 200_000;
    private readonly SemaphoreSlim gate = new(1);
    private readonly CancellationTokenSource stop = new();
    // Replaced whole, never changed in place: the pages read it while a box is added or removed.
    private volatile List<Account> accounts = [];
    private readonly Dictionary<string, Box> boxes = [];
    private bool loaded;
    // The copy is read once, on a background thread at start-up: a page asking meanwhile waits for it instead of reading half of it.
    private volatile bool ready;
    private readonly Lock loading = new();
    // What the pages read: replaced whole after each change, never modified while a sync runs on another thread.
    private volatile Snapshot view = new([], [], []);
    private sealed record Snapshot(Message[] Messages, Dictionary<string, DateTimeOffset> Closed, (string Account, string Id, string Label)[] Folders)
    {
        /// <summary>The conversations already grouped from this copy, by folder and box: a page renders them many times.</summary>
        public ConcurrentDictionary<(string Folder, string? Account), IReadOnlyList<Conversation>> Grouped { get; } = new();
    }

    public sealed record Account(string Id, string Kind, string Address, string Password);
    public sealed record Attachment(string Name, long Size);
    public sealed record Message(string Key, string AccountId, string Folder, uint Uid, string MessageId, string FromAddress, string FromName,
        string[] To, string Subject, string Text, DateTimeOffset At, bool Seen, Attachment[] Attachments, string[] References, bool Automated = false,
        string? Html = null, string[]? Cc = null);
    /// <summary>Where a folder of the server stands in the copy: its numbering, the last message taken, its path and its name for the list.</summary>
    public sealed class Cursor
    {
        public uint Validity { get; set; }
        public uint Last { get; set; }
        /// <summary>The lowest message asked for with « plus anciens » (0: none): from it up, the folder is kept whatever its age.</summary>
        public uint Floor { get; set; }
        public string Path { get; set; } = "";
        public string Label { get; set; } = "";
    }
    public sealed class Box
    {
        /// <summary>Folder (inbox, sent, drafts, junk, archive, dir:path) → its cursor. The four fields below are the format before 1.8.3, read once.</summary>
        public Dictionary<string, Cursor> Folders { get; set; } = [];
        public uint InboxValidity { get; set; }
        public uint InboxLast { get; set; }
        public uint SentValidity { get; set; }
        public uint SentLast { get; set; }
        public List<Message> Messages { get; set; } = [];
        /// <summary>Message-ID of an archived or deleted conversation (or, before 1.8.3, the correspondent's address) → when: older messages no longer show it.</summary>
        public Dictionary<string, DateTimeOffset> Closed { get; set; } = [];
    }
    /// <summary>One subject with one correspondent: the messages linked by their replies, or by the same subject.</summary>
    public sealed record Conversation(string Id, string Address, string Name, IReadOnlyList<Message> Messages)
    {
        public Message Last => Messages[^1];
        public int Unread => Messages.Count(m => IsReceived(m) && !m.Seen);
        /// <summary>Only newsletters and automatic notices, never answered: shown under « Autres ».</summary>
        public bool Automated => Messages.All(m => IsReceived(m) && m.Automated);
        public string Subject => Messages.LastOrDefault(m => m.Subject.Length > 0)?.Subject ?? "";
    }
    /// <summary>A message someone wrote to us (inbox, spam, archives, a folder), not one of ours (sent, drafts).</summary>
    public static bool IsReceived(Message m) => m.Folder is not ("sent" or "drafts");
    /// <summary>A ready-made message: its text is HTML with {variables}; its subject serves a new message.</summary>
    public sealed record Template(string Name, string Text, string Subject = "");
    /// <summary>The signature added to each message sent from Discussions, the models of reply and the review page they can name.</summary>
    public sealed record Writing(string Signature, string ReviewLink, Template[] Templates);
    public static readonly Writing DefaultWriting = new("Maxime\nMS3DPRINT · impression 3D\nms3dprint.fr", "", [
        new("Relance du devis", "Bonjour {prenom},\n\nAvez-vous pu consulter le devis ? Je reste disponible pour toute question ou pour l’ajuster."),
        new("Commande prête", "Bonjour {prenom},\n\nVotre commande est prête. Dites-moi quand vous souhaitez la récupérer ou si je vous l’envoie."),
        new("Demande d’avis", "Bonjour {prenom},\n\nMerci encore pour votre confiance. Si vous êtes satisfait, un avis m’aiderait beaucoup : {lien_avis}\n\nBonne journée"),
    ]);
    private sealed record Server(string Imap, string Smtp, bool KeepsSentCopy, string Label);

    public static readonly IReadOnlyDictionary<string, string> Kinds = new Dictionary<string, string> { ["ionos"] = "IONOS", ["gmail"] = "Gmail" };
    private static Server ServerOf(string kind) => kind switch
    {
        "ionos" => new("imap.ionos.fr", "smtp.ionos.fr", false, "IONOS"),
        "gmail" => new("imap.gmail.com", "smtp.gmail.com", true, "Gmail"),
        _ => throw new ArgumentException("Type de boîte inconnu.")
    };

    /// <summary>New messages received since the last pass (never at the first pass of a box), for the alerts.</summary>
    public event Action<IReadOnlyList<Message>>? Arrived;
    public string? Error { get; private set; }
    /// <summary>The last sync's failure of each box (account id → reason), shown beside the box.</summary>
    public IReadOnlyDictionary<string, string> BoxErrors { get; private set; } = new Dictionary<string, string>();
    public DateTimeOffset? LastSync { get; private set; }
    public event Action? Changed;
    /// <summary>A message has left: its recipients (to and cc) and its body.</summary>
    public event Action<string[], string>? Sent;
    public IReadOnlyList<Account> Accounts { get { EnsureLoaded(); return accounts; } }
    private string AccountsPath => Path.Combine(directory, "comptes");
    private string BoxPath(string id) => Path.Combine(directory, id + ".boite");
    private string WritingPath => Path.Combine(directory, "redaction");

    public Writing ReadWriting()
    {
        Writing writing;
        try { writing = File.Exists(WritingPath) ? JsonSerializer.Deserialize<Writing>(unprotect(File.ReadAllBytes(WritingPath)), Json) ?? DefaultWriting : DefaultWriting; }
        catch (Exception ex) when (ex is IOException or JsonException or CryptographicException or UnauthorizedAccessException) { writing = DefaultWriting; }
        // Signature and models are HTML; ones typed as text before (1.8.4, 1.8.8) keep their lines. A signature's HTML code
        // typed into the former formatted editor came back escaped (&lt;table…): it is code again.
        var signature = writing.Signature.Trim();
        if (PlainText(signature).TrimStart().StartsWith('<') && signature.Contains("&lt;")) signature = PlainText(signature).Trim();
        return writing with
        {
            Signature = signature.Contains('<') ? signature : TextToHtml(signature),
            Templates = [.. (writing.Templates ?? []).Select(t => t.Text.Contains('<') ? t : t with { Text = TextToHtml(t.Text.Trim()) })]
        };
    }

    public void SaveWriting(Writing writing)
    {
        Directory.CreateDirectory(directory);
        Write(WritingPath, protect(JsonSerializer.SerializeToUtf8Bytes(writing, Json)));
    }

    /// <summary>The box that answers the requests: the professional IONOS one when there is one.</summary>
    public Account? ProAccount => Accounts.FirstOrDefault(a => a.Kind == "ionos") ?? Accounts.FirstOrDefault();

    /// <summary>The messages received or sent and kept (drafts, spam and bin left out), all boxes: those a request can be joined to.</summary>
    public IReadOnlyList<Message> Kept() { EnsureLoaded(); return [.. view.Messages.Where(m => m.Folder is not ("drafts" or "junk" or "trash"))]; }

    /// <summary>The conversation, in any kept folder, that holds a message (by its Message-ID or key).</summary>
    public (string Folder, Conversation Conversation)? Find(string id)
    {
        foreach (var folder in new[] { "inbox" }.Concat(Folders().Select(f => f.Id).Where(f => f is not ("drafts" or "junk" or "trash"))))
            if (Conversations(folder).FirstOrDefault(c => c.Messages.Any(m => m.MessageId == id || m.Key == id)) is { } found) return (folder, found);
        return null;
    }

    /// <summary>The text followed by the signature set in Paramètres (« -- » line, as mail programs expect).</summary>
    /// <summary>A text as HTML, its lines kept.</summary>
    public static string TextToHtml(string text) => WebUtility.HtmlEncode(text.Replace("\r\n", "\n")).Replace("\n", "<br>");

    /// <summary>Unread messages of the main conversations (newsletters left aside), for the menu, the home page and the page Email alike.</summary>
    public int Unread => Conversations().Where(IsMain).Sum(c => c.Unread);

    /// <summary>The addresses of the clients and requests, read again before each pass (set once at start).</summary>
    public Func<IEnumerable<string>>? KnownAddresses { get; set; }
    private IReadOnlySet<string> known = new HashSet<string>();

    /// <summary>A main conversation: someone wrote it by hand, or an automatic mail from a client or a request.</summary>
    public bool IsMain(Conversation c) => !c.Automated || known.Contains(c.Address);

    internal void RefreshKnown()
    {
        if (KnownAddresses is null) return;
        try { known = KnownAddresses().Select(a => a.Trim()).Where(a => a.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase); }
        // Never in the way of the relève: the last list stays, the error is logged.
        catch (Exception ex) { Desktop.ErrorLog.Write(ex); }
    }

    private void Publish() => view = new([.. boxes.Values.SelectMany(b => b.Messages)],
        boxes.Values.SelectMany(b => b.Closed).GroupBy(c => c.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Max(c => c.Value), StringComparer.OrdinalIgnoreCase),
        [.. boxes.SelectMany(b => b.Value.Folders.Select(f => (b.Key, f.Key, f.Value.Label)))]);

    private void EnsureLoaded()
    {
        if (ready) return;
        lock (loading)
        {
            if (loaded) return;
            loaded = true;
            try { Load(); } finally { ready = true; }
        }
    }

    private void Load()
    {
        try
        {
            if (File.Exists(AccountsPath)) accounts = JsonSerializer.Deserialize<List<Account>>(unprotect(File.ReadAllBytes(AccountsPath)), Json) ?? [];
            foreach (var account in accounts)
            {
                var box = boxes[account.Id] = File.Exists(BoxPath(account.Id))
                    ? JsonSerializer.Deserialize<Box>(Unpack(unprotect(File.ReadAllBytes(BoxPath(account.Id)))), Json) ?? new() : new();
                if (box.InboxValidity != 0) box.Folders.TryAdd("inbox", new() { Validity = box.InboxValidity, Last = box.InboxLast });
                if (box.SentValidity != 0) box.Folders.TryAdd("sent", new() { Validity = box.SentValidity, Last = box.SentLast });
                box.InboxValidity = box.SentValidity = 0;
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or CryptographicException or UnauthorizedAccessException)
        {
            Error = "La copie locale de la messagerie est illisible : synchronisez de nouveau.";
        }
        Publish();
    }

    /// <summary>The IONOS box set up for the requests comes along the first time, so nothing has to be typed again.</summary>
    public void Adopt(string kind, string address, string password)
    {
        EnsureLoaded();
        if (File.Exists(AccountsPath) || accounts.Any(a => a.Address.Equals(address, StringComparison.OrdinalIgnoreCase))) return;
        accounts = [.. accounts, new(Guid.NewGuid().ToString("N"), kind, address, password)];
        boxes[accounts[^1].Id] = new();
        SaveAccounts();
        Publish();
    }

    /// <summary>Checks the address and password on both servers before keeping them; a known address gets its new password.</summary>
    public async Task<Account> AddAccountAsync(string kind, string address, string password)
    {
        var server = ServerOf(kind);
        address = MailboxAddress.Parse(address.Trim()).Address;
        password = kind == "gmail" ? password.Replace(" ", "") : password; // Google shows app passwords in groups of four
        if (password.Length == 0) throw new ArgumentException("Indiquez le mot de passe.");
        using var timeout = Deadline();
        using (var imap = new ImapClient()) await Connect(imap, server, address, password, timeout.Token);
        using (var smtp = new SmtpClient()) await Connect(smtp, server, address, password, timeout.Token);
        await gate.WaitAsync(stop.Token);
        try
        {
            EnsureLoaded();
            var known = accounts.FindIndex(a => a.Address.Equals(address, StringComparison.OrdinalIgnoreCase));
            var account = new Account(known >= 0 ? accounts[known].Id : Guid.NewGuid().ToString("N"), kind, address, password);
            if (known >= 0) accounts = [.. accounts.Select((a, i) => i == known ? account : a)];
            else { accounts = [.. accounts, account]; boxes[account.Id] = new(); }
            SaveAccounts();
            Error = null;
            if (wake.CurrentCount == 0) wake.Release(); // its watch starts at once
            return account;
        }
        finally { Publish(); gate.Release(); Changed?.Invoke(); }
    }

    /// <summary>Forgets the box on this PC only (password and copy); nothing changes on the server.</summary>
    public async Task RemoveAccountAsync(string id)
    {
        await gate.WaitAsync(stop.Token);
        try
        {
            EnsureLoaded();
            accounts = [.. accounts.Where(a => a.Id != id)];
            boxes.Remove(id);
            SaveAccounts();
            if (File.Exists(BoxPath(id))) File.Delete(BoxPath(id));
        }
        finally { Publish(); gate.Release(); Changed?.Invoke(); }
    }

    /// <summary>The conversations of a folder (of one box, or all): « inbox » shows the inbox with what we sent; another folder shows its own messages.</summary>
    public IReadOnlyList<Conversation> Conversations(string folder = "inbox", string? accountId = null)
    {
        EnsureLoaded();
        var snapshot = view;
        return snapshot.Grouped.GetOrAdd((folder, accountId), _ => Grouped(snapshot, folder, accountId));
    }

    private IReadOnlyList<Conversation> Grouped(Snapshot snapshot, string folder, string? accountId)
    {
        var own = accounts.Select(a => a.Address).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var (messages, closed) = (snapshot.Messages, snapshot.Closed);
        var inbox = folder == "inbox";
        bool Open(Conversation c) => !c.Messages.Select(m => m.MessageId).Append(c.Id).Append(c.Address)
            .Any(k => closed.TryGetValue(k, out var at) && c.Last.At <= at);
        return Group(messages.Where(m => (accountId is null || m.AccountId == accountId) && (inbox ? m.Folder is "inbox" or "sent" : m.Folder == folder)), own)
            .Where(c => !inbox || Open(c))
            .OrderByDescending(c => c.Last.At).ToArray();
    }

    /// <summary>The other folders of the boxes (spam, archives, drafts, the folders of filters), for the folder list of Discussions.</summary>
    public IReadOnlyList<(string Id, string Label, int Unread)> Folders(string? accountId = null)
    {
        EnsureLoaded();
        var snapshot = view;
        var messages = snapshot.Messages.Where(m => accountId is null || m.AccountId == accountId).ToArray();
        var order = new[] { "drafts", "archive", "junk", "trash" };
        return [.. snapshot.Folders.Where(f => (accountId is null || f.Account == accountId) && f.Id is not ("inbox" or "sent"))
            .GroupBy(f => f.Id).Select(g => (g.Key, g.First().Label, messages.Count(m => m.Folder == g.Key && IsReceived(m) && !m.Seen)))
            .OrderBy(f => f.Key == "trash" ? 99 : Array.IndexOf(order, f.Key) is var i and >= 0 ? i : 9).ThenBy(f => f.Label, StringComparer.CurrentCultureIgnoreCase)];
    }

    /// <summary>
    /// One conversation per subject, like a mail program: the messages linked by their replies (References, In-Reply-To),
    /// and those with the same subject and the same correspondent. A message is shown once even if both boxes have it.
    /// </summary>
    public static IReadOnlyList<Conversation> Group(IEnumerable<Message> messages, IReadOnlySet<string> own)
    {
        string? Other(Message m) => IsReceived(m) && !own.Contains(m.FromAddress) ? m.FromAddress
            : m.To.FirstOrDefault(t => !own.Contains(t))
            // Between our own boxes only (site form from contact@ to contact@, a forward, a note to self): kept, with its sender.
            ?? (m.FromAddress.Length > 0 ? m.FromAddress : m.To.FirstOrDefault());
        var list = messages.Where(m => Other(m) is { Length: > 0 })
            .GroupBy(m => m.MessageId.Length > 0 ? m.MessageId : m.Key).Select(d => d.OrderBy(m => m.Uid == 0).First()).ToArray();
        var parent = new Dictionary<string, string>();
        string Find(string x)
        {
            while (parent.TryGetValue(x, out var p) && p != x) x = parent[x] = parent.GetValueOrDefault(p, p);
            return x;
        }
        void Join(string a, string b) { a = Find(a); b = Find(b); if (a != b) parent[a] = b; }
        foreach (var m in list)
        {
            parent.TryAdd("k:" + m.Key, "k:" + m.Key);
            if (m.MessageId.Length > 0) Join("k:" + m.Key, "id:" + m.MessageId);
            foreach (var reference in m.References) Join("k:" + m.Key, "id:" + reference);
            if (Topic(m.Subject) is { Length: > 0 } topic) Join("k:" + m.Key, "s:" + Other(m)!.ToLowerInvariant() + "|" + topic);
        }
        return list.GroupBy(m => Find("k:" + m.Key)).Select(g =>
        {
            var thread = g.OrderBy(m => m.At).ToArray();
            var with = thread.LastOrDefault(m => IsReceived(m) && !own.Contains(m.FromAddress)) ?? thread[^1];
            var address = Other(with)!.ToLowerInvariant();
            var name = thread.LastOrDefault(m => IsReceived(m) && m.FromName.Length > 0 && m.FromAddress.Equals(address, StringComparison.OrdinalIgnoreCase))?.FromName ?? address;
            // The first message of the thread, as its replies name it: stays the same when part of it is archived.
            var id = thread.FirstOrDefault(m => m.References.Length > 0)?.References[0] ?? (thread[0].MessageId.Length > 0 ? thread[0].MessageId : thread[0].Key);
            return new Conversation(id, address, name, thread);
        }).ToArray();
    }

    /// <summary>The subject without « Re: », « Tr: », « Fwd: »… and in lower case, to put replies with their message.</summary>
    public static string Topic(string subject) => ReplyPrefix().Replace(subject, "").Trim().ToLowerInvariant();
    [GeneratedRegex(@"^(\s*(re|tr|fw|fwd|réf|ref|aw|wg|sv|antw)\s*(\[\d+\]|\(\d+\))?\s*:\s*)+", RegexOptions.IgnoreCase)]
    private static partial Regex ReplyPrefix();

    public async Task RunAsync()
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                Watch();
                RefreshKnown();
                await SyncAsync();
                // A pass every three minutes, or at once when a box announces a new message.
                await wake.WaitAsync(TimeSpan.FromMinutes(Error is null ? 3 : 10), stop.Token);
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                // An unexpected error must not end the relève for the rest of the day: said, logged, tried again.
                Desktop.ErrorLog.Write(ex);
                Error = "La relève s’est interrompue sur une erreur imprévue : " + ex.Message;
                Changed?.Invoke();
                try { await Task.Delay(TimeSpan.FromMinutes(1), stop.Token); } catch (OperationCanceledException) { break; }
            }
        }
    }

    private readonly SemaphoreSlim wake = new(0);
    private readonly Dictionary<Account, CancellationTokenSource> watchers = [];

    /// <summary>One open connection per box, waiting for the server to announce a new message (IMAP IDLE); a box removed or changed gets a new one.</summary>
    private void Watch()
    {
        EnsureLoaded();
        var current = accounts.ToArray();
        foreach (var (account, cancel) in watchers.Where(w => !current.Contains(w.Key)).ToArray())
        {
            cancel.Cancel();
            watchers.Remove(account);
        }
        foreach (var account in current.Where(a => !watchers.ContainsKey(a)))
        {
            var cancel = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
            watchers[account] = cancel;
            _ = Task.Run(() => WatchAsync(account, cancel.Token));
        }
    }

    private async Task WatchAsync(Account account, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                using var imap = new ImapClient();
                await Connect(imap, ServerOf(account.Kind), account.Address, account.Password, token);
                if (!imap.Capabilities.HasFlag(ImapCapabilities.Idle)) return; // the passes every three minutes do the work
                await imap.Inbox.OpenAsync(FolderAccess.ReadOnly, token);
                while (!token.IsCancellationRequested)
                {
                    // Servers drop an idle connection after about half an hour: it is renewed every nine minutes.
                    using var done = new CancellationTokenSource(TimeSpan.FromMinutes(9));
                    var announced = false;
                    void Arrival(object? sender, EventArgs e) { announced = true; done.Cancel(); }
                    imap.Inbox.CountChanged += Arrival;
                    try { await imap.IdleAsync(done.Token, token); }
                    finally { imap.Inbox.CountChanged -= Arrival; }
                    if (announced && wake.CurrentCount == 0) wake.Release();
                }
            }
            catch (Exception ex) when (IsMailFailure(ex) && !token.IsCancellationRequested)
            {
                // Network lost or password refused: the passes report it; try again a little later.
                try { await Task.Delay(TimeSpan.FromMinutes(2), token); } catch (OperationCanceledException) { return; }
            }
            catch (OperationCanceledException) { return; }
        }
    }

    public async Task SyncAsync()
    {
        await gate.WaitAsync(stop.Token);
        var problems = new List<string>();
        var boxErrors = new Dictionary<string, string>();
        var arrived = new List<Message>();
        try
        {
            EnsureLoaded();
            foreach (var account in accounts.ToArray())
            {
                try
                {
                    using var timeout = Deadline(TimeSpan.FromMinutes(3));
                    using var imap = new ImapClient();
                    await Connect(imap, ServerOf(account.Kind), account.Address, account.Password, timeout.Token);
                    var box = boxes[account.Id];
                    // The copy is rewritten only when the pass changed it: it holds a year of messages.
                    var changed = await SyncFolder(account, box, imap.Inbox, "inbox", timeout.Token, arrived);
                    changed |= await SyncFolder(account, box, SentFolder(imap), "sent", timeout.Token, arrived);
                    var others = await OtherFolders(imap, account.Kind, timeout.Token);
                    foreach (var (id, folder, label) in others)
                    {
                        changed |= box.Folders.TryAdd(id, new());
                        changed |= box.Folders[id].Path != folder.FullName || box.Folders[id].Label != label;
                        (box.Folders[id].Path, box.Folders[id].Label) = (folder.FullName, label);
                        try { changed |= await SyncFolder(account, box, folder, id, timeout.Token, arrived); }
                        catch (Exception ex) when (ex is FolderNotFoundException or CommandException) { } // a folder removed meanwhile: the next pass forgets it
                    }
                    // A folder deleted or renamed on the server leaves the copy.
                    foreach (var gone in box.Folders.Keys.Where(k => k is not ("inbox" or "sent") && others.All(o => o.Id != k)).ToArray())
                    {
                        box.Folders.Remove(gone);
                        box.Messages.RemoveAll(m => m.Folder == gone);
                        changed = true;
                    }
                    changed |= Prune(box, DateTimeOffset.Now);
                    if (changed) SaveBox(account.Id);
                }
                catch (Exception ex) when (IsMailFailure(ex))
                {
                    problems.Add($"{ServerOf(account.Kind).Label} ({account.Address}) : {Describe(ex)}");
                    boxErrors[account.Id] = Describe(ex);
                }
            }
            Error = problems.Count == 0 ? null : string.Join(" · ", problems);
            BoxErrors = boxErrors;
            LastSync = DateTimeOffset.Now;
        }
        finally { Publish(); gate.Release(); Changed?.Invoke(); }
        if (arrived.Count > 0) Arrived?.Invoke(arrived);
    }

    /// <summary>The copy keeps a year: older messages stay on the server, the next passes never fetch them again.</summary>
    /// <returns>Whether anything was removed.</returns>
    public static bool Prune(Box box, DateTimeOffset now)
    {
        var removed = box.Messages.RemoveAll(m => m.At < now.AddDays(-KeptDays)
            && !(m.Uid != 0 && box.Folders.TryGetValue(m.Folder, out var cursor) && cursor.Floor != 0 && m.Uid >= cursor.Floor)) > 0;
        foreach (var old in box.Closed.Where(c => c.Value < now.AddDays(-KeptDays)).Select(c => c.Key).ToArray()) removed |= box.Closed.Remove(old);
        return removed;
    }

    /// <summary>
    /// The messages before the oldest of the copy, BatchSize at most per folder and box, fetched from the server and kept from then on.
    /// « inbox » brings the sent messages of the same time too, as it shows them. Returns how many came; 0: nothing older on the server.
    /// </summary>
    public async Task<int> LoadOlderAsync(string folder, string? accountId = null)
    {
        await gate.WaitAsync(stop.Token);
        var count = 0;
        try
        {
            EnsureLoaded();
            foreach (var account in accounts.Where(a => accountId is null || a.Id == accountId).ToArray())
            {
                var box = boxes[account.Id];
                using var timeout = Deadline(TimeSpan.FromMinutes(3));
                using var imap = new ImapClient();
                await Connect(imap, ServerOf(account.Kind), account.Address, account.Password, timeout.Token);
                foreach (var name in folder == "inbox" ? new[] { "inbox", "sent" } : new[] { folder })
                {
                    // A folder never synced yet: the next pass brings it first.
                    if (!box.Folders.TryGetValue(name, out var cursor) || cursor.Last == 0) continue;
                    var server = FolderOf(imap, box, name);
                    await server.OpenAsync(FolderAccess.ReadOnly, timeout.Token);
                    if (server.UidValidity != cursor.Validity) continue;
                    // UIDs grow with arrival: older is below the lowest one kept.
                    var lowest = box.Messages.Where(m => m.Folder == name && m.Uid != 0).Select(m => m.Uid).DefaultIfEmpty(cursor.Last + 1).Min();
                    if (lowest <= 1) continue;
                    var older = (await server.SearchAsync(SearchQuery.Uids(new UniqueIdRange(UniqueId.MinValue, new UniqueId(lowest - 1))), timeout.Token))
                        .OrderByDescending(u => u.Id).Take(BatchSize).OrderBy(u => u.Id).ToList();
                    if (older.Count == 0) continue;
                    count += (await FetchBatch(account, box, server, name, older, timeout.Token)).Count;
                    cursor.Floor = older[0].Id;
                }
                SaveBox(account.Id);
            }
        }
        finally { Publish(); gate.Release(); Changed?.Invoke(); }
        return count;
    }

    /// <returns>Whether the copy changed (messages added, removed or read, cursor moved).</returns>
    private async Task<bool> SyncFolder(Account account, Box box, IMailFolder folder, string name, CancellationToken token, List<Message> arrived)
    {
        await folder.OpenAsync(FolderAccess.ReadOnly, token);
        var changed = false;
        if (!box.Folders.TryGetValue(name, out var cursor)) box.Folders[name] = cursor = new();
        if (cursor.Validity != folder.UidValidity)
        {
            box.Messages.RemoveAll(m => m.Folder == name && m.Uid != 0);
            (cursor.Validity, cursor.Last, cursor.Floor) = (folder.UidValidity, 0, 0);
            changed = true;
        }
        var last = cursor.Last;

        // What is still on the server, and whether it was read: messages archived or deleted elsewhere leave the copy.
        var known = box.Messages.Where(m => m.Folder == name && m.Uid != 0).ToList();
        if (known.Count > 0)
        {
            var present = (await folder.FetchAsync(new UniqueIdRange(new UniqueId(known.Min(m => m.Uid)), new UniqueId(last)),
                MessageSummaryItems.UniqueId | MessageSummaryItems.Flags, token)).ToDictionary(s => s.UniqueId.Id);
            changed |= box.Messages.RemoveAll(m => m.Folder == name && m.Uid != 0 && !present.ContainsKey(m.Uid)) > 0;
            for (var i = 0; i < box.Messages.Count; i++)
                if (box.Messages[i] is { Uid: not 0 } m && m.Folder == name && present.TryGetValue(m.Uid, out var s)
                    && (s.Flags?.HasFlag(MessageFlags.Seen) ?? m.Seen) != m.Seen)
                {
                    box.Messages[i] = m with { Seen = !m.Seen };
                    changed = true;
                }
        }

        SearchQuery scope = SearchQuery.Uids(new UniqueIdRange(new UniqueId(last + 1), UniqueId.MaxValue));
        if (last == 0) scope = scope.And(SearchQuery.DeliveredAfter(DateTime.UtcNow.AddDays(-FirstDays)));
        var pending = (await folder.SearchAsync(scope, token)).Where(u => u.Id > last).OrderBy(u => u.Id).ToList();
        // Oldest first, a few batches a pass: a large first backlog comes over the next passes without a gap.
        for (var start = 0; start < pending.Count && start < BatchSize * 5; start += BatchSize)
        {
            var uids = pending.Skip(start).Take(BatchSize).ToList();
            var added = await FetchBatch(account, box, folder, name, uids, token);
            // The first pass of a box brings its backlog: no alert for it.
            if (last != 0) arrived.AddRange(added.Where(m => m.Folder == "inbox" && !m.Seen));
            cursor.Last = uids[^1].Id;
            changed = true;
        }
        return changed;
    }

    private async Task<List<Message>> FetchBatch(Account account, Box box, IMailFolder folder, string name, IList<UniqueId> uids, CancellationToken token)
    {
        var received = name is not ("sent" or "drafts");
        var added = new List<Message>();
        var summaries = await folder.FetchAsync(uids, new FetchRequest(MessageSummaryItems.UniqueId | MessageSummaryItems.Envelope | MessageSummaryItems.Flags
            | MessageSummaryItems.References | MessageSummaryItems.BodyStructure, BulkHeaders), token);
        foreach (var summary in summaries.OrderBy(s => s.UniqueId.Id))
        {
            var envelope = summary.Envelope ?? new Envelope();
            var from = envelope.From.Mailboxes.FirstOrDefault();
            // Only the text parts are downloaded, never the attachments: the HTML for the display, the plain text for lists and search.
            string text = "", html = "";
            if (summary.HtmlBody is { Octets: < 1_000_000 } htmlPart && await folder.GetBodyPartAsync(summary.UniqueId, htmlPart, token) is TextPart htmlContent)
                html = htmlContent.Text ?? "";
            if (summary.TextBody is { Octets: < 1_000_000 } textPart && await folder.GetBodyPartAsync(summary.UniqueId, textPart, token) is TextPart textContent)
                text = textContent.Text ?? "";
            if (text.Length == 0) text = PlainText(html);
            var message = new Message($"{account.Id}:{name}:{folder.UidValidity}:{summary.UniqueId.Id}", account.Id, name, summary.UniqueId.Id,
                envelope.MessageId ?? "", from?.Address ?? "", from?.Name ?? "", [.. envelope.To.Mailboxes.Select(t => t.Address)],
                envelope.Subject ?? "", Trim(text), envelope.Date ?? DateTimeOffset.UtcNow, !received || (summary.Flags?.HasFlag(MessageFlags.Seen) ?? false),
                [.. summary.Attachments.Select(a => new Attachment(a.FileName ?? "pièce jointe", a.Octets))],
                [.. (summary.References ?? new MessageIdList()).Append(envelope.InReplyTo ?? "").Where(r => r.Length > 0)],
                received && IsAutomated(from?.Address ?? "", summary.Headers),
                html.Length is > 0 and <= HtmlLimit ? await InlineImages(folder, summary, html, token) : null, [.. envelope.Cc.Mailboxes.Select(c => c.Address)]);
            // A message sent from here was kept until the Sent folder has it.
            if (!received && message.MessageId.Length > 0) box.Messages.RemoveAll(m => m.Folder == name && m.Uid == 0 && m.MessageId == message.MessageId);
            box.Messages.Add(message);
            added.Add(message);
        }
        return added;
    }

    // shortcut: at most 300 Ko of images joined per message (logos, signatures), raise it if real mails need more.
    private const int InlineImageLimit = 300_000;

    /// <summary>
    /// The images the HTML takes from the message itself (cid:, logos and Outlook signatures) downloaded and put in as data:
    /// addresses, which the reading frame shows; other attachments are never downloaded.
    /// </summary>
    private static async Task<string> InlineImages(IMailFolder folder, IMessageSummary summary, string html, CancellationToken token)
    {
        if (html.IndexOf("cid:", StringComparison.OrdinalIgnoreCase) < 0) return html;
        var images = new List<(string Id, string Type, byte[] Bytes)>();
        var budget = InlineImageLimit;
        foreach (var part in summary.BodyParts.Where(p => p.ContentId is { Length: > 0 } && p.ContentType.MediaType.Equals("image", StringComparison.OrdinalIgnoreCase)))
        {
            var id = part.ContentId!.Trim('<', '>', ' ');
            // Octets is the size as sent, base64 already: about what the data: address takes.
            if (part.Octets > budget || html.IndexOf("cid:" + id, StringComparison.OrdinalIgnoreCase) < 0) continue;
            if (await folder.GetBodyPartAsync(summary.UniqueId, part, token) is not MimePart { Content: { } content }) continue;
            using var bytes = new MemoryStream();
            await content.DecodeToAsync(bytes, token);
            images.Add((id, part.ContentType.MimeType, bytes.ToArray()));
            budget -= (int)part.Octets;
        }
        return WithImages(html, images, InlineImageLimit);
    }

    /// <summary>Each « cid:id » of the HTML replaced by its image as a data: address, while the total stays within the budget.</summary>
    public static string WithImages(string html, IEnumerable<(string Id, string Type, byte[] Bytes)> images, int budget)
    {
        foreach (var (id, type, bytes) in images)
        {
            var data = $"data:{type};base64,{Convert.ToBase64String(bytes)}";
            if (data.Length > budget) continue;
            var replaced = Regex.Replace(html, "cid:" + Regex.Escape(id) + "(?=[\"'\\s)>])", _ => data, RegexOptions.IgnoreCase);
            if (replaced.Length == html.Length) continue;
            budget -= replaced.Length - html.Length;
            html = replaced;
        }
        return html;
    }

    private static readonly string[] BulkHeaders =["List-Unsubscribe", "List-Id", "Precedence", "Auto-Submitted"];
    [GeneratedRegex(@"^(no-?reply|ne-?pas-?repondre|donotreply|do-not-reply|newsletter|news|notifications?|mailer-daemon|postmaster|marketing|bounce[s]?)([.+_-].*)?@", RegexOptions.IgnoreCase)]
    private static partial Regex RobotSender();

    /// <summary>A newsletter or an automatic notice: mailing-list headers, an automatic-reply mark, or a robot sender (no-reply@…).</summary>
    public static bool IsAutomated(string sender, HeaderList? headers)
    {
        if (RobotSender().IsMatch(sender)) return true;
        if (headers is null) return false;
        if (headers.Contains("List-Unsubscribe") || headers.Contains("List-Id")) return true;
        if (headers["Precedence"] is { } precedence && precedence.Trim().ToLowerInvariant() is "bulk" or "list" or "junk") return true;
        return headers["Auto-Submitted"] is { } auto && !auto.Trim().Equals("no", StringComparison.OrdinalIgnoreCase);
    }

    private static string Trim(string text)
    {
        text = text.Replace("\r\n", "\n").Trim();
        return text.Length > TextLimit ? text[..TextLimit] + "…" : text;
    }

    [GeneratedRegex(@"<(script|style)[\s\S]*?</\1>|<br\s*/?>|</p>|</div>|<[^>]+>", RegexOptions.IgnoreCase)]
    private static partial Regex Tags();
    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex Blank();

    /// <summary>The text of an HTML-only message: line breaks kept, markup and scripts dropped.</summary>
    public static string PlainText(string? html) => Blank().Replace(WebUtility.HtmlDecode(Tags().Replace(html ?? "",
        m => ListItem().IsMatch(m.Value) ? "• " : LineEnd().IsMatch(m.Value) ? "\n" : CellEnd().IsMatch(m.Value) ? "\t" : "")), "\n\n").Trim();
    [GeneratedRegex(@"^</t[dh]\b", RegexOptions.IgnoreCase)]
    private static partial Regex CellEnd();
    [GeneratedRegex(@"^<li\b", RegexOptions.IgnoreCase)]
    private static partial Regex ListItem();
    [GeneratedRegex(@"^<(br|/p|/div|/li|/h\d|/tr|/blockquote)\b", RegexOptions.IgnoreCase)]
    private static partial Regex LineEnd();

    private static readonly string[] SentNames = ["Sent", "Envoyés", "Sent Items", "Éléments envoyés", "Sent Messages"],
        TrashNames = ["Trash", "Corbeille", "Deleted Items", "Éléments supprimés", "Deleted Messages"],
        DraftNames = ["Drafts", "Brouillons"], JunkNames = ["Spam", "Junk", "Indésirables", "Courrier indésirable", "Junk E-mail"],
        ArchiveNames = ["Archives", "Archive"];

    /// <summary>
    /// The folders shown besides the inbox and the sent messages: drafts, spam, archives, the bin and the folders of filters.
    /// Gmail's « Tous les messages », « Important » and « Suivis », which repeat the inbox, are left aside.
    /// </summary>
    private static async Task<List<(string Id, IMailFolder Folder, string Label)>> OtherFolders(ImapClient imap, string kind, CancellationToken token)
    {
        var sent = SentFolder(imap).FullName;
        var found = new List<(string Id, IMailFolder Folder, string Label)>();
        foreach (var folder in await imap.GetFoldersAsync(imap.PersonalNamespaces[0], StatusItems.None, false, token))
        {
            var a = folder.Attributes;
            if (a.HasFlag(FolderAttributes.NoSelect) || a.HasFlag(FolderAttributes.NonExistent) || folder.FullName == sent
                || folder.FullName.Equals(imap.Inbox.FullName, StringComparison.OrdinalIgnoreCase)
                || a.HasFlag(FolderAttributes.Sent) || a.HasFlag(FolderAttributes.All)
                || a.HasFlag(FolderAttributes.Flagged) || a.HasFlag(FolderAttributes.Important)
                || SentNames.Contains(folder.Name)) continue;
            var (id, label) = a.HasFlag(FolderAttributes.Trash) || TrashNames.Contains(folder.Name) ? ("trash", "Corbeille")
                : a.HasFlag(FolderAttributes.Drafts) || DraftNames.Contains(folder.Name) ? ("drafts", "Brouillons")
                : a.HasFlag(FolderAttributes.Junk) || JunkNames.Contains(folder.Name) ? ("junk", "Spam")
                : a.HasFlag(FolderAttributes.Archive) || ArchiveNames.Contains(folder.Name) ? ("archive", "Archives")
                : ("dir:" + folder.FullName, folder.Name);
            if (found.All(f => f.Id != id)) found.Add((id, folder, label));
        }
        return found;
    }

    /// <summary>The folder of the server a message of the copy comes from.</summary>
    private static IMailFolder FolderOf(ImapClient imap, Box box, string id) => id switch
    {
        "inbox" => imap.Inbox,
        "sent" => SentFolder(imap),
        "drafts" => DraftsFolder(imap),
        _ => box.Folders.TryGetValue(id, out var cursor) && cursor.Path.Length > 0 ? imap.GetFolder(cursor.Path)
            : throw new InvalidOperationException("Ce dossier n’existe plus sur le serveur : synchronisez de nouveau.")
    };

    private static IMailFolder DraftsFolder(ImapClient imap)
    {
        if (imap.Capabilities.HasFlag(ImapCapabilities.SpecialUse) && imap.GetFolder(SpecialFolder.Drafts) is { } drafts) return drafts;
        return imap.GetFolder(imap.PersonalNamespaces[0]).GetSubfolders().FirstOrDefault(f => DraftNames.Contains(f.Name))
            ?? throw new InvalidOperationException("Le dossier Brouillons de la boîte est introuvable.");
    }

    private static IMailFolder SentFolder(ImapClient imap)
    {
        if (imap.Capabilities.HasFlag(ImapCapabilities.SpecialUse) && imap.GetFolder(SpecialFolder.Sent) is { } sent) return sent;
        var personal = imap.GetFolder(imap.PersonalNamespaces[0]);
        return personal.GetSubfolders().FirstOrDefault(f => SentNames.Contains(f.Name))
            ?? throw new InvalidOperationException("Le dossier Envoyés est introuvable.");
    }

    /// <summary>Marks the received messages of a conversation read or unread, here and on the server.</summary>
    public Task MarkAsync(Conversation conversation, bool seen) => OnServer(conversation.Messages.Where(m => IsReceived(m) && m.Uid != 0 && m.Seen != seen),
        async (folder, uids, token) =>
        {
            if (seen) await folder.AddFlagsAsync(uids, MessageFlags.Seen, true, token);
            else await folder.RemoveFlagsAsync(uids, MessageFlags.Seen, true, token);
        },
        (box, message) => { var i = box.Messages.IndexOf(message); if (i >= 0) box.Messages[i] = message with { Seen = seen }; });

    /// <summary>Archive: the received messages leave the inbox (the folder or label « Archives », IONOS and Gmail alike). Delete: they go to the bin, recoverable there.</summary>
    public Task CloseAsync(Conversation conversation, bool delete) => MoveAsync(conversation, delete ? "trash" : "archive");

    /// <summary>The received messages of a conversation to « inbox », « archive », « trash » or another folder of their box (« junk », « dir:… »).</summary>
    public Task MoveAsync(Conversation conversation, string target) => OnServer(conversation.Messages.Where(m => IsReceived(m) && m.Uid != 0 && m.Folder != target),
        (_, _, _) => Task.CompletedTask, (box, message) => box.Messages.Remove(message), moving: (conversation, target));

    private async Task OnServer(IEnumerable<Message> messages, Func<IMailFolder, IList<UniqueId>, CancellationToken, Task> act, Action<Box, Message> local,
        (Conversation Conversation, string Target)? moving = null)
    {
        await gate.WaitAsync(stop.Token);
        try
        {
            EnsureLoaded();
            var list = messages.ToArray();
            foreach (var group in list.GroupBy(m => (m.AccountId, m.Folder)))
            {
                var account = accounts.FirstOrDefault(a => a.Id == group.Key.AccountId) ?? throw new InvalidOperationException("Cette boîte n’est plus configurée.");
                using var timeout = Deadline();
                using var imap = new ImapClient();
                await Connect(imap, ServerOf(account.Kind), account.Address, account.Password, timeout.Token);
                var box = boxes[account.Id];
                var folder = FolderOf(imap, box, group.Key.Folder);
                await folder.OpenAsync(FolderAccess.ReadWrite, timeout.Token);
                // Only what this copy knows of the folder's current numbering: a UID from an older one would hit another message.
                var mine = group.Where(m => m.Key.Split(':')[^2] == folder.UidValidity.ToString()).ToArray();
                var uids = mine.Select(m => new UniqueId(m.Uid)).ToList();
                if (uids.Count > 0)
                {
                    if (moving is { } move) await folder.MoveToAsync(uids, Destination(imap, box, account.Kind, move.Target), timeout.Token);
                    else await act(folder, uids, timeout.Token);
                }
                foreach (var message in mine) local(box, message);
                SaveBox(account.Id);
            }
            // Out of the inbox: what stays of the conversation (our sent messages) leaves the list until a new message comes.
            if (moving is { } done && list.Any(m => m.Folder == "inbox"))
                foreach (var (id, box) in boxes)
                {
                    foreach (var key in done.Conversation.Messages.Select(m => m.MessageId).Where(k => k.Length > 0).Append(done.Conversation.Id))
                        box.Closed[key] = DateTimeOffset.Now;
                    SaveBox(id);
                }
        }
        finally { Publish(); gate.Release(); Changed?.Invoke(); }
    }

    private static IMailFolder Destination(ImapClient imap, Box box, string kind, string target)
    {
        if (target == "inbox") return imap.Inbox;
        if (target is not ("trash" or "archive"))
            return box.Folders.TryGetValue(target, out var cursor) && cursor.Path.Length > 0 ? imap.GetFolder(cursor.Path)
                : throw new InvalidOperationException("Ce dossier n’existe pas dans cette boîte.");
        var delete = target == "trash";
        // Gmail too: a label « Archives » (never « Tous les messages », which Email does not show), so what is archived stays visible here.
        var special = delete ? SpecialFolder.Trash : SpecialFolder.Archive;
        if (imap.Capabilities.HasFlag(ImapCapabilities.SpecialUse) && imap.GetFolder(special) is { } folder) return folder;
        var personal = imap.GetFolder(imap.PersonalNamespaces[0]);
        var names = delete ? TrashNames : ArchiveNames;
        return personal.GetSubfolders().FirstOrDefault(f => names.Contains(f.Name))
            ?? (delete ? throw new InvalidOperationException("La corbeille de la boîte est introuvable.") : personal.Create("Archives", true)
                ?? throw new InvalidOperationException("Le dossier Archives n’a pas pu être créé."));
    }

    /// <summary>Sends from one of the boxes; in reply to a message it stays in the same thread. Attachments: 20 Mo at most.</summary>
    /// <param name="body">The text, or with <paramref name="html"/> the formatted message written in Discussions.</param>
    /// <param name="parent">The message answered (its Message-ID and its own references), to stay in the same thread.</param>
    /// <param name="draft">The Message-ID of the draft this message comes from: removed from Brouillons once sent.</param>
    /// <returns>The Message-ID of the message sent.</returns>
    public async Task<string> SendAsync(string accountId, string to, string subject, string body, (string Id, string[] References)? parent, IReadOnlyList<string> files,
        IReadOnlyList<string>? cc = null, bool html = false, string? draft = null)
    {
        if (string.IsNullOrWhiteSpace(subject) || subject.IndexOfAny(['\r', '\n']) >= 0 || string.IsNullOrWhiteSpace(html ? PlainText(body) : body))
            throw new ArgumentException("Indiquez un objet et un texte.");
        // Every message leaves as HTML, so that the signature keeps its formatting; a text written elsewhere (Demandes) keeps its lines.
        body = SignHtml(html ? body : TextToHtml(body.Trim()));
        html = true;
        var recipient = Address(to) ?? throw new ArgumentException("L’adresse du destinataire n’est pas valide.");
        var copies = Copies(cc);
        if (files.Sum(f => new FileInfo(f).Length) > 20 * 1024 * 1024) throw new ArgumentException("Les pièces jointes dépassent 20 Mo.");
        // Sending does not wait for a relève in progress: the gate only guards the local copy, which is filed afterwards.
        var account = Accounts.FirstOrDefault(a => a.Id == accountId) ?? throw new InvalidOperationException("Choisissez la boîte d’envoi.");
        lock (sends)
        {
            sends.RemoveAll(s => s.At < DateTimeOffset.Now.AddHours(-1));
            if (sends.Count(s => s.AccountId == account.Id) >= 30)
                throw new InvalidOperationException("Trente messages envoyés depuis une heure : attendez un peu avant le suivant.");
        }
        var server = ServerOf(account.Kind);
        var message = await Build(account, [recipient], copies, subject.Trim(), body, html, parent, files);
        using (var timeout = Deadline(TimeSpan.FromMinutes(3)))
        using (var smtp = new SmtpClient())
        {
            await Connect(smtp, server, account.Address, account.Password, timeout.Token);
            await smtp.SendAsync(message, timeout.Token);
        }
        lock (sends) sends.Add((account.Id, DateTimeOffset.Now));
        Sent?.Invoke([recipient.Address, .. copies.Select(c => c.Address)], body);
        // The copy in Envoyés (IONOS) and the draft's removal go on behind: the message has left, no need to wait for them.
        _ = Task.Run(() => FileSentAsync(account, server, message, body, files, draft));
        return message.MessageId ?? "";
    }

    private readonly List<(string AccountId, DateTimeOffset At)> sends = [];

    /// <summary>After a sending: the copy in Envoyés (Gmail files it itself), the draft out of Brouillons, the message in the local copy.</summary>
    private async Task FileSentAsync(Account account, Server server, MimeMessage message, string body, IReadOnlyList<string> files, string? draft)
    {
        try { await gate.WaitAsync(stop.Token); }
        catch (OperationCanceledException) { return; }
        try
        {
            EnsureLoaded();
            var box = boxes[account.Id];
            if (!server.KeepsSentCopy || draft is not null)
                try
                {
                    using var timeout = Deadline(TimeSpan.FromMinutes(3));
                    using var imap = new ImapClient();
                    await Connect(imap, server, account.Address, account.Password, timeout.Token);
                    if (!server.KeepsSentCopy)
                    {
                        var sent = SentFolder(imap);
                        await sent.OpenAsync(FolderAccess.ReadWrite, timeout.Token);
                        await sent.AppendAsync(message, MessageFlags.Seen, timeout.Token);
                    }
                    if (draft is not null) await RemoveDraft(imap, box, draft, timeout.Token);
                }
                catch (Exception ex) when (IsMailFailure(ex)) { Error = "Message envoyé, mais sa copie ou son brouillon n’a pas pu être rangé : " + Describe(ex); }
            box.Messages.Add(Local(account, "sent", message, body, true, files));
            SaveBox(account.Id);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.Cryptography.CryptographicException)
        {
            Error = "Message envoyé, mais sa copie locale n’a pas pu être enregistrée : " + ex.Message;
        }
        finally { Publish(); gate.Release(); Changed?.Invoke(); }
    }

    /// <summary>Keeps the message being written in the Brouillons folder of the box (found again in Thunderbird or the webmail), replacing its former version.</summary>
    /// <returns>The Message-ID of the draft, to give back at the next save or at the sending.</returns>
    public async Task<string> SaveDraftAsync(string accountId, string to, string subject, string html, (string Id, string[] References)? parent,
        IReadOnlyList<string> files, IReadOnlyList<string>? cc, string? replaces)
    {
        var recipients = to.Trim().Length == 0 ? [] : new[] { Address(to) ?? throw new ArgumentException("L’adresse du destinataire n’est pas valide.") };
        var copies = Copies(cc);
        await gate.WaitAsync(stop.Token);
        try
        {
            EnsureLoaded();
            var account = accounts.FirstOrDefault(a => a.Id == accountId) ?? throw new InvalidOperationException("Choisissez la boîte.");
            var box = boxes[account.Id];
            var message = await Build(account, recipients, copies, subject.Trim(), html, true, parent, files);
            using var timeout = Deadline(TimeSpan.FromMinutes(3));
            using var imap = new ImapClient();
            await Connect(imap, ServerOf(account.Kind), account.Address, account.Password, timeout.Token);
            var drafts = DraftsFolder(imap);
            await drafts.OpenAsync(FolderAccess.ReadWrite, timeout.Token);
            await drafts.AppendAsync(message, MessageFlags.Draft | MessageFlags.Seen, timeout.Token);
            if (replaces is not null) await RemoveDraft(imap, box, replaces, timeout.Token);
            box.Messages.Add(Local(account, "drafts", message, html, true, files));
            SaveBox(account.Id);
            return message.MessageId ?? "";
        }
        finally { Publish(); gate.Release(); Changed?.Invoke(); }
    }

    /// <summary>Deletes a draft from the box (the message being written is not sent).</summary>
    public async Task DeleteDraftAsync(Message draft)
    {
        await gate.WaitAsync(stop.Token);
        try
        {
            EnsureLoaded();
            var account = accounts.FirstOrDefault(a => a.Id == draft.AccountId) ?? throw new InvalidOperationException("Cette boîte n’est plus configurée.");
            using var timeout = Deadline();
            using var imap = new ImapClient();
            await Connect(imap, ServerOf(account.Kind), account.Address, account.Password, timeout.Token);
            await RemoveDraft(imap, boxes[account.Id], draft.MessageId, timeout.Token);
            SaveBox(account.Id);
        }
        finally { Publish(); gate.Release(); Changed?.Invoke(); }
    }

    private static async Task RemoveDraft(ImapClient imap, Box box, string messageId, CancellationToken token)
    {
        box.Messages.RemoveAll(m => m.Folder == "drafts" && m.MessageId == messageId);
        if (messageId.Trim('<', '>').Length == 0) return;
        var drafts = DraftsFolder(imap);
        await drafts.OpenAsync(FolderAccess.ReadWrite, token);
        var uids = await drafts.SearchAsync(SearchQuery.HeaderContains("Message-ID", messageId.Trim('<', '>')), token);
        if (uids.Count == 0) return;
        await drafts.AddFlagsAsync(uids, MessageFlags.Deleted, true, token);
        if (imap.Capabilities.HasFlag(ImapCapabilities.UidPlus)) await drafts.ExpungeAsync(uids, token);
        else await drafts.ExpungeAsync(token);
    }

    private static MailboxAddress? Address(string text) =>
        MailboxAddress.TryParse(text.Trim(), out var address) && address.Address.IndexOf('@') > 0 ? address : null;

    private static List<MailboxAddress> Copies(IReadOnlyList<string>? cc) =>
        [.. (cc ?? []).Select(a => a.Trim()).Where(a => a.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(a => Address(a) ?? throw new ArgumentException($"L’adresse en copie « {a} » n’est pas valide."))];

    private async Task<MimeMessage> Build(Account account, IEnumerable<MailboxAddress> to, IEnumerable<MailboxAddress> cc, string subject, string body, bool html,
        (string Id, string[] References)? parent, IReadOnlyList<string> files)
    {
        var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(account.Address));
        message.To.AddRange(to);
        message.Cc.AddRange(cc);
        message.Subject = subject;
        message.Date = DateTimeOffset.Now;
        message.MessageId = MimeKit.Utils.MimeUtils.GenerateMessageId(account.Address.Split('@')[1]);
        if (parent is { Id.Length: > 0 } answered)
        {
            message.InReplyTo = answered.Id;
            foreach (var id in answered.References.Append(answered.Id).Distinct().TakeLast(20)) message.References.Add(id);
        }
        var builder = html ? new BodyBuilder { HtmlBody = Page(body), TextBody = PlainText(body) } : new BodyBuilder { TextBody = body.Trim() };
        foreach (var file in files) await builder.Attachments.AddAsync(file, stop.Token);
        message.Body = builder.ToMessageBody();
        return message;
    }

    private static string Page(string html) => "<!doctype html><html><head><meta charset=\"utf-8\"></head><body><div style=\"font-family:'Segoe UI',Arial,sans-serif;font-size:14px;line-height:1.5\">"
        + Inline(html) + "</div></body></html>";

    /// <summary>
    /// Mail programs drop style sheets: the tables pasted in the editor (ui.js keeps them bare) and the quoted message get their
    /// look inline, as Gmail does.
    /// </summary>
    public static string Inline(string html) => CellTag().Replace(BareTag().Replace(html, m => m.Groups[1].Value.ToLowerInvariant() switch
    {
        "table" => "<table style=\"border-collapse:collapse;margin:8px 0\"",
        _ => "<blockquote style=\"margin:0 0 0 .8ex;border-left:1px solid #ccc;padding-left:1ex;color:#555\""
    }), m => m.Value + " style=\"border:1px solid #ccc;padding:4px 8px;text-align:left;vertical-align:top\"");
    [GeneratedRegex(@"<(table|blockquote)(?=[\s>])(?![^>]*\bstyle=)", RegexOptions.IgnoreCase)]
    private static partial Regex BareTag();
    [GeneratedRegex(@"<t[dh](?=[\s>])(?![^>]*\bstyle=)", RegexOptions.IgnoreCase)]
    private static partial Regex CellTag();

    /// <summary>What the copy keeps of a message sent or saved from here, until the next pass brings the server's.</summary>
    private static Message Local(Account account, string folder, MimeMessage message, string body, bool html, IReadOnlyList<string> files) =>
        new($"{account.Id}:{folder}:0:{message.MessageId}", account.Id, folder, 0, message.MessageId ?? "", account.Address, "",
            [.. message.To.Mailboxes.Select(m => m.Address)], message.Subject ?? "", Trim(html ? PlainText(body) : body), message.Date, true,
            [.. files.Select(f => new Attachment(Path.GetFileName(f), new FileInfo(f).Length))], [.. message.References],
            Html: html ? body : null, Cc: [.. message.Cc.Mailboxes.Select(c => c.Address)]);

    /// <summary>The formatted message followed by the HTML signature set in Paramètres.</summary>
    public string SignHtml(string html)
    {
        var signature = Embeddable(ReadWriting().Signature.Trim());
        // A signature can be only a logo: no text, still a signature. Its own layout, not the message's line spacing.
        return signature.Length == 0 ? html : html + "<br><br><div class=\"signature\" style=\"line-height:normal\">" + signature + "</div>";
    }

    /// <summary>A whole page (Thunderbird's signature is one: html, head, body) reduced to what fits inside a message: its styles and its body.</summary>
    public static string Embeddable(string html)
    {
        var body = Regex.Match(html, @"<body\b[^>]*>(.*?)(</body>|$)", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        if (!body.Success) return html;
        var styles = Regex.Matches(html[..body.Index], @"<style\b[^>]*>(.*?)</style>", RegexOptions.IgnoreCase | RegexOptions.Singleline)
            .Where(s => s.Groups[1].Value.Trim().Length > 0);
        return string.Concat(styles.Select(s => s.Value)) + body.Groups[1].Value.Trim();
    }

    /// <summary>Downloads one attachment into a private temporary folder and returns its path, to open it like any file.</summary>
    public async Task<string> SaveAttachmentAsync(Message message, int index)
    {
        await gate.WaitAsync(stop.Token);
        try
        {
            EnsureLoaded();
            var account = accounts.FirstOrDefault(a => a.Id == message.AccountId) ?? throw new InvalidOperationException("Cette boîte n’est plus configurée.");
            if (message.Uid == 0) throw new InvalidOperationException("Ce message vient de partir : sa pièce jointe sera disponible après la prochaine synchronisation.");
            using var timeout = Deadline(TimeSpan.FromMinutes(3));
            using var imap = new ImapClient();
            await Connect(imap, ServerOf(account.Kind), account.Address, account.Password, timeout.Token);
            var folder = FolderOf(imap, boxes[account.Id], message.Folder);
            await folder.OpenAsync(FolderAccess.ReadOnly, timeout.Token);
            if (folder.UidValidity.ToString() != message.Key.Split(':')[^2]) throw new InvalidOperationException("Ce message a changé sur le serveur : synchronisez puis réessayez.");
            var mime = await folder.GetMessageAsync(new UniqueId(message.Uid), timeout.Token);
            var part = mime.Attachments.OfType<MimePart>().ElementAtOrDefault(index) ?? throw new InvalidOperationException("La pièce jointe est introuvable.");
            var name = string.Concat((part.FileName ?? "piece-jointe").Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
            var folderPath = Path.Combine(Path.GetTempPath(), "MS3DPRINT Manager", "pieces-jointes", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(message.Key)))[..12]);
            Directory.CreateDirectory(folderPath);
            var path = Path.Combine(folderPath, name);
            if (part.Content is null) throw new InvalidOperationException("La pièce jointe est vide.");
            await using (var stream = File.Create(path)) await part.Content.DecodeToAsync(stream, timeout.Token);
            return path;
        }
        finally { gate.Release(); }
    }

    private void SaveAccounts()
    {
        Directory.CreateDirectory(directory);
        Write(AccountsPath, protect(JsonSerializer.SerializeToUtf8Bytes(accounts, Json)));
    }

    private void SaveBox(string id)
    {
        Directory.CreateDirectory(directory);
        Write(BoxPath(id), protect(Pack(JsonSerializer.SerializeToUtf8Bytes(boxes[id], Json))));
    }

    /// <summary>A box's copy compressed before encryption (HTML shrinks about tenfold).</summary>
    internal static byte[] Pack(byte[] json)
    {
        using var packed = new MemoryStream();
        using (var gzip = new GZipStream(packed, CompressionLevel.Fastest)) gzip.Write(json);
        return packed.ToArray();
    }

    /// <summary>A box's copy, compressed (since December 2026) or the plain JSON written before.</summary>
    internal static byte[] Unpack(byte[] bytes)
    {
        if (bytes is not [0x1f, 0x8b, ..]) return bytes;
        using var json = new MemoryStream();
        using (var gzip = new GZipStream(new MemoryStream(bytes), CompressionMode.Decompress)) gzip.CopyTo(json);
        return json.ToArray();
    }

    private static void Write(string path, byte[] bytes)
    {
        File.WriteAllBytes(path + ".tmp", bytes);
        File.Move(path + ".tmp", path, true);
    }

    private CancellationTokenSource Deadline(TimeSpan? limit = null)
    {
        var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
        timeout.CancelAfter(limit ?? TimeSpan.FromSeconds(60));
        return timeout;
    }

    private static async Task Connect(ImapClient client, Server server, string address, string password, CancellationToken token)
    {
        // The revocation lists of the certificate authorities are often out of reach (antivirus filtering, network): checking them
        // refused the box. The certificate and the server's name are still checked, as in Thunderbird.
        client.CheckCertificateRevocation = false;
        await client.ConnectAsync(server.Imap, 993, SecureSocketOptions.SslOnConnect, token);
        await client.AuthenticateAsync(address, password, token);
    }

    private static async Task Connect(SmtpClient client, Server server, string address, string password, CancellationToken token)
    {
        // The revocation lists of the certificate authorities are often out of reach (antivirus filtering, network): checking them
        // refused the box. The certificate and the server's name are still checked, as in Thunderbird.
        client.CheckCertificateRevocation = false;
        await client.ConnectAsync(server.Smtp, 465, SecureSocketOptions.SslOnConnect, token);
        await client.AuthenticateAsync(address, password, token);
    }

    private static bool IsMailFailure(Exception ex) => ex is IOException or ProtocolException or CommandException or AuthenticationException
        or OperationCanceledException or InvalidOperationException or NotSupportedException or System.Net.Sockets.SocketException or SslHandshakeException;

    private static string Describe(Exception ex) => ex switch
    {
        AuthenticationException => "adresse ou mot de passe refusé (pour Gmail, il faut un mot de passe d’application)",
        OperationCanceledException => "le serveur n’a pas répondu à temps",
        System.Net.Sockets.SocketException or SslHandshakeException => "serveur injoignable (réseau ?)",
        _ => ex.Message
    };

    public void Dispose() => stop.Cancel();
}
