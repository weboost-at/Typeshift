using Typeshift.Tools.Performance.Toolsets;

namespace Typeshift.Tools.Performance.Agents;

// The agents of measure live, which name no model, since the provider's client brings its own: each of the first three
// has the smoke agent's instruction and adds one thing it offers, so the difference of its first request to the smoke
// agent's is what that thing costs
internal partial class LiveToolsAgent : Agent
{
    public LiveToolsAgent()
    {
        WithInstructions(SmokeAgent.Instruction);

        UseToolset<OrderToolset>();
    }
}

internal partial class LiveQuestionsAgent : Agent
{
    public LiveQuestionsAgent()
    {
        WithInstructions(SmokeAgent.Instruction);

        UseQuestions();
    }
}

internal partial class LiveChainAgent : Agent
{
    public LiveChainAgent()
    {
        WithInstructions(SmokeAgent.Instruction);

        UseToolset<ChainToolset>();
    }
}

// Over its maximum a conversation is summarized down to the target before the next model call, as CompactingAgent does
internal partial class LiveCompactingAgent : Agent
{
    public LiveCompactingAgent()
    {
        WithInstructions(SmokeAgent.Instruction);

        WithRunOptions()
            .WithMaxInputTokens(4_000)
            .WithTargetInputTokens(2_000);
    }
}
