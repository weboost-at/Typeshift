using Microsoft.Extensions.AI;

namespace Typeshift;

/// <summary>
/// Carries a decision a run waits for, in the run's response or in its last streaming update. It exists in memory
/// only: it is never stored with the conversation and never sent to a provider. Read the decisions with
/// <c>response.Decisions</c>. To write a whole response as JSON, add this content to your options with
/// <c>AddTypeshiftContentTypes()</c>, since Microsoft.Extensions.AI's own options do not know it.
/// </summary>
// D81: derived from the general request for input, so a consumer of Microsoft.Extensions.AI's types sees that the
// run waits; its RequestId is the decision's id
public sealed class DecisionRequestContent : InputRequestContent
{
    // D94: the name the content is written under, a wire contract from the first beta on
    internal const string TypeDiscriminator = "decisionRequest";

    /// <summary>
    /// Wraps a decision.
    /// </summary>
    /// <param name="decision">The decision.</param>
    public DecisionRequestContent(Decision decision)
        : base(decision.Id) =>
        Decision = decision;

    /// <summary>
    /// The decision the run waits for.
    /// </summary>
    public Decision Decision { get; }

    /// <summary>
    /// The id of the model's call the decision waits for, as the call's <see cref="FunctionCallContent"/> carries it
    /// in the same response: the tool call, <c>exit_plan_mode</c> for a plan or <c>ask_user</c> for questions. A UI
    /// uses it to show the prompt beside the call, as AG-UI's <c>toolCallId</c> does. Answer by the decision's id,
    /// never by this one. Null for a content your app made.
    /// </summary>
    public string? CallId { get; init; }
}
