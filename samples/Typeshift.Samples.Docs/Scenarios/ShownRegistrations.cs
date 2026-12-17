#pragma warning disable TYPESHIFT001 // the model policy is experimental
using System.ClientModel;
using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Trace;
using Typeshift.Samples.Agents;
using Typeshift.Samples.Hosting;
using Typeshift.Samples.Stores.EfCore;

namespace Typeshift.Samples.Scenarios;

// The registrations the guide shows beside the scenarios' own, each on services of its own, built as an app builds
// them and resolved. A real provider's client is built with a key that is no key: it calls nobody until a run does
internal static class ShownRegistrations
{
    private const string Key = "sk-not-a-key";

    public static async Task RunAsync(IChatClient client)
    {
        await StoresAsync();
        await ChatClientsAsync(client);
        await ConnectorAsync();

        await using (var mcp = Build(Registration.ShowMcpRegistration))
        {
            await using var scope = mcp.CreateAsyncScope();
            Expect(scope.ServiceProvider.GetRequiredService<IMcpToolProvider>() is McpToolProvider, "the MCP provider");
        }

        await using (var rule = Build(Registration.ShowApprovalRule))
        {
            await using var scope = rule.CreateAsyncScope();
            Expect(scope.ServiceProvider.GetServices<IToolApprovalRule>().Single() is ShellGuard, "the approval rule");
        }

        await using (var live = Build(Registration.ShowLiveUpdateOptions))
        {
            var options = live.GetRequiredService<LiveUpdateOptions>();
            Expect(options.PublishInterval == TimeSpan.FromMilliseconds(250), "the live updates' interval");
        }

        await using (var telemetry = Build(Registration.ShowOpenTelemetry))
        {
            telemetry.GetRequiredService<TracerProvider>();
            Expect(new ActivitySource("Typeshift").HasListeners(), "OpenTelemetry to listen to Typeshift's spans");
        }

        var summary = Models.ShowSummaryProvider();
        Expect(summary is { SummaryProvider: "openai", SummaryModel: "gpt-5-mini" }, "the summary model's settings");
    }

    // The database store, then the one in memory that a test host swaps in for it
    private static async Task StoresAsync()
    {
        await using (var app = Build(Registration.ShowEfCoreRegistration))
        {
            Expect(app.GetRequiredService<IConversationStore<int>>() is EfTypeshiftStore, "the store");
            Expect(app.GetService<IDbContextFactory<TypeshiftDb>>() is not null, "the database");
        }

        await using var test = Build(services =>
        {
            Registration.ShowEfCoreRegistration(services);
            Registration.ShowTestHost(services);
        });

        Expect(test.GetRequiredService<IConversationStore<int>>() is InMemoryTypeshiftStore<int>, "the swapped store");
    }

    private static async Task ChatClientsAsync(IChatClient client)
    {
        await using (var keyed = Build(services => Models.ShowKeyedChatClients(services, client, client)))
        {
            Expect(keyed.GetKeyedService<IChatClient>("openai") is not null, "a client under the key openai");
            Expect(keyed.GetKeyedService<IChatClient>("anthropic") is not null, "a client under the key anthropic");
        }

        await using (var one = Build(services => Models.ShowChatClient(services, client)))
        {
            Expect(one.GetService<IChatClient>() is not null, "one client for every agent");
        }

        await using (var defaulted = Build(services => Models.ShowDefaultProvider(services, client, client)))
        {
            await using var scope = defaulted.CreateAsyncScope();
            var assistant = scope.ServiceProvider.GetRequiredService<AgentHost<AssistantAgent>>();

            var answer = await assistant.RunAsync("Where is my refund?");
            Expect(answer.Text == CannedChatClient.Answer, "an agent that names no provider on the default provider");
        }

        await using (var openAi = Build(services => Models.ShowOpenAiClient(services, Key)))
        {
            Expect(Model(openAi, "openai") == "gpt-5-mini", "OpenAI's client under the key openai");
        }

        await using (var anthropic = Build(services => Models.ShowAnthropicClient(services, Key)))
        {
            Expect(Model(anthropic, "anthropic") == "claude-sonnet-5-5", "Anthropic's client under the key anthropic");
        }

        await using (var local = Build(Models.ShowLocalClient))
        {
            var metadata = local.GetRequiredKeyedService<IChatClient>("local").GetService<ChatClientMetadata>();
            Expect(metadata?.ProviderUri == new Uri("http://localhost:1234/v1"), "the local server's endpoint");
        }

        var providers = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Providers:openai:ApiKey"] = Key,
                ["Providers:local:Endpoint"] = "http://localhost:1234/v1",
                ["Providers:local:ApiKey"] = "none"
            })
            .Build();

        await using (var configured = Build(services => Models.ShowProvidersFromConfiguration(services, providers)))
        {
            Expect(Model(configured, "openai") == "default", "a client for each provider of the configuration");
            Expect(Model(configured, "local") == "default", "a client for each provider of the configuration");
        }

        var unkeyed = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Providers:openai:Endpoint"] = "https://x" })
            .Build();

        Expect(
            await ThrowsAsync<InvalidOperationException>(() =>
            {
                Models.ShowProvidersFromConfiguration(new ServiceCollection(), unkeyed);
                return Task.CompletedTask;
            }),
            "a provider without a key to fail at startup");

        await using (var wrapped = Build(services =>
        {
            services.AddLogging();
            Models.ShowWrappedClient(services, Key);
        }))
        {
            var logging = wrapped.GetRequiredKeyedService<IChatClient>("openai").GetService<LoggingChatClient>();
            Expect(logging is not null, "the client wrapped in logging");
        }

        await using (var guarded = Build(services => OutputGuardrail.ShowRegistration(services, client)))
        {
            var guardrail = guarded.GetRequiredKeyedService<IChatClient>("openai").GetService<RedactedCardNumbers>();
            Expect(guardrail is not null, "the client wrapped in the output guardrail");
        }

        await using (var retrying = Build(services => Models.ShowRetries(services, Key)))
        {
            Expect(Model(retrying, "openai") == "gpt-5-mini", "OpenAI's client with retries");
        }

        await using (var classified = Build(Models.ShowClassifyModelFailure))
        {
            var classify = classified.GetRequiredService<TypeshiftOptions>().ClassifyModelFailure!;
            var refused = new ClientResultException("Too many requests.");

            Expect(classify(refused) == ModelFailure.Unknown, "a client's exception of no status to be of no kind");
            Expect(classify(new InvalidOperationException()) is null, "another exception left to Typeshift");
        }

        using var completions = Models.ShowOpenAiChatClient(Key);
        Expect(completions.GetService<ChatClientMetadata>()?.DefaultModelId == "gpt-5-mini", "a Completions client");

        using var responses = Models.ShowOpenAiResponsesClient(Key);
        Expect(responses.GetService<ChatClientMetadata>()?.DefaultModelId == "gpt-5-mini", "a Responses client");

        using var beta = Models.ShowAnthropicBetaClient(Key);
        Expect(beta.GetService<ChatClientMetadata>()?.DefaultModelId == "claude-sonnet-5-5", "Anthropic's beta client");
    }

    // The connector the guide shows builds a client from a document alone, and refuses a kind it does not know
    private static async Task ConnectorAsync()
    {
        await using var connectors = Build(Models.ShowProviderConnector);
        await using var scope = connectors.CreateAsyncScope();
        var connector = scope.ServiceProvider.GetRequiredService<IChatProviderConnector>();
        var document = await new SampleStoredProviders().LoadAsync(7, CancellationToken.None);

        using var openAi = await connector.ConnectAsync(document, CancellationToken.None);
        Expect(openAi.GetService<ChatClientMetadata>()?.DefaultModelId == "gpt-5-mini", "the document's client");
        Expect(
            !document.ToString().Contains(document.ApiKey!, StringComparison.Ordinal),
            "a document's text leaves its key out");

        Expect(
            await ThrowsAsync<InvalidOperationException>(async () =>
                await connector.ConnectAsync(document with { Kind = "local" }, CancellationToken.None)),
            "no client for a kind the connector does not know");
    }

    private static ServiceProvider Build(Action<IServiceCollection> register)
    {
        var services = new ServiceCollection();
        register(services);

        return services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });
    }

    // The model of the client registered under the provider's key
    private static string? Model(IServiceProvider services, string provider) =>
        services.GetRequiredKeyedService<IChatClient>(provider).GetService<ChatClientMetadata>()?.DefaultModelId;

    private static async Task<bool> ThrowsAsync<TException>(Func<Task> act)
        where TException : Exception
    {
        try
        {
            await act();
            return false;
        }
        catch (TException)
        {
            return true;
        }
    }

    private static void Expect(bool condition, string what)
    {
        if (!condition) throw new InvalidOperationException($"Expected {what}.");
    }
}

#pragma warning restore TYPESHIFT001
