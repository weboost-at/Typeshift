namespace Typeshift.Tools.Performance.Guards;

// The handler under every HttpClient the tool builds: a request leaves only for the configured endpoint, over https,
// or, for the loopback's own client only, for 127.0.0.1. It refuses before sending, and counts what it lets through, so an invocation can
// compare the requests that reached the network with the ones its budget saw
internal sealed class HostGuard(Uri? endpoint, bool allowLoopback) : DelegatingHandler
{
    public const string Loopback = "127.0.0.1";

    private int _sent;

    public int Sent => Volatile.Read(ref _sent);

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var uri = request.RequestUri
            ?? throw new InvalidOperationException("Refused a request without a URI.");

        // The refusal names no host: on a wrong scheme or port, the host is the endpoint's
        if (!Allows(uri))
            throw new InvalidOperationException(
                "Refused a request: this run only calls the configured endpoint and the loopback.");

        Interlocked.Increment(ref _sent);

        return base.SendAsync(request, cancellationToken);
    }

    private bool Allows(Uri uri) =>
        allowLoopback && uri.Host == Loopback
        || endpoint is { } configured
        && uri.Scheme == Uri.UriSchemeHttps
        && string.Equals(uri.IdnHost, configured.IdnHost, StringComparison.OrdinalIgnoreCase)
        && uri.Port == configured.Port;
}
