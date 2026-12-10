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
    private List<Account> accounts = [];
    private readonly Dictionary<string, Box> boxes = [];
    private bool loaded;
    // What the pages read: replaced whole after each change, never modified while a sync runs on another thread.
    private volatile Snapshot view = new([], []);
    private sealed record Snapshot(Message[] Messages, Dictionary<string, DateTimeOffset> Closed);

    public sealed record Account(string Id, string Kind, string Address, string Password);
    public sealed record Attachment(string Name, long Size);
    public sealed record Message(string Key, string AccountId, string Folder, uint Uid, string MessageId, string FromAddress, string FromName,
        string[] To, string Subject, string Text, DateTimeOffset At, bool Seen, Attachment[] Attachments, string[] References, bool Automated = false,
        string? Html = null, string[]? Cc = null);
    public sealed class Box
    {
        public uint InboxValidity { get; set; }
        public uint InboxLast { get; set; }
        public uint SentValidity { get; set; }
        public uint SentLast { get; set; }
        public List<Message> Messages { get; set; } = [];
        /// <summary>Conversation (correspondent's address) → archived or deleted at: older messages no longer show it in the list.</summary>
        public Dictionary<string, DateTimeOffset> Closed { get; set; } = [];
    }
    public sealed record Conversation(string Address, string Name, IReadOnlyList<Message> Messages)
    {
        public Message Last => Messages[^1];
        public int Unread => Messages.Count(m => m.Folder == "inbox" && !m.Seen);
        /// <summary>Only newsletters and automatic notices, never answered: shown under « Autres ».</summary>
        public bool Automated => Messages.All(m => m.Folder == "inbox" && m.Automated);
    }
    public sealed record Template(string Name, string Text);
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
    public DateTimeOffset? LastSync { get; private set; }
    public event Action? Changed;
    public IReadOnlyList<Account> Accounts { get { EnsureLoaded(); return accounts; } }
    private string AccountsPath => Path.Combine(directory, "comptes");
    private string BoxPath(string id) => Path.Combine(directory, id + ".boite");
    private string WritingPath => Path.Combine(directory, "redaction");

    public Writing ReadWriting()
    {
        try { return File.Exists(WritingPath) ? JsonSerializer.Deserialize<Writing>(unprotect(File.ReadAllBytes(WritingPath)), Json) ?? DefaultWriting : DefaultWriting; }
        catch (Exception ex) when (ex is IOException or JsonException or CryptographicException or UnauthorizedAccessException) { return DefaultWriting; }
    }

    public void SaveWriting(Writing writing)
    {
        Directory.CreateDirectory(directory);
        Write(WritingPath, protect(JsonSerializer.SerializeToUtf8Bytes(writing, Json)));
    }

    /// <summary>The box that answers the requests: the professional IONOS one when there is one.</summary>
    public Account? ProAccount => Accounts.FirstOrDefault(a => a.Kind == "ionos") ?? Accounts.FirstOrDefault();

    /// <summary>The messages received, as last synced (all boxes): Demandes picks the answers to its requests there.</summary>
    public IReadOnlyList<Message> Received() { EnsureLoaded(); return [.. view.Messages.Where(m => m.Folder == "inbox")]; }

    /// <summary>The text followed by the signature set in Paramètres (« -- » line, as mail programs expect).</summary>
    public string Sign(string body)
    {
        var signature = ReadWriting().Signature.Trim();
        return signature.Length == 0 ? body.Trim() : body.TrimEnd() + "\n\n-- \n" + signature;
    }

    /// <summary>Unread messages of the main conversations (newsletters left aside), for the menu.</summary>
    public int Unread => Conversations().Where(c => !c.Automated).Sum(c => c.Unread);

    private void Publish() => view = new([.. boxes.Values.SelectMany(b => b.Messages)],
        boxes.Values.SelectMany(b => b.Closed).GroupBy(c => c.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Max(c => c.Value), StringComparer.OrdinalIgnoreCase));

    private void EnsureLoaded()
    {
        if (loaded) return;
        loaded = true;
        try
        {
            if (File.Exists(AccountsPath)) accounts = JsonSerializer.Deserialize<List<Account>>(unprotect(File.ReadAllBytes(AccountsPath)), Json) ?? [];
            foreach (var account in accounts)
                boxes[account.Id] = File.Exists(BoxPath(account.Id))
                    ? JsonSerializer.Deserialize<Box>(unprotect(File.ReadAllBytes(BoxPath(account.Id))), Json) ?? new() : new();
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
        accounts.Add(new(Guid.NewGuid().ToString("N"), kind, address, password));
        boxes[accounts[^1].Id] = new();
        SaveAccounts();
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
            if (known >= 0) accounts[known] = account;
            else { accounts.Add(account); boxes[account.Id] = new(); }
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
            accounts.RemoveAll(a => a.Id == id);
            boxes.Remove(id);
            SaveAccounts();
            if (File.Exists(BoxPath(id))) File.Delete(BoxPath(id));
        }
        finally { Publish(); gate.Release(); Changed?.Invoke(); }
    }

    public IReadOnlyList<Conversation> Conversations()
    {
        EnsureLoaded();
        var own = accounts.Select(a => a.Address).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var (messages, closed) = (view.Messages, view.Closed);
        return Group(messages, own)
            .Where(c => !closed.TryGetValue(c.Address, out var at) || c.Last.At > at)
            .OrderByDescending(c => c.Last.At).ToArray();
    }

    /// <summary>One conversation per correspondent: who wrote to us, or whom we wrote to. A message is shown once even if both boxes have it.</summary>
    public static IReadOnlyList<Conversation> Group(IEnumerable<Message> messages, IReadOnlySet<string> own)
    {
        string? Other(Message m) => m.Folder == "inbox" && !own.Contains(m.FromAddress) ? m.FromAddress
            : m.To.FirstOrDefault(t => !own.Contains(t));
        return messages
            .Where(m => Other(m) is { Length: > 0 })
            .GroupBy(m => Other(m)!.ToLowerInvariant())
            .Select(g =>
            {
                var list = g.GroupBy(m => m.MessageId.Length > 0 ? m.MessageId : m.Key).Select(d => d.OrderBy(m => m.Uid == 0).First())
                    .OrderBy(m => m.At).ToArray();
                var name = list.LastOrDefault(m => m.Folder == "inbox" && m.FromName.Length > 0)?.FromName ?? g.Key;
                return new Conversation(g.Key, name, list);
            }).ToArray();
    }

    public async Task RunAsync()
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                Watch();
                await SyncAsync();
                // A pass every three minutes, or at once when a box announces a new message.
                await wake.WaitAsync(TimeSpan.FromMinutes(Error is null ? 3 : 10), stop.Token);
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { break; }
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
                    await SyncFolder(account, box, imap.Inbox, "inbox", timeout.Token, arrived);
                    await SyncFolder(account, box, SentFolder(imap), "sent", timeout.Token, arrived);
                    Prune(box, DateTimeOffset.Now);
                    SaveBox(account.Id);
                }
                catch (Exception ex) when (IsMailFailure(ex))
                {
                    problems.Add($"{ServerOf(account.Kind).Label} ({account.Address}) : {Describe(ex)}");
                }
            }
            Error = problems.Count == 0 ? null : string.Join(" · ", problems);
            LastSync = DateTimeOffset.Now;
        }
        finally { Publish(); gate.Release(); Changed?.Invoke(); }
        if (arrived.Count > 0) Arrived?.Invoke(arrived);
    }

    /// <summary>The copy keeps a year: older messages stay on the server, the next passes never fetch them again.</summary>
    public static void Prune(Box box, DateTimeOffset now)
    {
        box.Messages.RemoveAll(m => m.At < now.AddDays(-KeptDays));
        foreach (var old in box.Closed.Where(c => c.Value < now.AddDays(-KeptDays)).Select(c => c.Key).ToArray()) box.Closed.Remove(old);
    }

    private async Task SyncFolder(Account account, Box box, IMailFolder folder, string name, CancellationToken token, List<Message> arrived)
    {
        await folder.OpenAsync(FolderAccess.ReadOnly, token);
        var inbox = name == "inbox";
        if ((inbox ? box.InboxValidity : box.SentValidity) != folder.UidValidity)
        {
            box.Messages.RemoveAll(m => m.Folder == name && m.Uid != 0);
            if (inbox) { box.InboxValidity = folder.UidValidity; box.InboxLast = 0; }
            else { box.SentValidity = folder.UidValidity; box.SentLast = 0; }
        }
        var last = inbox ? box.InboxLast : box.SentLast;

        // What is still on the server, and whether it was read: messages archived or deleted elsewhere leave the copy.
        var known = box.Messages.Where(m => m.Folder == name && m.Uid != 0).ToList();
        if (known.Count > 0)
        {
            var present = (await folder.FetchAsync(new UniqueIdRange(new UniqueId(known.Min(m => m.Uid)), new UniqueId(last)),
                MessageSummaryItems.UniqueId | MessageSummaryItems.Flags, token)).ToDictionary(s => s.UniqueId.Id);
            box.Messages.RemoveAll(m => m.Folder == name && m.Uid != 0 && !present.ContainsKey(m.Uid));
            for (var i = 0; i < box.Messages.Count; i++)
                if (box.Messages[i] is { Uid: not 0 } m && m.Folder == name && present.TryGetValue(m.Uid, out var s))
                    box.Messages[i] = m with { Seen = s.Flags?.HasFlag(MessageFlags.Seen) ?? m.Seen };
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
            if (inbox) box.InboxLast = uids[^1].Id; else box.SentLast = uids[^1].Id;
        }
    }

    private async Task<List<Message>> FetchBatch(Account account, Box box, IMailFolder folder, string name, IList<UniqueId> uids, CancellationToken token)
    {
        var inbox = name == "inbox";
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
                envelope.Subject ?? "", Trim(text), envelope.Date ?? DateTimeOffset.UtcNow, !inbox || (summary.Flags?.HasFlag(MessageFlags.Seen) ?? false),
                [.. summary.Attachments.Select(a => new Attachment(a.FileName ?? "pièce jointe", a.Octets))],
                [.. (summary.References ?? new MessageIdList()).Append(envelope.InReplyTo ?? "").Where(r => r.Length > 0)],
                inbox && IsAutomated(from?.Address ?? "", summary.Headers),
                html.Length is > 0 and <= HtmlLimit ? html : null, [.. envelope.Cc.Mailboxes.Select(c => c.Address)]);
            // A message sent from here was kept until the Sent folder has it.
            if (!inbox && message.MessageId.Length > 0) box.Messages.RemoveAll(m => m.Uid == 0 && m.MessageId == message.MessageId);
            box.Messages.Add(message);
            added.Add(message);
        }
        return added;
    }

    private static readonly string[] BulkHeaders = ["List-Unsubscribe", "List-Id", "Precedence", "Auto-Submitted"];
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
        m => m.Value.StartsWith("<br", StringComparison.OrdinalIgnoreCase) || m.Value.StartsWith("</p", StringComparison.OrdinalIgnoreCase)
            || m.Value.StartsWith("</div", StringComparison.OrdinalIgnoreCase) ? "\n" : "")), "\n\n").Trim();

    private static IMailFolder SentFolder(ImapClient imap)
    {
        if (imap.Capabilities.HasFlag(ImapCapabilities.SpecialUse) && imap.GetFolder(SpecialFolder.Sent) is { } sent) return sent;
        var personal = imap.GetFolder(imap.PersonalNamespaces[0]);
        return personal.GetSubfolders().FirstOrDefault(f => f.Name is "Sent" or "Envoyés" or "Sent Items" or "Éléments envoyés")
            ?? throw new InvalidOperationException("Le dossier Envoyés est introuvable.");
    }

    /// <summary>Marks the received messages of a conversation read or unread, here and on the server.</summary>
    public Task MarkAsync(Conversation conversation, bool seen) => OnServer(conversation.Messages.Where(m => m.Folder == "inbox" && m.Uid != 0 && m.Seen != seen),
        async (folder, uids, token) =>
        {
            if (seen) await folder.AddFlagsAsync(uids, MessageFlags.Seen, true, token);
            else await folder.RemoveFlagsAsync(uids, MessageFlags.Seen, true, token);
        },
        (box, message) => { var i = box.Messages.IndexOf(message); if (i >= 0) box.Messages[i] = message with { Seen = seen }; });

    /// <summary>Archive: the received messages leave the inbox (Gmail: « Tous les messages », IONOS: Archives). Delete: they go to the bin, recoverable there.</summary>
    public Task CloseAsync(Conversation conversation, bool delete) => OnServer(conversation.Messages.Where(m => m.Folder == "inbox" && m.Uid != 0),
        (_, _, _) => Task.CompletedTask, (box, message) => box.Messages.Remove(message), closing: (conversation.Address, delete));

    private async Task OnServer(IEnumerable<Message> messages, Func<IMailFolder, IList<UniqueId>, CancellationToken, Task> act, Action<Box, Message> local,
        (string Address, bool Delete)? closing = null)
    {
        await gate.WaitAsync(stop.Token);
        try
        {
            EnsureLoaded();
            foreach (var group in messages.ToArray().GroupBy(m => m.AccountId))
            {
                var account = accounts.FirstOrDefault(a => a.Id == group.Key) ?? throw new InvalidOperationException("Cette boîte n’est plus configurée.");
                using var timeout = Deadline();
                using var imap = new ImapClient();
                await Connect(imap, ServerOf(account.Kind), account.Address, account.Password, timeout.Token);
                await imap.Inbox.OpenAsync(FolderAccess.ReadWrite, timeout.Token);
                var box = boxes[account.Id];
                // Only what this copy knows of the current inbox: a UID from an older numbering would hit another message.
                var mine = group.Where(m => m.Key.Split(':')[2] == imap.Inbox.UidValidity.ToString()).ToArray();
                var uids = mine.Select(m => new UniqueId(m.Uid)).ToList();
                if (uids.Count > 0)
                {
                    if (closing is { } close)
                    {
                        var target = Destination(imap, account.Kind, close.Delete);
                        await imap.Inbox.MoveToAsync(uids, target, timeout.Token);
                    }
                    else await act(imap.Inbox, uids, timeout.Token);
                }
                foreach (var message in mine) local(box, message);
                SaveBox(account.Id);
            }
            if (closing is { } done)
                foreach (var (id, box) in boxes)
                {
                    box.Closed[done.Address] = DateTimeOffset.Now;
                    SaveBox(id);
                }
        }
        finally { Publish(); gate.Release(); Changed?.Invoke(); }
    }

    private static IMailFolder Destination(ImapClient imap, string kind, bool delete)
    {
        var special = delete ? SpecialFolder.Trash : kind == "gmail" ? SpecialFolder.All : SpecialFolder.Archive;
        if (imap.Capabilities.HasFlag(ImapCapabilities.SpecialUse) && imap.GetFolder(special) is { } folder) return folder;
        var personal = imap.GetFolder(imap.PersonalNamespaces[0]);
        var names = delete ? new[] { "Trash", "Corbeille", "Deleted Items", "Éléments supprimés" } : ["Archives", "Archive"];
        return personal.GetSubfolders().FirstOrDefault(f => names.Contains(f.Name))
            ?? (delete ? throw new InvalidOperationException("La corbeille de la boîte est introuvable.") : personal.Create("Archives", true)
                ?? throw new InvalidOperationException("Le dossier Archives n’a pas pu être créé."));
    }

    /// <summary>Sends from one of the boxes; in reply to a message it stays in the same thread. Attachments: 20 Mo at most.</summary>
    /// <param name="parent">The message answered (its Message-ID and its own references), to stay in the same thread.</param>
    /// <returns>The Message-ID of the message sent.</returns>
    public async Task<string> SendAsync(string accountId, string to, string subject, string body, (string Id, string[] References)? parent, IReadOnlyList<string> files,
        IReadOnlyList<string>? cc = null)
    {
        if (string.IsNullOrWhiteSpace(subject) || subject.IndexOfAny(['\r', '\n']) >= 0 || string.IsNullOrWhiteSpace(body))
            throw new ArgumentException("Indiquez un objet et un texte.");
        body = Sign(body);
        if (!MailboxAddress.TryParse(to.Trim(), out var recipient) || recipient.Address.IndexOf('@') <= 0)
            throw new ArgumentException("L’adresse du destinataire n’est pas valide.");
        var copies = new List<MailboxAddress>();
        foreach (var address in (cc ?? []).Select(a => a.Trim()).Where(a => a.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase))
            copies.Add(MailboxAddress.TryParse(address, out var copy) && copy.Address.IndexOf('@') > 0
                ? copy : throw new ArgumentException($"L’adresse en copie « {address} » n’est pas valide."));
        if (files.Sum(f => new FileInfo(f).Length) > 20 * 1024 * 1024) throw new ArgumentException("Les pièces jointes dépassent 20 Mo.");
        await gate.WaitAsync(stop.Token);
        try
        {
            EnsureLoaded();
            var account = accounts.FirstOrDefault(a => a.Id == accountId) ?? throw new InvalidOperationException("Choisissez la boîte d’envoi.");
            var box = boxes[account.Id];
            if (box.Messages.Count(m => m.Uid == 0 && m.At > DateTimeOffset.Now.AddHours(-1)) >= 30)
                throw new InvalidOperationException("Trente messages envoyés depuis une heure : attendez un peu avant le suivant.");
            var server = ServerOf(account.Kind);
            var message = new MimeMessage();
            message.From.Add(MailboxAddress.Parse(account.Address));
            message.To.Add(recipient);
            message.Cc.AddRange(copies);
            message.Subject = subject.Trim();
            message.Date = DateTimeOffset.Now;
            message.MessageId = MimeKit.Utils.MimeUtils.GenerateMessageId(account.Address.Split('@')[1]);
            if (parent is { Id.Length: > 0 } answered)
            {
                message.InReplyTo = answered.Id;
                foreach (var id in answered.References.Append(answered.Id).Distinct().TakeLast(20)) message.References.Add(id);
            }
            var builder = new BodyBuilder { TextBody = body.Trim() };
            foreach (var file in files) await builder.Attachments.AddAsync(file, stop.Token);
            message.Body = builder.ToMessageBody();
            using var timeout = Deadline(TimeSpan.FromMinutes(3));
            using (var smtp = new SmtpClient())
            {
                await Connect(smtp, server, account.Address, account.Password, timeout.Token);
                await smtp.SendAsync(message, timeout.Token);
            }
            // Gmail files the copy itself; IONOS does not.
            if (!server.KeepsSentCopy)
                try
                {
                    using var imap = new ImapClient();
                    await Connect(imap, server, account.Address, account.Password, timeout.Token);
                    var sent = SentFolder(imap);
                    await sent.OpenAsync(FolderAccess.ReadWrite, timeout.Token);
                    await sent.AppendAsync(message, MessageFlags.Seen, timeout.Token);
                }
                catch (Exception ex) when (IsMailFailure(ex)) { Error = "Message envoyé, mais sa copie n’a pas pu être rangée dans Envoyés : " + Describe(ex); }
            box.Messages.Add(new($"{account.Id}:sent:0:{message.MessageId}", account.Id, "sent", 0, message.MessageId, account.Address, "",
                [recipient.Address], message.Subject, Trim(body), message.Date, true, [.. files.Select(f => new Attachment(Path.GetFileName(f), new FileInfo(f).Length))],
                [.. message.References], Cc: [.. copies.Select(c => c.Address)]));
            SaveBox(account.Id);
            return message.MessageId;
        }
        finally { Publish(); gate.Release(); Changed?.Invoke(); }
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
            var folder = message.Folder == "inbox" ? imap.Inbox : SentFolder(imap);
            await folder.OpenAsync(FolderAccess.ReadOnly, timeout.Token);
            if (folder.UidValidity.ToString() != message.Key.Split(':')[2]) throw new InvalidOperationException("Ce message a changé sur le serveur : synchronisez puis réessayez.");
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
        Write(BoxPath(id), protect(JsonSerializer.SerializeToUtf8Bytes(boxes[id], Json)));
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
        await client.ConnectAsync(server.Imap, 993, SecureSocketOptions.SslOnConnect, token);
        await client.AuthenticateAsync(address, password, token);
    }

    private static async Task Connect(SmtpClient client, Server server, string address, string password, CancellationToken token)
    {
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
