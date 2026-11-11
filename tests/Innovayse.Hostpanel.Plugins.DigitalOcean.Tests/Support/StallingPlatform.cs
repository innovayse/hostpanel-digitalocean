namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Support;

/// <summary>
/// A platform that accepts every request and never answers, until the caller gives up: the way a hung endpoint behaves.
/// </summary>
internal sealed class StallingPlatform : HttpMessageHandler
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
        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        throw new InvalidOperationException("The wait cannot end without a cancellation.");
    }
}
