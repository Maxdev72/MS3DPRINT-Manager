using Android.Security.Keystore;
using Java.Security;
using Javax.Crypto;
using Javax.Crypto.Spec;
using System.Security.Cryptography;

namespace MS3DPRINT.Manager.Companion.Services;

internal static class AndroidKeystoreProtection
{
    private const string Alias = "ms3dprint-nextcloud-v1";
    private static readonly object Gate = new();

    private static IKey Key(bool create)
    {
        using var store = KeyStore.GetInstance("AndroidKeyStore") ?? throw new CryptographicException("Stockage sécurisé indisponible.");
        store.Load(null);
        if (!store.ContainsAlias(Alias))
        {
            if (!create) throw new CryptographicException("La clé de connexion n’est plus disponible. Reconnectez-vous à Nextcloud.");
            using var generator = KeyGenerator.GetInstance("AES", "AndroidKeyStore") ?? throw new CryptographicException("Chiffrement indisponible.");
            using var specification = new KeyGenParameterSpec.Builder(Alias, KeyStorePurpose.Encrypt | KeyStorePurpose.Decrypt)
                .SetBlockModes(KeyProperties.BlockModeGcm)
                .SetEncryptionPaddings(KeyProperties.EncryptionPaddingNone)
                .SetKeySize(256).Build();
            generator.Init(specification!);
            generator.GenerateKey();
        }
        return store.GetKey(Alias, null) ?? throw new CryptographicException("Clé de connexion indisponible.");
    }

    public static byte[] Seal(byte[] plain)
    {
        lock (Gate)
        {
            using var cipher = Cipher.GetInstance("AES/GCM/NoPadding") ?? throw new CryptographicException("Chiffrement indisponible.");
            cipher.Init(Javax.Crypto.CipherMode.EncryptMode, Key(create: true));
            var iv = cipher.GetIV() ?? throw new CryptographicException("Initialisation du chiffrement impossible.");
            if (iv.Length != 12) throw new CryptographicException("Paramètres de chiffrement inattendus.");
            return [1, .. iv, .. (cipher.DoFinal(plain) ?? throw new CryptographicException("Chiffrement impossible."))];
        }
    }

    public static byte[] Open(byte[] encrypted)
    {
        if (encrypted.Length < 29 || encrypted[0] != 1) throw new CryptographicException("Connexion mémorisée illisible.");
        lock (Gate)
        {
            using var cipher = Cipher.GetInstance("AES/GCM/NoPadding") ?? throw new CryptographicException("Chiffrement indisponible.");
            using var parameters = new GCMParameterSpec(128, encrypted.AsSpan(1, 12).ToArray());
            cipher.Init(Javax.Crypto.CipherMode.DecryptMode, Key(create: false), parameters);
            return cipher.DoFinal(encrypted.AsSpan(13).ToArray()) ?? throw new CryptographicException("Connexion mémorisée illisible.");
        }
    }
}
