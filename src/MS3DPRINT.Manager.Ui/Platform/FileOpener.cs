using Microsoft.AspNetCore.Components;
using MS3DPRINT.Manager.Core.Files;
using MS3DPRINT.Manager.Core.Storage;
using MS3DPRINT.Manager.Core.Templates;
using MS3DPRINT.Manager.Desktop;

namespace MS3DPRINT.Manager.Ui.Platform;

/// <summary>
/// Opening a file from any page (MainWindow.OpenFileAsync): image and PDF in the application, 3D model in the viewer,
/// programs refused, otherwise its Windows application, then a slicer, then « Ouvrir avec ». Each file opened inside the
/// workspace's main folders joins the recent files of the home page. One per window (scoped).
/// </summary>
public sealed class FileOpener(IDesktop desktop, Notifications notifications, NavigationManager navigation)
{
    private const string ExecutableRefused = "Ce fichier est un programme ou un script : le logiciel ne le lance pas. Ouvrez son dossier dans l’Explorateur si vous êtes sûr de sa provenance.";

    /// <summary>The image or PDF shown by the window's preview (FilePreviewHost), or null.</summary>
    public string? Preview { get; private set; }
    public event Action? Changed;

    public async Task Open(string path)
    {
        if (!File.Exists(path)) { notifications.Notify("Ce fichier n’est plus disponible.", error: true); return; }
        if (PreviewFileSupport.GetKind(path) != PreviewFileKind.None) { Show(path); await Remember(path); return; }
        if (ThreeDFileSupport.IsPreviewable(path)) { navigation.NavigateTo("visionneuse?fichier=" + Uri.EscapeDataString(path)); return; }
        if (OpenOutside(path)) await Remember(path);
    }

    public void ClosePreview() { Preview = null; Changed?.Invoke(); }

    private void Show(string path) { Preview = path; Changed?.Invoke(); }

    /// <returns>True when an application took the file.</returns>
    public bool OpenOutside(string path)
    {
        if (ExecutableFileGuard.IsExecutable(path)) { notifications.Notify(ExecutableRefused, error: true); return false; }
        if (desktop.OpenFile(path)) return true;
        // Windows has no application for this type of file: a slicer for a 3D model, else the « Ouvrir avec » window.
        if (SlicerLauncher.TryOpen(path) is { } slicer) { notifications.Notify($"Ouvert dans {slicer}."); return true; }
        return OpenWith(path);
    }

    public bool OpenWith(string path)
    {
        if (ExecutableFileGuard.IsExecutable(path)) { notifications.Notify(ExecutableRefused, error: true); return false; }
        if (desktop.OpenWith(path) is not { } error) return true;
        notifications.Notify("Impossible d’ouvrir ce fichier avec une autre application : " + error, error: true);
        return false;
    }

    public event Action? RecentChanged;

    private async Task Remember(string path)
    {
        var root = new WorkspaceLocation().Resolve();
        var relative = Path.GetRelativePath(Path.GetFullPath(root), Path.GetFullPath(path));
        if (Path.IsPathRooted(relative) || !FolderTemplates.Main.Contains(relative.Split(Path.DirectorySeparatorChar)[0], StringComparer.OrdinalIgnoreCase)) return;
        try
        {
            await Task.Run(() => new RecentFileStore(root).Remember(path, DateTimeOffset.Now));
            RecentChanged?.Invoke();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or System.Text.Json.JsonException)
        { notifications.Notify("Fichier ouvert, mais son raccourci récent n’a pas pu être enregistré : " + exception.Message, error: true); }
    }
}
