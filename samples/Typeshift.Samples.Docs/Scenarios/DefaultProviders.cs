using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Typeshift.Samples.Hosting;
using Typeshift.Samples.Quickstart;

namespace Typeshift.Samples.Scenarios;

// The default provider resolver of models.md: a run whose agent names no provider runs on the document the resolver
// returns for the customer of its scope, and on the default client where it returns null
internal static class DefaultProviders
{
    private const string DocumentAnswer = "Answered on the account of the document.";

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
        await RunWithoutADocumentAsync(client);
        await RunOnTheSettingsIdAsync(client);
    }

    private static async Task RunOnTheScopesCustomerAsync(IChatClient client)
    {
        var connected = new List<int>();

        await using var provider = Build<StoredProviderResolver>(client, new SampleCustomer(), connected);
        await using var scope = provider.CreateAsyncScope();
        var research = scope.ServiceProvider.GetRequiredService<AgentHost<ResearchAgent>>();

        var answer = await research.RunAsync("Vienna");

        Expect(answer.Text == DocumentAnswer, "a run that names no provider to answer on the document's client");
        Expect(connected.SequenceEqual([7]), "the connector asked for the document of the scope's customer");
    }

    private static async Task RunWithoutADocumentAsync(IChatClient client)
    {
        var connected = new List<int>();

        await using var provider = Build<StoredProviderResolver>(client, new FreeCustomer(), connected);
        await using var scope = provider.CreateAsyncScope();
        var research = scope.ServiceProvider.GetRequiredService<AgentHost<ResearchAgent>>();

        var answer = await research.RunAsync("Vienna");

        Expect(!string.IsNullOrEmpty(answer.Text), "a run of a customer without a document to answer");
        Expect(answer.Text != DocumentAnswer, "a run of a customer without a document on the default client");
        Expect(connected.Count == 0, "the connector not asked for a customer without a document");
    }

    private static async Task RunOnTheSettingsIdAsync(IChatClient client)
    {
        var connected = new List<int>();

        await using var provider = Build<SettingsProviderResolver>(client, new SampleCustomer(), connected);
        await using var scope = provider.CreateAsyncScope();
        var research = scope.ServiceProvider.GetRequiredService<AgentHost<ResearchAgent>>();

        var onDocument = await research.WithSettingsId(7).RunAsync("Vienna");
        Expect(onDocument.Text == DocumentAnswer, "a run with a settings id to answer on the document's client");
        Expect(connected.SequenceEqual([7]), "a run with a settings id on the document of that customer");

        var answer = await research.RunAsync("Vienna");
        Expect(!string.IsNullOrEmpty(answer.Text), "a run without a settings id to answer");
        Expect(answer.Text != DocumentAnswer, "a run without a settings id on the default client");
        Expect(connected.Count == 1, "the connector not asked for a run the resolver names no document for");
    }

    private static ServiceProvider Build<TResolver>(
        IChatClient client,
        ICurrentCustomer customer,
        List<int> connected)
        where TResolver : class, IDefaultProviderResolver
    {
        var services = new ServiceCollection();

        services.AddChatClient(client);
        services.AddSingleton(connected);
        services.AddScoped(_ => customer);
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

    // A customer whose plan has no document, so the resolver returns null for its runs
    private sealed class FreeCustomer : ICurrentCustomer
    {
        public int Id => 8;

        public string Name => "Grace";

        public string Plan => "Free";
    }

    // Serves each document from a client of its own, whose answer tells it from the default client, and notes the
    // customer it was asked for
    private sealed class RecordingConnector(List<int> connected) : IChatProviderConnector
    {
        public ValueTask<IChatClient> ConnectAsync(ChatProvider provider, CancellationToken cancellationToken)
        {
            connected.Add(((CustomerProvider)provider).Customer);

            return ValueTask.FromResult<IChatClient>(
                new ScriptedChatClient(new ChatMessage(ChatRole.Assistant, DocumentAnswer)));
        }
    }
}
