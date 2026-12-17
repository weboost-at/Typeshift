using Typeshift.Tools.Performance.Toolsets;

namespace Typeshift.Tools.Performance.Agents;

// The agents of measure live's token rows: each has the smoke agent's instruction and adds one thing it offers, so the
// difference of its first request to the smoke agent's is what that thing costs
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

internal partial class LiveCallerAgent : Agent
{
    public LiveCallerAgent()
    {
        WithInstructions(SmokeAgent.Instruction);

        UseAgent<SmokeOrderAgent>();
    }
}
