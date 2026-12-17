using System.Runtime.CompilerServices;

namespace Typeshift.Tools.Performance.Guards;

// The handler under every HttpClient the tool builds: a request leaves only for the configured endpoint, over https,
// or, for the loopback's own client only, for 127.0.0.1. It refuses before sending, and counts what it lets through,
// so an invocation can compare the requests that reached the network with the ones its budget saw
internal sealed class HostGuard(Uri? endpoint, bool allowLoopback) : DelegatingHandler
{
    public const string Loopback = "127.0.0.1";

    // The request of the budget's call in flight, which the guard marks when it lets the request through, so that a
    // cancelled call knows whether it reached the network. The flag flows with the budget call's own execution flow,
    // so a request sent from a flow the call did not start (a detached task) is not seen
    private static readonly AsyncLocal<StrongBox<bool>?> Passage = new();

    private int _sent;

    public int Sent => Volatile.Read(ref _sent);

    // Called by the budget before it sends: the box reads true once a guard let the call's request through
    public static StrongBox<bool> Watch() => Passage.Value = new StrongBox<bool>();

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
        if (Passage.Value is { } passage) passage.Value = true;

        return base.SendAsync(request, cancellationToken);
    }

    private bool Allows(Uri uri) =>
        allowLoopback && uri.Host == Loopback
        || endpoint is { } configured
        && uri.Scheme == Uri.UriSchemeHttps
        && string.Equals(uri.IdnHost, configured.IdnHost, StringComparison.OrdinalIgnoreCase)
        && uri.Port == configured.Port;
}
