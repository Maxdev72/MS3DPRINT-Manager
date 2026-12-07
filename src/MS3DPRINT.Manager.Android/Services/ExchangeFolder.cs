using Avalonia.Platform.Storage;
using MS3DPRINT.Manager.Core.Mobile;

namespace MS3DPRINT.Manager.Companion.Services;

/// <summary>The "Echanges mobile" folder of the Nextcloud workspace, reached through the Android file picker (no wide storage permission).</summary>
public sealed class ExchangeFolder
{
    private IStorageFolder? _folder;
    public bool IsConfigured => _folder is not null;
    public string? Name { get; private set; }
    public int Generation { get; private set; }

    /// <summary>Reopens the folder chosen earlier. False when it was never chosen or is no longer reachable.</summary>
    public async Task<bool> RestoreAsync(IStorageProvider storage, LocalData data)
    {
        _folder = null;
        Generation++;
        if (string.IsNullOrEmpty(data.FolderBookmark)) return false;
        try
        {
            _folder = await storage.OpenFolderBookmarkAsync(data.FolderBookmark);
            Name = _folder is null ? null : data.FolderName ?? _folder.Name;
            return _folder is not null;
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or UnauthorizedAccessException or Java.Lang.Exception)
        { _folder = null; return false; }
    }

    public async Task<bool> PickAsync(IStorageProvider storage, LocalData data)
    {
        var picked = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Choisir le dossier « Echanges mobile »", AllowMultiple = false });
        if (picked.FirstOrDefault() is not { } folder) return false;
        var bookmark = await folder.SaveBookmarkAsync();
        Generation++;
        _folder = folder; Name = folder.Name;
        data.FolderBookmark = bookmark; data.FolderName = folder.Name;
        return true;
    }

    public async Task<IReadOnlyList<string>> ListNamesAsync()
    {
        var names = new List<string>();
        if (_folder is null) return names;
        await foreach (var item in _folder.GetItemsAsync()) names.Add(item.Name);
        return names;
    }

    /// <summary>Repairs an interrupted copy and verifies its contents before the local original may be removed.</summary>
    public async Task WriteAsync(string name, byte[] bytes)
    {
        var folder = _folder ?? throw new IOException("Le dossier d’échange n’est pas choisi.");
        await MobileTransfer.WriteVerifiedAsync(bytes, () => ReadAsync(name), async content =>
        {
            var file = await folder.CreateFileAsync(name) ?? throw new IOException("Le dossier d’échange refuse la création du fichier.");
            await using var stream = await file.OpenWriteAsync();
            await stream.WriteAsync(content);
            await stream.FlushAsync();
        });
    }

    /// <summary>Creates then deletes a tiny file: proves that the phone may write in the folder.</summary>
    public async Task TestWriteAsync()
    {
        var folder = _folder ?? throw new IOException("Le dossier d’échange n’est pas choisi.");
        var file = await folder.CreateFileAsync("test-connexion-" + Guid.NewGuid().ToString("N")[..6] + ".tmp") ?? throw new IOException("Le dossier d’échange refuse la création du fichier.");
        await using (var stream = await file.OpenWriteAsync()) await stream.WriteAsync("ok"u8.ToArray());
        await file.DeleteAsync();
    }

    public async Task<byte[]?> ReadAsync(string name)
    {
        if (_folder is null) return null;
        await foreach (var item in _folder.GetItemsAsync())
        {
            if (!string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase) || item is not IStorageFile file) continue;
            await using var stream = await file.OpenReadAsync();
            using var limited = new MS3DPRINT.Manager.Core.Files.LimitedReadStream(stream,
                new MS3DPRINT.Manager.Core.Files.ReadBudget(32L * 1024 * 1024), "Le fichier d’échange dépasse 32 Mo.");
            using var memory = new MemoryStream();
            await limited.CopyToAsync(memory);
            return memory.ToArray();
        }
        return null;
    }
}
