namespace Typeshift.Tools.Performance.Agents;

internal partial class PlainAgent : Agent
{
    public const string Instruction = "Answer the customer's question in one short sentence.";

    public PlainAgent()
    {
        WithInstructions(Instruction);

        WithChatOptions()
            .WithModel("loopback");
    }
}
