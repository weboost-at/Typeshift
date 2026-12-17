using Typeshift.Tools.Performance.Toolsets;

namespace Typeshift.Tools.Performance.Agents;

// The agents of the smoke name no model: a run takes the client's own, so the smoke picks the model with the client it
// registers, and a sub-agent or a handoff target needs no model of its own

internal partial class SmokeAgent : Agent
{
    public const string Instruction = "Answer the customer in one short sentence.";

    public SmokeAgent() => WithInstructions(Instruction);
}

internal partial class SmokeToolAgent : Agent
{
    public SmokeToolAgent()
    {
        WithInstructions("Answer the customer in one short sentence. Look an order up with a tool before you answer.");

        UseToolset<OrderToolset>();
    }
}

internal partial class SmokeApprovalAgent : Agent
{
    public SmokeApprovalAgent()
    {
        WithInstructions("Refund the order the customer names with the tool, then say so in one short sentence.");

        UseToolset<RefundToolset>();
    }
}

internal partial class SmokeQuestionAgent : Agent
{
    public SmokeQuestionAgent()
    {
        WithInstructions("Before you answer, ask the customer one question with ask_user, then answer in a sentence.");

        UseQuestions();
    }
}

// Over its maximum a conversation is summarized before the next model call
internal partial class SmokeCompactingAgent : Agent
{
    public const int MaxInputTokens = 400;

    public SmokeCompactingAgent()
    {
        WithInstructions(SmokeAgent.Instruction);

        WithRunOptions()
            .WithMaxInputTokens(MaxInputTokens)
            .WithTargetInputTokens(200);
    }
}

internal partial class SmokeCallerAgent : Agent
{
    public SmokeCallerAgent()
    {
        WithInstructions("Ask the order agent about the customer's order, then answer in one short sentence.");

        UseAgent<SmokeOrderAgent>();
    }
}

internal partial class SmokeOrderAgent : Agent
{
    public SmokeOrderAgent()
    {
        WithDescription("Knows the state of every order.");
        WithInstructions(SmokeAgent.Instruction);
    }
}

internal partial class SmokeTriageAgent : Agent
{
    public SmokeTriageAgent()
    {
        WithInstructions("A customer asks about an invoice: hand the conversation to billing at once.");

        UseHandoff<SmokeBillingAgent>();
    }
}

internal partial class SmokeBillingAgent : Agent
{
    public SmokeBillingAgent()
    {
        WithDescription("Answers questions about invoices.");
        WithInstructions(SmokeAgent.Instruction);
    }
}
