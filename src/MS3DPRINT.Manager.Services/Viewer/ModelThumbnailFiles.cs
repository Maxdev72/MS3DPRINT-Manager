using System.Security.Cryptography;
using System.Text;
using MS3DPRINT.Manager.Core.Files;
using SkiaSharp;

namespace MS3DPRINT.Manager.Desktop.Viewer;

/// <summary>
/// Thumbnails of 3D models as PNG bytes for the web pages, in the same cache folder and with the same names as the current
/// version (ModelThumbnails): a picture made by one version is reused by the other.
/// </summary>
public static class ModelThumbnailFiles
{
    public const int Size = 112;
    // The same limit as the 3D viewer: a model it opens also gets its picture (made once, then cached).
    private const long MaxFileBytes = MeshLoader.MaxFileBytes;
    private const uint Background = 0xFF0E1522;
    private static readonly SemaphoreSlim Gate = new(Math.Max(1, MS3DPRINT.Estimator.Parallelism.ThumbnailSlots));

    public static string CacheDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify), "MS3DPRINT Manager", "thumbnails");

    public static bool IsEligible(string path)
        => ThreeDFileSupport.IsPreviewable(path) && new FileInfo(path) is { Exists: true, Length: > 0 and <= MaxFileBytes };

    public static string CachePath(string modelPath, long length, DateTime lastWriteUtc, int size = Size)
    {
        var key = $"{Path.GetFullPath(modelPath).ToUpperInvariant()}|{length}|{lastWriteUtc.Ticks}|{size}";
        return Path.Combine(CacheDirectory, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)))[..24] + ".png");
    }

    /// <summary>The PNG of a model, from the cache or rendered once; null when the file is not a model that can be shown.</summary>
    public static async Task<byte[]?> GetAsync(string path, int size = Size, CancellationToken cancellationToken = default)
    {
        await Gate.WaitAsync(cancellationToken);
        try
        {
            return await Task.Run(() =>
            {
                if (!IsEligible(path)) return null;
                var info = new FileInfo(path);
                var cached = CachePath(path, info.Length, info.LastWriteTimeUtc, size);
                if (File.Exists(cached)) return File.ReadAllBytes(cached);
                var mesh = MeshLoader.Load(path, cancellationToken);
                var pixels = SoftwareRenderer.Render(mesh, new ViewCamera { Zoom = size > Size ? 1.15 : 1.6 }, new RenderOptions(size, size, false, 0xFF58A6FF, Background), null, cancellationToken);
                using var bitmap = new SKBitmap(new SKImageInfo(size, size, SKColorType.Bgra8888, SKAlphaType.Opaque));
                System.Runtime.InteropServices.Marshal.Copy((int[])(object)pixels, 0, bitmap.GetPixels(), pixels.Length);
                using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
                var bytes = data.ToArray();
                Directory.CreateDirectory(CacheDirectory);
                File.WriteAllBytes(cached, bytes);
                return bytes;
            }, cancellationToken);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or NotSupportedException or FormatException or UnauthorizedAccessException or ArgumentException or OperationCanceledException)
        { return null; }
        finally { Gate.Release(); }
    }
}
