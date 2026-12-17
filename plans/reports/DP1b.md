# DP1b report: the other resolver tests and the run-time error rows

## Commits (branch `claude/exciting-edison-ez1nds`)

| sha | subject |
|---|---|
| f1da7ff | Updated DefaultProviderResolverTests, models, clients, requests, raw path |
| 53abbb0 | Updated diagnostics.md, run-time rows of the default provider resolver |
| 9337dd7 | Updated RunDefaultProvider, a waiter of a cancelled starter asks again (DP1a review item 7) |
| fa411b8 | Updated DefaultProviderRequest and AgentHost docs, raw path and Kind (DP1a review items 8, 9) |

(6df5aa1 between them is the orchestrator's ledger commit.)

## What was built

- The twelve remaining tests of plan 4.2 in `Hosting/DefaultProviderResolverTests` (26 tests now): the document's
  model, the agent's and the call site's model over it, equal documents sharing one client, each run asking again,
  the typed settings id (`Guid`), a scoped `Tenant` the resolver reads from the host's scope, the request's agent,
  run middleware seeing the document as `AgentRun.Provider`, the response entry naming `Name` not the key, the raw
  path's client on the document, and the raw path asking once for options, client and call. A private `SeenBy`
  helper, copied from `ChatClientResolutionTests`. All passed on the first run: they showed no bug, so no fix.
- `docs/guide/diagnostics.md#errors-at-run-time`, Chat clients table: row "which names no provider..." adds the
  resolver to cause and fix; new rows `named none for the run`, `return a provider document from the resolver` (E1)
  and `named a provider document without a Kind` (E2); the connector row's cause adds "or your default provider
  resolver returned one"; the second-registration row adds `names a second default provider resolver` (E3). All link
  `./models.md#the-default-provider` (MP1 moves them, models-page ruling 5).
- `<exception>` tags: `CreateChatClientAsync(CancellationToken)` and `CreateChatClientAsync(ChatOptions, ...)` name a
  document without a Kind, as `ResolveOptionsAsync` does.

## DP1a review fixes

- 7: `RunDefaultProvider.WaitAsync`: a waiter whose awaited resolution ended cancelled while its own token is live
  calls `GetAsync` again. Regression test first (`RunDefaultProviderTests.Given_A_Waiter_Whose_Starter_Was_Cancelled_
  It_Asks_Again`, failed with `TaskCanceledException` before the fix), gated by the resolver's `TaskCompletionSource`,
  no time. Asserts the provider and two asks. No CHANGELOG line: the resolver is unreleased.
- 8: `DefaultProviderRequest.Agent` says the raw path always names the host's agent.
- 9: the `CreateChatClientAsync` clause, both overloads.

## Tests and checks

See "Full check" below.

## Deviations

- None of behavior. Item 9 was applied to both `CreateChatClientAsync` overloads (the ruling named the one near
  line 1140; the token-only one resolves options too, so it throws the same).

## Not checked, slips, risks

- Run members (`RunAsync` and the generated host members) keep their generic `InvalidOperationException` tag
  ("something the run needs is not registered"), which does not name a document without a Kind. Changing the
  generated docs would move every agent snapshot; left for S2 or the owner.
- Process slip: f1da7ff's subject is 73 characters (the lint warned, I committed anyway; no amend allowed).
- A first `check.sh full` was started in the background with a 10-minute limit and stopped by its task id at once;
  it was rerun with a longer limit.
- New public API, diagnostics, settings, log events: none. Snapshots accepted: none.

## Full check

`check.sh full`: FULL GREEN at fa411b8. Build -warnaserror (30s); suite 2632/0 three times (59s, 54s, 57s) and
under da-DK (53s); pack validated and its consumer; docs scenarios; AOT and trimmed publishes and runs; slopwatch;
`npm run docs:check`; demos built and run offline (multi-provider, coder, support).
