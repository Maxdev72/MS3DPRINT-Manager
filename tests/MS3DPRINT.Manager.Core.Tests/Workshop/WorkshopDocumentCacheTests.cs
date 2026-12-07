using MS3DPRINT.Manager.Companion.Services;

namespace MS3DPRINT.Manager.Core.Tests.Workshop;

public sealed class WorkshopDocumentCacheTests
{
    [Fact]
    public void Reopening_repairs_a_truncated_viewer_copy_from_the_valid_download()
    {
        var root = Directory.CreateTempSubdirectory("workshop-viewer-cache-");
        try
        {
            var content = "%PDF-1.7 complete fictitious document"u8.ToArray();
            var path = WorkshopDocumentCache.Store(root.FullName, ".pdf", content);
            File.WriteAllBytes(path, content[..5]);
            Assert.Equal(path, WorkshopDocumentCache.Store(root.FullName, ".pdf", content));
            Assert.Equal(content, File.ReadAllBytes(path));
            Assert.Empty(root.GetFiles("*.tmp"));
            Assert.Throws<ArgumentException>(() => WorkshopDocumentCache.Store(root.FullName, "/../outside", content));
        }
        finally { root.Delete(true); }
    }
}
