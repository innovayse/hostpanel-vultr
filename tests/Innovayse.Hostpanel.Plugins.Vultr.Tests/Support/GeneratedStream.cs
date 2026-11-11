namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Support;

/// <summary>
/// A read-only stream that makes up its content: it answers one chunk of the letter x at once, then either goes on
/// forever or waits until the reader gives up.
/// </summary>
internal sealed class GeneratedStream : Stream
{
    /// <summary>
    /// Whether the stream stops answering after the first chunk, instead of going on forever.
    /// </summary>
    private readonly bool _stalls;

    /// <summary>
    /// Whether the first chunk has been given.
    /// </summary>
    private bool _firstChunkGiven;

    /// <summary>
    /// Initializes the stream.
    /// </summary>
    /// <param name="stalls">
    /// <see langword="true"/> to stall after the first chunk, <see langword="false"/> to go on forever.
    /// </param>
    public GeneratedStream(bool stalls)
    {
        _stalls = stalls;
    }

    /// <inheritdoc/>
    public override bool CanRead => true;

    /// <inheritdoc/>
    public override bool CanSeek => false;

    /// <inheritdoc/>
    public override bool CanWrite => false;

    /// <inheritdoc/>
    public override long Length => throw new NotSupportedException();

    /// <inheritdoc/>
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public override void Flush()
    {
    }

    /// <inheritdoc/>
    public override int Read(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (_stalls && _firstChunkGiven)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }

        _firstChunkGiven = true;
        buffer.Span.Fill((byte)'x');
        return buffer.Length;
    }

    /// <inheritdoc/>
    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }
}
