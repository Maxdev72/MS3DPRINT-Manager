using MS3DPRINT.Manager.Services;

namespace MS3DPRINT.Manager.Ui.Platform;

/// <summary>A new message from a person (newsletters left aside): a notification in the application and in Windows when the window is behind.</summary>
public sealed class MailAlerts
{
    public MailAlerts(MailCenter mail, Notifications notifications, IDesktop desktop)
    {
        mail.Arrived += arrived =>
        {
            var people = arrived.Where(m => !m.Automated).ToArray();
            if (people.Length == 0) return;
            var first = people[0];
            var who = first.FromName.Length > 0 ? first.FromName : first.FromAddress;
            var title = people.Length == 1 ? $"Nouveau message de {who}" : $"{people.Length} nouveaux messages";
            var text = people.Length == 1 ? first.Subject : string.Join(", ", people.Select(m => m.FromName.Length > 0 ? m.FromName : m.FromAddress).Distinct().Take(3));
            notifications.Add(new NotificationEntry(title, text, false, null) { Link = ("Ouvrir Discussions", "discussions") });
            desktop.Alert(title, text, "discussions");
        };
    }
}
