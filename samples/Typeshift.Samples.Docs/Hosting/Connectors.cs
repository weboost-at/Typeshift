using System.ClientModel;
using Anthropic;
using Microsoft.Extensions.AI;
using OpenAI;

namespace Typeshift.Samples.Hosting;

// begin-snippet: provider-connector
internal sealed class Connectors : IChatProviderConnector
{
    public ValueTask<IChatClient> ConnectAsync(ChatProvider provider, CancellationToken cancellationToken) =>
        ValueTask.FromResult(provider.Kind switch
        {
            "openai" => OpenAi(provider),
            "anthropic" => new AnthropicClient { ApiKey = provider.ApiKey }.AsIChatClient(provider.Model),
            _ => throw new InvalidOperationException($"No connector for the provider kind '{provider.Kind}'.")
        });

    // The document's key and endpoint, and its model as the client's own
    private static IChatClient OpenAi(ChatProvider provider)
    {
        var options = new OpenAIClientOptions();
        if (provider.Endpoint is { } endpoint) options.Endpoint = endpoint;

        var key = provider.ApiKey
            ?? throw new InvalidOperationException($"The provider '{provider.Name}' has no key.");

        return new OpenAIClient(new ApiKeyCredential(key), options)
            .GetChatClient(provider.Model ?? "gpt-5-mini")
            .AsIChatClient();
    }
}
// end-snippet

// The scenarios' connector, which serves each document a client with an answer of its own, so that a run which
// answers it shows the document took the run
internal sealed class CannedConnector : IChatProviderConnector
{
    public const string Answer = "Answered on the account of the provider document.";

    public ValueTask<IChatClient> ConnectAsync(ChatProvider provider, CancellationToken cancellationToken) =>
        ValueTask.FromResult<IChatClient>(new ScriptedChatClient(new ChatMessage(ChatRole.Assistant, Answer)));
}
