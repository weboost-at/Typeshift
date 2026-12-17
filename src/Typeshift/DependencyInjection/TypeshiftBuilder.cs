using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Typeshift;

/// <summary>
/// The registration chain <c>AddTypeshift()</c> starts.
/// </summary>
public sealed class TypeshiftBuilder
{
    private readonly IServiceCollection _services;

    internal TypeshiftBuilder(IServiceCollection services) => _services = services;

    /// <summary>
    /// The services the chain registers into: your app's own after <c>services.AddTypeshift()</c>, and those of the
    /// container <c>TypeshiftRuntime.Create</c> builds. Register here what the chain has no call for, such as logging
    /// or a service your tools resolve.
    /// </summary>
    public IServiceCollection Services => _services;

    /// <summary>
    /// Registers a store, a singleton, and turns persistence on for what it keeps: agents' own settings, stored
    /// settings, conversations, their decisions or several of them. Call it once per class, for example for a store of
    /// settings and another of conversations. A store interface has one store: a call whose store implements an
    /// interface another call's store is registered as throws. Without any store, Typeshift keeps everything in memory
    /// until the app stops.
    /// More in the guide:
    /// <see href="https://weboost-at.github.io/Typeshift/guide/implementing-a-store#register-your-store">Register your
    /// store</see>.
    /// </summary>
    /// <param name="replace">
    /// True when the store takes over each interface it implements from the store registered as it before, as a test
    /// host's does.
    /// </param>
    /// <typeparam name="TStore">
    /// An <c>IAgentSettingsStore</c>, an <c>ISettingsStore&lt;TId&gt;</c>, an <c>IConversationStore&lt;TId&gt;</c>, an
    /// <c>IDecisionStore&lt;TId&gt;</c>, or several of them, of any id types (TSH028). A run's ids pick the store of
    /// their type.
    /// </typeparam>
    /// <returns>The same chain.</returns>
    /// <exception cref="InvalidOperationException">
    /// <typeparamref name="TStore"/> is no store, or another store is registered as one of its interfaces and
    /// <paramref name="replace"/> is false.
    /// </exception>
    public TypeshiftBuilder WithStore<
        [DynamicallyAccessedMembers(
            DynamicallyAccessedMemberTypes.PublicConstructors | DynamicallyAccessedMemberTypes.Interfaces)] TStore>(
        bool replace = false)
        where TStore : class =>
        AddStore(
            typeof(TStore),
            new StoreClaim(typeof(TStore), null, TypeNames.Of<TStore>()),
            replace,
            ServiceDescriptor.Singleton<TStore, TStore>(),
            contract => ServiceDescriptor.Singleton(contract, Resolve<TStore>));

    /// <summary>
    /// Registers a store you created yourself, as each store interface <typeparamref name="TStore"/> implements. Your
    /// app owns the instance, so the container never disposes it.
    /// </summary>
    /// <param name="store">The store, a singleton.</param>
    /// <param name="replace">
    /// True when the store takes over each interface it implements from the store registered as it before.
    /// </param>
    /// <typeparam name="TStore">
    /// The store's type as your code declares it: an <c>IAgentSettingsStore</c>, an <c>ISettingsStore&lt;TId&gt;</c>,
    /// an <c>IConversationStore&lt;TId&gt;</c>, an <c>IDecisionStore&lt;TId&gt;</c>, or several of them, of any id
    /// types (TSH028).
    /// </typeparam>
    /// <returns>The same chain.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="store"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    /// <typeparamref name="TStore"/> is no store, or another store is registered as one of its interfaces and
    /// <paramref name="replace"/> is false.
    /// </exception>
    public TypeshiftBuilder WithStore<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] TStore>(
        TStore store,
        bool replace = false)
        where TStore : class
    {
        ArgumentNullException.ThrowIfNull(store);

        return AddStore(
            typeof(TStore),
            new StoreClaim(typeof(TStore), store, TypeNames.Of(store.GetType())),
            replace,
            typeof(TStore).IsInterface ? null : new ServiceDescriptor(typeof(TStore), store),
            contract => new ServiceDescriptor(contract, store));
    }

    /// <summary>
    /// Registers a store the container builds with your factory, a singleton, as each store interface
    /// <typeparamref name="TStore"/> implements: for a store whose constructor takes what the container cannot give
    /// it, such as a folder or a connection string.
    /// </summary>
    /// <param name="create">Creates the store, once, from the root services.</param>
    /// <param name="replace">
    /// True when the store takes over each interface it implements from the store registered as it before.
    /// </param>
    /// <typeparam name="TStore">
    /// The store's type as the factory returns it: an <c>IAgentSettingsStore</c>, an
    /// <c>ISettingsStore&lt;TId&gt;</c>, an <c>IConversationStore&lt;TId&gt;</c>, an <c>IDecisionStore&lt;TId&gt;</c>,
    /// or several of them, of any id types (TSH028).
    /// </typeparam>
    /// <returns>The same chain.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="create"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    /// <typeparamref name="TStore"/> is no store, or another store is registered as one of its interfaces and
    /// <paramref name="replace"/> is false.
    /// </exception>
    public TypeshiftBuilder WithStore<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] TStore>(
        Func<IServiceProvider, TStore> create,
        bool replace = false)
        where TStore : class
    {
        ArgumentNullException.ThrowIfNull(create);

        return AddStore(create, new StoreClaim(typeof(TStore), create, TypeNames.Of<TStore>()), replace);
    }

    // D67: a member of the chain like the other calls, so a file that knows the Typeshift namespace alone, as one
    // around TypeshiftRuntime.Create does, or the namespace of AddTypeshift() alone, finds it
    /// <summary>
    /// Registers the file store, which keeps agents' own settings in a JSON file per agent, in the <c>settings</c>
    /// folder of the options' folder: a singleton the container builds, which waits on your app's
    /// <see cref="TimeProvider"/> when one is registered. Another store that keeps agents' own settings beside it
    /// throws, the one in memory apart, which leaves them to the files.
    /// </summary>
    /// <param name="configure">Sets the options; the defaults when null.</param>
    /// <param name="replace">
    /// True when the file store takes agents' own settings over from the store registered for them before.
    /// </param>
    /// <returns>The same chain.</returns>
    /// <exception cref="ArgumentException">The options' <c>Folder</c> is null or white space.</exception>
    /// <exception cref="InvalidOperationException">
    /// Another store keeps agents' own settings and <paramref name="replace"/> is false.
    /// </exception>
    public TypeshiftBuilder WithFileStore(Action<FileStoreOptions>? configure = null, bool replace = false)
    {
        var options = new FileStoreOptions();
        configure?.Invoke(options);

        ArgumentException.ThrowIfNullOrWhiteSpace(options.Folder, "FileStoreOptions.Folder");

        // Resolved at registration, not at the first resolve; each kind of data gets a folder of its own
        var folder = Path.GetFullPath(options.Folder);
        var settings = Path.Combine(folder, "settings");

        // D38: the folder tells one file store from another, so the same call twice is one store
        return AddStore(
            provider => new FileAgentSettingsStore(
                settings,
                provider.GetService<TimeProvider>(),
                LogEvents.For(provider)),
            new StoreClaim(typeof(FileAgentSettingsStore), folder, $"WithFileStore(Folder = '{folder}')"),
            replace);
    }

    // A store the container builds with a factory, under its declared type and behind each interface it implements.
    // One declared as an interface is that registration, and its other interfaces resolve it
    private TypeshiftBuilder AddStore<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] TStore>(
        Func<IServiceProvider, TStore> create,
        StoreClaim store,
        bool replace)
        where TStore : class =>
        AddStore(
            typeof(TStore),
            store,
            replace,
            typeof(TStore).IsInterface ? null : ServiceDescriptor.Singleton(create),
            contract => contract == typeof(TStore)
                ? ServiceDescriptor.Singleton(contract, create)
                : ServiceDescriptor.Singleton(contract, Resolve<TStore>));

    // D38, D72: a store is registered as each store interface its declared type implements, of any id type; the type
    // check reads no members. A store your app created is registered as that instance, which the container never
    // disposes. A store interface another store holds is not taken over unless the call says so
    private TypeshiftBuilder AddStore(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] Type type,
        StoreClaim store,
        bool replace,
        ServiceDescriptor? own,
        Func<Type, ServiceDescriptor> describe)
    {
        var contracts = Contracts(type);

        if (contracts.Length == 0)
            throw new InvalidOperationException(
                $"{type.Name} is no store: implement ISettingsStore<TId>, IConversationStore<TId>, "
                + "IDecisionStore<TId> or IAgentSettingsStore (TSH028).");

        StoreClaims.Of(_services).Add(_services, store, contracts, replace, own, describe);

        return this;
    }

    // The store the container built, behind each interface it is registered as
    private static object Resolve<TStore>(IServiceProvider provider) where TStore : class =>
        provider.GetRequiredService<TStore>();

    // D72: the store interfaces a type implements, of whatever id types, the type itself when it is one
    private static Type[] Contracts(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] Type store) =>
        [
            .. (store.IsInterface ? store.GetInterfaces().Append(store) : store.GetInterfaces())
                .Where(StoreAccess.IsStoreInterface)
        ];

    // D88: the app's one class that turns a document into a client, resolved from the run's services
    /// <summary>
    /// Registers the class that turns a <see cref="ChatProvider"/> a run is handed into the chat client that serves
    /// it, scoped: Typeshift resolves it from the services of the run that hands in a document it holds no client for.
    /// An app has one connector, which may switch on the document's <c>Kind</c>: the same class again changes nothing,
    /// and another throws.
    /// More in the guide:
    /// <see href="https://weboost-at.github.io/Typeshift/guide/models#the-connector">The connector</see>.
    /// </summary>
    /// <typeparam name="TConnector">The connector.</typeparam>
    /// <returns>The same chain.</returns>
    /// <exception cref="InvalidOperationException">Another connector is registered.</exception>
    public TypeshiftBuilder WithProviderConnector<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TConnector>()
        where TConnector : class, IChatProviderConnector =>
        AddOne<IChatProviderConnector, TConnector>(held => new InvalidOperationException(
            $"WithProviderConnector<{TypeNames.Of<TConnector>()}>() names a second provider connector, and {held} is "
            + "registered as the IChatProviderConnector already: an app has one connector, which may switch on the "
            + "document's Kind. Register one of them."));

    // D92: the app's one resolver, scoped as the connector is (D88); a second one throws, as a second connector does
    /// <summary>
    /// Registers the class that names the provider document of each run that names no provider, scoped: Typeshift
    /// resolves it from the services of the run, at most once for a run, and runs that it names none for go to the
    /// default provider. An app has one resolver: the same class again changes nothing, and another throws.
    /// More in the guide:
    /// <see href="https://weboost-at.github.io/Typeshift/guide/models#a-default-provider-per-run">A default provider
    /// per run</see>.
    /// </summary>
    /// <typeparam name="TResolver">The resolver.</typeparam>
    /// <returns>The same chain.</returns>
    /// <exception cref="InvalidOperationException">Another default provider resolver is registered.</exception>
    public TypeshiftBuilder WithDefaultProviderResolver<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TResolver>()
        where TResolver : class, IDefaultProviderResolver =>
        AddOne<IDefaultProviderResolver, TResolver>(held => new InvalidOperationException(
            $"WithDefaultProviderResolver<{TypeNames.Of<TResolver>()}>() names a second default provider resolver, "
            + $"and {held} is registered as the IDefaultProviderResolver already: an app has one resolver. Register "
            + "one of them."));

    // D63: a second class for a service the app has one of throws, as a second store for one interface does (D38),
    // since the order of two calls would pick it; one the app registered itself counts, and the same class again
    // changes nothing
    private TypeshiftBuilder AddOne<
        TService,
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TImplementation>(
        Func<string, InvalidOperationException> second)
        where TService : class
        where TImplementation : class, TService
    {
        var registered = _services.LastOrDefault(service => service.ServiceType == typeof(TService));

        if (registered is null)
        {
            _services.AddScoped<TService, TImplementation>();
            return this;
        }

        if (registered.ImplementationType == typeof(TImplementation)) return this;

        var held = registered.ImplementationType ?? registered.ImplementationInstance?.GetType();

        throw second(held is null ? "a factory" : TypeNames.Of(held));
    }

    /// <summary>
    /// Sets what every run of the app does, such as <c>options => options.PersistAllConversations = true</c>, and how
    /// runs publish live updates, in <c>options.LiveUpdates</c>. Calls add up, each changing the options the last left.
    /// </summary>
    /// <param name="configure">Changes the options.</param>
    /// <returns>The same chain.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="configure"/> is null.</exception>
    public TypeshiftBuilder WithOptions(Action<TypeshiftOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);

        configure(Options);
        return this;
    }

    // D63: the default provider is a choice of the app's, made once, so a typo of a provider's key never falls back,
    // and a second call that names another key throws rather than leave the order of two calls to pick it
    /// <summary>
    /// Names the provider that serves every run that names none and that your <see cref="IDefaultProviderResolver"/>,
    /// when registered, names no document for, by its key: the client registered under the key, as
    /// <c>services.AddKeyedChatClient(key, client)</c> registers one, in place of the client registered for every
    /// agent. A run that names a provider is never served by it, and a key nothing serves fails the runs that take it,
    /// naming the keys clients are registered under. The same key again changes nothing, and another throws.
    /// More in the guide:
    /// <see href="https://weboost-at.github.io/Typeshift/guide/models#the-default-provider">The default provider</see>.
    /// </summary>
    /// <param name="provider">The provider's key.</param>
    /// <typeparam name="TProviderId">The key's type, any type the app registered a client under.</typeparam>
    /// <returns>The same chain.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="provider"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="provider"/> is text that is white space, or a <see cref="ChatProvider"/>, which a run is handed
    /// at its call site.
    /// </exception>
    /// <exception cref="InvalidOperationException">An earlier call named another default provider.</exception>
    public TypeshiftBuilder WithDefaultProvider<TProviderId>(TProviderId provider) where TProviderId : notnull
    {
        ArgumentNullException.ThrowIfNull(provider);
        if (provider is string text) ArgumentException.ThrowIfNullOrWhiteSpace(text, nameof(provider));

        // D88: the default is a key among the app's registered clients; a document belongs to the run that is handed it
        if (provider is ChatProvider)
        {
            throw new ArgumentException(
                "The default provider is the key of a registered client, such as WithDefaultProvider(\"openai\"): "
                + "hand a ChatProvider to the run with host.WithProvider(provider).",
                nameof(provider));
        }

        var named = new ProviderId<TProviderId>(provider);

        if (Options.DefaultProvider is { } held && !Equals(held, named))
        {
            throw new InvalidOperationException(
                $"WithDefaultProvider('{named}') names a second default provider, and '{held}' is the default provider "
                + "already: the default serves every run that names no provider, so name it once.");
        }

        Options.DefaultProvider = named;
        return this;
    }

    // The one instance every call changes, registered by the first call that needs it
    private TypeshiftOptions Options
    {
        get
        {
            var options = _services.Select(service => service.ImplementationInstance).OfType<TypeshiftOptions>()
                .FirstOrDefault();

            if (options is null) _services.AddSingleton(options = new TypeshiftOptions());
            return options;
        }
    }

    /// <summary>
    /// Registers the <see cref="ConversationTracker{TId}"/> of an id type as its own singleton, for an app published
    /// with Native AOT: there the container cannot make the tracker of a value type, such as <see cref="Guid"/> or
    /// <see cref="int"/>, from the one it has for every id type. Elsewhere, and for <see cref="string"/> ids, the
    /// container has it without this call. Inject or resolve the tracker itself: all trackers of the type, as an
    /// <c>IEnumerable</c>, are this one and the container's, and under Native AOT resolving them throws.
    /// </summary>
    /// <typeparam name="TId">The type of the conversation ids, as <c>WithConversationId</c> gives them.</typeparam>
    /// <returns>The same chain.</returns>
    public TypeshiftBuilder WithConversationTracker<TId>() where TId : notnull
    {
        // D72: closed here, so the container makes no generic type at run time
        _services.TryAddSingleton(provider => new ConversationTracker<TId>(
            provider.GetRequiredService<ITypeshiftRuntime>()));

        return this;
    }

    /// <summary>
    /// Adds a rule that decides tool calls before your app is asked, scoped; any rule that rejects a call wins, then
    /// any that approves it.
    /// </summary>
    /// <typeparam name="TRule">The rule.</typeparam>
    /// <returns>The same chain.</returns>
    public TypeshiftBuilder WithApprovalRule<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TRule>()
        where TRule : class, IToolApprovalRule
    {
        _services.AddScoped<IToolApprovalRule, TRule>();
        return this;
    }

    /// <summary>
    /// Adds middleware around every run of every agent, scoped; the first registered is the outermost.
    /// </summary>
    /// <typeparam name="TMiddleware">The middleware.</typeparam>
    /// <returns>The same chain.</returns>
    public TypeshiftBuilder WithRunMiddleware<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TMiddleware>()
        where TMiddleware : class, IRunMiddleware
    {
        _services.AddScoped<IRunMiddleware, TMiddleware>();
        return this;
    }

    /// <summary>
    /// Adds middleware around every tool call of every agent, scoped; the first registered is the outermost.
    /// </summary>
    /// <typeparam name="TMiddleware">The middleware.</typeparam>
    /// <returns>The same chain.</returns>
    public TypeshiftBuilder WithToolMiddleware<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TMiddleware>()
        where TMiddleware : class, IToolMiddleware
    {
        _services.AddScoped<IToolMiddleware, TMiddleware>();
        return this;
    }

    /// <summary>
    /// Registers what connects the MCP servers agents use, scoped.
    /// </summary>
    /// <typeparam name="TProvider">The provider.</typeparam>
    /// <returns>The same chain.</returns>
    public TypeshiftBuilder WithMcpToolProvider<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TProvider>()
        where TProvider : class, IMcpToolProvider
    {
        _services.AddScoped<IMcpToolProvider, TProvider>();
        return this;
    }

    // D95: a factory, so the container builds the trace with the first run and disposes its listener with itself
    /// <summary>
    /// Writes each run's steps to the console while you develop, one line each: the run's start and end with its
    /// model, provider, duration and tokens, each model call and tool call, and the run's retries, fallbacks and
    /// decisions. Every line names its run, so lines of concurrent runs stay apart. Messages and tool arguments appear
    /// only where the spans carry them, when <c>OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT</c> is
    /// <c>true</c>. What OpenTelemetry records stays as it is. The lines are for people and may change in any release.
    /// A later call replaces the writer.
    /// More in the guide:
    /// <see href="https://weboost-at.github.io/Typeshift/guide/observability#runs-in-the-console">Runs in the
    /// console</see>.
    /// </summary>
    /// <param name="writer">
    /// Where the lines go; null for <see cref="Console.Out"/>, such as <c>Console.Error</c> to keep standard output
    /// for your app.
    /// </param>
    /// <returns>The same chain.</returns>
    public TypeshiftBuilder WithConsoleTrace(TextWriter? writer = null)
    {
        _services.RemoveAll<ConsoleTrace>();
        _services.AddSingleton(_ => new ConsoleTrace(writer ?? Console.Out));
        return this;
    }
}
