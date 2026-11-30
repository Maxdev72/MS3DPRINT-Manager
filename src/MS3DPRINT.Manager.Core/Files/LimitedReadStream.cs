namespace MS3DPRINT.Manager.Core.Files;

/// <summary>Bytes left to read across several streams of one archive.</summary>
public sealed class ReadBudget(long bytes)
{
    public long Left { get; internal set; } = bytes;
}

/// <summary>
/// Reads a stream (a ZIP entry) while counting what is really decompressed: a ZIP header can announce a tiny size for a huge
/// entry, so the limit is checked on the bytes read, and crossing it fails with <see cref="InvalidDataException"/>.
/// </summary>
public sealed class LimitedReadStream(Stream inner, ReadBudget budget, string tooLarge) : Stream
{
    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

    public override int Read(byte[] buffer, int offset, int count) => Count(inner.Read(buffer, offset, count));
    public override int Read(Span<byte> buffer) => Count(inner.Read(buffer));

    private int Count(int read)
    {
        budget.Left -= read;
        if (budget.Left < 0) throw new InvalidDataException(tooLarge);
        return read;
    }

    public override void Flush() { }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    protected override void Dispose(bool disposing) { if (disposing) inner.Dispose(); base.Dispose(disposing); }
}
