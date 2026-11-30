using System.Text;
using MS3DPRINT.Manager.Windows.Remote;

namespace MS3DPRINT.Manager.Core.Tests;

public sealed class WindowsDataProtectionTests
{
    [Fact]
    public void The_offline_copy_is_unreadable_on_disk_and_comes_back_whole()
    {
        var copy = Encoding.UTF8.GetBytes("""{"clients":[{"address":"12 rue des Lilas, 72000 Le Mans"}]}""");
        var stored = WindowsDataProtection.Protect(copy);
        Assert.DoesNotContain("Lilas", Encoding.UTF8.GetString(stored));
        Assert.NotEqual((byte)'{', stored[0]); // the cache tells an encrypted copy from an old plain one by this byte
        Assert.Equal(copy, WindowsDataProtection.Unprotect(stored));
        Assert.Throws<InvalidDataException>(() => WindowsDataProtection.Unprotect([1, 2, 3]));
    }
}
