using MS3DPRINT.Manager.Desktop.Agenda;
using Xunit;

namespace MS3DPRINT.Manager.Ui.Tests;

public sealed class GoogleAgendaTests
{
    private static readonly DateOnly Day = new(2026, 12, 10);

    [Fact]
    public void Plan_adds_changes_and_removes_only_what_differs()
    {
        var wanted = new[]
        {
            new DueEntry("a", "Nouveau (A-1)", Day, "x"),
            new DueEntry("b", "Déplacé (B-1)", Day.AddDays(2), "x"),
            new DueEntry("c", "Inchangé (C-1)", Day, "x"),
        };
        var existing = new[]
        {
            new RemoteDue("e-b", "b", "Déplacé (B-1)", Day, "x"),
            new RemoteDue("e-c", "c", "Inchangé (C-1)", Day, "x"),
            new RemoteDue("e-c2", "c", "Inchangé (C-1)", Day, "x"),
            new RemoteDue("e-old", "z", "Terminé (Z-1)", Day, "x"),
        };

        var plan = DueSync.Plan(wanted, existing);

        Assert.Equal(["a"], plan.Add.Select(e => e.Key));
        Assert.Equal([("e-b", "b")], plan.Change.Select(c => (c.EventId, c.Entry.Key)));
        Assert.Equal(["e-c2", "e-old"], plan.Remove.Order());
    }

    [Fact]
    public void Plan_is_empty_when_the_calendar_already_matches()
    {
        var plan = DueSync.Plan([new DueEntry("a", "A", Day, "d")], [new RemoteDue("e", "a", "A", Day, "d")]);
        Assert.Empty(plan.Add); Assert.Empty(plan.Change); Assert.Empty(plan.Remove);
    }

    [Fact]
    public void Client_id_must_be_a_google_desktop_client()
    {
        var agenda = new GoogleAgenda(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json"), new HttpClient());
        Assert.Throws<ArgumentException>(() => agenda.SetClient("pas-un-id", "secret"));
        Assert.False(agenda.IsConfigured);
    }
}
