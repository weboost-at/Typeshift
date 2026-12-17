namespace Typeshift.Tools.Performance.Agents;

// An agent whose input past 4,000 tokens is shrunk to 2,000 before each model call
internal partial class CompactingAgent : Agent
{
    public CompactingAgent()
    {
        WithInstructions(PlainAgent.Instruction);

        WithChatOptions()
            .WithModel("loopback");

        WithRunOptions()
            .WithMaxInputTokens(4_000)
            .WithTargetInputTokens(2_000);
    }
}
