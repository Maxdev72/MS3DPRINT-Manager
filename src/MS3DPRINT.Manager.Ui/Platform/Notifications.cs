namespace MS3DPRINT.Manager.Ui.Platform;

/// <summary>Information (green), alert that needs a look, e.g. a printer warning (amber), error of the software (red).</summary>
public enum NotificationLevel { Info, Warning, Error }

public sealed class NotificationEntry(string title, string message, bool error, string? detail)
{
    public string Title { get; } = title;
    public string Message { get; } = message;
    public bool Error => Level == NotificationLevel.Error;
    public NotificationLevel Level { get; init; } = error ? NotificationLevel.Error : NotificationLevel.Info;
    public string? Detail { get; } = detail;
    public DateTimeOffset Created { get; } = DateTimeOffset.Now;
    /// <summary>The last time the same message came back; <see cref="Repeats"/> counts the times.</summary>
    public DateTimeOffset Last { get; private set; } = DateTimeOffset.Now;
    public int Repeats { get; private set; } = 1;
    public bool Read { get; set; }
    /// <summary>An action on the result, e.g. « Ouvrir le dossier » after saving a file.</summary>
    public (string Label, Action Run)? Action { get; init; }
    /// <summary>The page that shows the subject, e.g. (« Voir sur Surveillance », "surveillance").</summary>
    public (string Label, string Route)? Link { get; init; }

    internal bool SameAs(NotificationEntry other) => other.Title == Title && other.Message == Message && other.Level == Level;

    internal void Repeat()
    {
        Repeats++;
        Last = DateTimeOffset.Now;
        Read = false;
    }
}

/// <summary>
/// Messages of the session, shared by every window: each one shows briefly as a toast in the main window and stays in
/// the notification centre (the last 200). The same message coming back is one line with a counter, not a new line.
/// </summary>
public sealed class Notifications
{
    public const int Kept = 200;
    private readonly List<NotificationEntry> _entries = [];
    private readonly object _gate = new();

    /// <summary>Raised after any change; <see cref="Posted"/> also carries the new message, for the toasts.</summary>
    public event Action? Changed;
    public event Action<NotificationEntry>? Posted;

    public IReadOnlyList<NotificationEntry> Entries { get { lock (_gate) return [.. _entries]; } }
    public int Unread { get { lock (_gate) return _entries.Count(entry => !entry.Read); } }

    public NotificationEntry Notify(string message, bool error = false, string? detail = null, (string Label, Action Run)? action = null)
        => Add(new NotificationEntry(message, "", error, detail) { Action = action });

    public NotificationEntry Add(NotificationEntry entry)
    {
        lock (_gate)
        {
            if (_entries.FirstOrDefault(entry.SameAs) is { } known)
            {
                known.Repeat();
                _entries.Remove(known);
                entry = known;
            }
            _entries.Insert(0, entry);
            if (_entries.Count > Kept) _entries.RemoveRange(Kept, _entries.Count - Kept);
        }
        Posted?.Invoke(entry);
        Changed?.Invoke();
        return entry;
    }

    public void MarkRead() => MarkRead(Entries);

    public void MarkRead(IEnumerable<NotificationEntry> entries)
    {
        var changed = false;
        lock (_gate) foreach (var entry in entries.Where(e => !e.Read)) { entry.Read = true; changed = true; }
        if (changed) Changed?.Invoke();
    }

    public void Clear()
    {
        lock (_gate) _entries.Clear();
        Changed?.Invoke();
    }
}
