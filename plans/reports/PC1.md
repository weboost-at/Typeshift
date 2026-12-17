# PC1 report: the plain side and parity, offline

Branch `claude/exciting-edison-ez1nds`, 2 commits:

- `3a74f1db` Added Plain folder, the performance tool's plain M.E.AI side
- `26840632` Changed performance tool, A is plain M.E.AI and pairs report parity

## What changed

- `Plain/PlainPipeline.cs`: `ChatClientBuilder(client).UseFunctionInvocation().UseOpenTelemetry(sourceName: "PlainApp")`,
  `ChatOptions { Instructions, ModelId, Tools }`; `AskAsync`, `AskAsync<T>`, `StreamAsync`, `ConverseAsync(List<ChatMessage>)`.
- `Plain/PlainTools.cs`: `AIFunctionFactory.Create` lambdas over `OrderToolset`'s static methods, names and
  descriptions as string literals (not `OrderToolset.ToolNames`, which is generated Typeshift output).
- `Rig.RawAsync`, `AuthorNamed`, `RawPipeline`, `OrderTool` removed; `Rig.Plain(instructions, tools)` builds A over
  the rig's client (model `loopback` offline, the client's default live, as the agents do); `Rig.Traffic` is the
  loopback that counts calls and bytes, null for a live rig.
- `Measuring/RunOutcome.cs` (answer, tool calls in order, first update, model calls, request bytes),
  `Measuring/Parity.cs` ("n of m", first difference, `diverged` under 80%), `Variant.Answering` / `Variant.Streaming`,
  `Sample.RequestBytes` and `Outcome`, `Summary.RequestBytesMedian`, `MeasureRow.Parity`, report columns
  `Request bytes A / B` and `Parity`, `MeasureCommand.Verdict` (exit 1 on any diverging pair, any effort).
- Scenarios M1, M3, M4 (1, 4, 8 rounds, slope note on the 8-round row), M5, M9 use plain A; live L2-L4 too (minimal,
  PC4 reworks live). M2 stays Typeshift against Typeshift (PC2).
- Checks: C1 `Given_Plain_And_Typeshift_The_Requests_Differ_Only_By_What_Typeshift_Adds` (M1, M3, M5 at 0 and 100,
  M4 at 1 and 4 rounds, every request; prints each difference), C5 offline and live, C7
  `Given_The_Plain_Folder_It_Names_No_Typeshift_Type`, C10 extended (plain M1: 1 call; 8 rounds: 9 calls each side),
  and the every-scenario check now requires 9 plain rows, all with parity.

## Verified facts (worth the performance page in PC5)

- The only difference between the plain and the Typeshift request, over every shape above, is
  `$.messages[n].name`: Typeshift names the agent (`"tool_agent"`) as author of its assistant messages, which later
  requests of a tool loop carry (20 bytes per earlier answer). Tool names, descriptions and JSON schemas are byte
  for byte the same as `AIFunctionFactory`'s with `[Description]` on the parameter. M1, M3 and M5 bodies are identical.
- Parity held for every plain pair in the full run and in every `check`.

## Checks

- Tool `check`: 70 of 70, five runs in a row green.
- `.claude/scripts/check.sh full`: FULL GREEN at `26840632` (suite 2,691 / 0 failed, three runs and da-DK, docs,
  AOT and trimmed publishes, slopwatch, docs:check, demos, the tool's build/check/smoke/measure --quick).
- `measure --quick`: exit 0, prints M1, M3, M4 (1, 4, 8), M5 (4 lengths), M9 with plain A and the new columns.
- `measure M1`: **exit 1, three times**, only for the stability rule (both A and B thirds drift, e.g. A 684/536/602),
  parity 1000 of 1000. In the full `measure` run, where M0 runs first, M1 was stable. Looks like warm-up when M1
  starts the process on this shared VM; not changed in this slice (LP ruling 22). See Open points.
- Full `measure`: exit 1 for unstable rows only, none diverging.
- No library code, public API, generator, docs page or CHANGELOG touched. No real provider calls.

## One full measure run (2026-12-17, 4 cores, Ubuntu 24.04.5, .NET 11.0.0, Typeshift 0.1.0-alpha.8.154+cecf7cde)

Numbers not recorded on any page.

| Row | B - A median [95% CI] us | Request bytes A / B | Parity | Note |
|---|---|---|---|---|
| M0 HTTP floor ( POST of 1 KB ) | - | - | - | unstable thirds 198/192/178 |
| M1 A run, no tools ( plain / Typeshift ) | 117.5 [112.3, 121.7] | 171 / 171 | 1000 of 1000 | |
| M2 A run with a conversation ( no conversation / conversation ) | 38.9 [34.0, 43.4] | 171 / 171 | 1000 of 1000 | unstable A thirds 349/237/221, B thirds 408/272/252 |
| M3 Streaming ( plain / Typeshift ) | 75.3 [-266.5, 482.2] | 225 / 225 | 100 of 100 | |
| M4 Tool round trip, 1 round ( FICC / toolset ) | 154.7 [146.3, 165.9] | 2,577 / 2,597 | 1000 of 1000 | unstable A thirds 422/549/454, B thirds 581/754/622 |
| M4 Tool round trip, 4 rounds ( FICC / toolset ) | 198.9 [188.2, 209.4] | 8,280 / 8,480 | 1000 of 1000 | |
| M4 Tool round trip, 8 rounds ( FICC / toolset ) | 335.4 [313.8, 365.8] | 19,314 / 20,034 | 750 of 750 | unstable each further round adds 26.3 us to B - A; A thirds 1699/1628/2056, B thirds 2045/1972/2434 |
| M5 Stored history of 0 entries ( plain / Typeshift ) | 137.8 [118.5, 156.9] | 171 / 171 | 100 of 100 | unstable A thirds 202/163/236, B thirds 336/316/394 |
| M5 Stored history of 100 entries ( plain / Typeshift ) | 672.6 [654.6, 710.7] | 22,051 / 22,051 | 100 of 100 | unstable A thirds 380/396/400, B thirds 1078/1223/1075 |
| M5 Stored history of 400 entries ( plain / Typeshift ) | 1627.0 [1591.8, 1711.7] | 88,351 / 88,351 | 100 of 100 | |
| M5 Stored history of 1600 entries ( plain / Typeshift ) | 7051.4 [6866.0, 7279.0] | 354,751 / 354,751 | 100 of 100 | unstable slope of the stored run over the four lengths: 5.77 us per entry |
| M6 Compaction ( clearing only / with a summary call ) | 1461.6 [1390.5, 1585.3] | - | - | unstable the histories differ; B - A is the summary call; A thirds 791/849/871, B thirds 2229/2466/2502 |
| M7 Sub-agent ( caller, sub-agent, answer ) | - | - | - | unstable thirds 1293/528/595 |
| M8 Handoff ( triage hands off, billing answers ) | - | - | - | unstable thirds 757/889/644 |
| M10 Timeout then fallback ( Typeshift ) | - | - | - | time beyond the configured wait of 50 ms; its self time still holds that wait |
| M10 Retry then fallback on a 429 ( Typeshift ) | - | - | - | unstable time of the path; thirds 537/509/618 |
| M10 Fallback on a 404 ( Typeshift ) | - | - | - | unstable time of the path; thirds 378/418/369 |
| M11 Cancellation ( cancel after the first update ) | - | - | - | unstable First is the time from Cancel() to the exception; thirds 1263/1605/1497 |

Concurrency (M9), self time p50 us plain / Typeshift: c=1 34.1 / 254.2, c=4 17.5 / 178.8, c=16 6.3 / 55.6, c=64 4.1 / 30.8, c=256 4.1 / 28.9; throughput at the ideal for both.

## Deviations

- Live L2-L4 switched to the plain pipeline already, since `RawAsync` is gone; their labels and parity reporting are
  minimal until PC4.
- M4's "further round" note is now the slope of B - A over 1, 4 and 8 rounds, on the 8-round row.
- C1's allowed list is one entry, and stricter than a path list: the plain side must lack the value and Typeshift's
  must be the agent's name.

## Open points and risks

- `measure M1` alone fails the stability rule on this VM (see above): PC5's recording run, or a warm-up change, may
  need it. Owner call, default taken: leave the warm-up as LP ruling 22 has it.
- Parity offline also compares the answer text (the loopback answers alike); live only that an answer exists.
- C7 tokenizes Plain/ with regexes (comments, strings, chars stripped), not Roslyn: a raw string literal `"""` in
  Plain/ would not be stripped (none exists).
- Not checked: M7, M12 shapes in C1 (PC2's).
