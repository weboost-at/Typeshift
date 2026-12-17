using Typeshift.Tools.Performance.Agents;
using Typeshift.Tools.Performance.Loopback;
using Typeshift.Tools.Performance.Toolsets;

namespace Typeshift.Tools.Performance.Smoke;

// tool-call, approval and question: two requests each, the second of which carries what the first one asked for
internal static class ToolChecks
{
    private const string Questions =
        """
        {"questions":[{"question":"Which kind of problem is it?","header":"Problem","options":[
          {"label":"Leak","description":"Water on the floor."},
          {"label":"Noise","description":"A loud machine."}]}]}
        """;

    public static IReadOnlyList<SmokeCheck> All { get; } =
    [
        new("tool-call", 2, 1_000, SmokeCheck.OneWordOutput, true, ToolCallAsync),
        new("approval", 2, 700, SmokeCheck.OneWordOutput, true, ApprovalAsync),
        new("question", 2, 2_200, SmokeCheck.OneWordOutput, true, QuestionAsync)
    ];

    private static async Task<SmokeOutcome> ToolCallAsync(SmokeRun run)
    {
        const string Tool = OrderToolset.ToolNames.GetOrderStatus;
        run.Env.Script(
            LoopbackReply.ToolCall(Tool, ScenarioArguments),
            LoopbackReply.Answer("Order A-1001 has shipped."));

        var host = run.Env.Fresh<SmokeToolAgent>();
        var response = await host.RunAsync(
            run.Prompt(
                "Where is order A-1001? Look it up first.",
                $"Call the {Tool} tool with orderId A-1001 now, then answer in one sentence."),
            run.Ct);

        var entries = await host.LoadConversationAsync(run.Ct);
        if (!entries.Called(Tool)) return SmokeOutcome.Inconclusive($"the model did not call {Tool}");

        var findings = new Findings();
        findings.Require(entries.Results(Tool) == 1, "the entries hold the call and its result");
        findings.Expect(run.Scope.Of("chat").Count == 2, "two model calls");
        findings.Require(run.Scope.Of("execute_tool").Count == 1, "one execute_tool span");
        findings.Require(response.Text.Length > 0, "the answer arrived after the result");

        return findings.ToOutcome();
    }

    private static async Task<SmokeOutcome> ApprovalAsync(SmokeRun run)
    {
        const string Tool = RefundToolset.ToolNames.RefundOrder;
        run.Env.Script(
            LoopbackReply.ToolCall(Tool, ScenarioArguments),
            LoopbackReply.Answer("Order A-1001 is refunded."));

        var host = run.Env.Fresh<SmokeApprovalAgent>();
        var first = await host.RunAsync(
            run.Prompt("Refund order A-1001.", $"Call the {Tool} tool with orderId A-1001 now."),
            run.Ct);

        var decisions = first.Decisions.OfType<ApprovalDecision>().ToList();
        if (decisions is not [var decision])
            return SmokeOutcome.Inconclusive($"the model called {Tool} {decisions.Count} times, not once");

        var findings = new Findings();
        findings.Require(decision.Tool == Tool, "the run ended with a decision for the tool");
        findings.Require(
            (await host.GetDecisionsAsync(run.Ct)).Open.Count == 1,
            "the store holds the one open decision");
        findings.Require(run.Scope.Events("typeshift.decision.asked").Count == 1, "one decision.asked event");

        var answered = await host.AnswerAsync([decision.Approve()], run.Ct);

        findings.Require((await host.LoadConversationAsync(run.Ct)).Results(Tool) == 1, "the tool ran once");
        findings.Require(answered.Text.Length > 0 && answered.Decisions.Count == 0, "the run answered");
        findings.Require(
            run.Scope.Events("typeshift.decision.settled").Any(each =>
                each.Tags.GetValueOrDefault("typeshift.decision.outcome") == "approved"),
            "a decision.settled event with the outcome approved");

        return findings.ToOutcome();
    }

    private static async Task<SmokeOutcome> QuestionAsync(SmokeRun run)
    {
        run.Env.Script(
            LoopbackReply.ToolCall("ask_user", Questions),
            LoopbackReply.Answer("Thanks, I will note the leak."));

        var host = run.Env.Fresh<SmokeQuestionAgent>();
        var first = await host.RunAsync(
            run.Prompt(
                "My dishwasher is broken. Ask me what is wrong before you answer.",
                "Call ask_user now with one question about what is wrong with my dishwasher, with two options."),
            run.Ct);

        var questions = first.Decisions.OfType<QuestionDecision>().ToList();
        if (questions is not [var asked])
            return SmokeOutcome.Inconclusive($"the model called ask_user {questions.Count} times, not once");

        var findings = new Findings();
        findings.Require(asked.Questions.Count > 0, "the run ended with a QuestionDecision");

        var answered = await host.AnswerAsync(
            [asked.Answer([.. asked.Questions.Select(question => new QuestionAnswer([question.Options[0].Label]))])],
            run.Ct);

        findings.Require(answered.Text.Length > 0 && answered.Decisions.Count == 0, "answering it completed the run");
        findings.Require(
            run.Scope.Events("typeshift.decision.settled").Any(each =>
                each.Tags.GetValueOrDefault("typeshift.decision.outcome") == "answered"),
            "a decision.settled event with the outcome answered");

        return findings.ToOutcome();
    }

    private const string ScenarioArguments = """{"orderId":"A-1001"}""";
}
