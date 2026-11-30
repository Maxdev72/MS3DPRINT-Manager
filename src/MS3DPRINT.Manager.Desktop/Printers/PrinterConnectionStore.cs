using System.Text.Json;

namespace MS3DPRINT.Manager.Desktop.Printers;

/// <summary>Local network access to a Bambu Lab printer (LAN address, serial number, access code shown on its screen).</summary>
public sealed record PrinterConnection(string Host, string Serial, string AccessCode);

/// <summary>
/// Kept on this PC only, not in the workspace: the address is only valid on this network and the access code must not
/// be synced to the server or other devices. The access code gives full control of the printer on the local network: the file
/// is encrypted with the user's account where the system allows it (<see cref="MS3DPRINT.Manager.Core.Storage.LocalProtection"/>).
/// </summary>
public sealed class PrinterConnectionStore(string path)
{
    public static PrinterConnectionStore Default { get; } = new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify), "MS3DPRINT Manager", "printer-connections.json"));

    public PrinterConnection? Get(Guid printerId) => Load().TryGetValue(printerId, out var value) ? value : null;

    public void Set(Guid printerId, PrinterConnection? connection)
    {
        var all = Load();
        if (connection is null) all.Remove(printerId); else all[printerId] = connection;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        // Written beside, then swapped in: a reader never sees a half-written file.
        var temporary = path + ".tmp";
        File.WriteAllBytes(temporary, MS3DPRINT.Manager.Core.Storage.LocalProtection.Seal(JsonSerializer.SerializeToUtf8Bytes(all)));
        File.Move(temporary, path, overwrite: true);
        lock (_gate) _lastRead = new(all);
    }

    private readonly object _gate = new();
    private Dictionary<Guid, PrinterConnection> _lastRead = [];

    private Dictionary<Guid, PrinterConnection> Load()
    {
        try
        {
            var all = File.Exists(path) ? JsonSerializer.Deserialize<Dictionary<Guid, PrinterConnection>>(MS3DPRINT.Manager.Core.Storage.LocalProtection.Open(File.ReadAllBytes(path))) ?? [] : [];
            lock (_gate) _lastRead = new(all);
            return all;
        }
        // A file briefly locked or unreadable keeps the last connections read, so the live cards stay and a save does not
        // wipe the other printers. InvalidDataException: encrypted by another Windows account; the codes are entered again.
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or InvalidDataException) { lock (_gate) return new(_lastRead); }
    }
}
