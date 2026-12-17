# MP1 report: models.md in the technical register

Branch `claude/exciting-edison-ez1nds`, 6 commits of mine (`18d0caa4` between them is the orchestrator's ledger).

## Commits

| sha | subject |
|---|---|
| c94db634 | Updated DefaultProviders scenario, tells the document's client apart (DP4 ruling 23) |
| 4597886e | Added TelemetryTests, entries of a document without a name (DP4 ruling 24) |
| 9e523040 | Updated guide pages, the handover sentence and lines over 120 columns (DP4 ruling 25) |
| d45f084a | Renamed CustomerProvider sample to StoredProvider, a provider document (plan 5.1, 4.2; models-page ruling 6) |
| d45a79c0 | Rewrote models.md, resolution tables, provider documents and cache (plan 2.5, 2.6; DP4 rulings 22, 26, 28; models-page rulings 3, 4, 5) |
| c5f025ad | Updated AGENTS.md, the fact map rows of models.md (plan 5.5) |

## Checks

`.claude/scripts/check.sh full`: FULL GREEN at c5f025ad, `artifacts/check/summary.txt` reads "c5f025ad full, 0
uncommitted". Build -warnaserror 30 s; suite 2652/0 three times (61 s, 58 s, 59 s) and under da-DK (60 s); pack
validated against the baseline; package consumer; docs scenarios; AOT and trimmed publishes and runs; slopwatch; docs
check; demos built and the three run offline. `npm run docs:check` also green after the page and after the AGENTS row.
No snapshot accepted; `PublicApi.verified.txt` and `GeneratedContract.verified.txt` unchanged.

## What changed

- **Ruling 23:** `Scenarios/DefaultProviders.cs` connects each document to its own `ScriptedChatClient` with a
  constant answer, asserts the resolved run answered from it, and adds `RunWithoutADocumentAsync` with a private
  `FreeCustomer` (plan "Free", id 8) that runs on the default client without a connector call. The settings-id run
  asserts the same split.
- **Ruling 24:** `TelemetryTests.Given_A_Resolved_Document_Without_A_Name_Its_Response_Entries_Name_Its_Kind`.
- **Ruling 25:** multi-agent.md's handover sentence rewritten (`ResearchAgent` takes the run's default: the resolved
  document, else the default provider's client; now links `#a-default-provider-per-run`), and prose lines over 120
  columns rewrapped in multi-agent.md, architecture.md, registration.md, settings-and-stores.md. how-a-run-works.md's
  only long line is its frontmatter `description`, left as it is (as are the other pages' descriptions).
  registration.md's resolver bullet now links `models.md#how-a-run-finds-its-client-and-model` (the link was
  dead for two commits until d45a79c0 added the heading).
- **Renames (5.1):** `Hosting/CustomerProvider.cs` → `StoredProvider.cs` (`StoredProvider(Guid Id, int Owner)`,
  `IStoredProviders.LoadAsync(int owner, ct)`, `SampleStoredProviders`), regions `provider-document` and
  `provider-document-run`, `Registration.cs`, `DefaultProviders.cs`, `StoredProviderResolver.cs` (settings-id local
  `owner`), the `CannedConnector` comment, and `ShownRegistrations.ConnectorAsync` with "the document's client" and
  the key-out-of-`ToString` check. `ICurrentCustomer` stays: it is the app's customer, not the provider frame.
- **models.md:** the outline of plan 2.5 in order: Providers, clients and models; How a run finds its client and model
  (Mermaid flow of 7 nodes with the resolver edge, provider table of 6 ranks with the resolver at 4, model table of
  5); Registering clients with its call table; the kept anchor and Provider documents (members table, equality,
  where a run takes a document, the danger callout); The connector; The client cache (table, option table); The
  default provider (H2, lead per ruling 22); A default provider per run (lifetime and one-per-app per ruling 26,
  links "provider document" on first use per ruling 28); Naming a model; The provider id type; Choosing at the call
  site; The summary model (call-site row); A real client, Providers from configuration, Wrapping a client (kept);
  When a provider fails (Exception and Message holds columns, three resolver rows, null connector, tool loop);
  The model policy (calls table, ruling 4's sentence); A policy at the call site (2.7 rewrite); Which failure is
  which (thread-safe bullet); Related (Diagnostics, Glossary).
- XML links of `IDefaultProviderResolver` and `WithDefaultProviderResolver` moved to `#a-default-provider-per-run`
  (ruling 5). `writing.md` gains the kept-anchor rule (ruling 3), under Links.
- AGENTS.md: the models.md row per 5.5 (plus `registration.md#the-chain` for the three chain calls), and the errors
  row's "Also mentioned in" names `models.md#when-a-provider-fails`.

New public API, diagnostics, settings, log events, exceptions: none. CHANGELOG: none (docs, tests and samples only).

## Deviations

- **Page length 1006 lines**, over the plan's "about 900". The resolver's section with its three regions (DP4) came
  after the plan's estimate; the collapsed page is about 560 lines. No section repeats another page; MP2's reviewer
  may cut the `Registering clients` call table, which overlaps the first section's table, if the owner wants fewer.
- The model policy's limits: `delay` is also at most `uint.MaxValue - 1` milliseconds (`ModelPolicy.cs:186`), so the
  table says so; plan 2.5 named only "not negative".
- The resolver's failure rows (null without a default, a document without a `Kind`, the resolver throws) were added
  to "When a provider fails", as DP plan 5.1 asks, with the words of `diagnostics.md:1301-1302`.
- Ruling 23's non-Business customer is a private class of the scenario, not a shared sample type.

## Owner calls (defaults taken)

- None new. README.md is not touched; no change to it is needed (it shows `Models.cs` regions, which did not move).

## Facts worth a docs entry

All stated on models.md now. The client cache's cancellation row (fact 14) rests on MP0's test, which models-page
ruling 8 says may skip the retry branch; MP2 tightens that test, the page's row stays.

## Not checked, slips, risks

- The Mermaid flow was not looked at in `npm run docs:dev`; the site build passed.
- No `humanizer` skill run; I reread the lead, the section intros and ruling 22's sentences against `writing.md`.
- Other pages still link `models.md#providers-your-customers-bring` (diagnostics.md, glossary.md, registration.md,
  what-is-typeshift.md, src XML of `ChatProvider`, `IChatProviderConnector`, `AgentHost.WithProvider`,
  `WithProviderConnector`); the explicit anchor keeps them working, and MP2 moves them (plan 5.2, 5.4).
- The glossary row "Default provider" agrees with the lead; the Connector and Provider document rows still say
  "Providers your customers bring" (MP2, ruling 7).
