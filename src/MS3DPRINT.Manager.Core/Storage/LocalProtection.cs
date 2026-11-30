namespace MS3DPRINT.Manager.Core.Storage;

/// <summary>
/// Encryption of private files kept on this PC (client copy, printer access codes), set by the host where the system offers it
/// (Windows: the user's account). Without it (Linux) the files stay plain in the user's private folder.
/// </summary>
public static class LocalProtection
{
    public static Func<byte[], byte[]>? Protect { get; set; }
    public static Func<byte[], byte[]>? Unprotect { get; set; }

    public static byte[] Seal(byte[] plain) => Protect is { } protect ? protect(plain) : plain;

    /// <summary>A file saved before encryption is plain JSON (it starts with « { »): read as is, encrypted at its next save.</summary>
    public static byte[] Open(byte[] stored) => stored.Length > 0 && stored[0] != (byte)'{' && Unprotect is { } unprotect ? unprotect(stored) : stored;
}
