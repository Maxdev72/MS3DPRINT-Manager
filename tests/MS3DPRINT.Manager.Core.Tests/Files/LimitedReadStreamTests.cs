using MS3DPRINT.Manager.Core.Files;

namespace MS3DPRINT.Manager.Core.Tests.Files;

public sealed class LimitedReadStreamTests
{
    [Fact]
    public void The_bytes_really_read_are_counted_across_the_streams_of_one_archive()
    {
        var budget = new ReadBudget(100);
        using (var first = new LimitedReadStream(new MemoryStream(new byte[60]), budget, "trop gros")) first.CopyTo(Stream.Null);
        Assert.Equal(40, budget.Left);
        // The second entry would pass on its own, not with what the first one already used.
        using var second = new LimitedReadStream(new MemoryStream(new byte[60]), budget, "trop gros");
        Assert.Equal("trop gros", Assert.Throws<InvalidDataException>(() => second.CopyTo(Stream.Null)).Message);
    }
}
