using MS3DPRINT.Manager.Core.Mobile;

namespace MS3DPRINT.Manager.Core.Tests.Mobile;

public sealed class MobileTransferTests
{
    [Fact]
    public async Task An_interrupted_copy_is_repaired_and_read_back_before_success()
    {
        byte[] destination = [1, 2];
        await MobileTransfer.WriteVerifiedAsync([1, 2, 3, 4], () => Task.FromResult<byte[]?>(destination),
            bytes => { destination = bytes; return Task.CompletedTask; });
        Assert.Equal(new byte[] { 1, 2, 3, 4 }, destination);
    }

    [Fact]
    public async Task An_identical_retry_does_not_write_again()
    {
        await MobileTransfer.WriteVerifiedAsync([1, 2, 3], () => Task.FromResult<byte[]?>([1, 2, 3]),
            _ => throw new InvalidOperationException("Une copie identique ne doit pas être réécrite."));
    }

    [Fact]
    public async Task A_different_file_is_never_overwritten()
    {
        await Assert.ThrowsAsync<IOException>(() => MobileTransfer.WriteVerifiedAsync([1, 2, 3],
            () => Task.FromResult<byte[]?>([9, 8]), _ => throw new InvalidOperationException("Écrasement interdit.")));
    }

    [Fact]
    public async Task A_provider_that_stores_only_part_of_the_file_does_not_report_success()
    {
        byte[]? destination = null;
        await Assert.ThrowsAsync<IOException>(() => MobileTransfer.WriteVerifiedAsync([1, 2, 3],
            () => Task.FromResult(destination), bytes => { destination = bytes[..1]; return Task.CompletedTask; }));
    }
}
