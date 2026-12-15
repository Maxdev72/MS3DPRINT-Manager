using MS3DPRINT.Manager.Core.Files;
using SkiaSharp;

namespace MS3DPRINT.Manager.Desktop.Viewer;

/// <summary>
/// Thumbnails of photos and pictures as JPEG bytes for the file lists and the photo strip: decoded at a reduced scale,
/// turned upright (a phone photo carries its rotation apart), made once then kept in the thumbnail cache.
/// </summary>
public static class ImageThumbnailFiles
{
    // Beyond this, a picture is not decoded for a thumbnail (a scan of several hundred megapixels): the file icon stays.
    private const long MaxFileBytes = 80L * 1024 * 1024;
    private static readonly SemaphoreSlim Gate = new(Math.Max(1, MS3DPRINT.Estimator.Parallelism.ThumbnailSlots));

    public static bool IsEligible(string path)
        => PreviewFileSupport.GetKind(path) == PreviewFileKind.Image && new FileInfo(path) is { Exists: true, Length: > 0 and <= MaxFileBytes };

    /// <summary>The JPEG of a picture, its longest side at most <paramref name="size"/>; null when it cannot be read.</summary>
    public static async Task<byte[]?> GetAsync(string path, int size, CancellationToken cancellationToken = default)
    {
        await Gate.WaitAsync(cancellationToken);
        try
        {
            return await Task.Run(() =>
            {
                if (!IsEligible(path)) return null;
                var info = new FileInfo(path);
                var cached = Path.ChangeExtension(ModelThumbnailFiles.CachePath(path, info.Length, info.LastWriteTimeUtc, size), ".jpg");
                if (File.Exists(cached)) return File.ReadAllBytes(cached);
                var bytes = Make(path, size);
                if (bytes is null) return null;
                Directory.CreateDirectory(ModelThumbnailFiles.CacheDirectory);
                File.WriteAllBytes(cached, bytes);
                return bytes;
            }, cancellationToken);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or NotSupportedException or FormatException or UnauthorizedAccessException or ArgumentException or OperationCanceledException)
        { return null; }
        finally { Gate.Release(); }
    }

    internal static byte[]? Make(string path, int size)
    {
        using var codec = SKCodec.Create(path);
        if (codec is null) return null;
        var full = codec.Info;
        var scale = Math.Min(1f, (float)size / Math.Max(full.Width, full.Height));
        // The codec decodes JPEG at 1/2, 1/4, 1/8 directly: much faster than the full picture then a resize.
        var decoded = codec.GetScaledDimensions(Math.Max(scale, 1f / 8));
        using var bitmap = new SKBitmap(new SKImageInfo(decoded.Width, decoded.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
        var result = codec.GetPixels(bitmap.Info, bitmap.GetPixels());
        if (result is not (SKCodecResult.Success or SKCodecResult.IncompleteInput)) return null;
        var width = Math.Max(1, (int)Math.Round(full.Width * scale));
        var height = Math.Max(1, (int)Math.Round(full.Height * scale));
        using var small = bitmap.Resize(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear)) ?? bitmap.Copy();
        using var upright = Upright(small, codec.EncodedOrigin);
        using var image = SKImage.FromBitmap(upright);
        using var data = image.Encode(SKEncodedImageFormat.Jpeg, 82);
        return data?.ToArray();
    }

    private static SKBitmap Upright(SKBitmap source, SKEncodedOrigin origin)
    {
        if (origin is SKEncodedOrigin.TopLeft or SKEncodedOrigin.Default) return source.Copy();
        var swap = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var target = new SKBitmap(swap ? source.Height : source.Width, swap ? source.Width : source.Height, source.ColorType, source.AlphaType);
        using var canvas = new SKCanvas(target);
        float w = source.Width, h = source.Height;
        canvas.SetMatrix(origin switch
        {
            SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),
            SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightTop => new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1),
            SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1),
            _ => SKMatrix.Identity
        });
        canvas.DrawBitmap(source, 0, 0);
        return target;
    }
}
