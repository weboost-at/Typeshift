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
