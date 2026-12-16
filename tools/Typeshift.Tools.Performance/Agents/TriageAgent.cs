namespace Typeshift.Tools.Performance.Agents;

// An agent that hands the conversation to billing, which answers: two model calls for one run
internal partial class TriageAgent : Agent
{
    public TriageAgent()
    {
        WithInstructions("Find out what the customer needs, then hand off to billing.");

        WithChatOptions()
            .WithModel("loopback");

        UseHandoff<BillingAgent>();
    }
}

internal partial class BillingAgent : Agent
{
    public BillingAgent()
    {
        WithDescription("Answers questions about invoices.");
        WithInstructions(PlainAgent.Instruction);

        WithChatOptions()
            .WithModel("loopback");
    }
}
