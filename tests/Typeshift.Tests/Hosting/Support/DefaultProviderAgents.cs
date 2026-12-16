using Typeshift.Tests.Compaction.Support;
using Typeshift.Tests.MultiAgent.Support;

namespace Typeshift.Tests.Hosting.Support;

// D92: agents of a run whose provider the app's resolver names. Names neither a provider nor a model
public partial class TenantAgent : Agent
{
    public TenantAgent() => WithInstructions("Answer the tenant.");
}

// Names a model and no provider, so it asks the resolved provider for its own model
public partial class TenantModelAgent : Agent
{
    public const string Model = "tenant-model";

    public TenantModelAgent() => WithChatOptions().WithModel(Model);
}

// Names no provider and calls a helper that names none either
public partial class TenantLeadAgent : Agent
{
    public TenantLeadAgent() => UseAgent<TenantHelperAgent>();
}

// A sub-agent with a model of its own and no provider
/// <summary>
/// Helps the tenant's lead.
/// </summary>
public partial class TenantHelperAgent : Agent
{
    public const string Model = "tenant-helper-model";

    public TenantHelperAgent() => WithChatOptions().WithModel(Model);
}

// Names a provider and calls a helper that names none
public partial class KeyedTenantLeadAgent : Agent
{
    public const string ModelProvider = "scripted";

    public KeyedTenantLeadAgent()
    {
        WithChatOptions().WithProvider(ModelProvider);

        UseAgent<TenantHelperAgent>();
    }
}

// Names no provider and hands off to an agent that names none either
public partial class TenantFrontAgent : Agent
{
    public TenantFrontAgent() => UseHandoff<TenantBackAgent>();
}

// The agent handed to, with a model of its own and no provider
/// <summary>
/// Takes over the tenant's conversation.
/// </summary>
public partial class TenantBackAgent : Agent
{
    public const string Model = "tenant-back-model";

    public TenantBackAgent() => WithChatOptions().WithModel(Model);
}

// Names no provider and compacts once a test's run settings turn it on, so its summary runs on the resolved one
public partial class TenantCompactingAgent : Agent
{
    public TenantCompactingAgent()
    {
        WithRunOptions()
            .Configurable(r => r.MaxInputTokens)
            .Configurable(r => r.TargetInputTokens)
            .Configurable(r => r.SummaryModel);

        UseToolset<ReadingToolset>();
    }
}

// Names no provider and calls a helper that names one of its own; the helper's guarded tools are never called
#pragma warning disable TSH024
public partial class TenantKeyedHelperLeadAgent : Agent
{
    public TenantKeyedHelperLeadAgent() => UseAgent<HelperAgent>();
}
#pragma warning restore TSH024

// Names no provider and starts a helper that names none, in the background
public partial class TenantBackgroundLeadAgent : Agent
{
    public TenantBackgroundLeadAgent() => UseAgent<TenantHelperAgent>().InBackground();
}

// D89: names no provider and declares a fallback to one, so a run on a resolved document meets that rule
#pragma warning disable TYPESHIFT001 // the agent declares a model policy, which is experimental
public partial class TenantFallbackAgent : Agent
{
    public const string FallbackProvider = "fallback-provider";

    public TenantFallbackAgent() =>
        WithRunOptions()
            .WithModelPolicy(ModelPolicy.Handle(ModelFailure.Unavailable).FallbackToProvider(FallbackProvider));
}
#pragma warning restore TYPESHIFT001
