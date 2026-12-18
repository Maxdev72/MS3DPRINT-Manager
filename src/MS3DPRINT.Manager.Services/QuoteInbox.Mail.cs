using System.Text.Json;
using System.Text.RegularExpressions;

namespace MS3DPRINT.Manager.Services;

/// <summary>
/// The e-mails of the requests go through the boxes of Discussions (MailCenter): the professional box sends, with the signature,
/// and the answers are picked from the copy Discussions keeps. No connection of its own any more.
/// </summary>
public sealed partial class QuoteInbox
{
    private string MailSettingsPath => Path.Combine(root, "demandes-messagerie");
    public sealed record MailSettings(string Address, string Password, bool ReadReplies);
    /// <summary>A mail linked to a request (<see cref="Ref"/>), or only suggested for one (<see cref="SuggestedRef"/>, with why).</summary>
    public sealed record QuoteMail(string Id, string? Ref, string Sender, string Subject, string Text, DateTimeOffset At,
        string State, string? Mime = null, string? SuggestedRef = null, string[]? References = null, string? SuggestedWhy = null);

    /// <summary>The boxes of Discussions; set once at start.</summary>
    public MailCenter? Mailbox { get; set; }

    /// <summary>The address that answers the requests, or null when no box is linked.</summary>
    public string? MailAddress => Mailbox?.ProAccount?.Address;

    public string? MailError => Mailbox?.Error;

    /// <summary>The IONOS box set before Discussions existed: only read to bring it into Discussions.</summary>
    public MailSettings? ReadMailSettings() => File.Exists(MailSettingsPath)
        ? JsonSerializer.Deserialize<MailSettings>(unprotect(File.ReadAllBytes(MailSettingsPath)), Json) : null;

    /// <summary>
    /// Links to a request the messages of Discussions that concern it, in three levels. Sure, linked at once: an answer in a
    /// thread, [reference] in the subject, a delivery failure, the rest of a conversation already linked. Likely, only suggested:
    /// the reference written in the text, the address of a request in progress or one learned for it, a request closed for over a
    /// month. Never: newsletters, spam, bin, drafts, and the conversations detached or whose suggestion was ignored.
    /// Only the link is kept here: the text stays in Discussions. Local work, no network.
    /// </summary>
    public async Task SyncMailAsync()
    {
        if (Mailbox is not { } mailbox) return;
        var messages = mailbox.Kept();
        var own = mailbox.Accounts.Select(a => a.Address).ToHashSet(StringComparer.OrdinalIgnoreCase);
        await gate.WaitAsync(stop.Token);
        try
        {
            var state = Load();
            var changed = false;
            var before = Suggested(state);
            // Sent by a former version and waiting for their copy in Envoyés: they did leave.
            for (var i = 0; i < state.Mail.Count; i++)
                if (state.Mail[i].State is "sent_pending_copy") { state.Mail[i] = state.Mail[i] with { State = "sent", Mime = null }; changed = true; }
            // The conversation of each message, as Email shows it: a refusal and a link hold for the whole of it.
            var threads = new Dictionary<string, MailCenter.Conversation>();
            foreach (var thread in MailCenter.Group(messages, own))
                foreach (var m in thread.Messages) threads.TryAdd(MailId(m), thread);
            IReadOnlyList<MailCenter.Message> ThreadOf(MailCenter.Message m) => threads.TryGetValue(MailId(m), out var t) ? t.Messages : [m];
            bool Refused(MailCenter.Message m) => ThreadOf(m).Any(x => state.Refused.Contains(MailId(x)));
            var known = state.Mail.Where(x => x.Ref is not null).Select(x => x.Id).ToHashSet();
            // Mail id → its request, kept up to date by Join: looked up for every message of every conversation below.
            var linkedTo = new Dictionary<string, string>();
            foreach (var x in state.Mail) if (x.Ref is not null) linkedTo.TryAdd(x.Id, x.Ref);
            var hints = new Dictionary<string, (string Ref, string Why)>();
            void Join(MailCenter.Message message, string reference, string? stateOverride)
            {
                Link(state, reference, message, stateOverride);
                state.Items[reference].Journal.Add(new(DateTimeOffset.Now, stateOverride == "undelivered" ? $"Avis de non-remise : {message.Subject}"
                    : MailCenter.IsReceived(message) ? $"Réponse reçue : {message.Subject}" : $"E-mail envoyé : {message.Subject}"));
                known.Add(MailId(message));
                linkedTo.TryAdd(MailId(message), reference);
                changed = true;
            }
            foreach (var message in messages.OrderBy(m => m.At))
            {
                var id = MailId(message);
                if (known.Contains(id) || Refused(message)) continue;
                var received = MailCenter.IsReceived(message);
                var sender = message.FromAddress;
                var reference = MatchMail(state, message.Subject, message.References);
                var failure = received && (sender.StartsWith("mailer-daemon@", StringComparison.OrdinalIgnoreCase) || sender.StartsWith("postmaster@", StringComparison.OrdinalIgnoreCase));
                if (failure && reference is null)
                    reference = MatchMail(state, message.Subject, state.Mail.Where(x => message.Text.Contains(x.Id, StringComparison.OrdinalIgnoreCase)).Select(x => x.Id));
                if (reference is null) continue;
                // A request closed long ago is not reopened behind your back: the mail is only offered to it.
                if (!failure && ClosedLongAgo(state.Items[reference])) { hints[id] = (reference, "demande clôturée depuis plus d’un mois"); continue; }
                Join(message, reference, failure ? "undelivered" : null);
            }
            // The rest of a conversation already linked follows it, as Email shows them together.
            foreach (var message in messages.OrderBy(m => m.At))
            {
                if (known.Contains(MailId(message)) || Refused(message) || hints.ContainsKey(MailId(message))) continue;
                var reference = ThreadOf(message).Select(m => linkedTo.GetValueOrDefault(MailId(m)))
                    .FirstOrDefault(r => r is not null && state.Items.ContainsKey(r));
                if (reference is not null && !ClosedLongAgo(state.Items[reference])) Join(message, reference, null);
            }
            // Suggestions are worked out again at each pass: a request that closes or an address learned changes them.
            for (var i = state.Mail.Count - 1; i >= 0; i--)
                if (state.Mail[i].Ref is null)
                {
                    if (state.Mail[i].Text.Length == 0) state.Mail.RemoveAt(i);
                    else state.Mail[i] = state.Mail[i] with { SuggestedRef = null, SuggestedWhy = null };
                }
            foreach (var message in messages)
            {
                var id = MailId(message);
                if (known.Contains(id) || !MailCenter.IsReceived(message) || message.Automated || own.Contains(message.FromAddress) || Refused(message)) continue;
                if ((hints.TryGetValue(id, out var hint) ? hint : Suggest(state, message)) is not ({ } reference, var why)) continue;
                var index = state.Mail.FindIndex(x => x.Id == id);
                var entry = new QuoteMail(id, null, message.FromAddress, message.Subject, index >= 0 ? state.Mail[index].Text : "", message.At, "received",
                    SuggestedRef: reference, References: message.References, SuggestedWhy: why);
                if (index >= 0) state.Mail[index] = entry; else state.Mail.Add(entry);
            }
            if (changed || !before.SequenceEqual(Suggested(state))) SaveMailState(state);
        }
        finally { gate.Release(); Changed?.Invoke(); }
    }

    private static string[] Suggested(State state) => [.. state.Mail.Where(x => x.SuggestedRef is not null).Select(x => $"{x.Id}|{x.SuggestedRef}|{x.SuggestedWhy}").Order()];

    private static string EffectiveStatus(LocalQuote item) => item.Pending?.Update.Status ?? item.Data.Status;

    private static bool IsOpenStatus(string status) => status is "nouveau" or "infos_demandees" or "a_chiffrer" or "devis_envoye";

    /// <summary>Won, lost or spam, with nothing written on it for a month.</summary>
    private static bool ClosedLongAgo(LocalQuote item) => !IsOpenStatus(EffectiveStatus(item))
        && item.Journal.Select(j => j.At).DefaultIfEmpty(DateTimeOffset.FromUnixTimeSeconds(item.Data.CreatedAt)).Max() < DateTimeOffset.Now.AddDays(-30);

    /// <summary>The request a mail likely belongs to, and why; null when nothing points to one.</summary>
    private static (string Ref, string Why)? Suggest(State state, MailCenter.Message message)
    {
        foreach (Match match in ReferenceInText().Matches(message.Text))
            if (state.Items.TryGetValue(match.Value.ToUpperInvariant(), out var named)) return (named.Data.Ref, "référence écrite dans le message");
        var open = state.Items.Values.Where(x => IsOpenStatus(EffectiveStatus(x))).OrderByDescending(x => x.Data.CreatedAt).ToArray();
        if (open.FirstOrDefault(x => x.Data.Email.Equals(message.FromAddress, StringComparison.OrdinalIgnoreCase)) is { } same)
            return (same.Data.Ref, "même adresse que la demande en cours");
        if (open.FirstOrDefault(x => state.Addresses.TryGetValue(x.Data.Ref, out var learned) && learned.Contains(message.FromAddress, StringComparer.OrdinalIgnoreCase)) is { } known)
            return (known.Data.Ref, "adresse déjà rattachée à cette demande");
        return null;
    }

    [GeneratedRegex(@"\b(?:MS3|D)-[A-Z0-9]+(?:-[A-Z0-9]+)*\b", RegexOptions.IgnoreCase)]
    private static partial Regex ReferenceInText();

    /// <summary>The request suggested for a conversation (the latest of its messages that has one), and why.</summary>
    public (string Ref, string Why)? SuggestionFor(IEnumerable<MailCenter.Message> messages)
    {
        var ids = messages.Select(MailId).ToHashSet();
        return Current.Mail.Where(x => x.Ref is null && x.SuggestedRef is not null && ids.Contains(x.Id) && Current.Items.ContainsKey(x.SuggestedRef))
            .OrderByDescending(x => x.At).Select(x => ((string Ref, string Why)?)(x.SuggestedRef!, x.SuggestedWhy ?? "")).FirstOrDefault();
    }

    /// <summary>A conversation taken back from its request: the links go, and the automatic linking never takes it again.</summary>
    public async Task UnlinkAsync(IEnumerable<MailCenter.Message> messages)
    {
        var ids = messages.Select(MailId).ToHashSet();
        await gate.WaitAsync(stop.Token);
        try
        {
            var state = Load();
            foreach (var reference in state.Mail.Where(x => x.Ref is not null && ids.Contains(x.Id)).Select(x => x.Ref!).Distinct().ToArray())
                if (state.Items.TryGetValue(reference, out var item))
                    item.Journal.Add(new(DateTimeOffset.Now, "Conversation détachée depuis Email"));
            Forget(state, ids);
            SaveMailState(state);
        }
        finally { gate.Release(); Changed?.Invoke(); }
    }

    /// <summary>A suggestion turned down: never offered again for this conversation.</summary>
    public async Task IgnoreSuggestionAsync(IEnumerable<MailCenter.Message> messages)
    {
        var ids = messages.Select(MailId).ToHashSet();
        await gate.WaitAsync(stop.Token);
        try
        {
            var state = Load();
            Forget(state, ids);
            SaveMailState(state);
        }
        finally { gate.Release(); Changed?.Invoke(); }
    }

    private static void Forget(State state, IReadOnlySet<string> ids)
    {
        // A mail once waiting « à trier » keeps the text copied then, without its link.
        state.Mail.RemoveAll(x => ids.Contains(x.Id) && x.Text.Length == 0);
        for (var i = 0; i < state.Mail.Count; i++)
            if (ids.Contains(state.Mail[i].Id)) state.Mail[i] = state.Mail[i] with { Ref = null, SuggestedRef = null, SuggestedWhy = null };
        state.Refused.UnionWith(ids);
    }

    /// <summary>A conversation of Discussions joined to a request: its messages, and the answers that will follow them in the thread.</summary>
    public async Task LinkAsync(string reference, IEnumerable<MailCenter.Message> messages)
    {
        await gate.WaitAsync(stop.Token);
        try
        {
            var state = Load();
            if (!state.Items.TryGetValue(reference, out var item)) throw new InvalidOperationException("Cette demande n’existe plus.");
            var kept = messages.Where(m => m.Folder is not ("drafts" or "junk" or "trash")).ToArray();
            // Joined by hand: a refusal made before no longer holds, and a sender other than the client is learned for this request.
            state.Refused.ExceptWith(kept.Select(MailId));
            var own = Mailbox?.Accounts.Select(a => a.Address).ToHashSet(StringComparer.OrdinalIgnoreCase) ?? [];
            foreach (var sender in kept.Where(MailCenter.IsReceived).Select(m => m.FromAddress.Trim()).Distinct(StringComparer.OrdinalIgnoreCase))
                if (sender.Contains('@') && !own.Contains(sender) && !sender.Equals(item.Data.Email, StringComparison.OrdinalIgnoreCase))
                {
                    var learned = state.Addresses.TryGetValue(reference, out var list) ? list : state.Addresses[reference] = [];
                    if (!learned.Contains(sender, StringComparer.OrdinalIgnoreCase)) learned.Add(sender);
                }
            var linked = kept.Count(m => Link(state, reference, m, null));
            if (linked == 0) { SaveMailState(state); return; }
            item.Journal.Add(new(DateTimeOffset.Now, linked == 1 ? "1 e-mail rattaché depuis Email" : $"{linked} e-mails rattachés depuis Email"));
            SaveMailState(state);
        }
        finally { gate.Release(); Changed?.Invoke(); }
    }

    /// <summary>The request a conversation is joined to, if any.</summary>
    public string? LinkedRequest(IEnumerable<MailCenter.Message> messages)
    {
        var ids = messages.Select(MailId).ToHashSet();
        return Current.Mail.FirstOrDefault(x => x.Ref is not null && ids.Contains(x.Id) && Current.Items.ContainsKey(x.Ref))?.Ref;
    }

    /// <summary>The request still in progress for an address (neither won, lost nor spam): a new mail of it belongs there rather than to a new request.</summary>
    public LocalQuote? OpenRequest(string email) => email.Trim().Length == 0 ? null : Current.Items.Values
        .Where(x => x.Data.Email.Equals(email.Trim(), StringComparison.OrdinalIgnoreCase)
            && (x.Pending?.Update.Status ?? x.Data.Status) is "nouveau" or "infos_demandees" or "a_chiffrer" or "devis_envoye")
        .MaxBy(x => x.Data.CreatedAt);

    public static string MailId(MailCenter.Message message) => message.MessageId.Length > 0 ? message.MessageId : message.Key;

    /// <summary>Records the link of one message, never its text; false when it already belongs to a request.</summary>
    private static bool Link(State state, string reference, MailCenter.Message message, string? stateOverride)
    {
        var id = MailId(message);
        var index = state.Mail.FindIndex(x => x.Id == id);
        if (index >= 0 && state.Mail[index].Ref is not null) return false;
        var entry = new QuoteMail(id, reference, message.FromAddress, message.Subject, "", message.At,
            stateOverride ?? (MailCenter.IsReceived(message) ? "received" : "sent"), References: message.References);
        // A mail once waiting « à trier » keeps the text copied then.
        if (index >= 0) state.Mail[index] = entry with { Text = state.Mail[index].Text };
        else state.Mail.Add(entry);
        return true;
    }

    internal static string? MatchMail(State state, string subject, IEnumerable<string> parents)
    {
        foreach (var id in parents.Reverse())
        {
            var link = state.Mail.FirstOrDefault(x => x.Id == id)?.Ref;
            if (link is not null && state.Items.ContainsKey(link)) return link;
        }
        foreach (Match match in Regex.Matches(subject, @"\[((?:MS3|D)-[A-Z0-9-]+)\]", RegexOptions.IgnoreCase))
        {
            var key = match.Groups[1].Value.ToUpperInvariant();
            if (state.Items.ContainsKey(key)) return key;
        }
        return null;
    }

    private void SaveMailState(State state)
    {
        Save(state);
        Current = state;
    }
}
