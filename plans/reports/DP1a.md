# DP1a report: the resolver API and per-run resolution

## Commits (branch `claude/exciting-edison-ez1nds`)

| sha | subject |
|---|---|
| 8a82f70 | Updated SourceConventionTests, namespace check trims the name (accepted C1 review fix, item 1) |
| 3407f91 | Added IDefaultProviderResolver, a run without a provider asks it once |

## What was built

- `IDefaultProviderResolver`, `DefaultProviderRequest` (internal constructor, `Agent`, `TryGetSettingsId<TId>`) and
  `TypeshiftBuilder.WithDefaultProviderResolver<TResolver>()`, exactly as plan 2.2.
- `AgentRun.Read<TId>` moved to `StoreId.TryRead<TId>`, used by `AgentRun` and `DefaultProviderRequest`.
- `RunDefaultProvider` (internal): no resolver gives `ChatClients.DefaultProvider` without allocating (ValueTask);
  with one, a `Lock` guards the kept task; a kept task that faulted or was cancelled is replaced; the starter awaits
  the task itself, every other asker `WaitAsync(ct)`. The resolver's synchronous part runs outside the lock: the
  task is created unstarted inside the lock and run with `RunSynchronously(TaskScheduler.Default)` after it.
- `ResolveOptionsCoreAsync` takes `RunDefaultProvider? defaults`; it sets `options.Default` (creating the holder when
  not handed) and asks it only when no layer and no call site named a provider. `ResolveRunAsync` passes
  `handover.Default`; the raw path's 3-argument overload passes null.
- `ReachableProviders` resolves each reached agent through the same holder (`resolved.Default!`, always set by
  `ResolveOptionsCoreAsync`).
- `RunHandover.Default` filled at the three handover sites: `SubAgentFunction`, `ConversationChatClient.TakeAsync`
  and the handoff in `ConversationChatClient`.
- `ResolvedChatOptions.Default`, carried by `Clone` (`ResolvedChatOptionsTests` covers it by reflection).
- `ChatClients.NoDefault` takes `services`; the resolver clause (E1) only when a resolver is registered. The text
  without a resolver is unchanged (the existing whole-message test in `ChatClientResolutionTests` is green).
- `WithProviderConnector` and `WithDefaultProviderResolver` share a private `AddOne<TService, TImplementation>`; the
  connector's message is byte for byte as before (its whole-message test is green).
- XML docs of plan 2.3 (`AgentRun.Provider`, `ChatProvider`, `IChatProviderConnector`, `WithDefaultProvider`,
  `WithProvider(ChatProvider)`, `CreateChatClientAsync`'s and `ResolveOptionsAsync`'s `<exception>`).
- D92 after D89 with its index row; the D63, D87 and D88 edits. CHANGELOG `### Added` line of 5.5.
- `docs/contributing/status.md`: the two new test classes in the providers row (`docs:check` requires it now).

## Tests

- New: `Hosting/DefaultProviderResolverTests` (the first fourteen of 4.2), `Hosting/RunDefaultProviderTests` (4.3,
  four tests), the five registration tests of 4.4 in `ProviderRegistrationTests`, support `Hosting/Support/
  Resolvers.cs` and `DefaultProviderAgents.cs` (4.1, every fixture of the list; most are used by DP1b and S2 only).
- `check.sh quick` before the commit: 2619 total, 0 failed. Full check results below.

## Snapshots

`PublicApi.verified.txt`: exactly the six lines of 2.2. `GeneratedContract.verified.txt` and every generator snapshot
unchanged; nothing under `src/Typeshift/Generated` or `src/Typeshift.Generators` touched.

## Deviations

- Test renamed for the 120-column rule: `Given_A_Resolver_That_Names_None_And_No_Default_The_Run_Stores_No_Entry_And_
  Frees_Its_Conversation` is `Given_A_Resolver_Naming_None_And_No_Default_The_Run_Stores_No_Entry_And_Frees_Its_
  Conversation` (the plan's name is 122 columns as a declaration).
- `RunDefaultProvider.GetAsync` returns `ValueTask<ProviderId?>`, not `Task`, so a run without a resolver allocates
  nothing more than the holder.
- One commit for the feature rather than several small ones: the API, the plumbing and the tests only build together
  past the `StoreId.TryRead` move, which shares `AgentRun.cs` with a docs edit.
- C1 fix: `SyntaxNode.ToString()` already leaves leading and trailing trivia out, so `.Trim()` changes nothing at run
  time; done as ruled.

## New

- Public API: the six lines above. Exceptions: E2 (`RunDefaultProvider`, `InvalidOperationException`, a document
  without a Kind), E3 (`WithDefaultProviderResolver`), E1's clause. No diagnostic, setting or log event.
- The rows of `docs/guide/diagnostics.md#errors-at-run-time` for E1/E2/E3 are DP1b's (ruling 5).

## Not checked / risks

- Sub-agents, handoffs, summary, telemetry and `TypeshiftRuntime.Create` with a resolver are plumbed but pinned only
  by DP1b and S2 tests.
- A waiter shares the kept task's cancellation: if the run that started the resolution is cancelled, another run of
  the same holder waiting on it sees an `OperationCanceledException` too (the plan accepts it; within one run the
  token is the run's).

## Full check

`check.sh full`: FULL GREEN at 3407f91. Build -warnaserror; suite 2619/0 three times (57s, 56s, 57s) and under da-DK
(59s); pack validated against the baseline and its consumer; docs scenarios; AOT and trimmed publishes and runs;
slopwatch; `npm run docs:check`; demos built and run offline (multi-provider, coder, support).
