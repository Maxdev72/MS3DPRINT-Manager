using System.Text.Json;

namespace MS3DPRINT.Manager.Companion.Services;

public sealed record NextcloudConnection(string WorkshopUrl, string Username, string AppPassword)
{
    public Uri ValidateAndGetUri()
    {
        if (WorkshopUrl is null || WorkshopUrl.Length > 4096 || !Uri.TryCreate(WorkshopUrl.Trim(), UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(uri.UserInfo)
            || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
            throw new ArgumentException("Indiquez l’adresse HTTPS du dossier de l’atelier, sans identifiant dans l’adresse, paramètre ni fragment.");
        if (string.IsNullOrWhiteSpace(Username) || Username.Length > 1024 || Username.Contains(':')
            || Username.Any(char.IsControl) || string.IsNullOrEmpty(AppPassword) || AppPassword.Length > 8192)
            throw new ArgumentException("L’identifiant et le mot de passe d’application Nextcloud sont requis.");
        return new Uri(uri.AbsoluteUri.TrimEnd('/') + "/");
    }

    public override string ToString() => "Connexion Nextcloud (accès protégés)";
}

/// <summary>Protection is provided by Android Keystore; tests inject their own protection without touching that key.</summary>
public sealed class NextcloudConnectionStore(string path, Func<byte[], byte[]> protect, Func<byte[], byte[]> unprotect)
{
    private readonly string _path = Path.GetFullPath(path);

    public NextcloudConnection? Load()
    {
        if (!File.Exists(_path)) return null;
        using var source = File.OpenRead(_path);
        using var limited = new MS3DPRINT.Manager.Core.Files.LimitedReadStream(source,
            new MS3DPRINT.Manager.Core.Files.ReadBudget(64 * 1024), "La configuration Nextcloud est trop volumineuse.");
        using var memory = new MemoryStream(); limited.CopyTo(memory);
        var plain = unprotect(memory.ToArray());
        try
        {
            var value = JsonSerializer.Deserialize<NextcloudConnection>(plain) ?? throw new JsonException("Configuration Nextcloud vide.");
            value.ValidateAndGetUri();
            return value;
        }
        finally { System.Security.Cryptography.CryptographicOperations.ZeroMemory(plain); }
    }

    public void Save(NextcloudConnection connection)
    {
        connection.ValidateAndGetUri();
        var plain = JsonSerializer.SerializeToUtf8Bytes(connection);
        byte[] encrypted;
        try { encrypted = protect(plain); }
        finally { System.Security.Cryptography.CryptographicOperations.ZeroMemory(plain); }
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var temporary = _path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            { stream.Write(encrypted); stream.Flush(true); }
            File.Move(temporary, _path, true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    public void Forget() { if (File.Exists(_path)) File.Delete(_path); }
}
