# PC4: the live scenario set (offline only, nothing spent)

## Commits
- 832e5e25 Fixed performance checks and rows, the accepted fixes of PC2's review (rulings 25-31)
- 9f76721a Changed measure live, the rows of the offline measure at live sizes
- 3c324fc8 Fixed performance tool lines, within 120 columns (missed 120-column lines of the previous commit)

## Rulings 25-31
- 25: C1's `content` allowance only for shapes starting `M7,` and `tool` role, quoted text equal to the plain text;
  `JsonException` is a difference. `AllowedDifferences` takes a `DifferenceSite(Shape, Agent, Role)`. New check
  `Given_A_Content_Difference_Outside_The_Tool_Messages_Of_M7_Or_Not_Quoted_Text_It_Is_Not_Allowed`.
- 26: M11 plain keeps a message list with the cancelled turn (`PlainPipeline.ConverseStreamingAsync`), asks next on it.
- 27: `KeptMessages` 104 (was 10), threshold 5. Final request at the default: 11,740 bytes plain, 11,785 Typeshift
  (about 2,935 / 2,946 tokens at 4 bytes per token, JSON overhead included). Printed in M6's note, loopback only.
- 28: M12 note (`StructuredScenario.ReflectionNote`). 29: `$schema` pinned to the 2020-12 draft URL.
- 30: `CallerAgent.Instruction` used by C1 and C10. 31: comment in `PlainPipeline`.

## PC4
- `Toolsets/ChainToolset.cs` (`get_order`, 8 rounds from A-1001), `PlainTools.Chain`, `LiveChainAgent`,
  `LiveCompactingAgent` (4,000 / 2,000), `Agents/Live/LiveCaller.cs` (`CallerAgent`/`OrderAgent` in a namespace of
  their own with `WithStorageKind`, so the tool is `order_agent` on both sides). `LiveCallerAgent` removed.
- `Live/LiveSizes.cs`: every row's warm-up, pairs, calls per run and worst input; `Plan.MeasureLive` reads it.
- `Live/LiveRows.cs` (M1, M3, M4 1 and 8, M5 100/400/1,600, M6 at 400 entries, M7, M12), `RigSource` (provider rig
  shared, loopback twin per row), `PairNonce` (tag ending each pair's question), `TokenTable` (T1), `ToolCalls`.
  `LiveMeasureCommand.cs` 179 lines. Old L1 to L5 removed.
- `Report.LiveMarkdown`: Input, Cached, Output A / B, EUR per 1,000 runs A / B, Typeshift's input per 1,000 runs, parity.
- C9 rewritten; C1 gained "M4 chain" and "M7, live agents" shapes (only the agent-name difference).
- Output cap per request 384 to 512 (plan §7).

## dry-run (prices 0.066/0.396/0.012 and 0.12/0.48/0.03)
1,306 requests, 6,768,400 input, 668,672 output tokens: 0.7115 EUR qwen, 1.1332 EUR glm (`--model 2`). Both exit 0.

## Checks
Tool `check` green five times (85 checks); `check.sh full` FULL GREEN at 3c324fc8 (suite 2,691 x3, da-DK).

## Owner calls and risks
- M5 at 1,600 entries is about 72k input tokens; the context window of either model was not read (offline). If one is
  smaller, lower `LiveSizes.HistoryEntries`: the plan follows. Default taken: sizes of §3.
- M12 live uses `.Result`: a model that returns invalid JSON throws and stops the rows (spend still printed).
- T1 tool and sub-agent shapes run the full loop, so up to 3 more calls than the one read: budgeted as 12 requests.
- The stand-in answers tool calls with arguments for both the order tools and the sub-agent tool.
- Live parity counts model wording alike or not as before; the nonce keeps prompts unique per pair.
