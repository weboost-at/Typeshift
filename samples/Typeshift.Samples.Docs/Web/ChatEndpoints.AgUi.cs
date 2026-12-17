using System.Text.Json;
using System.Text.Json.Nodes;
using AGUI.Abstractions;
using AGUI.Server;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.AI;
using Typeshift.Samples.Agents;
using Typeshift.Samples.Hosting;

namespace Typeshift.Samples.Web;

internal static partial class ChatEndpoints
{
    // begin-snippet: ag-ui-options
    // AG-UI's types first, then Microsoft.Extensions.AI's and the content that carries a decision
    internal static readonly JsonSerializerOptions AgUiJson = CreateAgUiJson();

    private static readonly AGUIStreamOptions AgUiStream = new AGUIStreamOptions().MapInterrupt(Interrupt);

    private static JsonSerializerOptions CreateAgUiJson()
    {
        var json = new JsonSerializerOptions(AIJsonUtilities.DefaultOptions) { WriteIndented = false };
        json.TypeInfoResolverChain.Insert(0, AGUIJsonUtilities.DefaultTypeInfoResolver);
        json.AddTypeshiftContentTypes();
        json.MakeReadOnly();
        return json;
    }

    private static readonly JsonElement ApprovalSchema = JsonElement.Parse(
        """{"type":"object","properties":{"approved":{"type":"boolean"}},"required":["approved"]}""");

    private static readonly JsonElement AnswersSchema = JsonElement.Parse(
        """
        {"type":"object","properties":{"answers":{"type":"array","items":{"type":"object","properties":
        {"selected":{"type":"array","items":{"type":"string"}},"text":{"type":"string"}}}}},"required":["answers"]}
        """);

    // An approval or a plan ends the run as AG-UI's own tool approval, bound to the model's call, and questions as
    // an input request. The id is the decision's, and the decision's JSON is the metadata. A decision without a
    // call, content the app made, is a plain interrupt
    private static AGUIInterrupt? Interrupt(AIContent content)
    {
        if (content is not DecisionRequestContent { Decision: var decision, CallId: var callId })
            return null;

        if (callId is null)
            return new AGUIInterrupt
            {
                Id = decision.Id,
                Reason = "decision",
                Metadata = JsonSerializer.SerializeToElement(decision, AgUiJson)
            };

        var (reason, message, schema) = decision switch
        {
            ApprovalDecision approval => (
                "tool_call",
                $"Approval required for tool call: {approval.Tool}",
                ApprovalSchema),
            PlanDecision => ("tool_call", "Approval required for the plan", ApprovalSchema),
            QuestionDecision questions => (
                "input_required",
                string.Join('\n', questions.Questions.Select(question => question.Text)),
                AnswersSchema),
            _ => ("input_required", decision.Id, AnswersSchema)
        };

        return new AGUIInterrupt
        {
            Id = decision.Id,
            Reason = reason,
            ToolCallId = callId,
            Message = message,
            ResponseSchema = schema,
            Metadata = JsonSerializer.SerializeToElement(decision, AgUiJson)
        };
    }
    // end-snippet

    private static void MapAgUi(RouteGroupBuilder chat)
    {
        // begin-snippet: ag-ui-endpoint
        chat.MapPost("/ag-ui", async Task<IResult> (
            int chatId,
            HttpRequest request,
            AgentHost<SupportAgent> support,
            ICurrentCustomer customer,
            CancellationToken ct) =>
        {
            var input = (await request.ReadFromJsonAsync<RunAgentInput>(AgUiJson, ct))!;
            var context = input.ToChatRequestContext(AgUiJson, AgUiStream);
            var host = support.WithSettingsId(customer.Id).WithConversationId(chatId);

            // The conversation holds the chat, so a run takes the user's last message or the answers to interrupts
            var updates = input.Resume is { Count: > 0 } resume
                ? host.AnswerStreamingAsync([.. resume.Select(Answer)], ct)
                : host.RunStreamingAsync(context.Messages[^1], ct);

            try
            {
                var events = (await StartedAsync(updates, ct))
                    .AsAGUIEventStreamAsync(context, ct)
                    .Select(@event => JsonSerializer.Serialize(@event, AgUiJson));

                return TypedResults.ServerSentEvents(events);
            }
            catch (DecisionClosedException)
            {
                // Answered already, in another tab or by a retry: the UI drops the interrupt
                return TypedResults.Conflict();
            }
        });
        // end-snippet
    }

    // begin-snippet: ag-ui-answer
    // A resolved interrupt's payload is the answer endpoint's body without the decision's id: {"approved":true}
    private static DecisionAnswer Answer(AGUIResume resume)
    {
        if (resume is not { Status: ResumeStatus.Resolved, Payload: { } payload })
            return DecisionAnswer.Reject(resume.InterruptId);

        var body = JsonObject.Create(payload)!;
        body["decisionId"] = resume.InterruptId;
        return body.Deserialize<DecisionAnswer>(AgUiJson)!;
    }
    // end-snippet
}
