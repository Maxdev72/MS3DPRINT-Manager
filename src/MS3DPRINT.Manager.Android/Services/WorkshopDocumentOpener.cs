using Android.Content;
using Android.Webkit;
using AndroidX.Core.Content;
using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace MS3DPRINT.Manager.Companion.Services;

internal static class WorkshopDocumentOpener
{
    public static async Task OpenAsync(string relativePath, byte[] bytes)
    {
        if (bytes.Length > 32 * 1024 * 1024) throw new IOException("Ce document dépasse 32 Mio.");
        var activity = MainActivity.Instance ?? throw new IOException("Le téléphone n’est pas prêt à ouvrir un document.");
        var name = Path.GetFileName(relativePath.Replace('\\', '/'));
        var extension = Path.GetExtension(name).ToLowerInvariant();
        if (extension is not (".pdf" or ".png" or ".jpg" or ".jpeg" or ".webp" or ".txt" or ".csv"))
        { await ExportAsync(name, bytes); return; }
        var folder = Path.Combine(activity.CacheDir!.AbsolutePath, "workshop-documents");
        Directory.CreateDirectory(folder);
        var path = WorkshopDocumentCache.Store(folder, extension, bytes);
        // Automatic cache housekeeping touches only files whose names this class generates.
        var files = new DirectoryInfo(folder).GetFiles().Where(f => f.Name.Length > 64
            && f.Name[..64].All(Uri.IsHexDigit)).OrderByDescending(f => f.LastWriteTimeUtc).ToArray();
        long kept = new FileInfo(path).Length;
        foreach (var old in files.Where(f => f.FullName != path))
        {
            kept += old.Length;
            if (kept <= 64L * 1024 * 1024) continue;
            try { old.Delete(); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        try
        {
            var uri = FileProvider.GetUriForFile(activity, "fr.ms3dprint.compagnon.fileprovider", new Java.IO.File(path))
                ?? throw new IOException("Le document ne peut pas être partagé avec le lecteur.");
            var mime = MimeTypeMap.Singleton?.GetMimeTypeFromExtension(extension.TrimStart('.')) ?? "application/octet-stream";
            using var intent = new Intent(Intent.ActionView);
            intent.SetDataAndType(uri, mime); intent.AddFlags(ActivityFlags.GrantReadUriPermission);
            activity.StartActivity(intent);
        }
        catch (ActivityNotFoundException) { await ExportAsync(name, bytes); }
        catch (Java.Lang.Exception exception) { throw new IOException("Impossible d’ouvrir ce document sur le téléphone.", exception); }
    }

    private static async Task ExportAsync(string name, byte[] bytes)
    {
        var storage = App.Main is { } view ? TopLevel.GetTopLevel(view)?.StorageProvider : null;
        if (storage is null) throw new IOException("Le sélecteur de fichiers n’est pas disponible.");
        var target = await storage.SaveFilePickerAsync(new FilePickerSaveOptions { Title = "Enregistrer une copie du document", SuggestedFileName = name });
        if (target is null) return;
        await using var stream = await target.OpenWriteAsync();
        await stream.WriteAsync(bytes); await stream.FlushAsync();
    }
}
