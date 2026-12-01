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

    /// <summary>The main window came back to the front.</summary>
    event Action? Activated;

    /// <summary>Another start of the application asks for a page (a notification left in Windows opens Surveillance).</summary>
    event Action<string>? PageRequested;

    /// <summary>Shows a folder in the Windows Explorer.</summary>
    void OpenFolder(string path);

    /// <summary>Closes the application normally, as with the window's cross.</summary>
    void Quit();
}
