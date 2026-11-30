using MS3DPRINT.Manager.Desktop.Printers;

namespace MS3DPRINT.Manager.Core.Tests.Printers;

public sealed class PrinterConnectionStoreTests
{
    [Fact]
    public void Unreadable_file_keeps_the_last_connections_and_a_save_keeps_the_others()
    {
        var folder = Directory.CreateTempSubdirectory("ms3dprint-connections-");
        try
        {
            var path = Path.Combine(folder.FullName, "printer-connections.json");
            var store = new PrinterConnectionStore(path);
            Guid first = Guid.NewGuid(), second = Guid.NewGuid(), third = Guid.NewGuid();
            store.Set(first, new("192.0.2.1", "A", "a"));
            store.Set(second, new("192.0.2.2", "B", "b"));

            // Locked by another program: the cards keep their connection.
            using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
                Assert.Equal("192.0.2.1", store.Get(first)?.Host);

            // Damaged file: still the last connections, and saving a printer does not wipe the others.
            File.WriteAllText(path, "{ coupé");
            Assert.Equal("192.0.2.2", store.Get(second)?.Host);
            store.Set(third, new("192.0.2.3", "C", "c"));
            var reopened = new PrinterConnectionStore(path);
            Assert.Equal("192.0.2.1", reopened.Get(first)?.Host);
            Assert.Equal("192.0.2.3", reopened.Get(third)?.Host);
            Assert.False(File.Exists(path + ".tmp"));
        }
        finally { folder.Delete(recursive: true); }
    }
}
