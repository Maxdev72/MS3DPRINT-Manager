using MS3DPRINT.Manager.Core.Storage;

namespace MS3DPRINT.Manager.Core.Tests.Storage;

public sealed class AtomicFileTests
{
    [Fact]
    public void Write_replaces_the_file_and_leaves_nothing_beside_it()
    {
        var folder = Directory.CreateTempSubdirectory("ms3dprint-atomic-");
        try
        {
            var path = Path.Combine(folder.FullName, "reglage.json");
            AtomicFile.WriteAllText(path, "premier");
            AtomicFile.WriteAllText(path, "second");
            Assert.Equal("second", File.ReadAllText(path));
            Assert.Equal([path], Directory.GetFiles(folder.FullName));

            // A failed write keeps the previous content and removes its temporary file.
            using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
                Assert.True(Record.Exception(() => AtomicFile.WriteAllText(path, "troisième")) is IOException or UnauthorizedAccessException);
            Assert.Equal("second", File.ReadAllText(path));
            Assert.Equal([path], Directory.GetFiles(folder.FullName));
        }
        finally { folder.Delete(recursive: true); }
    }
}
