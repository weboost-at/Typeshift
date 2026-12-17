#pragma warning disable TYPESHIFT001 // the smoke checks the model policy, which is experimental
using System.ClientModel;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Typeshift.Tools.Performance.Budget;
using Typeshift.Tools.Performance.Clients;
using Typeshift.Tools.Performance.Configuration;
using Typeshift.Tools.Performance.Loopback;

namespace Typeshift.Tools.Performance.Smoke;

// What the checks of a smoke run on: a Typeshift runtime whose default client, and the keyed client "live", go through
// the budget to the configured target, or to the scripted loopback offline; a keyed client "slow" that is always the
// loopback's slow model; an evidence collector; and a resolver the provider check switches. Offline, a check scripts
// the loopback's answers where it needs a particular one, and live it scripts nothing
internal sealed class SmokeEnvironment : IAsyncDisposable
{
    public const string UnknownModel = "typeshift-no-such-model";
    public const string PlantedKey = "smoke-planted-key-0123456789";

    private readonly ClientFactory _factory;
    private readonly ServiceProvider _services;
    private readonly LiveTarget? _target;
    private int _outputCap = 64;
    private int _requests;
    private long _worstInput;
    private long _worstOutput;
    private int _lastStatus;
    private int _connectorCalls;

    private SmokeEnvironment(
        TimeProvider time,
        LiveTarget? target,
        BudgetAccount account,
        ClientFactory factory,
        LoopbackProvider? loopback,
        LoopbackProvider slow,
        Evidence evidence,
        ResolverSwitch resolver,
        Func<SmokeEnvironment, ServiceProvider> services)
    {
        Time = time;
        _target = target;
        Account = account;
        _factory = factory;
        Loopback = loopback;
        Slow = slow;
        Evidence = evidence;
        Resolver = resolver;
        _services = services(this);
    }

    public TimeProvider Time { get; }

    public BudgetAccount Account { get; }

    public LoopbackProvider? Loopback { get; }

    public LoopbackProvider Slow { get; }

    public Evidence Evidence { get; }

    public ResolverSwitch Resolver { get; }

    public bool Offline => _target is null;

    public string Model => _target?.Model ?? LoopbackProvider.DefaultModel;

    public string? SecondModel => _target?.SecondModel;

    // The guarded live client's requests that reached the network, against the budget's count at the end
    public int LiveSent => Offline ? Loopback!.Requests : _factory.LiveSent;

    // How long the timeout fallback waits on the slow model: the plan's 10 seconds live, a fraction of it offline
    public TimeSpan SlowWait => Offline ? TimeSpan.FromMilliseconds(300) : TimeSpan.FromSeconds(10);

    // The text of every secret a span or a log must never hold: the planted key of a provider document and, live, the
    // key the client sends
    public IReadOnlyList<string> Secrets => _target is { } target ? [PlantedKey, target.Credential] : [PlantedKey];

    public ITypeshiftRuntime Runtime => _services.GetRequiredService<ITypeshiftRuntime>();

    public ITypeshiftStore<Guid> Store => _services.GetRequiredService<ITypeshiftStore<Guid>>();

    public int ConnectorCalls => Volatile.Read(ref _connectorCalls);

    // The status of the last failed call of the live client, 0 when none failed
    public int LastStatus => Volatile.Read(ref _lastStatus);

    public static async Task<SmokeEnvironment> CreateAsync(
        TimeProvider time,
        LiveTarget? target,
        BudgetAccount account)
    {
        var factory = target is null ? new ClientFactory() : new ClientFactory(target);
        var slow = new LoopbackProvider(time);
        await slow.StartAsync();

        LoopbackProvider? loopback = null;
        if (target is null)
        {
            loopback = new LoopbackProvider(time);
            await loopback.StartAsync();
        }

        var evidence = new Evidence();
        var resolver = new ResolverSwitch();

        return new SmokeEnvironment(
            time,
            target,
            account,
            factory,
            loopback,
            slow,
            evidence,
            resolver,
            self => self.BuildServices());
    }

    public AgentHost<TAgent> Host<TAgent>() where TAgent : Agent => Runtime.CreateHost<TAgent>();

    // Offline, the answers the loopback gives next, in order; live, nothing: the model answers as it does
    public void Script(params LoopbackReply[] replies)
    {
        if (Loopback is null) return;

        foreach (var reply in replies) Loopback.Enqueue(reply);
    }

    // The tool-call arguments the loopback uses when no answer is scripted: the first tool it is offered
    public void ToolArguments(string arguments)
    {
        if (Loopback is not null) Loopback.DefaultToolArguments = arguments;
    }

    // The output tokens a request of the running check may spend
    public int OutputCap => _outputCap;

    public void BeginCheck(int outputCap)
    {
        _outputCap = outputCap;
        Loopback?.Unscript();
        Slow.Unscript();
        Volatile.Write(ref _requests, 0);
        Interlocked.Exchange(ref _worstInput, 0);
        Interlocked.Exchange(ref _worstOutput, 0);
    }

    public (int Requests, long WorstInput, long WorstOutput) EndCheck() =>
        (Volatile.Read(ref _requests), Interlocked.Read(ref _worstInput), Interlocked.Read(ref _worstOutput));

    public async ValueTask DisposeAsync()
    {
        await _services.DisposeAsync();
        Evidence.Dispose();
        _factory.Dispose();
        await Slow.DisposeAsync();
        if (Loopback is not null) await Loopback.DisposeAsync();
    }

    private ServiceProvider BuildServices()
    {
        var services = new ServiceCollection();

        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Debug).AddProvider(Evidence.Logs));
        services.AddChatClient(Guarded(Model));
        services.AddKeyedChatClient("live", Guarded(Model));
        services.AddKeyedChatClient("slow", _factory.CreateLoopback(Slow.Endpoint, "loopback-slow"));
        services.AddSingleton(Resolver);
        services.AddSingleton<Func<string?, IChatClient>>(model =>
        {
            Interlocked.Increment(ref _connectorCalls);
            return Guarded(model ?? Model);
        });

        services.AddTypeshift()
            .WithStore<InMemoryTypeshiftStore<Guid>>()
            .WithProviderConnector<LiveConnector>()
            .WithDefaultProviderResolver<SwitchedResolver>()
            .WithOptions(options => options.ClassifyModelFailure = exception => exception switch
            {
                ClientResultException failed => ModelFailure.FromStatus(failed.Status),
                _ => null
            });

        return services.BuildServiceProvider();
    }

    // The client of a model below the budget: the output cap of the check, the budget's reservation and settle, and a
    // tap that notes the status of a failed call, over the guarded client of the target or of the loopback
    private IChatClient Guarded(string model)
    {
        var raw = _target is null
            ? _factory.CreateLoopback(Loopback!.Endpoint, model)
            : _factory.CreateLive(model);

        return new Capped(new BudgetChatClient(new Tapped(raw, this), Account), this);
    }

    private sealed class Capped(IChatClient inner, SmokeEnvironment owner) : DelegatingChatClient(inner)
    {
        public override Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            var (sent, capped) = owner.Count(messages, options);

            return base.GetResponseAsync(sent, capped, cancellationToken);
        }

        public override IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            var (sent, capped) = owner.Count(messages, options);

            return base.GetStreamingResponseAsync(sent, capped, cancellationToken);
        }
    }

    // Counts the request against the plan of the check and puts the check's output cap on a copy of the options
    private (IList<ChatMessage> Messages, ChatOptions Options) Count(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options)
    {
        var capped = options?.Clone() ?? new ChatOptions();
        capped.MaxOutputTokens = Math.Min(capped.MaxOutputTokens ?? _outputCap, _outputCap);
        var sent = messages as IList<ChatMessage> ?? [.. messages];

        Interlocked.Increment(ref _requests);
        Interlocked.Add(ref _worstInput, Plan.WorstInput(sent, capped));
        Interlocked.Add(ref _worstOutput, capped.MaxOutputTokens.Value);

        return (sent, capped);
    }

    private sealed class Tapped(IChatClient inner, SmokeEnvironment owner) : DelegatingChatClient(inner)
    {
        public override async Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            try
            {
                return await base.GetResponseAsync(messages, options, cancellationToken);
            }
            catch (ClientResultException failed)
            {
                Volatile.Write(ref owner._lastStatus, failed.Status);
                throw;
            }
        }
    }
}

// What the resolver of the smoke answers: nothing until the provider check sets a document, then that document
internal sealed class ResolverSwitch
{
    private ChatProvider? _current;

    public ChatProvider? Current
    {
        get => Volatile.Read(ref _current);
        set => Volatile.Write(ref _current, value);
    }
}

internal sealed class SwitchedResolver(ResolverSwitch current) : IDefaultProviderResolver
{
    public ValueTask<ChatProvider?> ResolveAsync(DefaultProviderRequest request, CancellationToken cancellationToken) =>
        ValueTask.FromResult(current.Current);
}

#pragma warning restore TYPESHIFT001
