# PC2 report: the other plain counterparts, offline

Branch `claude/exciting-edison-ez1nds`, commits `79553d83` (Added plain counterparts, M2, M6, M7, M11 and M12 compare
with M.E.AI) and the line-length fix after it. Tools only: no library code, API or CHANGELOG line.

## What changed

- `Plain/PlainPipeline.cs`: optional reducer, built over the OTel-wrapped client, placed before each model call.
  `Plain/PlainReducer.cs` (`SummarizingChatReducer(summarizer, 10, 5)`, `MEAI001` pragma with its reason: the type is
  evaluation-only in 10.11.1). `Plain/PlainSubAgent.cs`: `order_agent(input)` tool, "Knows the state of every order.",
  runs a second pipeline inside an `invoke_agent` span (otherwise SpanClock would subtract the whole tool call as a
  tool span and understate plain self time).
- M2: plain list kept by the app against `WithConversationId`. M6: reducer against the compacting agent, both
  summarize in 2 model calls (parity holds); clearing-only kept as a "Typeshift only" row. M7: pair. M8, M10: variants
  column starts "Typeshift only". M11: pair, both sides follow the cancel with a next run, parity on the answer.
  M12: pair, `Scenarios/StructuredScenario.cs` over `PlainAgent` (no new agent), reuses `Smoke.OrderSummary`.
- `measure --quick` runs M0 to M12; usage text and unknown-id message say M0 to M12.
- C1 covers M7 and M12; C10 adds plain M6 (2 calls), M7 (3), M12 (1); every-scenario check now needs 14 pair rows,
  all with parity, and every non-M0 row without B to say "Typeshift only".

## Verified facts

- `SummarizingChatReducer` marks the messages it summarized: a history reused across runs gives 1 call after the
  first. Each run gets `Clone()`d messages.
- C1 differences beyond `$.messages[n].name`: (1) M7: a string tool result from `AIFunctionFactory` is sent as JSON
  text in quotes, Typeshift sends the text; (2) M12: M.E.AI writes `$schema` in the response schema, Typeshift does not.
  Names, descriptions, parameter schemas and the rest equal.
- M12 offline: Typeshift is faster than plain (B - A about -110 to -190 us): `GetResponseAsync<T>` builds its schema
  per call.

## Checks

Tool `check` 70 of 70, five runs green; `check.sh full` FULL GREEN at the last commit (suite 2,691 / 0, three runs and
da-DK), 0 uncommitted outside plans/.

## Deviations and owner calls

- Ruling 15 said one allowed C1 difference; there are three now (above), each a tight predicate printed on every run.
  Default taken: list them, keep the plain side as an app writes it (no `MarshalResult` tuning). Owner may instead
  want PC5 to list them as "what Typeshift sends differently".
- `Toolsets/ChainToolset.cs` not built: only live M4 at 8 rounds uses it (PC4); unused code otherwise.
- M6 note says sizes differ (reducer keeps 10 messages, agent targets 2,000 tokens).

## Not checked / risks

- M12's negative difference and M6's size gap are offline-loopback facts, not recorded anywhere yet (PC5).
- Rows are `unstable` in `--quick` as before (effort rule only fails them in full).
