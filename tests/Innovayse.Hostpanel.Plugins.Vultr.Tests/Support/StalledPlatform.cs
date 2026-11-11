namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Support;

/// <summary>
/// A platform that accepts a request and never answers it, until the caller gives up.
/// </summary>
internal sealed class StalledPlatform : HttpMessageHandler
{
    /// <summary>
    /// Waits until the request is cancelled.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Never returns an answer.</returns>
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.Infinite, cancellationToken);
        return new HttpResponseMessage();
    }
}
