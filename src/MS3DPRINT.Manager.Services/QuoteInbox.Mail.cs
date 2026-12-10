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

    public async Task SendMailAsync(string reference, string subject, string body, string? replyId)
    {
        if (string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(body) || subject.IndexOfAny(['\r', '\n']) >= 0)
            throw new ArgumentException("Indiquez un objet et un texte valides.");
        var mailbox = Mailbox ?? throw new InvalidOperationException("Reliez une boîte mail dans Paramètres › Connexions.");
        var account = mailbox.ProAccount ?? throw new InvalidOperationException("Reliez une boîte mail dans Paramètres › Connexions.");
        await gate.WaitAsync(stop.Token);
        try
        {
            var state = Load();
            var quote = state.Items[reference].Data;
            if (quote.Status == "spam") throw new InvalidOperationException("Cette demande est classée comme spam.");
            subject = subject.Contains($"[{reference}]", StringComparison.OrdinalIgnoreCase) ? subject.Trim() : $"[{reference}] {subject.Trim()}";
            var reply = state.Mail.FirstOrDefault(x => x.Id == replyId && x.Ref == reference && x.State == "received");
            var id = await mailbox.SendAsync(account.Id, quote.Email, subject, body, reply is null ? null : (reply.Id, reply.References ?? []), []);
            state.Mail.Add(new(id, reference, account.Address, subject, MailCenter.PlainText(mailbox.SignHtml(MailCenter.TextToHtml(body.Trim()))), DateTimeOffset.Now, "sent"));
            state.Items[reference].Journal.Add(new(DateTimeOffset.Now, $"E-mail envoyé : {subject}"));
            SaveMailState(state);
        }
        finally { gate.Release(); Changed?.Invoke(); }
    }

    /// <summary>Takes from the copy of Discussions the messages that concern a request: answer in a thread, [reference] in the subject,
    /// sender of a request, or a delivery failure. Local work only, no network.</summary>
    public async Task SyncMailAsync()
    {
        if (Mailbox is not { } mailbox) return;
        var received = mailbox.Received();
        await gate.WaitAsync(stop.Token);
        try
        {
            var state = Load();
            var changed = false;
            // Sent by a former version and waiting for their copy in Envoyés: they did leave.
            for (var i = 0; i < state.Mail.Count; i++)
                if (state.Mail[i].State is "sent_pending_copy") { state.Mail[i] = state.Mail[i] with { State = "sent", Mime = null }; changed = true; }
            var known = state.Mail.Select(x => x.Id).ToHashSet();
            foreach (var message in received.OrderBy(m => m.At))
            {
                var id = message.MessageId.Length > 0 ? message.MessageId : message.Key;
                if (known.Contains(id)) continue;
                var sender = message.FromAddress;
                var reference = MatchMail(state, message.Subject, message.References);
                var candidates = state.Items.Values.Where(x => sender.Length > 0 && x.Data.Email.Equals(sender, StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
                var failure = sender.StartsWith("mailer-daemon@", StringComparison.OrdinalIgnoreCase) || sender.StartsWith("postmaster@", StringComparison.OrdinalIgnoreCase);
                if (failure && reference is null)
                    reference = MatchMail(state, message.Subject, state.Mail.Where(x => message.Text.Contains(x.Id, StringComparison.OrdinalIgnoreCase)).Select(x => x.Id));
                if (reference is null && candidates.Length == 0 && !message.Subject.Contains("[MS3-", StringComparison.OrdinalIgnoreCase)) continue;
                state.Mail.Add(new(id, reference, sender, message.Subject, message.Text, message.At, failure ? "undelivered" : "received",
                    SuggestedRef: reference is null && candidates.Length == 1 ? candidates[0].Data.Ref : null, References: message.References));
                if (reference is not null)
                    state.Items[reference].Journal.Add(new(DateTimeOffset.Now, failure ? $"Avis de non-remise : {message.Subject}" : $"Réponse reçue : {message.Subject}"));
                known.Add(id);
                changed = true;
            }
            if (changed) SaveMailState(state);
        }
        finally { gate.Release(); Changed?.Invoke(); }
    }

    public async Task AttachMailAsync(string id, string reference)
    {
        await gate.WaitAsync(stop.Token);
        try
        {
            var state = Load();
            var index = state.Mail.FindIndex(x => x.Id == id && x.State == "received" && x.Ref is null);
            if (index < 0 || !state.Items.TryGetValue(reference, out var item)) return;
            state.Mail[index] = state.Mail[index] with { Ref = reference };
            item.Journal.Add(new(DateTimeOffset.Now, $"Réponse rattachée : {state.Mail[index].Subject}"));
            SaveMailState(state);
        }
        finally { gate.Release(); Changed?.Invoke(); }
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
