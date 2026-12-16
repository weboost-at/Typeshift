using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Typeshift.Samples.Hosting;
using Typeshift.Samples.Quickstart;

namespace Typeshift.Samples.Scenarios;

// The default provider resolver of models.md: a run whose agent names no provider runs on the document the resolver
// returns for the customer of its scope, and on the default client where it returns null
internal static class DefaultProviders
{
    public static void ShowRegistration(IServiceCollection services)
    {
        // begin-snippet: default-provider-resolver-registration
        services.AddTypeshift()
            .WithProviderConnector<Connectors>()
            .WithDefaultProviderResolver<StoredProviderResolver>();
        // end-snippet
    }

    public static async Task RunAsync(IChatClient client)
    {
        await RunOnTheScopesCustomerAsync(client);
        await RunOnTheSettingsIdAsync(client);
    }

    private static async Task RunOnTheScopesCustomerAsync(IChatClient client)
    {
        var connected = new List<int>();

        await using var provider = Build<StoredProviderResolver>(client, connected);
        await using var scope = provider.CreateAsyncScope();
        var research = scope.ServiceProvider.GetRequiredService<AgentHost<ResearchAgent>>();

        var answer = await research.RunAsync("Vienna");

        Expect(!string.IsNullOrEmpty(answer.Text), "a run that names no provider to answer");
        Expect(connected.SequenceEqual([7]), "the connector asked for the document of the scope's customer");
    }

    private static async Task RunOnTheSettingsIdAsync(IChatClient client)
    {
        var connected = new List<int>();

        await using var provider = Build<SettingsProviderResolver>(client, connected);
        await using var scope = provider.CreateAsyncScope();
        var research = scope.ServiceProvider.GetRequiredService<AgentHost<ResearchAgent>>();

        await research.WithSettingsId(7).RunAsync("Vienna");
        Expect(connected.SequenceEqual([7]), "a run with a settings id on the document of that customer");

        var answer = await research.RunAsync("Vienna");
        Expect(!string.IsNullOrEmpty(answer.Text), "a run without a settings id on the default client to answer");
        Expect(connected.Count == 1, "the connector not asked for a run the resolver names no document for");
    }

    private static ServiceProvider Build<TResolver>(IChatClient client, List<int> connected)
        where TResolver : class, IDefaultProviderResolver
    {
        var services = new ServiceCollection();

        services.AddChatClient(client);
        services.AddSingleton(connected);
        services.AddScoped<ICurrentCustomer, SampleCustomer>();
        services.AddSingleton<ICustomerProviders, SampleCustomerProviders>();

        services.AddTypeshift()
            .WithProviderConnector<RecordingConnector>()
            .WithDefaultProviderResolver<TResolver>();

        return services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });
    }

    private static void Expect(bool condition, string what)
    {
        if (!condition) throw new InvalidOperationException($"Expected {what}.");
    }

    // Serves every document from the canned client and notes the customer it was asked for
    private sealed class RecordingConnector(IChatClient canned, List<int> connected) : IChatProviderConnector
    {
        public ValueTask<IChatClient> ConnectAsync(ChatProvider provider, CancellationToken cancellationToken)
        {
            connected.Add(((CustomerProvider)provider).Customer);

            return ValueTask.FromResult(canned);
        }
    }
}
