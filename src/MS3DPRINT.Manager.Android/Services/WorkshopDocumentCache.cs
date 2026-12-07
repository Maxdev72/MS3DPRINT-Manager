using System.Security.Cryptography;

namespace MS3DPRINT.Manager.Companion.Services;

/// <summary>Verified viewer copies: an interrupted export never poisons later offline opens.</summary>
public static class WorkshopDocumentCache
{
    public static string Store(string directory, string extension, byte[] content)
    {
        if (extension.Length is < 2 or > 9 || extension[0] != '.' || !extension[1..].All(char.IsAsciiLetterOrDigit))
            throw new ArgumentException("Extension de document invalide.", nameof(extension));
        if (content.Length > 32 * 1024 * 1024) throw new IOException("Ce document dépasse 32 Mio.");
        Directory.CreateDirectory(directory);
        var digest = SHA256.HashData(content);
        var path = Path.Combine(directory, Convert.ToHexString(digest) + extension.ToLowerInvariant());
        if (File.Exists(path) && new FileInfo(path).Length == content.Length)
        {
            using var existing = File.OpenRead(path);
            if (SHA256.HashData(existing).AsSpan().SequenceEqual(digest)) return path;
        }
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            { stream.Write(content); stream.Flush(true); }
            File.Move(temporary, path, true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
        return path;
    }
}
