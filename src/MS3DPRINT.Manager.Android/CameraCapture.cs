using Android.App;
using Android.Content;
using Android.Provider;
using Android.Widget;
using AndroidX.Core.Content;
using MS3DPRINT.Manager.Companion.Services;

namespace MS3DPRINT.Manager.Companion;

/// <summary>
/// Takes a photo with the phone's camera app and returns it as a JPEG of reasonable size (long side 1600 px), upright.
/// If Android closes this app while the camera is open, the photo has no project to go to: it is kept in the phone's gallery.
/// </summary>
public static class CameraCapture
{
    private const int RequestCode = 4101;
    private static TaskCompletionSource<byte[]?>? _pending;
    private static Java.IO.File? _target;

    private static string MarkerPath => Path.Combine(Path.GetTempPath(), "photo-en-cours.txt");

    public static Task<byte[]?> TakePhotoAsync(Activity activity)
    {
        _pending?.TrySetResult(null);
        var directory = new Java.IO.File(activity.CacheDir, "photos");
        directory.Mkdirs();
        _target = new Java.IO.File(directory, $"ticket-{Guid.NewGuid():N}.jpg");
        try { File.WriteAllText(MarkerPath, _target.AbsolutePath); } catch (IOException) { }
        var uri = FileProvider.GetUriForFile(activity, "fr.ms3dprint.compagnon.fileprovider", _target)
            ?? throw new InvalidOperationException("Impossible de préparer le fichier de la photo.");
        var intent = new Intent(MediaStore.ActionImageCapture);
        intent.PutExtra(MediaStore.ExtraOutput, uri);
        intent.AddFlags(ActivityFlags.GrantWriteUriPermission | ActivityFlags.GrantReadUriPermission);
        _pending = new TaskCompletionSource<byte[]?>();
        try { activity.StartActivityForResult(intent, RequestCode); }
        catch (ActivityNotFoundException) { _pending.TrySetResult(null); }
        return _pending.Task;
    }

    public static void OnResult(Activity activity, int requestCode, Result resultCode)
    {
        if (requestCode != RequestCode) return;
        var pending = _pending; var file = _target; _pending = null; _target = null;
        // The process was restarted while the camera was open: find the file again from the marker.
        if (pending is null)
        {
            try { if (File.Exists(MarkerPath)) file = new Java.IO.File(File.ReadAllText(MarkerPath).Trim()); } catch (IOException) { }
        }
        try { File.Delete(MarkerPath); } catch (IOException) { }
        byte[]? photo = null;
        if (pending is not null && resultCode == Result.Ok && file is not null && file.Exists())
        {
            try { photo = PhotoTools.NormalizeFile(file.AbsolutePath); }
            catch (Exception exception) when (exception is Java.IO.IOException or IOException or OutOfMemoryException) { photo = null; }
        }
        if (pending is null && resultCode == Result.Ok && file is not null && file.Exists() && !KeepInGallery(activity, file)) return;
        if (file is not null && file.Exists()) file.Delete();
        pending?.TrySetResult(photo);
    }

    /// <summary>Copies a photo whose project was lost with the app into Images › MS3DPRINT, then says where it is.</summary>
    private static bool KeepInGallery(Activity activity, Java.IO.File file)
    {
        try
        {
            var photo = PhotoTools.NormalizeFile(file.AbsolutePath) ?? File.ReadAllBytes(file.AbsolutePath);
            var name = $"photo-{DateTime.Now:yyyyMMdd-HHmmss}.jpg";
            string place;
            if (OperatingSystem.IsAndroidVersionAtLeast(29))
            {
                var values = new ContentValues();
                values.Put(MediaStore.IMediaColumns.DisplayName, name);
                values.Put(MediaStore.IMediaColumns.MimeType, "image/jpeg");
                values.Put(MediaStore.IMediaColumns.RelativePath, Android.OS.Environment.DirectoryPictures + "/MS3DPRINT");
                var resolver = activity.ContentResolver ?? throw new IOException("Galerie indisponible.");
                var uri = resolver.Insert(MediaStore.Images.Media.ExternalContentUri!, values) ?? throw new IOException("Galerie indisponible.");
                using var stream = resolver.OpenOutputStream(uri) ?? throw new IOException("Galerie indisponible.");
                stream.Write(photo);
                place = "dans la galerie, album MS3DPRINT";
            }
            else
            {
                // shortcut: before Android 10 the gallery needs a storage permission; the photo stays in the Compagnon's own Pictures folder.
                var directory = activity.GetExternalFilesDir(Android.OS.Environment.DirectoryPictures) ?? throw new IOException("Stockage indisponible.");
                File.WriteAllBytes(Path.Combine(directory.AbsolutePath, name), photo);
                place = "dans le dossier Images du Compagnon";
            }
            Toast.MakeText(activity, $"Le Compagnon a été fermé pendant la photo. Elle est gardée {place} : ajoutez-la au projet avec « Fichiers ».", ToastLength.Long)!.Show();
            return true;
        }
        catch (Exception exception) when (exception is Java.Lang.Exception or IOException or OutOfMemoryException)
        {
            Toast.MakeText(activity, "La photo n’a pas pu être rangée dans la galerie : " + exception.Message, ToastLength.Long)!.Show();
            return false;
        }
    }
}
