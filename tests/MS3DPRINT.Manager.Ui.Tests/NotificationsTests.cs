using MS3DPRINT.Manager.Ui.Components;
using MS3DPRINT.Manager.Ui.Platform;

namespace MS3DPRINT.Manager.Ui.Tests;

public sealed class NotificationsTests
{
    [Fact]
    public void The_same_message_coming_back_is_one_unread_line_with_a_counter()
    {
        var notifications = new Notifications();
        var first = notifications.Add(new NotificationEntry("Alerte · H2D", "Buse bouchée", false, null) { Level = NotificationLevel.Warning });
        notifications.Notify("Projet créé.");
        notifications.MarkRead();

        var again = notifications.Add(new NotificationEntry("Alerte · H2D", "Buse bouchée", false, null) { Level = NotificationLevel.Warning });

        Assert.Same(first, again);
        Assert.Equal(2, again.Repeats);
        Assert.False(again.Read);
        Assert.Equal(2, notifications.Entries.Count);
        Assert.Same(again, notifications.Entries[0]);
        Assert.Equal(1, notifications.Unread);
    }

    [Fact]
    public void Another_alert_of_the_same_printer_is_a_line_of_its_own()
    {
        var notifications = new Notifications();
        notifications.Add(new NotificationEntry("Alerte · H2D", "Buse bouchée", false, null) { Level = NotificationLevel.Warning });
        notifications.Add(new NotificationEntry("Alerte · H2D", "Porte ouverte", false, null) { Level = NotificationLevel.Warning });
        Assert.Equal(2, notifications.Entries.Count);
    }

    [Fact]
    public void Marking_some_entries_read_leaves_the_others_unread()
    {
        var notifications = new Notifications();
        var a = notifications.Notify("Un");
        notifications.Notify("Deux", error: true);
        notifications.MarkRead([a]);
        Assert.True(a.Read);
        Assert.Equal(1, notifications.Unread);
        Assert.Equal(NotificationLevel.Error, notifications.Entries[0].Level);
    }

    [Fact]
    public void Recent_times_read_as_minutes()
    {
        var now = DateTimeOffset.Now;
        Assert.Equal("À l’instant", NotificationCenter.When(now.AddSeconds(-20), now));
        Assert.Equal("Il y a 5 min", NotificationCenter.When(now.AddMinutes(-5), now));
    }
}
