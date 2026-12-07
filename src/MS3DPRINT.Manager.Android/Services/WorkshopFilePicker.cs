using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace MS3DPRINT.Manager.Companion.Services;

/// <summary>Photos and files to add to a project: a camera photo (reduced JPEG) or originals chosen in the file picker.</summary>
internal static class WorkshopFilePicker
{
    private const long Limit = 32 * 1024 * 1024;

    public static async Task<IReadOnlyList<(string Name, byte[] Content)>> PickAsync(bool camera)
    {
        try
        {
            if (camera)
            {
                var activity = MainActivity.Instance ?? throw new IOException("L’appareil photo n’est pas disponible.");
                var photo = await CameraCapture.TakePhotoAsync(activity);
                return photo is null ? [] : [($"photo-{DateTime.Now:yyyyMMdd-HHmmss}.jpg", photo)];
            }

            var storage = (App.Main is { } view ? TopLevel.GetTopLevel(view)?.StorageProvider : null)
                ?? throw new IOException("Le sélecteur de fichiers n’est pas disponible.");
            var chosen = await storage.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Ajouter au projet", AllowMultiple = true });
            var files = new List<(string, byte[])>();
            foreach (var file in chosen)
            {
                await using var stream = await file.OpenReadAsync();
                if (stream.CanSeek && stream.Length > Limit) throw new IOException(file.Name + " dépasse 32 Mio.");
                using var memory = new MemoryStream();
                await stream.CopyToAsync(memory);
                if (memory.Length > Limit) throw new IOException(file.Name + " dépasse 32 Mio.");
                files.Add((file.Name, memory.ToArray()));
            }
            return files;
        }
        catch (Java.Lang.Exception exception) { throw new IOException(exception.Message, exception); }
    }
}
