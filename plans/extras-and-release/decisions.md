# Decisions: the three extras and the 1.0.0-beta.1 release

Answers and rulings, newest section last.

## Owner calls of the plan (ruled 2026-12-16, planning session)

1. **README beta wording (7.1):** E5 edits `docs/guide/what-is-typeshift.md` and `src/Typeshift/PACKAGE.md` and only
   proposes the README text of plan 4.4 item 9; the proposal goes into `plans/owner-calls.md`.
2. **The package validation baseline (7.2):** after each release the next session sets
   `PackageValidationBaselineVersion` to that release, `1.0.0-beta.1` first, so a later beta cannot take back an
   earlier beta's addition. E5 writes the rule into `docs/contributing/releasing.md`; the switch itself waits until
   nuget.org lists the package (release checklist, last item).
3. **Merging the build branch (7.3):** a pull request to `main`, merged without squashing, so CI's Windows and macOS
   legs and the pack run before the merge. The orchestrator opens it only when the owner says so.
4. **The changelog date (7.4):** E5 dates `## [1.0.0-beta.1]` with its own day; the owner fixes it on `main` when the
   tag comes later.
5. **E0 is built** in the planning session: `check.sh full` runs `dotnet pack` (package validation against the
   baseline) and the package consumer after the da-DK run.
6. **The order of the milestone** puts the owner's three items first: the extras (E1 to E4) run after the
   performance tool, before the release slice E5. Their files overlap the default-provider slices
   (`TypeshiftBuilder.cs`, `registration.md`, `CHANGELOG.md`), which land first.

## Review of the ledger (ruled 2026-12-16, planning session)

7. **Decision numbers:** LP3 lands first and takes D93, so the plan's D93 (6.1, its mentions in 1.6 and D81's
   amended sentence) is **D94** and its D94 (6.2) is **D95**. Code comments cite the numbers they land with.
8. **E5 is reviewed in its own session**: the orchestrator runs E5's reviewer right after the hand-back, rules, and
   has the accepted fixes built before it writes `STATE` `done`.
9. **E5 does not commit `plans/release-checklist.md`**: it reports the numbers, and the orchestrator writes them into
   the checklist. E5 spends nothing on the live provider.

## Review of E1 (opus, 2026-12-17, phase 5 session): 0 high, 2 medium, 2 low

10. **Accepted (medium): `CallId` is said to be "the id its FunctionCallContent carries in the same response".**
    False in the waiting branch of `ConversationChatClient` (verified: `Asking(waiting, messageId: null)` carries no
    call). Fix: say "the id of the call, in the response that asked for it" in `DecisionRequestContent.cs`'s XML
    doc, the CHANGELOG line and `chat-endpoint.md`'s last bullet of "Serialize a whole response". Rides in E3.
11. **Accepted (medium): `AddTypeshiftContentTypes()` adds Microsoft.Extensions.AI's contracts only when the options
    have no resolver** (verified at `TypeshiftExtensions.cs:115`). An AOT web app whose own context sits in the
    chain gets no `ChatResponse` contract and throws `NotSupportedException`. Safe default: always combine
    `existing, AIJsonUtilities.DefaultOptions.TypeInfoResolver, ours`, in that order (the app keeps precedence,
    Microsoft.Extensions.AI fills its own types, ours last), `existing` skipped when null. Test: options whose
    resolver is only an app context without Microsoft.Extensions.AI's types write a `ChatResponse` holding a
    decision with `$type` `decisionRequest`; it fails on the old code. The XML doc and `chat-endpoint.md` say what
    the call adds. Rides in E3, first.
12. **Rejected (low): B5 asserts an `init` property left unset is null.** It pins the public contract of a content
    the app builds itself; plan 1.5 asks for it.
13. **Accepted (low): `chat-endpoint.md` says a `LoggingChatClient` at trace level serializes contents,** which no
    test or sample shows. Fix: drop it from the page; D94 keeps it as context. Rides in E3.

## Review of E2 (sonnet, 2026-12-17, phase 5 session): 0 high/medium, 4 low

14. **Rejected (low): a 157-character line in `chat-endpoint.md`.** `docs:check` passed in E2's FULL GREEN; the
    docs rules set no wrap width for prose.
15. **Accepted (low): the page and the CHANGELOG promise what a generic AG-UI frontend shows,** which no scenario
    checks. Fix: say the interrupt uses AG-UI's tool approval fields; drop what a frontend does with them. Rides in E4.
16. **Accepted (low): a decision without `CallId` (content the app made) no longer becomes an interrupt.** Safe
    default: such a decision maps to the interrupt it had before E2, so no decision is dropped; a scenario or the
    page's sentence states it only if a check covers it. Rides in E4.
17. **Accepted (low): `MeasureChecks`' comment says "every run of L4 called the tool"; the check requires at least
    one.** Fix: reword the comment to what the check does (ruling 64 only asks that the row say how many). Rides in E4.

## Review of E3 (opus, 2026-12-17, phase 5 session): 0 high, 1 medium, 7 low

18. **Accepted (medium): `ConsoleTrace`'s catches call `Dispose()`, which disposes the listener inside the runtime's
    stop-handler loop** (verified: `ConsoleTrace.cs:50,72` at cde5dbe0). .NET restarts that loop when the list
    changes, so a listener registered before ours (an exporter) sees `ActivityStopped` twice: a span exported twice
    when the console pipe closes mid-run. Fix: both catches set only `_stopped = true`; the container disposes the
    listener. Test: a writer that fails on its second line, with a recording listener registered first, sees each
    span stop once. Goes to the E3-fix builder (strongest), first.
19. **Accepted (low): the sampling test checks the constant only.** Fix: run an agent with the trace as the only
    listener and assert the run span is not `Recorded`. E3-fix.
20. **Accepted (low): the second-call test passes without `RemoveAll`.** Fix: also assert
    `GetServices<ConsoleTrace>()` holds one entry. E3-fix.
21. **Accepted (low): observability.md says an exception's message always appears;** a failed model call prints only
    `error.type`. Fix: "a failed tool's or run's exception message". E3-fix.
22. **Accepted (low): `WithConsoleTrace`'s XML doc says messages appear where spans carry them, and its `writer`
    param attaches the example to null.** Fix: "Tool arguments and results appear only ..."; "the writer, such as
    `Console.Error`; null for `Console.Out`". E3-fix.
23. **Accepted (low): `ToolOf` and `EndOf` print `StatusDescription` without the CR/LF replacement,** so a multi-line
    message leaves an untagged line. Fix: the same replacement as `Cut`; a test with a two-line exception message.
    E3-fix.
24. **Accepted (low), safe default for an owner call: the page and CHANGELOG state fallback, settled-decision, plan
    and question lines no test covers.** Default: the page states nothing untested; add a test per line kind the page
    names, or drop the sentence. The `traceparent` note likewise. E3-fix.
25. **Rejected (low): 1697b3ee edits D94 apart from its code commit.** Both landed in one slice; history is not
    rewritten. Its line past 120 columns is rewrapped by E3-fix.

## Review of E4 (sonnet, 2026-12-17, phase 5 session): 0 high/medium, 3 low (+1 note)

26. **Rejected (low): 26fa53cc deletes `ConsoleSpans.cs` before the demos stop naming it.** The tip builds, the
    demos are outside the solution, and history on the branch is not rewritten.
27. **No code (low): the null-`CallId` branch is shown only in the snippet,** as ruling 16 asked.
28. **Accepted (low): the AOT sample's traced run checks only a non-empty answer.** Fix: `Expect` the traced run's
    text equals the first run's. Rides in E5, first.
29. **Rejected (note): the commit trailer names a model the reviewer did not expect.** Builders copy the attribution
    lines of the orchestrator's system reminder verbatim, as `RESUME.md` says.

## Review of E3-fix (opus, 2026-12-17, phase 6 session): 0 high, 1 medium, 3 low

30. **Accepted (medium): ruling 18's test was never seen failing.** Fix: the builder reverts only the src hunk of
    17094dc6 locally (not committed), runs `..._A_Listener_Before_It_Sees_Each_Span_Stop_Once`, restores, and
    records red or green in its report. Green: the fix stays as contract (safe default) and the test's comment says
    it pins a contract .NET 11 keeps; owner call 19. Rides with E5's review fixes.
31. **Accepted (low): the catch comment in `ConsoleTrace.cs` omits that a stopped trace's listener keeps sampling
    `AllData` until the container is disposed.** Fix: half a sentence there. Rides with E5's review fixes.
32. **Accepted (low): the `SpanListeners` collection serialises all of `ConsoleTraceTests`, and its comment names one
    reason.** Fix: one clause at `ConsoleTraceTests.cs` class comment naming both (sampling, and ruling 18's
    `RecordedActivities` seeing no other test's spans). Rides with E5's review fixes.
33. **Accepted (low): the second-call test's first two assertions pass without `RemoveAll`.** Fix: keep only
    `ContainSingle` and name the test for it (one rule per test). Rides with E5's review fixes.

## Review of E5 (sonnet, 2026-12-17, phase 6 session): 0 high, 1 medium, 3 low

34. **Accepted (medium): two commit subjects over 72 characters.** Fixed by the orchestrator before any push: the
    unpushed range reworded by `--msg-filter` (trees unchanged), now `710c5483` and `52d72094`.
35. **Accepted (low): `docs/contributing/releasing.md:15` runs 170 columns.** Fix: rewrap at 120. E5-fix.
36. **Accepted (low): `Directory.Build.props:23` comment names `0.1.0-alpha.0.N` for untagged builds,** stale once
    `v1.0.0-beta.1` exists. Fix: say untagged builds take the next patch's prerelease after the last tag, without a
    version number. E5-fix.
37. **Rejected (low): trailers name Opus 5.5.** They are the orchestrator's attribution lines, copied verbatim as
    `RESUME.md` says; the reviewer's expectation was wrong.
