namespace Typeshift.Tools.Performance.Agents;

// An agent that asks a sub-agent: three model calls for one run
internal partial class CallerAgent : Agent
{
    public const string Instruction =
        "Ask the order agent about the customer's order, then answer in one short sentence.";

    public CallerAgent()
    {
        WithInstructions(Instruction);

        WithChatOptions()
            .WithModel("loopback");

        UseAgent<OrderAgent>();
    }
}

internal partial class OrderAgent : Agent
{
    public OrderAgent()
    {
        WithDescription("Knows the state of every order.");
        WithInstructions(PlainAgent.Instruction);

        WithChatOptions()
            .WithModel("loopback");
    }
}
