using OfflineCaller = Typeshift.Tools.Performance.Agents.CallerAgent;

namespace Typeshift.Tools.Performance.Agents.Live;

// The caller and its sub-agent of measure live, named as the offline pair is so that the tool is called order_agent
// on either side, with no model of their own
internal partial class CallerAgent : Agent
{
    public CallerAgent()
    {
        WithStorageKind("LiveCallerAgent");
        WithInstructions(OfflineCaller.Instruction);

        UseAgent<OrderAgent>();
    }
}

internal partial class OrderAgent : Agent
{
    public OrderAgent()
    {
        WithStorageKind("LiveOrderAgent");
        WithDescription("Knows the state of every order.");
        WithInstructions(SmokeAgent.Instruction);
    }
}
