using System.Text.Json;
using MS3DPRINT.Manager.Core.Storage;
using MS3DPRINT.Manager.Core.Workspace;

namespace MS3DPRINT.Manager.Desktop.Dashboard;

/// <summary>The last backup made from this software (moved from MainWindow.Settings.Backups.cs), kept in the workspace metadata.</summary>
public static class WorkspaceBackupHistory
{
    private sealed record LastBackup(DateTimeOffset At, string ArchivePath, int FileCount, long TotalBytes, bool IncludesDocuments);

    private static string PathFor(string root) => Path.Combine(root, ".ms3dprint-manager", "last-backup.json");

    public static string Size(long bytes) => bytes >= 1024L * 1024 * 1024 ? $"{bytes / (1024d * 1024 * 1024):N1} Gio" : $"{bytes / (1024d * 1024):N1} Mio";

    public static bool IsBackupError(Exception exception) => exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or JsonException or System.Security.SecurityException;

    /// <summary>The status line shown under the backup buttons.</summary>
    public static string Status(string root)
    {
        try
        {
            var path = PathFor(root); WorkspacePathSafety.EnsureNoLinks(path);
            if (!File.Exists(path)) return "Aucune sauvegarde enregistrée depuis ce logiciel.";
            var last = JsonSerializer.Deserialize<LastBackup>(File.ReadAllText(path)) ?? throw new JsonException();
            return $"Dernière sauvegarde réussie : {last.At.ToLocalTime():dd/MM/yyyy à HH:mm} · {last.FileCount:N0} fichiers · {Size(last.TotalBytes)}\n" +
                (last.IncludesDocuments ? "Avec documents" : "Sans documents") + " · " + last.ArchivePath;
        }
        catch (Exception exception) when (IsBackupError(exception))
        { return "Historique de sauvegarde illisible. Vous pouvez créer une nouvelle sauvegarde."; }
    }

    public static void Record(string root, WorkspaceBackupPreview result, string archive, bool documents)
    {
        var path = PathFor(root); WorkspacePathSafety.EnsureNoLinks(path);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(new LastBackup(result.CreatedAt, archive, result.FileCount, result.TotalBytes, documents)));
            File.Move(temporary, path, overwrite: true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    /// <summary>A restored copy goes in a new folder, never inside the active workspace.</summary>
    public static string RestoreDestination(string root, string parent)
    {
        var destination = Path.Combine(parent, $"MS3DPRINT-restaure-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..4]}");
        if (Path.GetFullPath(destination).StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new IOException("Choisissez un dossier parent en dehors de l’espace de travail actif.");
        return destination;
    }
}
