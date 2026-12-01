namespace MS3DPRINT.Manager.Ui.Platform;

public sealed class NotificationEntry(string title, string message, bool error, string? detail)
{
    public string Title { get; } = title;
    public string Message { get; } = message;
    public bool Error { get; } = error;
    public string? Detail { get; } = detail;
    public DateTimeOffset Created { get; } = DateTimeOffset.Now;
    public bool Read { get; set; }
    /// <summary>An action on the result, e.g. « Ouvrir le dossier » after saving a file; shown on the toast only.</summary>
    public (string Label, Action Run)? Action { get; init; }
}

/// <summary>
/// Messages of the session, shared by every window: each one shows briefly as a toast in the main window and stays in
/// the notification centre (the last 200), as in the current version.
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
            _entries.Insert(0, entry);
            if (_entries.Count > Kept) _entries.RemoveRange(Kept, _entries.Count - Kept);
        }
        Posted?.Invoke(entry);
        Changed?.Invoke();
        return entry;
    }

    public void MarkRead()
    {
        lock (_gate) foreach (var entry in _entries) entry.Read = true;
        Changed?.Invoke();
    }

    public void Clear()
    {
        lock (_gate) _entries.Clear();
        Changed?.Invoke();
    }
}
