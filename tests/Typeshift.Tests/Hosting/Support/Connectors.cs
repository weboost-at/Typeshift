using Typeshift.Tests.Testing.Fakes;
using Microsoft.Extensions.AI;

namespace Typeshift.Tests.Hosting.Support;

// D88: connects each document to a client of its own over the test's scripted client, and keeps every client it
// connected, in order. A test that holds the gate closed holds each connection until it opens, and knows from
// Entered(index) that one is under way
public sealed class CountingConnector(ScriptedChatClient client, Connections connections) : IChatProviderConnector
{
    public async ValueTask<IChatClient> ConnectAsync(ChatProvider provider, CancellationToken cancellationToken)
    {
        var connected = new ConnectedClient(client, provider);
        connections.Enter(connected);

        await connections.Gate.Task.WaitAsync(cancellationToken);
        return connected;
    }
}

public sealed class Connections : List<ConnectedClient>
{
    // Open unless a test closes it, with a gate of its own in its place
    public TaskCompletionSource Gate { get; set; } = Opened();

    private readonly List<TaskCompletionSource> _entered = [];

    // Completes once the connection of that index, counted from 0, is under way
    public Task Entered(int index) => Signal(index).Task;

    public void Enter(ConnectedClient connected)
    {
        int index;

        lock (_entered)
        {
            Add(connected);
            index = Count - 1;
        }

        Signal(index).TrySetResult();
    }

    private TaskCompletionSource Signal(int index)
    {
        lock (_entered)
        {
            while (_entered.Count <= index) _entered.Add(new(TaskCreationOptions.RunContinuationsAsynchronously));

            return _entered[index];
        }
    }

    private static TaskCompletionSource Opened()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        gate.SetResult();
        return gate;
    }
}

// A client Typeshift keeps for a document, which knows whether it was disposed; it leaves the scripted client alone
public sealed class ConnectedClient(IChatClient inner, ChatProvider provider) : DelegatingChatClient(inner)
{
    public ChatProvider Provider => provider;

    public bool Disposed { get; private set; }

    protected override void Dispose(bool disposing) => Disposed = true;
}

// A connector that cannot connect, as one whose vault refuses the document's key
public sealed class FailingConnector : IChatProviderConnector
{
    public const string Reason = "The vault refused the key.";

    public ValueTask<IChatClient> ConnectAsync(ChatProvider provider, CancellationToken cancellationToken) =>
        throw new InvalidOperationException(Reason);
}

// A connector that breaks its contract and returns no client
public sealed class NullConnector : IChatProviderConnector
{
    public ValueTask<IChatClient> ConnectAsync(ChatProvider provider, CancellationToken cancellationToken) =>
        ValueTask.FromResult<IChatClient>(null!);
}

// A provider document of the app's own, with a member the base record lacks
public sealed record CustomerProvider(Guid Customer) : ChatProvider;

// A document that tells when the runtime looks it up among the clients it keeps, which is when a run joins or starts
// a connection: the hash of its probe completes the probe's task. Two probes are equal, so documents of one key are
public sealed record ProbedProvider(Probe Probe) : ChatProvider;

public sealed class Probe
{
    private readonly TaskCompletionSource _hashed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task Hashed => _hashed.Task;

    public override bool Equals(object? other) => other is Probe;

    public override int GetHashCode()
    {
        _hashed.TrySetResult();
        return 0;
    }
}
