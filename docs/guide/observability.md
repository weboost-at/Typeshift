---
title: Observability
description: The OpenTelemetry spans, events and metrics every run records, the events Typeshift logs, and a trace of each run in the console.
---

# Observability

Every run records OpenTelemetry spans and metrics, following the
[semantic conventions for generative AI](https://github.com/open-telemetry/semantic-conventions-genai). There's
nothing to switch on: you listen to the `Typeshift` source and meter, and each run, model call and tool call shows up
as a span.

## Trace runs in the console {#runs-in-the-console}

While you develop, `WithConsoleTrace()` writes each run's steps to the console, without any OpenTelemetry setup:

<!-- snippet: console-trace -->
<a id='snippet-console-trace'></a>
```cs
await using var runtime = TypeshiftRuntime.Create(client, typeshift => typeshift.WithConsoleTrace());
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Observability.cs#L58-L60' title='Snippet source file'>snippet source</a> | <a href='#snippet-console-trace' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

```text
[typeshift 3fa2c1] support_agent: run started, gpt-4o-mini on openai, conversation 42
[typeshift 3fa2c1] support_agent: chat gpt-4o-mini, 1.24 s, 812 in / 64 out tokens
[typeshift 3fa2c1]   billing_agent: run started, gpt-4o-mini
[typeshift 3fa2c1]   billing_agent: chat gpt-4o-mini, 0.61 s, 402 in / 30 out tokens
[typeshift 3fa2c1]   billing_agent: run ended, 0.70 s, 402 in / 30 out tokens
[typeshift 3fa2c1] support_agent: tool billing_agent, 0.71 s
[typeshift 3fa2c1] support_agent: chat gpt-4o-mini, 0.90 s, 1310 in / 41 out tokens
[typeshift 3fa2c1] support_agent: asks approval of close_ticket, decision 0196f2a1c3d84e5f9a0b
[typeshift 3fa2c1] support_agent: run ended waiting for 1 decision, 2.95 s, 2122 in / 105 out tokens
```

- Each line starts with its run's tag, so concurrent runs stay apart. Sub-agents share their caller's tag, indented.
- Tool arguments and results appear only with [message content](#message-content) on.
- `WithConsoleTrace(Console.Error)` keeps standard output free. Any `TextWriter` works.
- The wording may change in any release, so don't parse it. Leave the trace out of production builds.

## Send traces and metrics to OpenTelemetry {#listening}

<!-- snippet: open-telemetry -->
<a id='snippet-open-telemetry'></a>
```cs
services.AddOpenTelemetry()
    .WithTracing(tracing => tracing.AddSource("Typeshift"))
    .WithMetrics(metrics => metrics.AddMeter("Typeshift"));
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Registration.cs#L89-L93' title='Snippet source file'>snippet source</a> | <a href='#snippet-open-telemetry' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

### See a run locally

The standalone [Aspire dashboard](https://aspire.dev/dashboard/standalone/) shows spans, metrics and logs in the
browser, including each model call as a conversation. Start it with Docker and read its log for the sign-in link:

```bash
docker run --rm -d -p 18888:18888 -p 4317:18889 --name aspire-dashboard mcr.microsoft.com/aspire/dashboard:latest
docker logs aspire-dashboard
```

Add the `OpenTelemetry.Exporter.OpenTelemetryProtocol` package and export to it:

<!-- snippet: otlp-export -->
<a id='snippet-otlp-export'></a>
```cs
services.AddOpenTelemetry()
    .WithTracing(tracing => tracing.AddSource("Typeshift"))
    .WithMetrics(metrics => metrics.AddMeter("Typeshift"))
    .WithLogging()
    .UseOtlpExporter();
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Observability.cs#L81-L87' title='Snippet source file'>snippet source</a> | <a href='#snippet-otlp-export' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`UseOtlpExporter()` sends to `http://localhost:4317` unless `OTEL_EXPORTER_OTLP_ENDPOINT` says otherwise. Set
`OTEL_SERVICE_NAME` to name your app in the dashboard, and turn on [message content](#message-content) to see what the
model was sent. The dashboard keeps everything in memory, so it's for your machine only.

## What each run records

Every run, model call and tool call is a span, and retries, fallbacks and decisions are events on the run's span.

### Spans

| Span | One per | Key attributes |
|---|---|---|
| `invoke_agent {agent}` | Run | `gen_ai.agent.name`, `gen_ai.request.model`, `typeshift.provider`, `gen_ai.conversation.id`, `gen_ai.usage.input_tokens`, `gen_ai.usage.output_tokens`, `typeshift.decisions.asked`, `error.type` |
| `chat {model}` | Attempt of a model call, compaction summaries included | `gen_ai.provider.name`, `server.address`, `server.port`, the call's token usage |
| `execute_tool {tool}` | Tool call | `gen_ai.tool.name`, `gen_ai.tool.call.id`, `error.type` |

- `chat` and `execute_tool` are children of the run's span. The run's span is a child of whatever span is current
  where your app starts the run, so a run in a web request lands in that request's trace.
- A [handoff](./multi-agent.md) shows as a nested `invoke_agent` span of the agent handed to.
- The run's token usage includes its sub-agents and compaction summaries.
- `typeshift.provider` is the provider key, enum name or provider document's `Name` the run used. A run on the
  client registered for every agent has none.
- A tool that throws marks its `execute_tool` span as an error, with the message as status. A failed save or a
  failed summary is recorded on the run's span.

### Retries and fallbacks

When the [model policy](./models.md#the-model-policy) handles a failed model call, the run doesn't fail. Each retry
or fallback becomes an event on the run's span instead:

| Event | Attributes |
|---|---|
| `typeshift.model.retry` | `typeshift.model.failure`, `error.type`, `typeshift.model.retries` |
| `typeshift.model.fallback` | `typeshift.model.failure`, `error.type`, `typeshift.model.from.provider`, `typeshift.model.from.model`, `typeshift.model.to.provider`, `typeshift.model.to.model` |

The runs still answer, so alert on fallbacks if a provider that's down should page someone.

### Decisions

A run that ends waiting for your app isn't an error. What it asks, and how each call ends up, are events on the run's
span ([Approval and modes](./tool-approval.md)):

| Event | Added by | Attributes |
|---|---|---|
| `typeshift.decision.asked` | The run that asks | `gen_ai.tool.name`, `gen_ai.tool.call.id`, `typeshift.decision.id`, `typeshift.decision.kind` (`approval`, `plan`, `question`) |
| `typeshift.decision.settled` | The run that carries out the answers | The same, plus `typeshift.decision.outcome` |

The outcome is `approved`, `rejected`, `answered`, `declined`, `run` (needed no decision, ran with the answers),
`expired` (new input passed it by), `cancelled` or `unknown`. Alert on `unknown`: a run stopped while carrying out the
call, so nobody knows whether it took effect.

## Metrics

The meter records one measurement per model call, not per run:

| Instrument | Unit | Recorded for |
|---|---|---|
| `gen_ai.client.operation.duration` | `s` | Every model call |
| `gen_ai.client.token.usage` | `{token}` | Every call that reports usage, tagged `gen_ai.token.type` `input` or `output` |
| `gen_ai.client.operation.time_to_first_chunk` | `s` | Every streamed call |
| `gen_ai.client.operation.time_per_output_chunk` | `s` | Every streamed call |

Each measurement carries `gen_ai.operation.name`, `gen_ai.request.model`, `gen_ai.response.model` and the backend's
`gen_ai.provider.name`, `server.address` and `server.port`. The names come from Microsoft.Extensions.AI and follow
conventions that are still in development, so a later version may rename them.

## Logs

Typeshift logs to your container's `ILoggerFactory` under the category `Typeshift`. A runtime from
`TypeshiftRuntime.Create` logs nothing until you add logging to the chain's `Services`
([Dependency injection](./dependency-injection.md)).

Ids and names stay the same across versions, so filter and alert on those rather than on the message text:

| Id | Name | Level | Logged when |
|---|---|---|---|
| 1 | `NoStore` | Warning | No store is registered; logged once at the first save. |
| 2 | `StepNotStored` | Error | The store failed to append a step of a conversation. |
| 3 | `DecisionsNotClosed` | Error | The store failed to save that decisions were carried out. |
| 4 | `ContentNotStored` | Warning | A step was stored without content Microsoft.Extensions.AI can't write. |
| 5 | `ContentNotRead` | Warning | A loaded conversation holds content this version can't read. |
| 6 | `BackgroundAgentFailed` | Error | A [background sub-agent](./multi-agent.md#in-the-background) failed. |
| 7 | `SummaryFailed` | Warning | A compaction summary call failed ([The summary model](./models.md#the-summary-model)). |
| 8 | `CallWithoutVerdict` | Error | A call that needs approval reached the tool loop without one, usually a client with its own tool loop. |
| 9 | `UpdatesDropped` | Warning | A watcher of [live updates](./conversations.md#live-updates) fell behind. |
| 10 | `RunResolved` | Debug | A run got its client: agent, model, provider and the settings layers that applied. |
| 11 | `Compacted` | Debug | [Compaction](./conversations.md#compaction) shrank a model call. |
| 12 | `RuleDecided` | Debug | An [approval rule](./tool-approval.md#approval-rules) approved or rejected a call. |
| 13 | `FileStoreWaiting` | Debug | The file store waits for another save's lock file. |
| 14 | `FileStoreFolder` | Information | The file store saved for the first time, naming its folder. |
| 15 | `HandedOff` | Debug | An agent handed its conversation off. |
| 16 | `SteeringNotStored` | Error | A run middleware threw on steering input left at the end of a run. |
| 17 | `UnknownModelFailure` | Warning | A model call failed with an exception the model policy can't classify. |

The `Debug` events explain why a run picked a model or ran a tool without asking. Turn them on in
`appsettings.json`:

```json
{
  "Logging": {
    "LogLevel": {
      "Typeshift": "Debug"
    }
  }
}
```

A tool's exception is logged by Microsoft.Extensions.AI's tool loop, under
`Microsoft.Extensions.AI.FunctionInvokingChatClient` ([When a tool fails](./toolsets.md#when-a-tool-fails)).

## Capture message content {#message-content}

Spans leave out messages, tool arguments and tool results unless you set this before your app starts:

```bash
export OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT=true
```

`chat` spans then carry their messages, `execute_tool` spans carry `gen_ai.tool.call.arguments` and
`gen_ai.tool.call.result`, and decision events carry the call's arguments and what the model reads in the tool's
place, such as a rejection's reason. Exception messages go into span statuses either way.

::: warning Captured content is your customers' data
With content on, your traces hold what customers wrote and what your tools read for them. Turn it on only where
your tracing backend may keep that data.
:::

## Related

- [Providers and models](./models.md#the-model-policy): the policy behind retries and fallbacks.
- [Conversations](./conversations.md#live-updates): live updates of a run, for a UI.
- [Approval and modes](./tool-approval.md): the decisions the events report.
