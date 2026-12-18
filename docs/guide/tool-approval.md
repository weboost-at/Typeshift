---
title: Approval and modes
description: Make a tool wait for your app's approval, let rules decide the calls you're sure about, pick a mode and let the model ask the user.
---

# Approval and modes

Some tools shouldn't run unasked, such as one that closes a ticket. Mark them, and a run that calls one stops with a
decision your app approves or rejects. Rules, standing approvals and the run's mode decide which calls need asking at
all.

## Approve tool calls

### Requiring approval

`RequiresApproval()` makes every call of a tool wait for your app:

<!-- snippet: approval-tool -->
<a id='snippet-approval-tool'></a>
```cs
AddTool(CloseTicketAsync)
    .RequiresApproval();
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Tickets/TicketToolset.cs#L24-L27' title='Snippet source file'>snippet source</a> | <a href='#snippet-approval-tool' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

For a tool you can't change, such as one from a package, mark it on the agent's use instead. It then needs approval in
that agent only:

<!-- snippet: use-requires-approval -->
<a id='snippet-use-requires-approval'></a>
```cs
UseToolset<TicketEscalationToolset>()
    .RequiresApproval(t => t.EscalateTicket);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Agents/ReviewDeskAgent.cs#L16-L19' title='Snippet source file'>snippet source</a> | <a href='#snippet-use-requires-approval' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`UseMcpServer(...).RequiresApproval()` does the same for an [MCP server's](./toolsets.md#mcp-servers) tools. A
[context tool](./middleware.md#context-tools) needs approval when you wrap it in `ApprovalRequiredAIFunction`.

### When a call needs approval

The run ends without making the call, and the response's `Decisions` lists what waits for your app:

<!-- snippet: approval-run -->
<a id='snippet-approval-run'></a>
```cs
var chat = support.WithConversationId(8);
var answer = await chat.RunAsync("Close ticket 1234.");

var approvals = answer.Decisions.OfType<ApprovalDecision>().ToList();

foreach (var approval in approvals)
    Console.WriteLine($"Approve {approval.Tool}({approval.Arguments})?");
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Approval.cs#L16-L24' title='Snippet source file'>snippet source</a> | <a href='#snippet-approval-run' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Decisions are stored with the conversation, so the host needs a conversation id. Without one, a run whose agent offers
such tools throws `DecisionUnavailableException` before it calls the model, unless an approval rule is registered or
the run is in auto mode. Give the host an id, or
[keep every conversation](./conversations.md#keeping-every-conversation).

- A decision is an `ApprovalDecision`, a `PlanDecision` ([plan mode](#plan-mode)) or a `QuestionDecision`
  ([asking the user](#asking-the-user)). You answer all three the same way.
- Other tool calls of the same model response wait too, and run once every decision is answered.
- A streaming run carries its decisions in its last update, `update.Decisions`.
- `GetDecisionsAsync()` loads the open decisions without a run, for a page that was reloaded.

### Approving or rejecting

Each decision builds its answer with `Approve()` or `Reject(reason)`. Pass the answers to `AnswerAsync`, on a host with
the same conversation id:

<!-- snippet: approval-resume -->
<a id='snippet-approval-resume'></a>
```cs
var resumed = await chat.AnswerAsync([.. approvals.Select(approval => approval.Approve())]);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Approval.cs#L26-L28' title='Snippet source file'>snippet source</a> | <a href='#snippet-approval-resume' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Approved calls run, a rejected one reaches the model with your reason, and the run goes on. `AnswerStreamingAsync`
streams the rest instead.

- An answer names its decision by id only, so the call that runs is always the stored one, with the arguments your
  app showed ([Answer a decision](./chat-endpoint.md#answer-a-decision) has the JSON).
- You can answer one at a time. While decisions are open, `AnswerAsync` records the answer, calls no model and returns
  the rest.
- Answer with the settings id the asking run had, since the conversation doesn't keep it.
- `RecordAnswersAsync(answers)` records answers without a run, from a webhook for example, and
  [`ResumeAsync()`](./conversations.md#resuming) carries them out later.

## Decide calls without asking

Two things answer a call before your app is asked: an approval that stands for the conversation, and a rule.

### Approving for the conversation

`ApproveForConversation()` approves the call and every later call of the same tool in the conversation, across runs
and restarts:

<!-- snippet: approval-for-conversation -->
<a id='snippet-approval-for-conversation'></a>
```cs
var again = await chat.RunAsync("Close ticket 1234 again.");
var asked = again.Decisions.OfType<ApprovalDecision>().Single();

await chat.AnswerAsync([asked.ApproveForConversation()]);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Approval.cs#L46-L51' title='Snippet source file'>snippet source</a> | <a href='#snippet-approval-for-conversation' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`GetDecisionsAsync()` lists them in `Standing`, and `RevokeStandingApprovalAsync("close_ticket")` withdraws one.

- It matches the tool by name, whatever the arguments. An MCP server's tool is matched with its server, so revoke it
  with both: `RevokeStandingApprovalAsync("deploy", "deploy-server")`.
- It holds for every agent of the conversation, including handoffs and their sub-agents.
- A rule that rejects the call still wins.

::: danger A standing approval covers calls nobody sees
Approving `run_command` for the conversation approves every later command, whatever it runs. Offer it only for tools
whose every call you'd approve, and show your user what stands, with a way to revoke it.
:::

### Approval rules

A rule decides a call before your app is asked. Register it on the chain, and it's resolved from the run's services:

<!-- snippet: approval-rule-registration -->
<a id='snippet-approval-rule-registration'></a>
```cs
services.AddTypeshift()
    .WithApprovalRule<ShellGuard>();
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Registration.cs#L81-L84' title='Snippet source file'>snippet source</a> | <a href='#snippet-approval-rule-registration' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

This one only lets a few whole commands run in [auto mode](#auto-mode), and leaves everything else to your app:

<!-- snippet: approval-rule -->
<a id='snippet-approval-rule'></a>
```cs
internal sealed class ShellGuard : IToolApprovalRule
{
    // Whole commands: one that only starts with or contains one of them is another command
    private static readonly string[] Allowed = ["dotnet build", "dotnet test", "git status", "git diff"];

    // In auto mode nobody is asked, so a command the rule cannot name is rejected; elsewhere your app decides.
    // A provider sends each argument as a JsonElement, whose ToString() is the string itself
    public ValueTask<RuleVerdict> DecideAsync(
        FunctionCallContent call,
        AgentRun run,
        CancellationToken cancellationToken) =>
        ValueTask.FromResult(call is { Name: WorkspaceToolset.ToolNames.RunCommand, Arguments: { } arguments }
            && run.Mode == AgentMode.Auto
            && !(arguments.TryGetValue("command", out var value)
                && value?.ToString() is { } command
                && Allowed.Contains(command))
                ? RuleVerdict.Reject($"In auto mode only these commands run: {string.Join(", ", Allowed)}.")
                : RuleVerdict.Abstain);
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Hosting/ShellGuard.cs#L6-L26' title='Snippet source file'>snippet source</a> | <a href='#snippet-approval-rule' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

| Verdict | Means |
|---|---|
| `RuleVerdict.Reject(reason)` | Rejected in every mode, and the model gets the reason. Wins over every approval. |
| `RuleVerdict.Approve` | Runs, unless another rule rejects it. |
| `RuleVerdict.Abstain` | Other rules, a standing approval or the [mode](#the-three-modes) decide. |

- A rule sees only calls of tools that require approval. Guard the others with
  [tool middleware](./middleware.md#wrap-every-tool-call).
- Name tools by their generated constant, such as `WorkspaceToolset.ToolNames.RunCommand`. A renamed tool then breaks
  the build instead of silently slipping past the rule.
- Compare whole commands with the ones you allow. A list of forbidden words is no guard: `rm -r -f /` passes a check
  for `rm -rf`.

## Switch to plan or auto mode

### The three modes

Every run is in one of three modes:

| Mode | The model is offered | Tools that require approval |
|---|---|---|
| `Default` | Every tool. | Ask your app, unless a rule or a standing approval decides. |
| `Plan` | Tools marked `ReadOnly()`, sub-agents and `exit_plan_mode`. No handoffs. | Ask, as in `Default`, if they're also `ReadOnly()`. |
| `Auto` | Every tool. | Run without asking, unless a rule rejects the call. |

### Setting the mode

`WithMode(mode)` in the agent's `WithRunOptions()` sets the mode its runs start in, `Default` unless set. With
`Configurable(r => r.Mode)`, a run's settings can pick another:

<!-- snippet: switch-mode -->
<a id='snippet-switch-mode'></a>
```cs
var plan = new TriageAgent.Settings { Mode = AgentMode.Plan };
var chat = triage.WithConversationId(conversationId);

var planned = await chat.RunAsync("Sort out ticket 1234.", settings: plan);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Modes.cs#L15-L20' title='Snippet source file'>snippet source</a> | <a href='#snippet-switch-mode' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`SetModeAsync(mode)` switches a conversation without a run, and needs no configurable mode:

<!-- snippet: set-mode -->
<a id='snippet-set-mode'></a>
```cs
await chat.SetModeAsync(AgentMode.Default);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Modes.cs#L35-L37' title='Snippet source file'>snippet source</a> | <a href='#snippet-set-mode' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Once settings, an approved plan or `SetModeAsync` names a mode, the conversation keeps it for every later run, whichever
agent answers, until one of them names another. `GetDecisionsAsync()` returns it as `Mode`, and your store has to
[keep decisions](./implementing-a-store.md#keep-decisions).

::: danger A configurable mode lets settings turn approval off
With `Configurable(r => r.Mode)`, settings a customer stores or a page posts can say `Auto`, and tools that require
approval run unasked ([TSH037](./diagnostics.md#tsh037)). Pass a mode only in settings your own code builds, or use
`SetModeAsync`.
:::

### Plan mode

In plan mode the model researches with read-only tools and proposes a plan, and nothing changes until your app approves
it. The model calls `exit_plan_mode(plan)`, which ends the run with a `PlanDecision`:

<!-- snippet: plan-mode -->
<a id='snippet-plan-mode'></a>
```cs
var proposal = planned.Decisions.OfType<PlanDecision>().Single();

Console.WriteLine(proposal.Plan);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Modes.cs#L22-L26' title='Snippet source file'>snippet source</a> | <a href='#snippet-plan-mode' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Approve it with the mode the work goes on in, `Default` or `Auto`:

<!-- snippet: approve-plan -->
<a id='snippet-approve-plan'></a>
```cs
await chat.AnswerAsync([proposal.Approve(AgentMode.Auto)]);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Modes.cs#L28-L30' title='Snippet source file'>snippet source</a> | <a href='#snippet-approve-plan' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- `Reject(reason)` sends the model back to planning with your feedback.
- After `Approve(AgentMode.Auto)` the conversation stays in auto mode. Switch it back with
  `SetModeAsync(AgentMode.Default)` once the plan is done.
- Plan mode hides every tool without `ReadOnly()`, so mark each tool that only reads. A tool of no toolset, such as a
  provider's web search, gets the mark from `WithReadOnlyTools(...)`:

<!-- snippet: read-only-tools -->
<a id='snippet-read-only-tools'></a>
```cs
WithChatOptions()
    .WithProvider("openai")
    .WithModel("gpt-5-mini")
    .WithReadOnlyTools(new HostedWebSearchTool());
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Agents/TroubleshootingAgent.cs#L12-L17' title='Snippet source file'>snippet source</a> | <a href='#snippet-read-only-tools' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

### Auto mode

In auto mode, tools that require approval run without asking, and only a rule that rejects stops them. Guard auto mode
with rules that name what may run, as `ShellGuard` above does.

## Let the model ask the user {#asking-the-user}

`UseQuestions()` gives the agent the built-in `ask_user` tool, so the model can ask instead of guessing:

<!-- snippet: use-questions -->
<a id='snippet-use-questions'></a>
```cs
UseQuestions();
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Agents/SupportAgent.cs#L44-L46' title='Snippet source file'>snippet source</a> | <a href='#snippet-use-questions' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A call ends the run with a `QuestionDecision` of one to four questions. Each has a `Header`, a `Text`, two to four
`Options` and `MultiSelect`:

<!-- snippet: question-run -->
<a id='snippet-question-run'></a>
```cs
var chat = support.WithConversationId(34);
var response = await chat.RunAsync("Open a ticket for my dishwasher.");

var asked = response.Decisions.OfType<QuestionDecision>().Single();

foreach (var question in asked.Questions)
{
    var options = string.Join(", ", question.Options.Select(option => option.Label));
    Console.WriteLine($"{question.Header}: {question.Text} ({options})");
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Questions.cs#L14-L25' title='Snippet source file'>snippet source</a> | <a href='#snippet-question-run' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Answer with one string per question, in order. A string equal to an option's label picks it, and anything else is the
user's own words:

<!-- snippet: question-answer -->
<a id='snippet-question-answer'></a>
```cs
var resumed = await chat.AnswerAsync([asked.Answer("It leaks", "Since the last service, two weeks ago.")]);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Questions.cs#L30-L32' title='Snippet source file'>snippet source</a> | <a href='#snippet-question-answer' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- `new QuestionAnswer(["Today", "This week"], "Mostly evenings.")` picks several options and adds words.
- `Reject(reason)` declines the questions, and the model goes on without the answers.
- Rules and standing approvals never answer a question, and auto mode still asks.
- Sub-agents aren't offered `ask_user` ([TSH034](./diagnostics.md#tsh034)). Plan mode offers it, so the model can
  clear up the task before it plans.

## When a decision closes

A decision closes when your app answers it, when the conversation goes on with a new message or steering input, or
when your app calls `CancelDecisionsAsync()`. The calls of an expired or cancelled decision never run.

Answering a closed decision throws `DecisionClosedException` and records nothing. Its `Decisions` says why each one
closed:

| `DecisionClosedReason` | Means |
|---|---|
| `Answered` | Another answer stands, or the answers ran already: a second tab, or a retried post. |
| `Expired` | The user sent a new message or steering input first. |
| `Cancelled` | Your app called `CancelDecisionsAsync()`. |
| `Unknown` | The conversation holds no such decision. |

## Related

- [Conversations](./conversations.md): where decisions, standing approvals and the mode are stored.
- [Chat endpoints](./chat-endpoint.md): loading and answering decisions over HTTP.
- [Sub-agents and handoffs](./multi-agent.md): approval across agents.
- [Middleware and context](./middleware.md): guarding tools that need no approval.
