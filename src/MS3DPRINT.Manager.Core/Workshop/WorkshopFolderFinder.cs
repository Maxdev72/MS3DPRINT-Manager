namespace MS3DPRINT.Manager.Core.Workshop;

/// <summary>Finds the workshop folder in a Nextcloud account: the root and two levels below, hidden folders skipped, bounded.</summary>
public static class WorkshopFolderFinder
{
    private const int MaxListings = 60;

    public static async Task<IReadOnlyList<string>> FindAsync(
        Func<string, CancellationToken, Task<IReadOnlyList<WorkshopRemoteEntry>>> list, CancellationToken token = default)
    {
        var found = new List<string>();
        var queue = new Queue<(string Path, int Depth)>([("", 0)]);
        for (var listings = 0; queue.Count > 0 && listings < MaxListings; listings++)
        {
            var (path, depth) = queue.Dequeue();
            var folders = (await list(path, token).ConfigureAwait(false))
                .Where(entry => entry.IsDirectory).Select(entry => entry.Path.TrimEnd('/'))
                .Where(full => full != path) // some servers list the folder itself
                .Select(full => (Full: full, Name: full[(full.LastIndexOf('/') + 1)..])).ToArray();
            if (folders.Any(folder => folder.Name is "01_CLIENTS" or ".ms3dprint-manager")) { found.Add(path); continue; }
            if (depth < 2)
                foreach (var folder in folders.Where(folder => !folder.Name.StartsWith('.')))
                    queue.Enqueue((folder.Full, depth + 1));
        }
        return found.Order(StringComparer.Ordinal).ToArray();
    }
}
