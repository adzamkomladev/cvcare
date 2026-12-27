namespace CvCare.Infrastructure.Chat;

/// <summary>Bound bytes before the event parser buffers a whole event. The caller owns the HTTP body.</summary>
internal sealed class ResponseStream(Stream body) : Stream
{
    public const int AnswerLimit = 1_000_000;
    private int _remaining = 16_000_000;

    public override bool CanRead => true;
    public override bool CanWrite => false;
    public override bool CanSeek => false;
    public override long Length => throw new NotSupportedException();
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count) =>
        Account(body.Read(buffer, offset, Math.Min(count, _remaining + 1)));

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
        Account(await body.ReadAsync(buffer[..Math.Min(buffer.Length, _remaining + 1)], cancellationToken));

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    private int Account(int count)
    {
        if (count > _remaining)
        {
            throw new IOException("Response too large.");
        }

        _remaining -= count;
        return count;
    }

    public override void Flush() { }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
