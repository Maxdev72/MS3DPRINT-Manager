using MS3DPRINT.Manager.Core.Workspace;

namespace MS3DPRINT.Manager.Core.Mobile;

public static class MobileTaskWorkspace
{
    private static string FilePath(string root) => Path.Combine(root, ".ms3dprint-manager", "mobile-workspace-id.txt");

    public static Guid? Read(string root)
    {
        var path = FilePath(root);
        WorkspacePathSafety.EnsureNoLinks(path);
        if (!File.Exists(path)) return null;
        if (new FileInfo(path).Length > 100 || !Guid.TryParse(File.ReadAllText(path), out var id) || id == Guid.Empty)
            throw new InvalidDataException("L’identifiant de l’atelier mobile est illisible. Le fichier est conservé.");
        return id;
    }

    public static Guid GetOrCreate(string root)
    {
        using var mutation = ProfileMutationLock.Acquire(FilePath(root));
        if (Read(root) is { } existing) return existing;
        var id = Guid.NewGuid();
        MobileTaskProtocol.WriteFile(FilePath(root), System.Text.Encoding.UTF8.GetBytes(id.ToString("D")));
        return id;
    }
}
