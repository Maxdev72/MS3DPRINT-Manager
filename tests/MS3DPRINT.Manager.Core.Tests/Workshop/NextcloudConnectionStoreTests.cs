using System.Security.Cryptography;
using MS3DPRINT.Manager.Companion.Services;

namespace MS3DPRINT.Manager.Core.Tests.Workshop;

public sealed class NextcloudConnectionStoreTests
{
    [Fact]
    public void The_connection_is_protected_on_disk_and_a_failed_save_preserves_the_previous_configuration()
    {
        var root = Directory.CreateTempSubdirectory("workshop-connection-");
        var key = RandomNumberGenerator.GetBytes(32);
        byte[] Seal(byte[] value)
        {
            var nonce = RandomNumberGenerator.GetBytes(12);
            var cipher = new byte[value.Length]; var tag = new byte[16];
            using var aes = new AesGcm(key, 16); aes.Encrypt(nonce, value, cipher, tag);
            return [.. nonce, .. tag, .. cipher];
        }
        byte[] Open(byte[] value)
        {
            var plain = new byte[value.Length - 28];
            using var aes = new AesGcm(key, 16); aes.Decrypt(value.AsSpan(0, 12), value.AsSpan(28), value.AsSpan(12, 16), plain);
            return plain;
        }
        try
        {
            var path = Path.Combine(root.FullName, "connection.dat");
            var connection = new NextcloudConnection("https://cloud.example.invalid/remote.php/dav/files/user/Atelier/", "user", "PASSWORD_SENTINEL");
            var store = new NextcloudConnectionStore(path, Seal, Open);
            store.Save(connection);
            Assert.DoesNotContain("PASSWORD_SENTINEL", System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(path)));
            Assert.DoesNotContain("PASSWORD_SENTINEL", connection.ToString());
            Assert.Equal(connection, new NextcloudConnectionStore(path, Seal, Open).Load());
            var failing = new NextcloudConnectionStore(path, _ => throw new CryptographicException("test"), Open);
            Assert.Throws<CryptographicException>(() => failing.Save(connection with { Username = "other" }));
            Assert.Equal(connection, store.Load());
        }
        finally { root.Delete(true); }
    }

    [Theory]
    [InlineData("http://cloud.example.invalid/Atelier/")]
    [InlineData("https://user:secret@cloud.example.invalid/Atelier/")]
    [InlineData("https://cloud.example.invalid/Atelier/?secret=value")]
    [InlineData("https://cloud.example.invalid/Atelier/#part")]
    public void Connection_requires_https_and_rejects_embedded_credentials_query_and_fragment(string address)
        => Assert.Throws<ArgumentException>(() => new NextcloudConnection(address, "user", "password").ValidateAndGetUri());
}
