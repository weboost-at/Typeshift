---
title: Performance
description: What a run through Typeshift costs beside the model, measured against the same work written with Microsoft.Extensions.AI alone, and how to measure it on your machine.
---

# Performance

A run through Typeshift takes about 130 µs longer than the same call written with Microsoft.Extensions.AI alone, on a
loopback provider, and it sends the model the same tools, messages and options but for three small details. A model
call takes hundreds of milliseconds, so a provider's variation hides that difference. Read this page to see what the
numbers compare, to measure on your own machine and to judge how far they carry: every table names the machine, the
version and the date it was taken on.

## What is compared

Each row runs the same work two ways, in interleaved pairs, so that a slowdown of the machine hits both alike:

- **Plain** is the work as an app writes it with Microsoft.Extensions.AI alone: an `IChatClient` with the tool loop
  and OpenTelemetry on top, the instructions in the chat options, and the tools made with `AIFunctionFactory` over the
  same methods, with the same names and descriptions. No Typeshift type is on its path.
- **Typeshift** is the same work through an agent's host.

Both sides share the one `IChatClient` and send the same messages. What may differ is Typeshift's own work: the
bytes and tokens it adds to a request, its time, CPU and allocations, never the outcome. A pair that ends
differently, with another number of model calls or other tool calls, fails its row offline, and live the row reports
how many pairs agreed.

Three differences in the request remain, and the tool prints each as a check of its own:

- Typeshift names the agent on its answers, so a message of the assistant holds a `name` the plain one lacks.
- A tool result that is a string reaches the provider as quoted JSON text from Microsoft.Extensions.AI and as plain
  text from Typeshift (the sub-agent row).
- The schema of structured output carries a `$schema` entry when Microsoft.Extensions.AI writes it, and not when
  Typeshift does.

**Self time** is the wall time of a run minus its model calls and its tools, read from the run's
[spans](./observability.md). It is the part Typeshift and the SDK spend themselves. CPU time and bytes are those of the
whole process, the loopback included. The code of the tool is on
[GitHub](https://github.com/weboost-at/Typeshift/tree/main/tools/Typeshift.Tools.Performance).

## On a loopback provider

A model call varies as much as what Typeshift adds, so the tool measures against a loopback: a local server in the
tool that answers like an OpenAI-compatible Chat Completions provider, after a fixed delay where a row says so. No
number in this section includes a network or a model.

- **Version:** 0.1.0-alpha.8.172, with the tool at commit `7004b6c2`.
- **Date:** 2026-12-17.
- **Machine:** 4 cores, Ubuntu 24.04.5 LTS, .NET 11.0.0, a shared cloud VM with nothing else running.
- **Command:** `dotnet run --project tools/Typeshift.Tools.Performance -c Release -- measure`, which took about three
  and a half minutes and exited 1, because 13 of the run's 20 rows are flagged `unstable`.

A row is `unstable` when its samples, cut in thirds in time order, disagree by more than 10% in the median. This VM
does not meet that rule, so the rows below keep their flags, and a run on a quiet machine is the one a release
records. Read B - A within one run first: the medians of both sides drift together between runs, and the difference
between them drifts much less. Times are microseconds of wall time.

| Row | Pairs | Plain median | Typeshift median | B - A median [95% CI] | Self plain / Typeshift | Request bytes plain / Typeshift | Parity | Flag |
|---|---|---|---|---|---|---|---|---|
| M0 HTTP floor | 1,000 | 181.6 | - | - | 232.0 | - | - | unstable |
| M1 A run, no tools | 1,000 | 203.9 | 338.8 | 128.1 [124.8, 132.7] | 47.8 / 132.6 | 171 / 171 | 1,000 of 1,000 |  |
| M2 A run with a conversation | 1,000 | 178.5 | 286.6 | 107.5 [103.8, 111.5] | 49.8 / 115.4 | 171 / 171 | 1,000 of 1,000 | unstable |
| M3 Streaming | 100 | 67,777 | 68,321 | 288.6 [-33.3, 699.3] | 68.8 / 277.6 | 225 / 225 | 100 of 100 |  |
| M4 Tool round trip, 1 round | 1,000 | 449.4 | 601.6 | 145.5 [135.1, 156.0] | 49.4 / 139.6 | 2,577 / 2,597 | 1,000 of 1,000 | unstable |
| M4 Tool round trip, 4 rounds | 1,000 | 915.0 | 1,161 | 221.8 [210.4, 238.7] | 72.5 / 194.6 | 8,280 / 8,480 | 1,000 of 1,000 | unstable |
| M4 Tool round trip, 8 rounds | 650 | 1,570 | 1,988 | 358.5 [338.2, 381.7] | 106.1 / 296.8 | 19,314 / 20,034 | 650 of 650 | unstable |
| M5 Stored history of 0 entries | 100 | 168.5 | 278.3 | 96.7 [81.2, 119.4] | 44.2 / 107.5 | 171 / 171 | 100 of 100 | unstable |
| M5 Stored history of 100 entries | 100 | 346.5 | 977.0 | 567.8 [530.6, 645.2] | 47.7 / 579.0 | 22,051 / 22,051 | 100 of 100 | unstable |
| M5 Stored history of 400 entries | 100 | 846.0 | 2,696 | 1,809 [1,763, 1,917] | 48.9 / 1,794 | 88,351 / 88,351 | 100 of 100 |  |
| M5 Stored history of 1,600 entries | 100 | 2,626 | 9,999.6 | 7,499 [6,908, 8,128] | 138.4 / 7,323 | 354,751 / 354,751 | 100 of 100 | unstable |
| M6 Compaction by summary | 100 | 659.5 | 1,843 | 1,188 [1,163, 1,244] | 59.3 / 1,201 | 44,921 / 39,373 | 100 of 100 |  |
| M7 Sub-agent | 1,000 | 490.3 | 694.3 | 201.5 [192.6, 208.7] | 69.3 / 198.5 | 1,554 / 1,572 | 1,000 of 1,000 |  |
| M11 Cancellation | 1,000 | 535.3 | 1,459 | 872.8 [847.8, 897.8] | 64.6 / 797.6 | 450 / 508 | 1,000 of 1,000 | unstable |
| M12 Structured output | 1,000 | 277.3 | 251.0 | -29.8 [-32.6, -26.9] | 117.0 / 86.4 | 540 / 479 | 1,000 of 1,000 | unstable |

Rows that need a word:

- **M1 and M2:** a run adds about 128 µs to the plain call. M2 is the same run with the app keeping its messages in a
  list and Typeshift keeping its conversation, and adds about 108 µs. The self time is about 133 µs against 48 µs.
- **M3:** the whole stream takes as long as the loopback's pacing, and its interval for B - A holds 0. The first
  update arrives at 530.5 µs for plain and 708.8 µs for Typeshift.
- **M4:** the first tool round adds about 146 µs, and each further round about 31 µs. Typeshift's requests are a
  few bytes longer, the agent's name on each answer of the assistant, which is the first difference above.
- **M5:** B - A grows with the stored history, from about 97 µs for an empty conversation to about 7.5 ms for 1,600
  entries, a slope of about 6 µs for each entry. Plain sends the same history from memory, so the difference includes
  loading and mapping the stored entries, and the request bytes are equal.
- **M6:** both sides summarize the history in one model call, with different algorithms and the same job: plain with
  Microsoft.Extensions.AI's `SummarizingChatReducer`, Typeshift with its compacting agent. B - A is the summary call's
  client-side cost, and the final requests are about the same size, 11,740 bytes (about 2,935 tokens) for plain and
  11,785 bytes (about 2,946 tokens) for Typeshift. The reducer is evaluation-only in the version the tool references,
  and clones the history on each run, which counts as harness cost on the plain side.
- **M7:** the sub-agent costs about 202 µs more as a tool of an agent than as a function that runs a second plain
  pipeline.
- **M11:** after the cancel, plain keeps a message list that holds the cancelled turn and sends the next ask on it, as
  an app that keeps history would, and Typeshift continues its conversation. The time from `Cancel()` to the
  exception is 74.6 µs for plain and 575.1 µs for Typeshift.
- **M12:** plain builds the schema and parses the answer by reflection on each call, as `GetResponseAsync<T>` does,
  and the row measures that path. Typeshift's typed run is faster here, by about 30 µs.

Under concurrency the loopback holds each answer for 200 ms, and each of c workers makes its runs one after the other,
so c runs are in flight. Each level is warmed per variant and taken three times, and a row is the median of the three.

| Variant | c | Runs/s | Ideal | p50 ms | p95 ms | CPU use | Peak threads | Bytes/run | Self p50 µs |
|---|---|---|---|---|---|---|---|---|---|
| plain | 1 | 5.0 | 5.0 | 199.6 | 204.8 | 1 % | 5 | 22,899 | 34.0 |
| Typeshift | 1 | 5.0 | 5.0 | 201.8 | 204.8 | 1 % | 5 | 39,622 | 270.9 |
| plain | 4 | 19.9 | 20.0 | 200.4 | 204.7 | 1 % | 6 | 22,875 | 16.5 |
| Typeshift | 4 | 20.0 | 20.0 | 200.0 | 203.8 | 1 % | 6 | 39,645 | 179.0 |
| plain | 16 | 80.0 | 80.0 | 199.9 | 202.7 | 1 % | 6 | 22,898 | 5.6 |
| Typeshift | 16 | 79.5 | 80.0 | 201.8 | 204.1 | 1 % | 6 | 39,566 | 53.3 |
| plain | 64 | 318.4 | 320.0 | 201.1 | 206.1 | 2 % | 7 | 22,906 | 4.1 |
| Typeshift | 64 | 317.9 | 320.0 | 201.2 | 204.1 | 2 % | 7 | 39,612 | 28.1 |
| plain | 256 | 1,257.6 | 1,280.0 | 203.6 | 208.0 | 3 % | 7 | 23,913 | 3.1 |
| Typeshift | 256 | 1,252.9 | 1,280.0 | 203.2 | 207.8 | 4 % | 8 | 40,377 | 23.1 |

Typeshift's throughput stays within 1% of plain's, and within 2.5% of the ideal c / 200 ms up to 256 runs at once, with
the process using at most 4% of the four cores. Typeshift allocates about 16 to 17 KB more per run, at every level,
and the tool counted no lock contention and no collection at any level.

`--quick` is a check of the tool, not a measurement: it takes few runs and warms little, so its rows are not
comparable with these.

## Against a real provider

A real provider shows what the loopback cannot: the tokens Typeshift adds to a request, and that its self time holds
when responses come from a network. A model call takes about a second and varies by as much from one call to the
next, so B - A is the provider's noise and the self time is the part to read.

::: warning These numbers come from an earlier version of the tool
They were taken when side A was a raw pipeline shaped like Typeshift's, built to send the same request, and not the
plain pipeline an app writes. The tokens and times of a pair are therefore closer than a comparison with plain
Microsoft.Extensions.AI would show, and the prices were not set, so the tables hold tokens and no EUR.
:::

- **Version:** 0.1.0-alpha.8.113 for the smoke and 0.1.0-alpha.8.100 for `measure live`.
- **Date:** 2026-12-17.
- **Target:** the OpenAI-compatible Chat Completions shape, model `qwen/qwen4-35b-a3b`, with `z-ai/glm-5.3-flash` as
  the second model. The model reasons before it answers and reports those tokens as output.
- **Commands:** `smoke --spend` and `measure live --spend`, each after its `dry-run`.

The tokens of a run's first request, against the same instructions and question sent by hand:

| First request of a run | Input tokens | Added |
|---|---|---|
| The request written by hand | 46 | 0 |
| An agent with the same instructions | 46 | 0 |
| The same with a toolset of three tools | 759 | 713 |
| The same with `UseQuestions()`, on a conversation | 591 | 545 |
| The same with a sub-agent | 512 | 466 |
| The same with structured output | 46 | 0 |

The tools are what the model needs, so an app that writes them by hand pays the same tokens. The provider counts the
JSON schema of structured output as no input tokens. A seeded conversation of 16 entries took 858 input tokens without
compaction; over the compacting agent's maximum of 400 it took a summary call of 614 input and 384 output tokens, and
the answer then took 504 input tokens.

Ten pairs after one warm-up pair, or five for the tool round trip, in milliseconds except the self time:

| Row | A median | B median | B - A median [95% CI] | Self A / B µs | First A / B |
|---|---|---|---|---|---|
| L2 A run, live | 982.7 | 899.5 | -232.1 [-428.4, 300.3] | 143.7 / 733.3 | |
| L2 A run, loopback | 0.34 | 0.57 | 0.22 [0.06, 0.28] | 32.9 / 192.4 | |
| L3 Streaming, live | 1,096.8 | 1,339.2 | 246.0 [-417.9, 1,476.7] | 99.2 / 677.4 | 776.9 / 1,016.9 |
| L3 Streaming, loopback | 67.8 | 67.9 | -0.25 [-1.5, 1.9] | 100.5 / 420.5 | 0.77 / 1.03 |
| L4 Tool round trip, live | 1,879.1 | 1,260.0 | -225.5 [-2,099.7, 1,052.3] | 252.6 / 1,077.4 | |
| L4 Tool round trip, loopback | 0.75 | 0.94 | 0.19 [0.01, 0.25] | 73.3 / 285.1 | |

- **B - A live** swings by hundreds of milliseconds either way, and each interval holds zero: the provider's
  variation hides whatever Typeshift adds. An earlier run of the same command gave +19, -204 and +68 ms.
- **The self time** is the overhead to read: about 0.6 ms more for a run through Typeshift and 0.8 ms more for a tool
  round trip, with the provider's responses to parse. The loopback's rows of the same run give 0.16 and 0.21 ms, and
  the table above, warmed far longer, about a tenth of a millisecond; one warm-up pair leaves first calls in these
  samples.
- **The first update** of a stream arrives with the provider's first token, which here comes after the model's
  reasoning.

## Features without a counterpart

Some rows have no plain side, because a hand-written equivalent would reimplement Typeshift and not measure it. They
report one variant, labelled "Typeshift only", from the same run as the table above:

| Row | Pairs | Median | Self | Bytes | Flag and note |
|---|---|---|---|---|---|
| M6 Compaction by clearing | 100 | 914.0 | 433.6 | 388,736 | unstable |
| M8 Handoff | 1,000 | 667.0 | 257.7 | 120,208 | |
| M10 Timeout then fallback | 200 | 1,907 | 331.9 | 150,376 | time beyond the configured wait of 50 ms; its self time still holds that wait |
| M10 Retry then fallback on a 429 | 1,000 | 491.9 | 108.3 | 90,104 | unstable; time of the path |
| M10 Fallback on a 404 | 1,000 | 651.3 | 152.3 | 65,328 | unstable; time of the path |

- **Handoff (M8):** Microsoft.Extensions.AI has no handoff, so the row times a run in which a triage agent hands off to
  a billing agent.
- **The model policy (M10):** Microsoft.Extensions.AI has no typed timeout, retry or fallback to another model. The
  rows are the time of each path.
- **Compaction by clearing (M6):** clearing long tool results makes no summary call, and a plain pipeline has no such
  step.
- **Approvals and `ask_user`:** a run that holds one waits for a person to answer, so its time is the person's and no
  row measures it.
- **Cancellation's claim release:** M11 compares the cancel itself with plain's. Typeshift's side also releases its
  claim on the conversation, which a plain run does not have.

## Measure it yourself

The tool is a console app outside the solution. It never reads a key a proxy injects, and it stops before the caps and
the ledger it carries.

| Command | Does |
|---|---|
| `check` | The tool's own checks of its caps, ledger, loopback and plain side, offline. Run it first. |
| `measure [--quick]` | Every scenario against the loopback on this machine, as a table on the console and JSON under `artifacts/performance`. Exits 1 when a row is `unstable` or a pair differs. |
| `measure <id>` | One scenario, such as `measure M1`, without a file. An unknown id exits 2. |
| `smoke --offline` | The checks of each call path against a scripted loopback. |
| `dry-run smoke` or `dry-run measure live [--model 2]` | The plan of a live command, with its worst case in tokens and EUR; spends nothing. Exits 1 when the worst case passes a cap. |
| `smoke --spend` | The same checks against your provider. It spends. |
| `measure live --spend [--model 2]` | The live rows against your provider, on the model of `TYPESHIFT_LIVE_MODEL` or, with `--model 2`, of `TYPESHIFT_LIVE_MODEL_2`. It spends. |

Run `measure` with nothing else on the machine, and on a quiet one if a row is flagged. The commands that spend read
their target from `TYPESHIFT_LIVE_*` variables and call only that host. The command prints the list when you start it
without them.

- **Required:** `TYPESHIFT_LIVE_ENDPOINT`, `TYPESHIFT_LIVE_MODEL`, and the prices of every model a command calls:
  `TYPESHIFT_LIVE_PRICE_INPUT`, `_OUTPUT` and `_CACHED`, in EUR per million tokens with a decimal point, and the same
  ending in `_2` for `TYPESHIFT_LIVE_MODEL_2`. A model without prices is never called. A price below 0.001 EUR per
  million is refused, since it is more likely a price per token.
- **Caps:** at most 512 output tokens per request, 4 requests in flight, 5.00 EUR for one invocation and 21.00 EUR
  across the ledger. A variable can only lower a cap. A request reserves its worst case before it is sent, and the
  ledger is written when a request settles, so a kill loses at most the requests in flight.
- **The ledger:** `tools/Typeshift.Tools.Performance/ledger.json`, which holds each invocation's requests and tokens
  and is committed after each one, so the spend carries to the next session. A missing ledger stops every command that
  spends.
- **Exit codes:** 0 for success, 1 for a failed check, an unstable row or a plan over a cap, and 2 for a refused
  configuration or a command line the tool does not know.

## Why the numbers drift

A number of this page is the number of one run on one machine, and several things move it:

- **The machine and its load.** A shared VM drifts from run to run, and the medians of both sides move together. An
  earlier run on the same VM put the slope of the stored history at about 9.4 µs for each entry, where this run gave
  6.05.
- **The provider and the model.** A model that reasons spends a different number of output tokens on every call,
  far more than anything Typeshift changes. Its prices and its caching change with the date.
- **The library.** A change to the run pipeline moves its rows, and a release records the table again.

Read B - A inside one run, and compare two runs only on the same machine. That is why the page names the machine, the
version, the model and the date for every table.

## Related

- [How a run works](./how-a-run-works.md): the steps of a run that the self time covers.
- [Observability](./observability.md): the spans the self time is read from.
- [Models and providers](./models.md): how a run resolves its provider and model.
- [Status](../contributing/status.md#measurements): the smoke's verdicts and the ledger's balance.
