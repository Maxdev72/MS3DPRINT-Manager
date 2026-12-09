using System.Text.Json;
using System.Text.RegularExpressions;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Net.Smtp;
using MailKit.Search;
using MailKit.Security;
using MimeKit;

namespace MS3DPRINT.Manager.Services;

public sealed partial class QuoteInbox
{
    private string MailSettingsPath => Path.Combine(root, "demandes-messagerie");
    public string? MailError { get; private set; }
    public sealed record MailSettings(string Address, string Password, bool ReadReplies);
    public sealed record QuoteMail(string Id, string? Ref, string Sender, string Subject, string Text, DateTimeOffset At,
        string State, string? Mime = null, string? SuggestedRef = null, string[]? References = null);

    public MailSettings? ReadMailSettings() => File.Exists(MailSettingsPath)
        ? JsonSerializer.Deserialize<MailSettings>(unprotect(File.ReadAllBytes(MailSettingsPath)), Json) : null;

    public async Task ConfigureMailAsync(string address, string password, bool readReplies)
    {
        address = MailboxAddress.Parse(address).Address;
        if (password.Length == 0) throw new ArgumentException("Indiquez le mot de passe de la boîte.");
        await gate.WaitAsync(stop.Token);
        try
        {
            var settings = new MailSettings(address, password, readReplies);
            using var timeout = MailDeadline();
            using var smtp = new SmtpClient();
            await ConnectSmtp(smtp, settings, timeout.Token);
            using var imap = new ImapClient();
            await ConnectImap(imap, settings, timeout.Token);
            _ = imap.GetFolder(SpecialFolder.Sent) ?? throw new InvalidOperationException("Le dossier Envoyés est introuvable.");
            var state = Load();
            if (!string.Equals(ReadMailSettings()?.Address, address, StringComparison.OrdinalIgnoreCase))
            {
                state.MailLastUid = 0;
                state.MailUidValidity = 0;
            }
            state.MailBlocked = false;
            SaveMailState(state);
            Write(MailSettingsPath, protect(JsonSerializer.SerializeToUtf8Bytes(settings, Json)));
            MailError = null;
        }
        finally { gate.Release(); Changed?.Invoke(); }
    }

    public async Task SendMailAsync(string reference, string subject, string body, string? replyId)
    {
        if (string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(body) || subject.IndexOfAny(['\r', '\n']) >= 0)
            throw new ArgumentException("Indiquez un objet et un texte valides.");
        await gate.WaitAsync(stop.Token);
        try
        {
            var settings = ReadMailSettings() ?? throw new InvalidOperationException("Configurez la messagerie IONOS.");
            var state = Load();
            var quote = state.Items[reference].Data;
            if (quote.Status == "spam") throw new InvalidOperationException("Cette demande est classée comme spam.");
            if (state.Mail.Any(x => x.Ref == reference && x.State == "uncertain" && x.Text == body.Trim()))
                throw new InvalidOperationException("Vérifiez la boîte Envoyés avant de retenter cet envoi incertain avec un nouveau brouillon.");
            if (state.MailBlocked) throw new InvalidOperationException("La connexion IONOS est bloquée. Vérifiez le mot de passe dans les réglages.");
            if (state.Mail.Count(x => (x.State is "sent" or "sent_pending_copy" or "uncertain" or "rejected") && x.At > DateTimeOffset.UtcNow.AddHours(-1)) >= 20)
                throw new InvalidOperationException("La limite d’envoi de 20 messages par heure est atteinte.");
            var message = new MimeMessage();
            message.From.Add(MailboxAddress.Parse(settings.Address));
            message.To.Add(MailboxAddress.Parse(quote.Email));
            message.Subject = subject.Contains($"[{reference}]", StringComparison.OrdinalIgnoreCase) ? subject.Trim() : $"[{reference}] {subject.Trim()}";
            message.Date = DateTimeOffset.UtcNow;
            message.MessageId = $"{reference}.{Guid.NewGuid():N}@ms3dprint.fr";
            message.Body = new TextPart("plain") { Text = body.Trim() };
            var reply = state.Mail.FirstOrDefault(x => x.Id == replyId && x.Ref == reference && x.State == "received");
            if (reply is not null)
            {
                message.InReplyTo = reply.Id;
                foreach (var parent in (reply.References ?? []).Append(reply.Id).Distinct().TakeLast(20))
                    message.References.Add(parent);
            }
            using var raw = new MemoryStream();
            await message.WriteToAsync(raw, stop.Token);
            var entry = new QuoteMail(message.MessageId, reference, settings.Address, message.Subject, body.Trim(), message.Date,
                "uncertain", Convert.ToBase64String(raw.ToArray()));

            using var timeout = MailDeadline();
            using var smtp = new SmtpClient();
            try { await ConnectSmtp(smtp, settings, timeout.Token); }
            catch (MailKit.Security.AuthenticationException)
            {
                state.MailBlocked = true;
                SaveMailState(state);
                throw;
            }
            state.Mail.Add(entry);
            SaveMailState(state);
            try { await smtp.SendAsync(message, timeout.Token); }
            catch (SmtpCommandException exception) when (exception.ErrorCode is SmtpErrorCode.SenderNotAccepted or SmtpErrorCode.RecipientNotAccepted or SmtpErrorCode.MessageNotAccepted)
            {
                state.Mail[^1] = entry with { State = "rejected", Mime = null };
                SaveMailState(state);
                throw;
            }
            state.Mail[^1] = entry with { State = "sent_pending_copy" };
            state.Items[reference].Journal.Add(new(DateTimeOffset.Now, $"E-mail envoyé : {message.Subject}"));
            SaveMailState(state);
        }
        finally { gate.Release(); Changed?.Invoke(); }
        await SyncMailAsync();
    }

    public async Task SyncMailAsync()
    {
        await gate.WaitAsync(stop.Token);
        try
        {
            var settings = ReadMailSettings();
            if (settings is null) return;
            var state = Load();
            if (state.MailBlocked || (!settings.ReadReplies && !state.Mail.Any(x => x.State == "sent_pending_copy"))) return;
            using var timeout = MailDeadline();
            using var imap = new ImapClient();
            try { await ConnectImap(imap, settings, timeout.Token); }
            catch (MailKit.Security.AuthenticationException)
            {
                state.MailBlocked = true;
                SaveMailState(state);
                throw;
            }

            var pending = state.Mail.FindAll(x => x.State == "sent_pending_copy");
            if (pending.Count > 0)
            {
                var sent = imap.GetFolder(SpecialFolder.Sent) ?? throw new InvalidOperationException("Le dossier Envoyés est introuvable.");
                await sent.OpenAsync(FolderAccess.ReadOnly, timeout.Token);
                foreach (var item in pending)
                {
                    if ((await sent.SearchAsync(SearchQuery.HeaderContains("Message-ID", item.Id), timeout.Token)).Count == 0)
                    {
                        using var raw = new MemoryStream(Convert.FromBase64String(item.Mime!));
                        var message = await MimeMessage.LoadAsync(raw, timeout.Token);
                        await sent.AppendAsync(message, MessageFlags.Seen, timeout.Token);
                    }
                    state.Mail[state.Mail.IndexOf(item)] = item with { State = "sent", Mime = null };
                    SaveMailState(state);
                }
            }

            if (settings.ReadReplies)
            {
                var inbox = imap.Inbox;
                await inbox.OpenAsync(FolderAccess.ReadOnly, timeout.Token);
                if (state.MailUidValidity != inbox.UidValidity)
                {
                    state.MailUidValidity = inbox.UidValidity;
                    state.MailLastUid = 0;
                    SaveMailState(state);
                }
                SearchQuery scope = SearchQuery.Uids(new UniqueIdRange(new UniqueId(state.MailLastUid + 1), UniqueId.MaxValue));
                if (state.MailLastUid == 0) scope = scope.And(SearchQuery.DeliveredAfter(DateTime.UtcNow.AddDays(-30)));
                var uids = await inbox.SearchAsync(scope, timeout.Token);
                var batch = uids.Where(x => x.Id > state.MailLastUid).OrderBy(x => x.Id).Take(100).ToArray();
                var summaries = batch.Length == 0 ? [] : await inbox.FetchAsync(batch,
                    MessageSummaryItems.Envelope | MessageSummaryItems.References | MessageSummaryItems.Size, timeout.Token);
                foreach (var summary in summaries.OrderBy(x => x.UniqueId.Id))
                {
                    var envelope = summary.Envelope ?? new Envelope();
                    var id = envelope.MessageId ?? $"{inbox.UidValidity}:{summary.UniqueId.Id}";
                    var sender = envelope.From.Mailboxes.FirstOrDefault()?.Address ?? "";
                    var subject = envelope.Subject ?? "";
                    var parents = (summary.References ?? new MessageIdList()).Append(envelope.InReplyTo ?? "").ToArray();
                    var reference = MatchMail(state, subject, parents);
                    var candidates = state.Items.Values.Where(x => sender.Length > 0 && x.Data.Email.Equals(sender, StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
                    var possibleFailure = sender.StartsWith("mailer-daemon@", StringComparison.OrdinalIgnoreCase) ||
                        sender.StartsWith("postmaster@", StringComparison.OrdinalIgnoreCase);
                    if (!state.Mail.Any(x => x.Id == id) &&
                        (reference is not null || candidates.Length > 0 || possibleFailure || subject.Contains("[MS3-", StringComparison.OrdinalIgnoreCase)))
                    {
                        MimeMessage? message = summary.Size is <= 2_000_000 ? await inbox.GetMessageAsync(summary.UniqueId, timeout.Token) : null;
                        var text = message?.TextBody ?? (message is null ? "Message volumineux. Ouvrez-le dans Thunderbird." : "");
                        var deliveryFailure = message?.Body is MultipartReport report &&
                            string.Equals(report.ReportType, "delivery-status", StringComparison.OrdinalIgnoreCase);
                        if (deliveryFailure && reference is null && message?.Body is MultipartReport deliveryReport)
                            reference = MatchMail(state, subject, deliveryReport.OfType<MessagePart>().Select(part => part.Message?.MessageId ?? "")
                                .Concat(state.Mail.Where(x => text.Contains(x.Id, StringComparison.OrdinalIgnoreCase)).Select(x => x.Id)));
                        if (reference is not null || candidates.Length > 0 || subject.Contains("[MS3-", StringComparison.OrdinalIgnoreCase))
                        {
                            state.Mail.Add(new(id, reference, sender, subject, text[..Math.Min(text.Length, 20000)],
                                envelope.Date ?? DateTimeOffset.UtcNow, deliveryFailure ? "undelivered" : "received",
                                SuggestedRef: reference is null && candidates.Length == 1 ? candidates[0].Data.Ref : null, References: parents));
                            if (reference is not null)
                                state.Items[reference].Journal.Add(new(DateTimeOffset.Now,
                                    deliveryFailure ? $"Avis de non-remise : {subject}" : $"Réponse reçue : {subject}"));
                        }
                    }
                    state.MailLastUid = summary.UniqueId.Id;
                    SaveMailState(state);
                }
            }
            MailError = null;
        }
        catch (Exception ex) when (ex is IOException or MailKit.ProtocolException or MailKit.CommandException or MailKit.Security.AuthenticationException
            or OperationCanceledException or InvalidOperationException or NotSupportedException)
        {
            MailError = ex is OperationCanceledException ? "Délai de connexion à IONOS dépassé." : ex.Message;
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

    private CancellationTokenSource MailDeadline()
    {
        var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(60));
        return timeout;
    }

    private static async Task ConnectSmtp(SmtpClient client, MailSettings settings, CancellationToken token)
    {
        await client.ConnectAsync("smtp.ionos.fr", 465, SecureSocketOptions.SslOnConnect, token);
        await client.AuthenticateAsync(settings.Address, settings.Password, token);
    }

    private static async Task ConnectImap(ImapClient client, MailSettings settings, CancellationToken token)
    {
        await client.ConnectAsync("imap.ionos.fr", 993, SecureSocketOptions.SslOnConnect, token);
        await client.AuthenticateAsync(settings.Address, settings.Password, token);
    }
}
