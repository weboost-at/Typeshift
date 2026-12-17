#pragma warning disable TYPESHIFT001 // a run under a model policy writes its retries
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Typeshift.Tests.Agents.Support;
using Typeshift.Tests.Approval.Support;
using Typeshift.Tests.Decisions.Support;
using Typeshift.Tests.Hosting.Support;
using Typeshift.Tests.MultiAgent.Support;
using Typeshift.Tests.Telemetry.Support;
using Typeshift.Tests.Testing;
using FluentAssertions;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace Typeshift.Tests.Telemetry;

// D95: the trace writes what the spans of its own runtime's runs hold, so every line here is one of this test's runs.
// The class runs beside no other test, whose listener would record the spans a test here reads the sampling of
[Collection(SpanListeners.Collection)]
public sealed class ConsoleTraceTests : QuestionTestBase
{
    private const string Duration = @"\d+\.\d{2} s";

    private TraceLines Trace { get; } = new();

    protected override void ConfigureServices(IServiceCollection services)
    {
        base.ConfigureServices(services);

        services.AddTypeshift().WithConsoleTrace(Trace);
    }

    [Fact]
    public async Task Given_A_Run_The_Trace_Writes_Its_Start_Each_Call_And_Its_End_In_Order()
    {
        // Arrange
        ChatClient
            .Reply(Call(Data.Tool.CallId, "probe", ("query", Data.Tool.Query)))
            .Reply(Text(Data.Tool.Answer));

        // Act
        await RunAsync();

        // Assert
        Trace.Steps.Select(step => step.Split(',')[0])
            .Should()
            .Equal("run started", $"chat {ProbeAgent.Model}", "tool probe", $"chat {ProbeAgent.Model}", "run ended");
    }

    [Fact]
    public async Task Given_A_Model_Call_Its_Line_Holds_The_Model_The_Duration_And_The_Tokens()
    {
        // Arrange
        var usage = new UsageDetails
        {
            InputTokenCount = Data.Agent.InputTokens,
            OutputTokenCount = Data.Agent.OutputTokens
        };
        ChatClient.Reply(
            Text(Data.Tool.Answer),
            new ChatResponseUpdate(ChatRole.Assistant, [new UsageContent(usage)]));
        var tokens = string.Create(
            CultureInfo.InvariantCulture,
            $"{Data.Agent.InputTokens} in / {Data.Agent.OutputTokens} out tokens");

        // Act
        await RunAsync();

        // Assert
        Trace.Steps[1].Should().MatchRegex($"^chat {ProbeAgent.Model}, {Duration}, {tokens}$");
    }

    [Fact]
    public async Task Given_No_Content_Capture_No_Line_Holds_A_Tools_Arguments_Or_Result()
    {
        // Arrange
        await Host<ProbeAgent>().CaptureMessagesAsync(false, Ct);
        ChatClient
            .Reply(Call(Data.Tool.CallId, "probe", ("query", Data.Tool.Query)))
            .Reply(Text(Data.Tool.Answer));

        // Act
        await RunAsync();

        // Assert
        Trace.Lines.Should().NotContain(line => line.Contains(Data.Tool.Query, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Given_Content_Capture_The_Tool_Line_Holds_Its_Arguments_And_Result()
    {
        // Arrange
        await Host<ProbeAgent>().CaptureMessagesAsync(true, Ct);
        ChatClient
            .Reply(Call(Data.Tool.CallId, "probe", ("query", Data.Tool.Query)))
            .Reply(Text(Data.Tool.Answer));
        var query = Regex.Escape(Data.Tool.Query);

        // Act
        await RunAsync();

        // Assert
        ToolStep("probe").Should().MatchRegex($", arguments .*{query}.*, result .*{query}");
    }

    [Fact]
    public async Task Given_A_Long_Result_The_Tool_Line_Cuts_It()
    {
        // Arrange
        await Host<ProbeAgent>().CaptureMessagesAsync(true, Ct);
        ChatClient
            .Reply(Call(Data.Tool.CallId, "probe", ("query", Data.Telemetry.LongQuery)))
            .Reply(Text(Data.Tool.Answer));

        // Act
        await RunAsync();

        // Assert
        ToolStep("probe").Should().MatchRegex(@", result .{200}\.\.\.$");
    }

    [Fact]
    public async Task Given_A_Tool_That_Throws_Its_Line_Says_It_Failed_With_The_Exception()
    {
        // Arrange
        ChatClient
            .Reply(Call(Data.Tool.CallId, "crash", ("message", Data.Agent.Reason)))
            .Reply(Text(Data.Tool.Answer));
        var failed = Regex.Escape($"failed: {typeof(InvalidOperationException).FullName}: {Data.Agent.Reason}");

        // Act
        await Host<FailingAgent>().RunAsync(Data.Tool.Question, cancellationToken: Ct);

        // Assert
        ToolStep("crash").Should().MatchRegex($"^tool crash, {Duration}, {failed}$");
    }

    [Fact]
    public async Task Given_A_Tool_That_Throws_A_Message_Of_Two_Lines_Every_Line_Is_Tagged()
    {
        // Arrange
        ChatClient
            .Reply(Call(Data.Tool.CallId, "crash", ("message", $"{Data.Agent.Reason}\r\n{Data.Agent.Reason}")))
            .Reply(Text(Data.Tool.Answer));

        // Act
        await Host<FailingAgent>().RunAsync(Data.Tool.Question, cancellationToken: Ct);

        // Assert
        Trace.Lines.Should().OnlyContain(line => TraceLines.IsWhole(line));
    }

    [Fact]
    public async Task Given_A_Run_That_Asks_It_Writes_The_Decision_And_Ends_Waiting()
    {
        // Arrange
        ChatClient.Reply(Call(Data.Tool.CallId, "close_ticket", ("number", Data.Agent.Ticket.Default)));

        // Act
        var response = await Host<GuardedAgent>()
            .WithConversationId(Data.Agent.ConversationId)
            .RunAsync(Data.Tool.Question, cancellationToken: Ct);

        // Assert
        Trace.Steps[^2].Should().Be($"asks approval of close_ticket, decision {response.Decisions.Single().Id}");
        Trace.Steps[^1].Should().MatchRegex($"^run ended waiting for 1 decision, {Duration}$");
    }

    [Fact]
    public async Task Given_An_Answer_The_Continuing_Run_Writes_What_Became_Of_The_Call()
    {
        // Arrange
        ChatClient
            .Reply(Call(Data.Tool.CallId, "close_ticket", ("number", Data.Agent.Ticket.Default)))
            .Reply(Text(Data.Tool.Answer));
        var asked = await Chat.RunAsync(Data.Tool.Question, cancellationToken: Ct);
        var decision = asked.Decisions.OfType<ApprovalDecision>().Single();

        // Act
        await AnswerAsync(decision.Approve());

        // Assert
        Trace.Steps.Should().Contain($"close_ticket approved, decision {decision.Id}");
    }

    [Fact]
    public async Task Given_A_Plan_It_Writes_That_The_Run_Asks_Approval_Of_It()
    {
        // Arrange
        ChatClient.Reply(Call(Data.Tool.CallId, "exit_plan_mode", ("plan", Data.Tool.Answer)));

        // Act
        var response = await Asking.RunAsync(
            Data.Tool.Question,
            settings: new() { Mode = AgentMode.Plan },
            cancellationToken: Ct);

        // Assert
        Trace.Steps[^2].Should().Be($"asks approval of the plan, decision {response.Decisions.Single().Id}");
    }

    [Fact]
    public async Task Given_Questions_It_Writes_That_The_Run_Asks_Them()
    {
        // Arrange
        ChatClient.Reply(Ask(Data.Tool.CallId));

        // Act
        var response = await Asking.RunAsync(Data.Tool.Question, cancellationToken: Ct);

        // Assert
        Trace.Steps[^2].Should().Be($"asks questions, decision {response.Decisions.Single().Id}");
    }

    [Fact]
    public async Task Given_A_Run_That_Fails_Its_End_Line_Names_The_Exception()
    {
        // Arrange
        ChatClient.Reply(new InvalidOperationException(Data.Agent.Reason));
        var failed = Regex.Escape($"{typeof(InvalidOperationException).FullName}: {Data.Agent.Reason}");

        // Act
        await Record.ExceptionAsync(RunAsync);

        // Assert
        Trace.Steps[^1].Should().MatchRegex($"^run failed, {Duration}, {failed}$");
    }

    [Fact]
    public async Task Given_A_Run_That_Fails_With_A_Message_Of_Two_Lines_Every_Line_Is_Tagged()
    {
        // Arrange
        ChatClient.Reply(new InvalidOperationException($"{Data.Agent.Reason}\r\n{Data.Agent.Reason}"));

        // Act
        await Record.ExceptionAsync(RunAsync);

        // Assert
        Trace.Lines.Should().OnlyContain(line => TraceLines.IsWhole(line));
    }

    [Fact]
    public async Task Given_A_Retry_Under_A_Model_Policy_It_Writes_The_Retry_Before_The_End()
    {
        // Arrange
        ChatClient
            .Reply(new HttpRequestException(Data.Agent.Reason, null, HttpStatusCode.ServiceUnavailable))
            .Reply(Text(Data.Tool.Answer));

        // Act
        await Host<ProbeAgent>()
            .WithModelPolicy(ModelPolicy.Handle(ModelFailure.Unavailable).Retry(1))
            .RunAsync(Data.Tool.Question, cancellationToken: Ct);

        // Assert
        Trace.Steps[^2].Should().Be($"retry {ProbeAgent.Model} on {ProbeAgent.ModelProvider} after Unavailable");
    }

    [Fact]
    public async Task Given_A_Fallback_Under_A_Model_Policy_It_Writes_The_Fallback_Before_The_End()
    {
        // Arrange
        ChatClient
            .Reply(new HttpRequestException(Data.Agent.Reason, null, HttpStatusCode.ServiceUnavailable))
            .Reply(Text(Data.Tool.Answer));
        var from = $"{ProbeAgent.Model} on {ProbeAgent.ModelProvider}";
        var to = $"{Data.Agent.Model} on {ProbeAgent.ModelProvider}";

        // Act
        await Host<ProbeAgent>()
            .WithModelPolicy(ModelPolicy.Handle(ModelFailure.Unavailable).FallbackToModel(Data.Agent.Model))
            .RunAsync(Data.Tool.Question, cancellationToken: Ct);

        // Assert
        Trace.Steps[^2].Should().Be($"fallback from {from} to {to} after Unavailable");
    }

    [Fact]
    public async Task Given_A_Sub_Agent_Its_Lines_Are_Indented_Under_The_Callers_Tag()
    {
        // Arrange
        ChatClient
            .Reply(Call(Data.Tool.CallId, "helper_agent", ("input", Data.Agent.FollowUp)))
            .Reply(Text(Data.Tool.Answer));
        HelperClient.Reply(Text(Data.Agent.Reason));

        // Act
        await Host<LeadAgent>().RunAsync(Data.Tool.Question, cancellationToken: Ct);

        // Assert
        var lead = $"[typeshift {TraceLines.TagOf(Trace.Lines[0])}] lead_agent";
        var helper = $"[typeshift {TraceLines.TagOf(Trace.Lines[0])}]   helper_agent";
        Trace.Lines.Select(line => line[..line.IndexOf(':')])
            .Should()
            .Equal(lead, lead, helper, helper, helper, lead, lead, lead);
    }

    [Fact]
    public async Task Given_Two_Runs_At_Once_Each_Line_Is_Whole_And_Names_Its_Run()
    {
        // Arrange
        ChatClient
            .Reply(Call(Data.Tool.CallId, "meet", ("caller", Data.Tool.CallId)))
            .Reply(Call(Data.Tool.SecondCallId, "meet", ("caller", Data.Tool.SecondCallId)))
            .Reply(Text(Data.Tool.Answer))
            .Reply(Text(Data.Tool.Answer));

        // Act
        await Task.WhenAll(
            Host<OptionsAgent>().RunAsync(Data.Tool.Question, cancellationToken: Ct),
            Host<OptionsAgent>().RunAsync(Data.Tool.Question, cancellationToken: Ct));

        // Assert
        Trace.Lines.Should().OnlyContain(line => TraceLines.IsWhole(line));
        Trace.Lines.GroupBy(TraceLines.TagOf).Select(run => run.Count()).Should().Equal(5, 5);
    }

    [Fact]
    public async Task Given_A_Run_Of_Another_Container_It_Writes_Nothing_Here()
    {
        // Arrange
        var client = CreateScriptedClient();
        ChatClient.Reply(Text(Data.Tool.Answer));
        client.Reply(Text(Data.Tool.Answer)).Reply(Text(Data.Tool.Answer));
        await using var traced = TypeshiftRuntime.Create(
            client,
            typeshift => typeshift.WithConsoleTrace(new TraceLines()));
        await using var untraced = TypeshiftRuntime.Create(client);
        await RunAsync();

        // Act
        await traced.CreateHost<ModelOnlyAgent>().RunAsync(Data.Tool.Question, cancellationToken: Ct);
        await untraced.CreateHost<ModelOnlyAgent>().RunAsync(Data.Tool.Question, cancellationToken: Ct);

        // Assert
        Trace.Lines.Should().HaveCount(3);
    }

    [Fact]
    public async Task Given_The_Trace_As_The_Only_Listener_A_Run_Is_Not_Recorded()
    {
        // Arrange
        Activity? call = null;
        var client = CreateScriptedClient();
        client.Reply(Text(Data.Tool.Answer));
        var watched = client.AsBuilder()
            .Use((messages, options, next, ct) =>
            {
                call = Activity.Current;
                return next(messages, options, ct);
            })
            .Build();
        await using var runtime = TypeshiftRuntime.Create(
            watched,
            typeshift => typeshift.WithConsoleTrace(new TraceLines()));

        // Act
        await runtime.CreateHost<ModelOnlyAgent>().RunAsync(Data.Tool.Question, cancellationToken: Ct);

        // Assert
        RunOf(call!).Recorded.Should().BeFalse();
    }

    [Fact]
    public async Task Given_A_Writer_That_Throws_The_Run_Answers_And_The_Trace_Stops()
    {
        // Arrange
        var client = CreateScriptedClient();
        var writer = new FailingWriter();
        client.Reply(Text(Data.Tool.Answer)).Reply(Text(Data.Tool.Answer));
        await using var runtime = TypeshiftRuntime.Create(
            client,
            typeshift => typeshift.WithConsoleTrace(writer));
        await using var host = runtime.CreateHost<ModelOnlyAgent>();
        await host.RunAsync(Data.Tool.Question, cancellationToken: Ct);

        // Act
        var response = await host.RunAsync(Data.Tool.Question, cancellationToken: Ct);

        // Assert
        response.Text.Should().Be(Data.Tool.Answer);
        writer.Writes.Should().Be(1);
    }

    [Fact]
    public async Task Given_A_Writer_That_Throws_Mid_Run_A_Listener_Before_It_Sees_Each_Span_Stop_Once()
    {
        // Arrange
        using var recorded = new RecordedActivities();
        var client = CreateScriptedClient();
        client.Reply(Text(Data.Tool.Answer));
        await using var runtime = TypeshiftRuntime.Create(
            client,
            typeshift => typeshift.WithConsoleTrace(new FailingWriter(takes: 1)));

        // Act
        await runtime.CreateHost<ModelOnlyAgent>()
            .WithConversationId(Data.Agent.ConversationId)
            .RunAsync(Data.Tool.Question, cancellationToken: Ct);

        // Assert
        recorded.Inside(recorded.Run(Data.Agent.ConversationId)).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public async Task Given_A_Second_Call_The_Last_Writer_Gets_The_Lines()
    {
        // Arrange
        var client = CreateScriptedClient();
        var first = new TraceLines();
        var last = new TraceLines();
        client.Reply(Text(Data.Tool.Answer));
        await using var runtime = TypeshiftRuntime.Create(
            client,
            typeshift => typeshift.WithConsoleTrace(first).WithConsoleTrace(last));

        // Act
        await runtime.CreateHost<ModelOnlyAgent>().RunAsync(Data.Tool.Question, cancellationToken: Ct);

        // Assert
        first.Lines.Should().BeEmpty();
        last.Lines.Should().HaveCount(3);
        runtime.Services.GetServices<ConsoleTrace>().Should().ContainSingle();
    }

    protected override ValueTask DisposeCoreAsync()
    {
        Trace.Dispose();
        return ValueTask.CompletedTask;
    }

    private static Activity RunOf(Activity span) =>
        span.GetTagItem("gen_ai.operation.name") is "invoke_agent" ? span : RunOf(span.Parent!);

    private string ToolStep(string tool) => Trace.Steps.Single(step => step.StartsWith($"tool {tool},"));

    private async Task RunAsync() =>
        await Host<ProbeAgent>()
            .WithConversationId(Data.Agent.ConversationId)
            .RunAsync(Data.Tool.Question, cancellationToken: Ct);
}

#pragma warning restore TYPESHIFT001
