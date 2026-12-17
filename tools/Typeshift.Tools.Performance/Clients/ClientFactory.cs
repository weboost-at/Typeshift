using System.ClientModel;
using System.ClientModel.Primitives;
using Microsoft.Extensions.AI;
using OpenAI;
using Typeshift.Tools.Performance.Configuration;
using Typeshift.Tools.Performance.Guards;

namespace Typeshift.Tools.Performance.Clients;

// Builds every chat client the tool calls, each over an HttpClient whose first handler is the guard, with the SDK's
// retries off so that each attempt Typeshift makes is one request the budget sees, and the endpoint and the key set
// explicitly, never left to the SDK's own lookup in the environment. A handler under the guard follows no redirect,
// which would send a second request the guard never sees
internal sealed class ClientFactory : IDisposable
{
    private const string LoopbackKey = "loopback";

    private readonly HostGuard _liveGuard;
    private readonly HostGuard _loopbackGuard;
    private readonly HttpClient _live;
    private readonly HttpClient _loopback;
    private readonly LiveTarget? _target;

    public ClientFactory(LiveTarget? target = null)
    {
        _target = target;
        _liveGuard = new HostGuard(target?.Endpoint, allowLoopback: false)
        {
            InnerHandler = new SocketsHttpHandler { AllowAutoRedirect = false }
        };
        _loopbackGuard = new HostGuard(endpoint: null, allowLoopback: true)
        {
            InnerHandler = new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false }
        };
        _live = new HttpClient(_liveGuard);
        _loopback = new HttpClient(_loopbackGuard);
    }

    // The requests the guards let through, which an invocation compares with the requests its budget counted
    public int Sent => _liveGuard.Sent + _loopbackGuard.Sent;

    // Those that went to the live endpoint alone, which the budget's count must equal
    public int LiveSent => _liveGuard.Sent;

    public HttpClient Live => _live;

    public HttpClient Loopback => _loopback;

    public IChatClient CreateLoopback(Uri endpoint, string model) =>
        OpenAi(endpoint, LoopbackKey, model, _loopback);

    public IChatClient CreateLive(string? model = null)
    {
        var target = _target
            ?? throw new InvalidOperationException("A live client needs the configured target.");

        return target.Api switch
        {
            LiveTarget.OpenAi => OpenAi(target.Endpoint, target.Credential, model ?? target.Model, _live),
            _ => throw new InvalidOperationException($"No client for the API shape '{target.Api}'.")
        };
    }

    public void Dispose()
    {
        _live.Dispose();
        _loopback.Dispose();
    }

    private static IChatClient OpenAi(Uri endpoint, string key, string model, HttpClient http)
    {
        var options = new OpenAIClientOptions
        {
            Endpoint = endpoint,
            Transport = new HttpClientPipelineTransport(http),
            RetryPolicy = new ClientRetryPolicy(maxRetries: 0)
        };

        return new OpenAIClient(new ApiKeyCredential(key), options)
            .GetChatClient(model)
            .AsIChatClient();
    }
}
