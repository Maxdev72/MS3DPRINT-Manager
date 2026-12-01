namespace MS3DPRINT.Manager.Ui.Platform;

/// <summary>What the pages need from the operating system; Windows implements it now, Android later.</summary>
public interface IDesktop
{
    /// <summary>Files dropped on an element marked data-drop="zone", with their real paths.</summary>
    event Action<string, IReadOnlyList<string>>? FilesDropped;

    /// <param name="filter">"Modèles 3D|*.stl;*.3mf|Tous les fichiers|*.*"</param>
    /// <returns>The chosen file, or null when cancelled.</returns>
    Task<string?> PickFile(string title, string filter);

    /// <summary>Opens a page in its own window (Surveillance…), or brings it to the front when already open.</summary>
    void OpenWindow(string path, string title);
}
