# Decisions: a default provider resolved for each run

Answers and rulings, newest section last. A ruling is precise enough for a builder that never saw the review it
answers; every rejection says why.

## Owner calls of the plan (ruled 2026-12-16, planning session)

1. **7.1 Default, not override.** Taken as the plan proposes: the resolver answers only a run in which no layer names
   a provider, so an agent's `WithProvider(key)` in code and a user's stored `Settings.Provider` win. It follows the
   owner's words "as the default provider" and D63. The alternative (an implicit call-site provider that serves the
   whole run) is listed in `plans/owner-calls.md`.
2. **7.2 Keep alpha.8's behavior for declared provider fallbacks.** The planner proposed skipping an agent's declared
   `FallbackToProvider`/`FallbackTo` rules while a run is on a provider document. Rejected for 1.0.0-beta.1:
   - the models page's new frame treats a document as any provider your app learns at run time, often its own, so
     skipping every declared fallback on a document would surprise an app whose resolver names its own provider;
   - the owner asked for a policy that is "overridable at run time", and the call site already overrides it by handing
     a policy (`host.WithModelPolicy(...)`);
   - the policy is `[Experimental]`, so an opt-in skip can still follow in a minor.

   So S3 (plan 6.3), the D89 amendment (plan 5.4), R15 and the Breaking line of plan 5.5 are not built. S2 adds one
   test that pins the kept behavior, `Given_A_Run_On_A_Resolved_Document_A_Declared_Provider_Fallback_Applies`, in
   `ModelPolicyRunTests` or the class the plan's 4.4 names for policy tests. The models page states it (plan
   `plans/models-page/plan.md`, "The model policy"): a fallback declared in an agent's code applies whichever
   provider the run is on; a call site that must stay on its document hands a policy of its own. Listed in
   `plans/owner-calls.md` so the owner can overturn it.
3. **7.3 as the plan decided:** the alpha.8 item "a loader from a settings id to a provider document" is covered by
   `DefaultProviderRequest.TryGetSettingsId<TId>`; null falls to the static default; documents only; asked once per
   run on first need; scoped; one resolver per app; stable, not `[Experimental]`; no new log event or span tag.
4. **The resolver's place on the models page** is ruled in `plans/models-page/decisions.md`, ruling 5: the heading
   `### A default provider per run` under `## The default provider`, not plan 5.1's proposal. DP1's XML links point at
   `#the-default-provider`, which exists today; MP1 moves them.

## Review of the ledger (ruled 2026-12-16, planning session)

5. **DP1 is two slices.** DP1a: plan 6.1 with only these tests of 4.2, the first fourteen of its list, from
   `Given_A_Resolver_A_Run_That_Names_No_Provider_Runs_On_Its_Document` to
   `Given_A_Resolver_And_No_Connector_The_Run_Fails_Naming_The_Registration`; plus 4.1, 4.3 and, of 4.4, the
   registration tests only. DP1b: the other twelve tests of 4.2 and the rows of `docs/guide/diagnostics.md` (5.2's
   slice-1 rows), with whatever fix they show. Both on the strongest model.
6. **DP4's sample names** drop the customer frame from the start: its classes are `StoredProviderResolver` and
   `SettingsProviderResolver` (not `CustomerAccounts` and `SettingsAccounts`) in `Hosting/StoredProviderResolver.cs`,
   over today's `ICustomerProviders` and `CustomerProvider`, which MP1 renames everywhere, DP4's files included. The
   registration region sits in DP4's own `Scenarios/DefaultProviders.cs`, never in `Scenarios/Models.cs`, whose
   `openai-chat-client` region README.md shows. Plan 5.1's "Strict bring-your-own-key" reads "an app that must never
   fall back to its own account registers no static default" on the page.

## DP1a review (ruled 2026-12-16, phase 1 session)

Range `3425c6e..3407f91`, reviewer on opus: no high or medium findings. Four low; the accepted ones ride at the front
of DP1b.

7. **Accepted (low): a waiter never inherits the starter's cancellation.** `RunDefaultProvider.GetAsync` (~line 34):
   a waiter awaits `resolving.WaitAsync(ct)` on a task the starter's token cancels, so a waiter with a live token gets
   `OperationCanceledException`. Unreachable today (the start check asks once, before any sub-agent), but sub-agents
   run concurrently in S2's paths. Fix: when the awaited task ends cancelled and the waiter's own `ct` is not
   cancelled, the waiter asks again (`GetAsync` once more, which starts a new resolution since a cancelled task is not
   kept). Test in `RunDefaultProviderTests`:
   `Given_A_Waiter_Whose_Starter_Was_Cancelled_It_Asks_Again`, gated with `TaskCompletionSource`, asserting the
   waiter gets the provider and the resolver was asked twice.
8. **Accepted (low): `DefaultProviderRequest.Agent` on the raw path.** On the raw path the holder is built in
   `ResolveOptionsAsync` with the raw host's agent before the conversation's answering agent (D34) is known, so the
   XML doc's promise "the one that answers its conversation in its place" does not hold there. Fix: the doc sentence
   names the raw path (the raw host's agent), and DP1b's `Given_A_Resolver_It_Is_Asked_With_The_Agent_Of_The_Run`
   pins the host path; no behavior change.
9. **Accepted (low): `CreateChatClientAsync`'s `<exception cref="InvalidOperationException">`** (`AgentHost.cs`
   ~line 1140) adds the clause "or your resolver named a document without a Kind", as `ResolveOptionsAsync`'s does
   (~line 942). No test: `PublicApiDocumentationTests` already holds for the type.
10. **Noted: C1 ruling 1 was moot.** `SyntaxNode.ToString()` already leaves trivia out, so `8a82f70`'s `.Trim()`
    changes nothing. Kept: harmless, and reverting is a commit for nothing.

## DP1b hand-back (ruled 2026-12-16, phase 1 session)

11. **Rejected: the Kind clause in the generated host members' `<exception>` tags.** The builder left `RunAsync` and
    the other generated members with their generic `InvalidOperationException` tag. Their tag already names the type,
    and the row of `diagnostics.md#errors-at-run-time` carries the message; adding one clause would change every
    agent snapshot for a tooltip. Not built.
12. **Noted: `f1da7ff`'s subject is 73 characters**, one over the limit. History is not rewritten for it.

## DP1b review (ruled 2026-12-16, phase 1 session)

Range `17d9b82..fa411b8` without `plans/`, reviewer on sonnet: no high or medium findings.

13. **Rejected (low): the attribution trailer.** `Claude Opus 5.5` is the line the orchestrator's session gives every
    commit of this build; the reviewer compared it with its own model.
14. **Accepted (low): two rows of `diagnostics.md#errors-at-run-time` overlap.** The first row of the default-provider
    block (~line 1299) also names "your default provider resolver named none", the case the second row exists for.
    Fix: the first row keeps the no-resolver cause and fix only; the second carries the resolver case. Both rows keep
    quoting words their messages always hold, so `RunTimeErrorTests` stays the proof. Rides at the front of DP2.
15. **Rejected (low): one `<exception>` docs change in two commits** (`53abbb0`, `fa411b8`). History is not rewritten.

## DP2 review (ruled 2026-12-16, phase 1 session)

Range `20a9498..d3bdaea` without `plans/`, reviewer on sonnet: nothing high. The accepted items ride at the front of
DP4.

16. **Rejected (medium): three subjects over 72 characters** (`abd1e4e` 81, `0cdd713` 77, `0188e7c` 73). They are
    pushed on the session branch, and history is not rewritten. From DP4 on, every builder brief says a subject over 72
    characters is never committed: the `git-commit` lint must pass.
17. **Rejected (low): the summary test's `Connections.Single()`.** The test's proof is `Models` empty and
    `Request(2)`; no default `IChatClient` is registered in these bases, so a summary off the document would throw.
18. **Accepted (low): `SubAgentTests.cs` ~line 136** awaits `ChatClient.RequestedAsync(3)` without `.WaitAsync(Ct)`.
    Fix: add `.WaitAsync(Ct)` there (only the new test; the older lines 508 and 855 stay, they predate the build).
19. **Accepted (low): the literal `"scripted"`** in `Given_A_Resolver_A_Sub_Agent_That_Names_A_Provider_Keeps_It`
    becomes the agent's constant (`KeyedTenantLeadAgent.ModelProvider` or what the fixture names). `CompactionTests`'
    use of `Data.Agent.CompanyName` as a key is rejected: cosmetic.
20. **Accepted (low): R12 for entries.** A new test in `TelemetryTests` or the class that reads stored entries,
    `Given_A_Resolved_Document_Its_Response_Entries_Name_It`, asserts a run on a resolved document stores response
    entries carrying the document's `Name ?? Kind` (plan §3.1 R12), not its key.
21. **Rejected (low): one run that combines the three "ask once" paths.** The plan does not ask for it; each path is
    pinned, and the holder is one per run by construction (DP1a review).

## Review of DP4 (ruled 2026-12-16, phase 2 session; reviewer sonnet, range `957ac21..be1aa6a`)

22. **Accepted (medium): the lead and the intro of `### The default provider` contradict the resolver.** MP1, which
    rewrites models.md, writes both so a run without a provider takes the resolver's document first, then the
    registered default, linking `#a-default-provider-per-run`. Proof: the docs check, and the reviewer of MP1 reads
    the lead against the glossary row "Default provider".
23. **Accepted (medium): the scenario cannot tell the document's client from the default.** MP1 (which renames the
    sample files, models-page ruling 6) first gives `Scenarios/DefaultProviders.cs` a connector-returned client the
    scenario tells apart (a second scripted client with its own answer), asserts the run on the resolved document
    answered from it, and adds a non-Business customer that runs on the default client.
24. **Accepted (low): the `Kind` arm of R12 for entries is unpinned.** MP1's first step adds
    `Given_A_Resolved_Document_Without_A_Name_Its_Response_Entries_Name_Its_Kind` beside the test of ruling 20.
    Verified: no test reads `Kind` from a stored entry.
25. **Accepted (low): broken grammar in `multi-agent.md`'s handover sentence and prose lines over 120 columns** in
    `multi-agent.md`, `architecture.md`, `registration.md`, `settings-and-stores.md`, `how-a-run-works.md`. MP1's
    first step rewrites the sentence and rewraps those lines at 120.
26. **Accepted (low): models.md does not state the resolver's lifetime and the one-per-app rule.** MP1 states both in
    `### A default provider per run`, from plan §5.1's first fact, linking registration.md's row for the table.
27. **Rejected (low): the section's level.** `### A default provider per run` is the sibling H3 the outline of
    models-page plan §2.5 gives; ruling 5's anchor holds. MP1's outline decides the final level.
28. **Accepted (low): documents used before they are defined.** MP1's outline (plan §2.5) orders the page; its
    builder makes sure `### A default provider per run` links "Provider documents" on first use of the term.
