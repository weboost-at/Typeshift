using Typeshift.Tools.Performance.Toolsets;

namespace Typeshift.Tools.Performance.Agents;

internal partial class ToolAgent : Agent
{
    public ToolAgent()
    {
        WithInstructions(PlainAgent.Instruction);

        WithChatOptions()
            .WithModel("loopback");

        UseToolset<OrderToolset>();
    }
}
