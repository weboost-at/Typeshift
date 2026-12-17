using Typeshift.Tests.Agents.Support;
using Typeshift.Tests.Approval.Support;
using Typeshift.Tests.Hosting.Support;
using Typeshift.Tests.Testing.Fakes;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace Typeshift.Tests.MultiAgent.Support;

// The agent tests' host, with the helper's model on a scripted client of its own, so a sub-agent working alongside
// its caller answers from its own script, and a client under an enum's provider for the call sites that name it
public abstract class MultiAgentTestBase : AgentTestBase
{
    protected MultiAgentTestBase()
    {
        HelperClient = CreateScriptedClient();
        CallSite = CreateScriptedClient();
    }

    protected ScriptedChatClient HelperClient { get; }

    // The client of Vendor.Other, which no provider class serves; Vendor.Probe has none
    protected ScriptedChatClient CallSite { get; }

    protected ToolCalls ToolCalls { get; } = [];

    protected override void ConfigureServices(IServiceCollection services)
    {
        base.ConfigureServices(services);

        services.AddTypeshift().WithClientOfEveryProvider(TwoClients.For);
        services.AddKeyedChatClient(Vendor.Other, CallSite);
        services.AddSingleton(new HelperChatClient(HelperClient));
        services.AddSingleton(ToolCalls);
    }
}

public sealed record HelperChatClient(ScriptedChatClient Client);

// Answers the helper's model from the helper's client and every other model from the test's, recording each call
public sealed class TwoClients(IChatClient client, IChatClient helper) : IChatClient
{
    public static IChatClient For(IServiceProvider services, string provider) =>
        new RecordingChatClient(
            new TwoClients(
                services.GetRequiredService<ScriptedChatClient>(),
                services.GetRequiredService<HelperChatClient>().Client),
            provider,
            services.GetRequiredService<ProvidedModels>());

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default) =>
        Of(options).GetResponseAsync(messages, options, cancellationToken);

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default) =>
        Of(options).GetStreamingResponseAsync(messages, options, cancellationToken);

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        client.GetService(serviceType, serviceKey);

    // The test owns both
    public void Dispose()
    {
    }

    private IChatClient Of(ChatOptions? options) => options?.ModelId == HelperAgent.Model ? helper : client;
}

// Answers one question, with the guarded tools
public partial class HelperAgent : Agent
{
    public const string ModelProvider = "scripted";

    public const string Model = "helper-model";

    public const string About = "Answers one question about a ticket.";

    public HelperAgent()
    {
        WithDescription(About);

        WithChatOptions()
            .WithProvider(ModelProvider)
            .WithModel(Model)
            .Configurable(o => o.Temperature);

        UseToolset<GuardedToolset>();
    }
}

// The helper's guarded tools are the point: the tests see what becomes of a call that needs approval
#pragma warning disable TSH024
public partial class LeadAgent : Agent
{
    public LeadAgent()
    {
        WithChatOptions().WithProvider("scripted").WithModel("lead-model");

        WithRunOptions().Configurable(r => r.Mode);

        UseAgent<HelperAgent>();
    }
}

// A tool of its chat options under its sub-agent's name, which no declaration shows and only a run sees
public partial class ShadowedLeadAgent : Agent
{
    public ShadowedLeadAgent()
    {
        WithChatOptions()
            .WithProvider("scripted")
            .WithModel("lead-model")
            .WithTools(AIFunctionFactory.Create(() => "", "helper_agent"));

        UseAgent<HelperAgent>();
    }
}

// Asks the helper for a finding in a type of its own
public partial class TypedLeadAgent : Agent
{
    public TypedLeadAgent()
    {
        WithChatOptions().WithProvider("scripted").WithModel("lead-model");

        UseAgent<HelperAgent>().WithResult<HelperFinding>();
    }
}

public sealed record HelperFinding(int Ticket, string Reason);

public partial class CountingLeadAgent : Agent
{
    public CountingLeadAgent()
    {
        WithChatOptions().WithProvider("scripted").WithModel("lead-model");

        UseAgent<HelperAgent>().WithResult<int>();
    }
}

public partial class BackgroundTypedLeadAgent : Agent
{
    public BackgroundTypedLeadAgent()
    {
        WithChatOptions().WithProvider("scripted").WithModel("lead-model");

        UseAgent<HelperAgent>().InBackground().WithResult<HelperFinding>();
    }
}

// Closes tickets itself too, so the host can approve close_ticket for the conversation
public partial class TrustingLeadAgent : Agent
{
    public TrustingLeadAgent()
    {
        WithChatOptions().WithProvider("scripted").WithModel("lead-model");

        UseToolset<GuardedToolset>().Include(t => t.CloseTicket);

        UseAgent<HelperAgent>();
    }
}

public partial class BackgroundLeadAgent : Agent
{
    public BackgroundLeadAgent()
    {
        WithChatOptions().WithProvider("scripted").WithModel("lead-model");

        WithRunOptions().Configurable(r => r.MaxInputTokens);

        UseAgent<HelperAgent>().InBackground();
    }
}

// Hands the conversation off while its helper works in the background
public partial class BackgroundFrontAgent : Agent
{
    public BackgroundFrontAgent()
    {
        WithDescription("Finds out what the customer needs.");

        WithChatOptions().WithProvider("scripted").WithModel("front-model");

        UseAgent<HelperAgent>().InBackground();

        UseHandoff<BackAgent>();
    }
}

// Asks for approval while its helper works in the background
public partial class GuardedBackgroundLeadAgent : Agent
{
    public GuardedBackgroundLeadAgent()
    {
        WithChatOptions().WithProvider("scripted").WithModel("lead-model");

        UseToolset<GuardedToolset>().Include(t => t.CloseTicket);

        UseAgent<HelperAgent>().InBackground();
    }
}
#pragma warning restore TSH024

// Hands the conversation to an agent that asks for approval
public partial class GuardedFrontAgent : Agent
{
    public GuardedFrontAgent()
    {
        WithDescription("Finds out what the customer needs.");

        WithChatOptions().WithProvider("scripted").WithModel("front-model");

        UseHandoff<GuardedBackAgent>();
    }
}

// A front desk whose runs may name a mode, handing off to the agent that closes tickets behind approval
public partial class ModeFrontAgent : Agent
{
    public ModeFrontAgent()
    {
        WithDescription("Finds out what the customer needs.");

        WithChatOptions().WithProvider("scripted").WithModel("front-model");

        WithRunOptions().Configurable(r => r.Mode);

        UseHandoff<GuardedBackAgent>();
    }
}

public partial class GuardedBackAgent : Agent
{
    public GuardedBackAgent()
    {
        WithDescription("Closes tickets.");

        WithChatOptions().WithProvider("scripted").WithModel("back-model");

        UseToolset<GuardedToolset>().Include(t => t.CloseTicket);

        UseHandoff<GuardedFrontAgent>();
    }
}

// Notes what the customer needs and hands off, to either of two agents
public partial class NotingFrontAgent : Agent
{
    public NotingFrontAgent()
    {
        WithDescription("Notes what the customer needs, then hands off.");

        WithChatOptions().WithProvider("scripted").WithModel("front-model");

        UseToolset<GuardedToolset>().Include(t => t.Note);

        UseHandoff<BackAgent>();
        UseHandoff<GuardedBackAgent>();
    }
}

// Hands off to the front agent alone, which hands on to the back agent: a chain of two handoffs
public partial class EntryAgent : Agent
{
    public EntryAgent()
    {
        WithDescription("Greets the customer.");

        WithChatOptions().WithProvider("scripted").WithModel("entry-model");

        UseHandoff<FrontAgent>();
    }
}

public partial class FrontAgent : Agent
{
    public FrontAgent()
    {
        WithDescription("Finds out what the customer needs.");

        WithInstructions("Find out what the customer needs.");

        WithChatOptions().WithProvider("scripted").WithModel("front-model");

        UseHandoff<BackAgent>();
    }
}

public partial class BackAgent : Agent
{
    public const string Prompt = "Settle the customer's billing.";

    public BackAgent()
    {
        WithDescription("Settles billing.");

        WithInstructions(Prompt);

        WithChatOptions()
            .WithProvider("scripted")
            .WithModel("back-model")
            .Configurable(o => o.Temperature);

        UseHandoff<FrontAgent>();
    }
}
