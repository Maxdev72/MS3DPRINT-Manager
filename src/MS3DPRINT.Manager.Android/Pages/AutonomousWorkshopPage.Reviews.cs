using Avalonia.Controls;
using Avalonia.Layout;
using MS3DPRINT.Manager.Companion.Ui;
using MS3DPRINT.Manager.Core.Clients;
using UiKit = MS3DPRINT.Manager.Companion.Ui.Ui;

namespace MS3DPRINT.Manager.Companion.Pages;

/// <summary>Google reviews on the phone (docs/plans/2026-12-15-suivi-avis-google.md): the state on the client sheet, ask by SMS or e-mail,
/// the clients to ask at the top of Clients and on the Journée. The review page's link stays on this phone.</summary>
public sealed partial class AutonomousWorkshopPage
{
    private static string ReviewLinkFile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "lien-avis");

    private static string ReadReviewLink()
    {
        try { return File.Exists(ReviewLinkFile) ? File.ReadAllText(ReviewLinkFile).Trim() : ""; }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { return ""; }
    }

    /// <summary>Clients to ask (a delivery in the last 30 days, never asked) or to remind once.</summary>
    private static ClientProfile[] ReviewsDue(Core.Workshop.WorkshopState state)
    {
        var now = DateTimeOffset.Now;
        return state.Clients.Where(client => ReviewFollowUp.ToAsk(client, state.Projects, now) is not null || ReviewFollowUp.ToRemind(client, now))
            .OrderBy(WorkshopControls.ClientName, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    private Control[] ReviewBlock(ClientProfile client, Action again)
    {
        var now = DateTimeOffset.Now;
        var review = client.Review;
        var message = new ContentControl();
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(UiKit.Text(ReviewFollowUp.Label(review)
            ?? (ReviewFollowUp.ToAsk(client, _session()?.State?.Projects ?? [], now) is not null ? "À demander : livré récemment" : "Jamais demandé"), 15, review is null ? Pal.Muted : Pal.Text));
        void Add(string title, string glyph, string id, Action action, bool quiet = true)
        {
            var button = ActionButton(title, glyph, id, action, quiet);
            button.HorizontalAlignment = HorizontalAlignment.Left;
            panel.Children.Add(button);
        }

        var link = ReadReviewLink();
        if (review is null || ReviewFollowUp.ToRemind(client, now))
        {
            if (!link.Contains("http", StringComparison.OrdinalIgnoreCase)) panel.Children.Add(LinkEditor(link, again));
            else
            {
                var text = $"Bonjour{(WorkshopControls.Clean(client.PrimaryContact?.FirstName ?? client.FirstName) is { } first ? " " + first : "")}, "
                    + $"merci encore pour votre confiance. Si vous êtes satisfait, un avis m’aiderait beaucoup : {link}";
                var next = review is null ? ReviewFollowUp.Asked(now, ReviewFollowUp.ToAsk(client, _session()?.State?.Projects ?? [], now)?.Id) : ReviewFollowUp.Reminder(review, now);
                var number = new string((WorkshopControls.Clean(client.PrimaryContact?.Mobile) ?? WorkshopControls.Clean(client.PrimaryContact?.Phone) ?? "")
                    .Where(character => char.IsDigit(character) || character == '+').ToArray());
                if (number.Length > 0)
                    Add(review is null ? "Demander par SMS" : "Relancer par SMS", Glyph.Message, "WorkshopReviewSms",
                        () => _ = AskAsync(new Uri("smsto:" + number + "?body=" + Uri.EscapeDataString(text))), quiet: false);
                if (WorkshopControls.Clean(client.PrimaryContact?.Email) is { } mail)
                    Add(review is null ? "Demander par e-mail" : "Relancer par e-mail", Glyph.Mail, "WorkshopReviewMail",
                        () => _ = AskAsync(new Uri("mailto:" + mail + "?subject=" + Uri.EscapeDataString("Votre avis compte") + "&body=" + Uri.EscapeDataString(text))));
                Add(review is null ? "Marquer demandé" : "Marquer relancé", Glyph.Check, "WorkshopReviewAsked", () => _ = SaveReviewAsync(client, next, again, message));

                async Task AskAsync(Uri address)
                {
                    await OpenLinkAsync(address, message);
                    if (message.Content is null) await SaveReviewAsync(client, next, again, message);
                }
            }
        }
        if (review?.State != ReviewState.Left)
            Add("Avis laissé", Glyph.Check, "WorkshopReviewLeft", () => _ = SaveReviewAsync(client, new ClientReview(ReviewState.Left, now, review?.ProjectId), again, message));
        if (review is null) Add("Ne pas demander", Glyph.Close, "WorkshopReviewDeclined", () => _ = SaveReviewAsync(client, new ClientReview(ReviewState.Declined, now), again, message));
        else Add("Effacer le suivi", Glyph.Close, "WorkshopReviewClear", () => _ = SaveReviewAsync(client, null, again, message));
        if (link.Contains("http", StringComparison.OrdinalIgnoreCase))
            Add("Changer le lien d’avis", Glyph.Edit, "WorkshopReviewLink", () => { panel.Children.Add(LinkEditor(link, again)); });
        panel.Children.Add(message);
        return [UiKit.Overline("Avis Google"), panel];
    }

    private Control LinkEditor(string current, Action again)
    {
        var box = WorkshopControls.Identify(UiKit.Input(new TextBox { Text = current, MaxLength = 500, PlaceholderText = "https://g.page/r/…" }), "WorkshopReviewLinkBox", "Lien de votre page d’avis Google");
        var problem = new ContentControl();
        var save = ActionButton("Enregistrer le lien", Glyph.Check, "WorkshopReviewLinkSave", () =>
        {
            var link = box.Text?.Trim() ?? "";
            if (!Uri.TryCreate(link, UriKind.Absolute, out var address) || address.Scheme != Uri.UriSchemeHttps)
            {
                problem.Content = UiKit.Banner("Collez le lien de votre page d’avis, qui commence par https://.", BannerKind.Warning);
                return;
            }
            try { File.WriteAllText(ReviewLinkFile, link); again(); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            { problem.Content = UiKit.Banner(exception.Message, BannerKind.Error); }
        });
        save.HorizontalAlignment = HorizontalAlignment.Left;
        return new StackPanel
        {
            Spacing = 8,
            Children = { UiKit.Muted("Lien de votre page d’avis Google (gardé sur ce téléphone) :", 14), box, save, problem }
        };
    }

    private async Task SaveReviewAsync(ClientProfile client, ClientReview? review, Action again, ContentControl message)
    {
        if (ObservedSession() is not { State: { } state } session) return;
        var current = state.Clients.FirstOrDefault(item => item.Id == client.Id) ?? client;
        try
        {
            await SaveChecked(session, state.WorkspaceId, () => session.SaveClientAsync(current with { Review = review }, current));
            again();
        }
        catch (Exception exception) when (WorkshopControls.IsExpectedFailure(exception))
        {
            message.Content = UiKit.Banner("Le suivi d’avis n’a pas été enregistré. " + exception.Message, BannerKind.Error);
        }
    }
}
