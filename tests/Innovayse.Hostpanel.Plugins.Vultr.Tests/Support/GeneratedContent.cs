namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Support;

/// <summary>
/// The body of an answer that is read as a stream, as the body of a real answer is, and whose length is not announced.
/// </summary>
internal sealed class GeneratedContent : HttpContent
{
    /// <summary>
    /// Whether the body stalls after its first chunk, instead of going on forever.
    /// </summary>
    private readonly bool _stalls;

    /// <summary>
    /// Initializes the body.
    /// </summary>
    /// <param name="stalls">
    /// <see langword="true"/> to stall after the first chunk, <see langword="false"/> to go on forever.
    /// </param>
    public GeneratedContent(bool stalls)
    {
        _stalls = stalls;
    }

    /// <inheritdoc/>
    protected override Task<Stream> CreateContentReadStreamAsync()
    {
        return Task.FromResult<Stream>(new GeneratedStream(_stalls));
    }

    /// <inheritdoc/>
    protected override Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc/>
    protected override bool TryComputeLength(out long length)
    {
        length = 0;
        return false;
    }
}
