# Decisions: Typeshift against plain Microsoft.Extensions.AI (phase 7)

Answers and rulings on `plans/perf-compare/plan.md`, newest section last. Never write the endpoint's URL, its host
or the key into this file or any other file of the repository. The model ids and the owner's prices may stand here
(`plans/live-provider/decisions.md` 2 and "Endpoint").

## Owner calls of the plan (defaults taken 2026-12-17, planning; the owner may overturn any in `owner-calls.md`)

1. **Budget: 20 EUR for phase 7, at most 5 EUR per invocation**, enforced by the tool's EUR caps as compiled defaults:
   `RunEur` 5.00, `BudgetEur` 21.00 over the whole ledger (20 for phase 7, the about 0.02 EUR of earlier runs, the
   rest kept for the release-time smoke). A variable still only lowers a cap. Token caps become runaway guards (40
   million input and 4 million output per invocation, 200 million and 20 million in the ledger), 5,000 requests per
   invocation, 120 minutes of wall time. 5 EUR buys 75.8 million input or 12.6 million output tokens on
   `qwen/qwen4-35b-a3b` and 41.7 million or 10.4 million on `z-ai/glm-5.3-flash`, uncached; a planned invocation
   reserves about 8 million input and 0.67 million output tokens (0.79 EUR qwen, 1.28 EUR glm at worst).
2. **Prices are required for `--spend` and priced per model.** `TYPESHIFT_LIVE_PRICE_INPUT`, `_OUTPUT`, `_CACHED` for
   `TYPESHIFT_LIVE_MODEL` and the same with `_2` for `TYPESHIFT_LIVE_MODEL_2`, in EUR per million with a decimal
   point: qwen 0.066, 0.396, 0.012; glm 0.12, 0.48, 0.03. Each request is priced by the model it names; a request to an
   unpriced model never leaves. The orchestrator offers once to save the six variables on the environment.
3. **A is plain Microsoft.Extensions.AI as an app writes it.** The Typeshift-shaped raw pipeline (`Rig.RawAsync`,
   `AuthorNamed`, `RawPipeline`) is removed; the "same bytes" check becomes the printed list of what Typeshift adds.
4. **Handoff, the model policy, approvals and `ask_user` stay Typeshift-only rows**, labelled so: a hand-written
   equivalent would reimplement Typeshift rather than measure it.
5. **Compaction compares with M.E.AI's `SummarizingChatReducer`**, labelled "different algorithms, same job". If
   10.11.1 cannot summarize the seeded history in one call, M6 stays Typeshift-only with that reason.
6. **Live sizes:** both models, two invocations each, at the plan's §3 sizes, the longest history 1,600 entries (about
   72k input tokens) unless the model's context is smaller. A third invocation per model only when the first two
   disagree and the ledger allows.
7. **The comparison tables move to `docs/guide/performance.md`**, the canonical page; `status.md#measurements` keeps
   the smoke's verdicts, the ledger balance and a link. This rewrites a section, not a page.
8. **The page publishes EUR per 1,000 runs** at the dated prices, naming the model id, never the vendor or the URL.
9. **The page is "Performance" in the Concepts group**, after "How a run works", from the concept template.
10. **D93 is edited in place** in PC5's commit: A is plain Microsoft.Extensions.AI, the numbers live on the guide
    page, live caps are in EUR per model.
11. **Phase 7 lands after E5's release preparation and before the tag.** It touches no library code, public API,
    stamp or changelog; the orchestrator refreshes the release checklist's measurement line and `measure live`'s
    note (live-provider ruling 70) once PC6 has run.

## Orchestrator, 2026-12-17 (phase 6 session, after the plan)

12. **The owner said the tests "can use much more tokens" than expected.** The plan's expected 2.8 EUR stays the
    floor. PC6 adds invocations (up to four per model) while a row's confidence interval is wider than 10% of its
    median and the phase stays under 20 EUR; its report says how many ran and why.
13. **Rulings 1-11 are taken as the safe defaults** and listed in `owner-calls.md`; the owner reviews them with the
    release pull request.

## Orchestrator, PC1 hand-back (2026-12-17)

14. **`measure M1` alone exits 1 for instability only** (warm-up when M1 starts the process; stable after M0 in a full
    run). Default: warm-up unchanged (LP ruling 22); an exit for `unstable` rows is not a slice failure. Listed in
    `owner-calls.md`.
15. **C1's one allowed difference is `$.messages[n].name`**, the agent's name Typeshift sets on its answers; tool
    names, descriptions and schemas match byte for byte. Accepted; the page (PC5) lists it as what Typeshift adds.
16. **Live L2-L4 already use the plain pipeline** since `Rig.RawAsync` is gone; PC4 reworks them. Accepted.

## Review of PC1 (`cecf7cde..26840632`, reviewer sonnet, no high severity)

17. **C7 tokenizer holes (medium): accepted.** Handle `$"` interpolation holes, `"""` raw and `@""` verbatim strings,
    and recurse into subfolders of `Plain/` (no Roslyn reference in the tool, so no syntax tree). A test in `check`
    feeds each shape with a forbidden name and expects C7 to fail. Extension members outside the forbidden type names:
    rejected for now, C1's byte comparison catches what they would change on the wire.
18. **Outcome extraction inside the measured region (medium): accepted.** `Run` returns the raw response or the
    collected updates; the `RunOutcome` is built after wall, bytes and CPU are read. Time to first update from the
    Sampler's clock. Proven by `check` (the outcome path still yields parity) and an unchanged M1 call count.
19. **`Parity.Of` drops unequal counts and passes when no outcome was read (low): accepted.** A count mismatch is a
    diverging pair; a row with an A and no outcome fails `check`. The check covers every row with an A, PC2's
    included.
20. **C1's allowed `name` path on any role (low): accepted.** Allowed only where `role` at that index is `assistant`.
    Docs say "values match", not "bytes".
21. **C1 skips M4 at 8 rounds (low): accepted**, one more case in C1.

Fixes 17-21 go to PC3's builder as its first step (PC2 was already running).
