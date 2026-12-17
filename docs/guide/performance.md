---
title: Performance
description: What a run through Typeshift costs beside the model, measured against the same work written with Microsoft.Extensions.AI alone, and how to measure it on your machine.
---

# Performance

A run without tools through Typeshift takes about 130 µs longer than the same call written with
Microsoft.Extensions.AI alone, on a loopback provider, and more with a stored history or compaction
([M5 and M6](#on-a-loopback-provider)). Against real providers it sends the same input tokens as the plain call but
for a few in a sub-agent's request, and a model call varies by hundreds of milliseconds, which hides the time
Typeshift adds. Every table names the machine, the version and the date it was taken on, so you can judge how far its
numbers carry, and the last sections show how to measure on your own machine.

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

- **Version:** 0.1.0-alpha.8.172+52df114d, as the run printed it.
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

- **M0:** the time of one HTTP POST of 1 KB to the loopback, with no pipeline on top. It is the floor under every
  other row, not a plain run, and it is flagged `unstable`.
- **M1 and M2:** a run adds about 128 µs to the plain call. M2 is the same run with the app keeping its messages in a
  list and Typeshift keeping its conversation, and adds about 108 µs, a row flagged `unstable`. The self time is about
  133 µs against 48 µs.
- **M3:** the whole stream takes as long as the loopback's pacing, and its interval for B - A holds 0. The first
  update arrives at 530.5 µs for plain and 708.8 µs for Typeshift.
- **M4:** the first tool round adds about 146 µs, and each further round 25 to 34 µs, from rows flagged `unstable`.
  Typeshift's requests are a few bytes longer, 2,597 against 2,577 for one round: the 20 bytes are the agent's name
  on the answer of the assistant, the first difference above. The tools themselves cost the same bytes on both sides.
- **M5:** B - A grows with the stored history, from about 97 µs for an empty conversation to about 7.5 ms for 1,600
  entries, a slope of about 4.6 µs for each entry; Typeshift's own median grows by about 6 µs for each. Three of the
  four lengths are flagged `unstable`. Plain sends the same history from memory, so the difference includes loading
  and mapping the stored entries, and the request bytes are equal.
- **M6:** both sides summarize the history in one model call, with different algorithms and the same job: plain with
  Microsoft.Extensions.AI's `SummarizingChatReducer`, Typeshift with its compacting agent. B - A is the summary call's
  client-side cost, and the final requests are about the same size, 11,740 bytes (about 2,935 tokens) for plain and
  11,785 bytes (about 2,946 tokens) for Typeshift. The reducer is evaluation-only in the version the tool references,
  and clones the history on each run, which counts as harness cost on the plain side.
- **M7:** the sub-agent costs about 202 µs more as a tool of an agent than as a function that runs a second plain
  pipeline.
- **M11:** after the cancel, plain keeps a message list that holds the cancelled user turn and sends the next ask on
  it, as an app that keeps history would, and Typeshift continues its conversation. The time from `Cancel()` to the
  exception is 74.6 µs for plain and 575.1 µs for Typeshift, in a row flagged `unstable`.
- **M12:** plain builds the schema and parses the answer by reflection on each call, as `GetResponseAsync<T>` does,
  and the row measures that path. Typeshift's typed run is no slower here, in a row flagged `unstable`.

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

A real provider shows what the loopback cannot: the tokens and the EUR of each row, and whether Typeshift's self time
holds when responses come from a network. A model call takes one to several seconds and varies by as much from one
call to the next, so B - A is mostly the provider's noise, and the tokens and the self time are the parts to read.

- **Version:** 0.1.0-alpha.8.181+16ff6cde, as the runs printed it.
- **Date:** 2026-12-17.
- **Target:** the OpenAI-compatible Chat Completions shape, models `qwen/qwen4-35b-a3b` and `z-ai/glm-5.3-flash`. Both
  report a context of 1,048,576 tokens, so the longest stored history keeps its 1,600 entries. Both reason before
  they answer and report those tokens as output.
- **Prices on that date,** in EUR per million tokens of input, cached input and output: 0.066, 0.012 and 0.396 for
  `qwen/qwen4-35b-a3b`, and 0.12, 0.03 and 0.48 for `z-ai/glm-5.3-flash`.
- **Commands:** `measure live --spend` and `measure live --spend --model 2`, each after its `dry-run`,
  run three times for each model on the same day. The tables show the first.

The tokens of a run's first request, against the same instructions and question sent by hand:

| First request of a run | `qwen/qwen4-35b-a3b` plain / Typeshift | `z-ai/glm-5.3-flash` plain / Typeshift |
|---|---|---|
| No tools | 46 / 46 | 30 / 30 |
| A toolset of three tools | 759 / 759 | 659 / 659 |
| A sub-agent | 518 / 527 | 457 / 469 |
| Structured output | 46 / 46 | 30 / 30 |
| `UseQuestions()`, Typeshift only | - / 591 | - / 574 |

Typeshift sends the same input tokens as the plain call, its three tools included. The sub-agent's first request is 9
or 12 tokens longer, and the provider counts the JSON schema of structured output as no input tokens.

Each row below is the median per run. Times are milliseconds, the self time microseconds, and EUR are per 1,000 runs
at the prices above.

- **Typeshift's input** is what Typeshift's side pays for its input beyond the plain side's, per 1,000 runs at the
  median tokens, with each side's cached tokens at the cached price.
- **Flag** marks a row `unstable` by the same rule as [on the loopback](#on-a-loopback-provider): the thirds of its
  samples disagree by more than 10% in the median.

On `qwen/qwen4-35b-a3b`:

| Row | Pairs | Median plain / Typeshift | B - A median [95% CI] | Self plain / Typeshift µs | Input | Cached | Output | EUR per 1,000 runs | Typeshift's input, EUR per 1,000 runs | Parity | Flag |
|---|---|---|---|---|---|---|---|---|---|---|---|
| M1 A run | 60 | 1,162 / 1,231 | 95 [-210, 195] | 72.8 / 373.7 | 52 / 52 | 0 / 0 | 120 / 117 | 0.0510 / 0.0498 | 0.0000 | 60 of 60 | unstable |
| M3 Streaming | 60 | 980 / 1,024 | 48 [-80, 155] | 86.2 / 446.5 | 52 / 52 | 0 / 0 | 113 / 126 | 0.0482 / 0.0533 | 0.0000 | 60 of 60 |  |
| M4 Tool round trip, 1 round | 40 | 1,277 / 1,219 | -10 [-117, 91] | 169.1 / 570.3 | 781 / 781 | 0 / 0 | 79 / 83 | 0.0828 / 0.0844 | 0.0000 | 39 of 40 | unstable |
| M4 Tool round trip, 8 rounds | 20 | 5,192 / 4,981 | -749 [-1,827, 63] | 472.5 / 1,477 | 4,416 / 4,416 | 0 / 0 | 392 / 398 | 0.4467 / 0.4491 | 0.0000 | 14 of 20 diverged | unstable |
| M5 Stored history of 100 entries | 20 | 2,225 / 2,323 | -83 [-338, 668] | 96.5 / 1,090 | 5,232 / 5,232 | 4,352 / 4,352 | 274 / 258 | 0.2188 / 0.2125 | 0.0000 | 19 of 20 | unstable |
| M5 Stored history of 400 entries | 20 | 2,720 / 2,562 | -108 [-323, 352] | 127.1 / 2,069 | 21,432 / 21,432 | 19,584 / 19,584 | 273 / 298 | 0.4651 / 0.4750 | 0.0000 | 19 of 20 | unstable |
| M5 Stored history of 1,600 entries | 20 | 2,850 / 2,958 | -275 [-740, 690] | 233.5 / 7,722 | 87,432 / 87,432 | 87,040 / 87,040 | 231 / 243 | 1.1618 / 1.1666 | 0.0000 | 18 of 20 | unstable |
| M6 Compaction by summary | 15 | 5,184 / 6,344 | 636 [-458, 2,429] | 216.1 / 4,036 | 21,734 / 19,743 | 17,408 / 15,232 | 582 / 790 | 0.7249 / 0.7934 | -0.0139 | 15 of 15 | unstable |
| M7 Sub-agent | 30 | 2,182 / 2,316 | 23 [-153, 195] | 267.4 / 938.9 | 592 / 588 | 0 / 0 | 228 / 204 | 0.1294 / 0.1196 | -0.0003 | 29 of 30 |  |
| M12 Structured output | 40 | 1,004 / 1,094 | 107 [14, 214] | 448.2 / 441.2 | 52 / 52 | 0 / 0 | 112 / 123 | 0.0478 / 0.0521 | 0.0000 | 40 of 40 | unstable |

On `z-ai/glm-5.3-flash`:

| Row | Pairs | Median plain / Typeshift | B - A median [95% CI] | Self plain / Typeshift µs | Input | Cached | Output | EUR per 1,000 runs | Typeshift's input, EUR per 1,000 runs | Parity | Flag |
|---|---|---|---|---|---|---|---|---|---|---|---|
| M1 A run | 60 | 2,996 / 2,767 | -24 [-563, 440] | 79.2 / 365.7 | 35 / 35 | 0 / 0 | 208 / 203 | 0.1040 / 0.1016 | 0.0000 | 57 of 60 | unstable |
| M3 Streaming | 60 | 3,335 / 3,000 | -487 [-879, -41] | 83.8 / 544.5 | 35 / 35 | 0 / 0 | 234 / 220 | 0.1165 / 0.1098 | 0.0000 | 59 of 60 | unstable |
| M4 Tool round trip, 1 round | 40 | 1,661 / 1,645 | -32 [-201, 196] | 157.5 / 549.2 | 679 / 679 | 0 / 0 | 75 / 82 | 0.1175 / 0.1208 | 0.0000 | 40 of 40 | unstable |
| M4 Tool round trip, 8 rounds | 20 | 5,837 / 5,736 | 135 [-453, 433] | 466.7 / 1,432 | 3,248 / 3,248 | 0 / 0 | 235 / 224 | 0.5026 / 0.4973 | 0.0000 | 20 of 20 |  |
| M5 Stored history of 100 entries | 20 | 5,418 / 5,249 | 45 [-2,288, 1,334] | 103.6 / 1,177 | 4,235 / 4,235 | 0 / 0 | 423 / 366 | 0.7112 / 0.6839 | 0.0000 | 9 of 20 diverged | unstable |
| M5 Stored history of 400 entries | 20 | 4,753 / 5,380 | -21 [-343, 688] | 119.7 / 2,046 | 17,135 / 17,135 | 13,056 / 13,056 | 425 / 456 | 1.0852 / 1.1000 | 0.0000 | 10 of 20 diverged | unstable |
| M5 Stored history of 1,600 entries | 20 | 2,674 / 2,299 | -648 [-1,521, 1,396] | 236.7 / 7,453 | 69,891 / 69,891 | 69,632 / 69,632 | 182 / 153 | 2.2074 / 2.1935 | 0.0000 | 17 of 20 | unstable |
| M6 Compaction by summary | 15 | 10,304 / 11,968 | 2,334 [-4,340, 6,473] | 204.5 / 3,950 | 17,281 / 17,231 | 13,056 / 13,056 | 672 / 819 | 1.2212 / 1.2858 | -0.0060 | 9 of 15 diverged | unstable |
| M7 Sub-agent | 30 | 6,465 / 6,113 | -513 [-1,838, 1,632] | 246.9 / 779.4 | 515 / 518 | 0 / 0 | 373 / 366 | 0.2408 / 0.2378 | 0.0004 | 30 of 30 | unstable |

- **B - A** swings by hundreds of milliseconds either way, and its interval holds zero in all but two rows of the two
  models, one of each sign: the provider's variation hides whatever Typeshift adds.
- **The self time** is the overhead to read: about 0.3 ms more for a run through Typeshift, about 0.4 ms more for a
  tool round trip, and in step with the stored history, about 7.2 to 7.5 ms more at 1,600 entries, as on the
  loopback.
- **Input tokens** are the same on both sides in every row but two. The sub-agent's run differs by a few tokens, and
  compaction's summary keeps a shorter history than the reducer's, so Typeshift's input costs less there. The
  output tokens differ between the sides in both directions, and the EUR per 1,000 runs with them.
- **Cached input:** the provider reported cached tokens where a request repeats a long prefix, in the stored
  histories and compaction, though none for `z-ai/glm-5.3-flash`'s history of 100 entries. It reported none for the
  short rows, so their EUR are at the full input price.
- **Parity** counts the pairs that did the same thing: as many model calls, the same tools in the same order and an
  answer from each. A row where fewer than four in five pairs agree reads `diverged`. For a row that differs, the tool
  reports the first difference and not the side: an empty answer in M1, M3, the stored histories and compaction, and
  another set of tool calls in M4 and M7.
- **M12 on `z-ai/glm-5.3-flash`** failed as a whole row in each of the three invocations, with "The response did not
  contain JSON to be deserialized", so it has no numbers. Run alone once more with `--row M12` on 0.1.0-alpha.8.192, it failed the same way
  on the plain side, `GetResponseAsync<T>`, after seven pairs in which both sides answered.
- **The first update** of a stream with text came after 758 ms plain and 811 ms through Typeshift on
  `qwen/qwen4-35b-a3b`, of whole streams of 980 and 1,024 ms. On `z-ai/glm-5.3-flash` it came after 2,892 and 2,560
  ms, of 3,335 and 3,000 ms.
- **Two more invocations of each model** on the same day agreed in most rows. In the second, B - A fell outside the
  first invocation's interval in 3 of 10 provider rows for `qwen/qwen4-35b-a3b` and 2 of 9 for `z-ai/glm-5.3-flash`,
  and in the third in one row of each. The input tokens per row stayed within 2%, moving only where the model's own
  answers go into the next request, and the EUR per 1,000 runs moved by at most 12%.

## Features without a counterpart

Some rows have no plain side, because a hand-written equivalent would reimplement Typeshift and not measure it. They
report one variant, labelled "Typeshift only", from the same loopback run as the first table:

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
| `dry-run smoke [--check <name>]` or `dry-run measure live [--model 2] [--row <id>]` | The plan of a live command, with its worst case in tokens and EUR; spends nothing. Exits 1 when the worst case passes a cap. |
| `smoke --spend [--check <name>]` | The same checks against your provider. With `--check`, such as `--check cancellation`, only that check runs, within its own plan. It spends. |
| `measure live --spend [--model 2] [--row <id>]` | The live rows against your provider, on the model of `TYPESHIFT_LIVE_MODEL` or, with `--model 2`, of `TYPESHIFT_LIVE_MODEL_2`. With `--row`, such as `--row M12`, only that id's rows run, within their own plan. A row that fails names the side that failed. It spends. |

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

- **The machine and its load.** A shared VM drifts from run to run, and the medians of both sides move together,
  while their difference moves much less.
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
