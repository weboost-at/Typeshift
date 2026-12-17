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
