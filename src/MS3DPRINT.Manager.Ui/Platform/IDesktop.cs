namespace MS3DPRINT.Manager.Ui.Platform;

/// <summary>What the pages need from the operating system; Windows implements it now, Android later.</summary>
public interface IDesktop
{
    /// <summary>Files dropped on an element marked data-drop="zone", with their real paths.</summary>
    event Action<string, IReadOnlyList<string>>? FilesDropped;

    /// <param name="filter">"Modèles 3D|*.stl;*.3mf|Tous les fichiers|*.*"</param>
    /// <returns>The chosen file, or null when cancelled.</returns>
    Task<string?> PickFile(string title, string filter);

    /// <summary>A folder, or null when cancelled.</summary>
    Task<string?> PickFolder(string title);

    /// <summary>Where to write a new file (a backup…), or null when cancelled.</summary>
    /// <param name="filter">"Sauvegarde ZIP|*.zip"</param>
    Task<string?> PickSaveFile(string title, string suggestedName, string filter);

    /// <summary>Several files to import; empty when cancelled.</summary>
    Task<IReadOnlyList<string>> PickFiles(string title);

    /// <summary>Opens a file with its Windows application; returns false when Windows has none for its type.</summary>
    bool OpenFile(string path);

    /// <summary>The Windows « Ouvrir avec » window; null when it opened, otherwise the reason.</summary>
    string? OpenWith(string path);

    /// <summary>Opens a page in its own window (Surveillance…), or brings it to the front when already open.</summary>
    void OpenWindow(string path, string title);

    /// <summary>A separate window opened or closed.</summary>
    event Action? WindowsChanged;

    /// <summary>True while the page has its own window open (Surveillance on another screen…).</summary>
    bool IsWindowOpen(string path);

    void CloseWindow(string path);

    /// <summary>Opens one more full window of the application on this page (double screen); there can be several.</summary>
    void NewWindow(string path) { }

    /// <summary>
    /// False in the other full windows: what runs once for the whole application (updates, close choice, start-up) stays
    /// in the main one.
    /// </summary>
    bool IsMainWindow => true;

    /// <summary>
    /// A client, project or task was written while this window was not the one in use (another window, the phone…): the
    /// page reloads what it shows. Never raised in the window being worked in, so a form being filled is not reset.
    /// </summary>
    event Action? WorkspaceChanged { add { } remove { } }

    /// <summary>The main window came back to the front.</summary>
    event Action? Activated;

    /// <summary>Another start of the application asks for a page (a notification left in Windows opens Surveillance).</summary>
    event Action<string>? PageRequested;

    /// <summary>Opens a web page in the default browser (Google sign-in…); false when none opened.</summary>
    bool OpenBrowser(string url);

    bool OpenMail(string url) => false;

    /// <summary>A Windows notification when the window is not in front (new client message…); a click opens the page.</summary>
    void Alert(string title, string text, string page) { }

    /// <summary>Shows a folder in the Windows Explorer.</summary>
    void OpenFolder(string path);

    /// <summary>Opens the 3D-model search browser with one tab per page (a site already open is reused).</summary>
    void OpenModelBrowser(IReadOnlyList<(string Title, string Url)> pages);

    /// <summary>3D files the model browser finished downloading (a ZIP's models included), and a problem to tell, if any.</summary>
    event Action<IReadOnlyList<string>, string?>? ModelsDownloaded;

    /// <summary>The downloaded files are no longer on show: the buffer may clean them up later.</summary>
    void ReleaseDownloads(IReadOnlyList<string> paths);

    /// <summary>The close button was used and no choice is remembered yet: the page asks « Réduire » or « Quitter ».</summary>
    event Action? CloseRequested;

    /// <summary>Remembers the choice, then quits or reduces to the notification area.</summary>
    void CloseWith(bool quit);

    /// <summary>Starts the application again, after a change that every window must see (workshop mode).</summary>
    void Restart();

    /// <summary>Settings → Application: the next close asks again.</summary>
    void ResetCloseChoice();

    /// <summary>Closes the application normally, as with the window's cross.</summary>
    void Quit();
}
