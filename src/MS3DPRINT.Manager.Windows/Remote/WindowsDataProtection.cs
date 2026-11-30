using System.Security.Cryptography;

namespace MS3DPRINT.Manager.Windows.Remote;

/// <summary>
/// Windows data protection (DPAPI), tied to the user's Windows account: what it encrypts only that account on this PC can read.
/// Used for the offline copy of the server's clients (addresses, notes) kept in the user's profile. Through Microsoft's signed
/// library rather than a direct call to crypt32, which antivirus heuristics associate with password stealers.
/// </summary>
public static class WindowsDataProtection
{
    public static byte[] Protect(byte[] data) => ProtectedData.Protect(data, null, DataProtectionScope.CurrentUser);

    public static byte[] Unprotect(byte[] data)
    {
        try { return ProtectedData.Unprotect(data, null, DataProtectionScope.CurrentUser); }
        catch (CryptographicException exception) { throw new InvalidDataException("Copie chiffrée illisible sur ce compte Windows.", exception); }
    }
}
