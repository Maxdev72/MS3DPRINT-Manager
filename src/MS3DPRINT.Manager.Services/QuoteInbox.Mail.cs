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
    public sealed record QuoteMail(string Id, string? Ref, string Sender, string Subject, string Text, DateTimeOffset At,
        string State, string? Mime = null, string? SuggestedRef = null, string[]? References = null);

    /// <summary>The boxes of Discussions; set once at start.</summary>
    public MailCenter? Mailbox { get; set; }

    /// <summary>The address that answers the requests, or null when no box is linked.</summary>
    public string? MailAddress => Mailbox?.ProAccount?.Address;

    public string? MailError => Mailbox?.Error;

    /// <summary>The IONOS box set before Discussions existed: only read to bring it into Discussions.</summary>
    public MailSettings? ReadMailSettings() => File.Exists(MailSettingsPath)
        ? JsonSerializer.Deserialize<MailSettings>(unprotect(File.ReadAllBytes(MailSettingsPath)), Json) : null;

    /// <summary>
    /// Links to a request the messages of Discussions that concern it: an answer in a thread, [reference] in the subject, a delivery
    /// failure, or what was sent with the reference. Only the link is kept here: the text stays in Discussions. Local work, no network.
    /// </summary>
    public async Task SyncMailAsync()
    {
        if (Mailbox is not { } mailbox) return;
        var messages = mailbox.Kept();
        await gate.WaitAsync(stop.Token);
        try
        {
            var state = Load();
            var changed = false;
            // Sent by a former version and waiting for their copy in Envoyés: they did leave.
            for (var i = 0; i < state.Mail.Count; i++)
                if (state.Mail[i].State is "sent_pending_copy") { state.Mail[i] = state.Mail[i] with { State = "sent", Mime = null }; changed = true; }
            var known = state.Mail.Where(x => x.Ref is not null).Select(x => x.Id).ToHashSet();
            foreach (var message in messages.OrderBy(m => m.At))
            {
                var id = MailId(message);
                if (known.Contains(id)) continue;
                var received = MailCenter.IsReceived(message);
                var sender = message.FromAddress;
                var reference = MatchMail(state, message.Subject, message.References);
                var failure = received && (sender.StartsWith("mailer-daemon@", StringComparison.OrdinalIgnoreCase) || sender.StartsWith("postmaster@", StringComparison.OrdinalIgnoreCase));
                if (failure && reference is null)
                    reference = MatchMail(state, message.Subject, state.Mail.Where(x => message.Text.Contains(x.Id, StringComparison.OrdinalIgnoreCase)).Select(x => x.Id));
                if (reference is null) continue;
                Link(state, reference, message, failure ? "undelivered" : null);
                state.Items[reference].Journal.Add(new(DateTimeOffset.Now, failure ? $"Avis de non-remise : {message.Subject}"
                    : received ? $"Réponse reçue : {message.Subject}" : $"E-mail envoyé : {message.Subject}"));
                known.Add(id);
                changed = true;
            }
            if (changed) SaveMailState(state);
        }
        finally { gate.Release(); Changed?.Invoke(); }
    }

    /// <summary>A conversation of Discussions joined to a request: its messages, and the answers that will follow them in the thread.</summary>
    public async Task LinkAsync(string reference, IEnumerable<MailCenter.Message> messages)
    {
        await gate.WaitAsync(stop.Token);
        try
        {
            var state = Load();
            if (!state.Items.TryGetValue(reference, out var item)) throw new InvalidOperationException("Cette demande n’existe plus.");
            var linked = messages.Where(m => m.Folder is not ("drafts" or "junk" or "trash")).Count(m => Link(state, reference, m, null));
            if (linked == 0) return;
            item.Journal.Add(new(DateTimeOffset.Now, linked == 1 ? "1 e-mail rattaché depuis Discussions" : $"{linked} e-mails rattachés depuis Discussions"));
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
