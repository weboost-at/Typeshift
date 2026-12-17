# Decisions: the models page, technical

Answers and rulings, newest section last.

## Owner calls of the plan (ruled 2026-12-16, planning session)

1. **"In general, a more technical oriented docs page" means `docs/guide/models.md`.** The other guide pages change
   only where a sentence links to or repeats a fact of models.md (plan 5.2). The plan's rules of 2.1 go to the owner
   as a proposal for `docs/contributing/writing.md`, listed in `plans/owner-calls.md`, together with the candidates of
   plan 5.3.
2. **One page.** The model policy stays on models.md; no new page (a new page needs the owner).
3. **The old anchor stays.** `<a id="providers-your-customers-bring"></a>` sits above "Provider documents", since
   the published 0.1.0-alpha.8 XML docs link it, and `docs/contributing/writing.md` gains one rule: an explicit
   anchor kept for published XML docs is never removed. `#the-model-policy` keeps its exact heading, since alpha.8's
   `[Experimental]` attributes link it.
4. **Declared provider fallbacks apply on a document** (`plans/default-provider/decisions.md`, ruling 2): "The model
   policy" says so in one sentence, and says that a call site that must stay on its document hands a policy.
5. **The resolver's section** is `### A default provider per run` (`#a-default-provider-per-run`), under
   `## The default provider`, as plan 2.6 places it: a reader looking for the default provider finds it there, and it
   is one in the owner's words. This overrides the heading and place `plans/default-provider/plan.md` 5.1 proposes
   ("Resolving the default provider", after "The connector"); that section's facts list is what this section states.
   DP1 points the resolver's XML links at `#the-default-provider`; MP1 moves them to the new anchor in the commit that
   adds it.

## Review of the ledger (ruled 2026-12-16, planning session)

6. **MP1's rename covers DP4's files** (`Hosting/StoredProviderResolver.cs`, `Scenarios/DefaultProviders.cs`; see
   `plans/default-provider/decisions.md` 6). The resolver's regions stay in those files, not in `Scenarios/Models.cs`
   (plan 2.6 named it), since README.md shows a region of that file and mdsnippets would rewrite README.
7. **MP2 keeps what DP added.** The replacement texts of plan 5.2 and 5.4 (the glossary rows Connector and Provider
   document; the summaries in `ChatProvider.cs`, `IChatProviderConnector.cs` and `AgentHost.cs` `WithProvider`) were
   written before DP1 and DP4 added the resolver to the same lines: MP2 merges them and keeps every clause about the
   resolver.

## Review of MP0 (ruled 2026-12-16, phase 2 session; reviewer sonnet, range `b82b044..3f44f80`)

8. **Accepted (low): the cancellation test may skip the retry branch it guards (fact 14).** Not an owner call: the
   safe default is a deterministic test. MP2's first step pins the shared-entry interleaving: `Connections` signals
   each connection entered (by index, finding 3), and the test asserts the waiting run is still pending, holding
   the first connection's entry, before it cancels. Proof: the test fails with the retry branch of
   `ProviderClients.GetAsync` removed (the builder checks this once locally and restores it).
9. **Accepted (low): the cancelled run's outcome is unasserted.** Same test: assert the recorded exception is an
   `OperationCanceledException`.
10. **Accepted (low): `Entered` marks only the first connection.** Folded into 8.

## Review of MP1 (ruled 2026-12-16, phase 2 session; reviewer sonnet, range `c94db63..c5f025a`)

11. **Accepted (medium): the `provider-document-run` check of `Scenarios/RunningAgents.cs` cannot fail if the
    document is ignored.** Give that scenario's connector a client with its own answer and compare against it, as
    `DefaultProviders` does. Rides in front of LP1.
12. **Accepted (low): "When a provider fails" quotes the messages `diagnostics.md#errors-at-run-time` quotes**, and
    no test guards the copy. One fact, one page: the table keeps the exception and the cause and links the
    diagnostics row instead of quoting the words; the fact-map row of AGENTS.md drops models.md as a place that
    repeats them. Rides in front of LP1.
13. **Accepted (low): the `AddChatClient` row of "Registering clients"** reads "unless the resolver's document or
    the default provider's key takes the run". Rides in front of LP1.
14. **Accepted (low): two facts stated three times on models.md** (a call-site document wins over the resolver,
    which is not asked; a call-site provider serves the whole run). Kept in the rules list, linked from the other
    sections. Rides in front of LP1.
15. **Accepted (low): four pages keep the old link text "Providers your customers bring".** MP2's scope (§5.2);
    the reviewer of MP2 checks it. If MP2 missed it, it rides in front of LP1.
16. **Accepted as a deviation (low): models.md is 1006 lines against about 900.** Snippets and tables; not trimmed.

## Review of MP2 (ruled 2026-12-16, phase 3 session)

Reviewer (sonnet) on `8b2cf592~1..3c9675fb`: 0 high/medium, 6 low. Anchors, ruling 15, XML docs links, quoted words
of diagnostics.md and the README checked clean. All six ride in front of LP2.

17. **Accepted (low): `ChatClientResolutionTests` pending check cannot prove the waiting run joined the first
    connection** (`waiting.IsCompleted` is also false before it reaches `ProviderClients.GetAsync`). Before the
    cancel, assert the connector's count is still 1 and prove the join with a gate the test owns (for example a
    connector or `ProviderClients` seam already internal); add no public API. Proof: remove the retry catch, the test
    fails; make the waiting run start after the cancel, the test fails.
18. **Accepted (low): `Support/Connectors.cs` `Enter()` reads `Count - 1` of a list `Add` writes without a lock.**
    Take the index from the `Add` under one lock. Latent today.
19. **Accepted (low): `what-is-typeshift.md` before-you-ship line reads as "register none, or register a resolver".**
    Reword: register no default provider of your own that serves a run your code forgot to hand a document, unless
    it is a resolver that loads the document from the request's scope.
20. **Accepted in part (low): `chat-endpoint.md:59-62` "leaves it to the default provider per run" is vague.** No
    restatement of the order (ruling 14 keeps it in models.md's rules list): link that rule from the clause.
21. **Accepted (low): `builders.md` `WithProvider` Default cell still names "the client registered for every agent".**
    The cell becomes the default provider, linked; the sentence in "Sets" drops the repeat.
22. **Accepted (low): glossary "Provider document" repeats the Connector row and the resolver clause.** Drop the
    connector clause there; keep one link to models.md#provider-documents.
