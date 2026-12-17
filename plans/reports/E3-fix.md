# E3-fix report

Branch claude/exciting-edison-ez1nds, 6 commits 17094dc6..aeea0e23, not pushed.

## Commits
- 17094dc6 Updated ConsoleTrace.cs, a failed write stops the trace only (ruling 18)
- c7c14d51 Updated ConsoleTrace.cs, a failure's message of two lines stays one (ruling 23)
- d1412002 Updated ConsoleTraceTests.cs, a run and a second call are checked (rulings 19, 20)
- c6afebcd Updated ConsoleTraceTests.cs, every line kind of the page is tested (ruling 24)
- ddb0c4c3 Updated observability.md, the console trace states what tests cover (rulings 21, 22, 24 traceparent)
- aeea0e23 Updated decisions.md, D94's line on CallId wrapped within 120 columns (ruling 25)

## Checks
`check.sh full`: FULL GREEN at aeea0e23 (`artifacts/check/summary.txt` reads "aeea0e23 full, 2 uncommitted": the two
uncommitted files are the orchestrator's `plans/extras-and-release/decisions.md` and `plans/master-sequence.md`).
Suite 2691/0 in each of three runs (about 45 s each) and under da-DK. Build -warnaserror, slopwatch, docs:check,
pack against alpha.8, AOT and trimmed publishes and runs, demos, performance tool: all PASS. No snapshot changed,
PublicApi unchanged, AllocationBudgetTests budgets unchanged.

## Per ruling
- 18: catches set only `_stopped = true`; the container disposes the listener. Test
  `Given_A_Writer_That_Throws_Mid_Run_A_Listener_Before_It_Sees_Each_Span_Stop_Once` (`FailingWriter` takes a count
  of lines now). **Deviation: the test did not fail before the fix.** On .NET 11.0.0, disposing a listener inside
  `ActivityStopped` neither re-notifies earlier listeners nor skips later ones (verified with a standalone probe:
  listeners before and after the disposing one each saw every span once). The fix is kept, since it no longer
  depends on DiagnosticSource's iteration; the test guards the contract. No CHANGELOG change: nothing a user of
  .NET 11 can observe changed.
- 19: the constant-only test is replaced by `Given_The_Trace_As_The_Only_Listener_A_Run_Is_Not_Recorded`, which
  captures `Activity.Current` in a chat-client middleware and walks to the run span. `ConsoleTraceTests` now runs in
  a new non-parallel collection `SpanListeners` (`tests/Typeshift.Tests/Testing/SpanListeners.cs`), since any other
  test's recording listener would record the run. `ConsoleTrace.Sample` is private again. Seen failing with
  `AllDataAndRecorded`.
- 20: second-call test also asserts `runtime.Services.GetServices<ConsoleTrace>()` holds one. Seen failing without
  `RemoveAll`.
- 23: `OneLine` replaces CR/LF in `ToolOf`, `EndOf` and `Cut`. Two tests (tool and run, message "a\r\nb"), seen
  failing without the fix.
- 24: tests for the fallback, settled decision, plan and question lines; to reach the asking agent the class derives
  from `QuestionTestBase` (was `MultiAgentTestBase`; the sub-agent test still uses `HelperClient`, which both
  provide). The `traceparent` sentence is dropped from observability.md (untested HttpClient behavior).
- 21, 22: wording as ruled; the XML doc now says tool arguments and results, matching the CHANGELOG.
- 25: D94's 184-column line rewrapped. Line 2519 of decisions.md (another entry) is 121 columns, left alone.

## New
No public API, diagnostics, settings, log events or exceptions. New test helper: `SpanListeners` collection.

## Not checked, risks
- The class now runs alone after the parallel collections: about 22 tests, a second or two more wall time.
- Ruling 18's premise may hold on another DiagnosticSource; nobody can observe it on net11.0 today.
