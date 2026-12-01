namespace MS3DPRINT.Manager.Desktop;

/// <summary>Hooks set by the Windows installer build; both stay null for a portable or development build.</summary>
public static class UpdateService
{
    /// <summary>Looks for a newer version: its number, or null when this one is the latest. Throws when the check fails.</summary>
    public static Func<Task<string?>>? Check { get; set; }

    /// <summary>Downloads the version found by the last check.</summary>
    public static Func<Task>? Download { get; set; }

    /// <summary>Starts the installer, which waits for the application to close normally, then installs and restarts it.</summary>
    public static Action? InstallAfterExit { get; set; }

    /// <summary>Settings → Application: « Rechercher une mise à jour » asks the update watcher of the main window.</summary>
    public static event Action? CheckRequested;

    public static void RequestCheck() => CheckRequested?.Invoke();
}
