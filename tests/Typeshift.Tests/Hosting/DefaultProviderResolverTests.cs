using Typeshift.Tests.Hosting.Support;
using Typeshift.Tests.Testing.Fakes;
using FluentAssertions;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace Typeshift.Tests.Hosting;

// D92: the document the app's resolver names serves each run that names no provider, below every layer that names one
public class DefaultProviderResolverTests : HostTestBase
{
    private Action<IServiceCollection> _register = _ => { };

    public DefaultProviderResolverTests() => Other = CreateScriptedClient();

    private ScriptedChatClient Other { get; }

    private Connections Connections { get; } = [];

    private ResolvedProviders Provided { get; } = new();

    private ITypeshiftStore<Guid> Store => Services.GetRequiredService<ITypeshiftStore<Guid>>();

    protected override void ConfigureServices(IServiceCollection services)
    {
        services.AddTypeshift()
            .WithStore<InMemoryTypeshiftStore<Guid>>();

        services.AddSingleton(ChatClient);
        services.AddSingleton(Connections);
        services.AddSingleton(Provided);
        _register(services);
    }

    [Fact]
    public async Task Given_A_Resolver_A_Run_That_Names_No_Provider_Runs_On_Its_Document()
    {
        // Arrange
        _register = Resolved<DocumentResolver>;
        Provided.Document = Document(Data.Agent.Provider);
        ChatClient.Reply(Text(Data.Tool.Answer));

        // Act
        await Host<ModelOnlyAgent>().RunAsync(Data.Tool.Question, cancellationToken: Ct);

        // Assert
        Connections.Single().Provider.Should().Be(Document(Data.Agent.Provider));
    }

    [Fact]
    public async Task Given_A_Resolver_A_Streaming_Run_That_Names_No_Provider_Runs_On_Its_Document()
    {
        // Arrange
        _register = Resolved<DocumentResolver>;
        Provided.Document = Document(Data.Agent.Provider);
        ChatClient.Reply(Text(Data.Tool.Answer));

        // Act
        await Host<ModelOnlyAgent>().RunStreamingAsync(Data.Tool.Question, cancellationToken: Ct).ToListAsync(Ct);

        // Assert
        Connections.Single().Provider.Should().Be(Document(Data.Agent.Provider));
    }

    [Fact]
    public async Task Given_A_Resolver_A_Run_Whose_Agent_Names_A_Provider_Does_Not_Ask_It()
    {
        // Arrange
        _register = services =>
        {
            Resolved<DocumentResolver>(services);
            services.AddKeyedChatClient(Vendor.Probe, ChatClient);
        };

        Provided.Document = Document(Data.Agent.Provider);
        ChatClient.Reply(Text(Data.Tool.Answer));

        // Act
        await Host<VendorAgent>().RunAsync(Data.Tool.Question, cancellationToken: Ct);

        // Assert
        Provided.Asks.Should().Be(0);
    }

    [Fact]
    public async Task Given_A_Resolver_Settings_That_Name_A_Provider_Win_Over_It()
    {
        // Arrange
        _register = services =>
        {
            Resolved<DocumentResolver>(services);
            services.AddKeyedChatClient(Data.Agent.Provider, ChatClient);
        };

        Provided.Document = Document(Data.Agent.Model);
        var settings = new ModelOnlyAgent.Settings { Provider = Data.Agent.Provider };
        ChatClient.Reply(Text(Data.Tool.Answer));

        // Act
        await Host<ModelOnlyAgent>().RunAsync(Data.Tool.Question, settings, Ct);

        // Assert
        Connections.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_A_Resolver_A_Provider_At_The_Call_Site_Wins_And_It_Is_Not_Asked()
    {
        // Arrange
        _register = services =>
        {
            Resolved<DocumentResolver>(services);
            services.AddKeyedChatClient(Data.Agent.Provider, ChatClient);
        };

        Provided.Document = Document(Data.Agent.Model);
        ChatClient.Reply(Text(Data.Tool.Answer));

        // Act
        await Host<ModelOnlyAgent>()
            .WithProvider(Data.Agent.Provider)
            .RunAsync(Data.Tool.Question, cancellationToken: Ct);

        // Assert
        Provided.Asks.Should().Be(0);
    }

    [Fact]
    public async Task Given_A_Resolver_A_Document_At_The_Call_Site_Wins_Over_Its_Document()
    {
        // Arrange
        _register = Resolved<DocumentResolver>;
        Provided.Document = Document(Data.Agent.Model);
        ChatClient.Reply(Text(Data.Tool.Answer));

        // Act
        await Host<ModelOnlyAgent>()
            .WithProvider(Document(Data.Agent.Provider))
            .RunAsync(Data.Tool.Question, cancellationToken: Ct);

        // Assert
        Connections.Single().Provider.Should().Be(Document(Data.Agent.Provider));
    }

    [Fact]
    public async Task Given_A_Resolver_That_Names_None_The_Default_Provider_Serves_The_Run()
    {
        // Arrange
        _register = services =>
        {
            Resolved<NoneResolver>(services);
            services.AddChatClient(Other);
            services.AddKeyedChatClient(Vendor.Other, ChatClient);
            services.AddTypeshift().WithDefaultProvider(Vendor.Other);
        };

        ChatClient.Reply(Text(Data.Tool.Answer));

        // Act
        var response = await Host<ModelOnlyAgent>().RunAsync(Data.Tool.Question, cancellationToken: Ct);

        // Assert
        response.Text.Should().Be(Data.Tool.Answer);
    }

    [Fact]
    public async Task Given_A_Resolver_That_Names_None_The_Client_For_Every_Agent_Serves_The_Run()
    {
        // Arrange
        _register = services =>
        {
            Resolved<NoneResolver>(services);
            services.AddChatClient(ChatClient);
        };

        ChatClient.Reply(Text(Data.Tool.Answer));

        // Act
        var response = await Host<ModelOnlyAgent>().RunAsync(Data.Tool.Question, cancellationToken: Ct);

        // Assert
        response.Text.Should().Be(Data.Tool.Answer);
    }

    [Fact]
    public async Task Given_A_Resolver_That_Names_None_And_No_Default_The_Run_Fails_Naming_The_Resolver()
    {
        // Arrange
        _register = services =>
        {
            Resolved<NoneResolver>(services);
            services.AddKeyedChatClient(Vendor.Other, Other);
        };

        // Act
        var run = () => Host<ModelOnlyAgent>().RunAsync(Data.Tool.Question, cancellationToken: Ct);

        // Assert
        await run.Should().ThrowAsync<InvalidOperationException>().WithMessage(
            $"No chat client serves the agent 'model_only_agent' on '{ModelOnlyAgent.Model}', which names no "
            + "provider, and no default provider is registered, and the default provider resolver NoneResolver named "
            + "none for the run: register a client for every agent with services.AddChatClient(client) or "
            + "TypeshiftRuntime.Create(client), name a registered one with WithDefaultProvider(key), or return a "
            + "provider document from the resolver. Or name the run's provider with host.WithProvider(provider), "
            + "WithChatOptions().WithProvider(provider) or in the agent's settings.");
    }

    [Fact]
    public async Task Given_A_Resolver_Naming_None_And_No_Default_The_Run_Stores_No_Entry_And_Frees_Its_Conversation()
    {
        // Arrange
        _register = Resolved<NoneResolver>;
        var host = Host<ModelOnlyAgent>().WithConversationId(Data.Agent.ConversationId);
        await Record.ExceptionAsync(() => host.RunAsync(Data.Tool.Question, cancellationToken: Ct));

        // Act
        var again = () => host.RunAsync(Data.Tool.Question, cancellationToken: Ct);

        // Assert
        await again.Should().ThrowAsync<InvalidOperationException>().WithMessage("*NoneResolver named none*");
        (await Store.LoadConversationAsync(Data.Agent.ConversationId, Ct)).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_A_Resolver_That_Throws_The_Run_Fails_With_Its_Exception()
    {
        // Arrange
        _register = Resolved<FailingResolver>;

        // Act
        var run = () => Host<ModelOnlyAgent>().RunAsync(Data.Tool.Question, cancellationToken: Ct);

        // Assert
        await run.Should().ThrowAsync<InvalidOperationException>().WithMessage(FailingResolver.Reason);
    }

    [Fact]
    public async Task Given_A_Resolver_That_Throws_The_Run_Stores_No_Entry()
    {
        // Arrange
        _register = Resolved<FailingResolver>;
        var host = Host<ModelOnlyAgent>().WithConversationId(Data.Agent.ConversationId);

        // Act
        await Record.ExceptionAsync(() => host.RunAsync(Data.Tool.Question, cancellationToken: Ct));

        // Assert
        (await Store.LoadConversationAsync(Data.Agent.ConversationId, Ct)).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_A_Resolver_Whose_Document_Has_No_Kind_The_Run_Fails_Naming_The_Resolver()
    {
        // Arrange
        _register = Resolved<DocumentResolver>;
        Provided.Document = Document(Data.Agent.Provider) with { Kind = " " };

        // Act
        var run = () => Host<ModelOnlyAgent>().RunAsync(Data.Tool.Question, cancellationToken: Ct);

        // Assert
        await run.Should().ThrowAsync<InvalidOperationException>().WithMessage(
            "The default provider resolver DocumentResolver named a provider document without a Kind for the agent "
            + "'model_only_agent': set the document's Kind, which your IChatProviderConnector switches on.");
    }

    [Fact]
    public async Task Given_A_Resolver_And_No_Connector_The_Run_Fails_Naming_The_Registration()
    {
        // Arrange
        _register = services => services.AddTypeshift().WithDefaultProviderResolver<DocumentResolver>();
        Provided.Document = Document(Data.Agent.Provider);

        // Act
        var run = () => Host<ModelOnlyAgent>().RunAsync(Data.Tool.Question, cancellationToken: Ct);

        // Assert
        await run.Should()
            .ThrowAsync<InvalidOperationException>()
            .WithMessage("*since no IChatProviderConnector is registered*WithProviderConnector<TConnector>()*");
    }

    private AgentHost<TAgent> Host<TAgent>() where TAgent : Agent => Scope.GetRequiredService<AgentHost<TAgent>>();

    // A document of the scripted kind, told apart from another by its key
    private static ChatProvider Document(string key) => new() { Kind = "scripted", ApiKey = key };

    // The resolver, and the connector that turns each document into a client of the scripted one
    private static void Resolved<TResolver>(IServiceCollection services)
        where TResolver : class, IDefaultProviderResolver =>
        services.AddTypeshift()
            .WithDefaultProviderResolver<TResolver>()
            .WithProviderConnector<CountingConnector>();
}
