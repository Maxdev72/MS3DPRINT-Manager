using MS3DPRINT.Manager.Desktop.Viewer;
using SkiaSharp;

namespace MS3DPRINT.Manager.Ui.Tests;

public sealed class ImageThumbnailTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "ms3dprint-thumbs-" + Guid.NewGuid().ToString("N"));

    public ImageThumbnailTests() => Directory.CreateDirectory(_folder);
    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task A_photo_is_reduced_keeping_its_shape_and_a_broken_one_gives_nothing()
    {
        var photo = Path.Combine(_folder, "photo.jpg");
        using (var bitmap = new SKBitmap(1600, 800))
        {
            bitmap.Erase(SKColors.Orange);
            using var data = bitmap.Encode(SKEncodedImageFormat.Jpeg, 90);
            File.WriteAllBytes(photo, data.ToArray());
        }
        var broken = Path.Combine(_folder, "casse.jpg");
        File.WriteAllText(broken, "pas une image");

        var thumb = await ImageThumbnailFiles.GetAsync(photo, 112);

        using var read = SKBitmap.Decode(thumb!);
        Assert.Equal((112, 56), (read.Width, read.Height));
        Assert.Null(await ImageThumbnailFiles.GetAsync(broken, 112));
    }
}
