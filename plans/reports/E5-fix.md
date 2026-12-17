# E5-fix
Commits: bc9ac062 (rulings 30-33: test comment, catch comment, class comment, second-call test), 1e016d74
(ruling 35), e73940b6 (ruling 36).
Ruling 30: reverting only the src hunk of 17094dc6 leaves `..._A_Listener_Before_It_Sees_Each_Span_Stop_Once` GREEN
(22/22 ConsoleTraceTests). The fix stays; the test carries a comment that it pins a contract .NET 11 keeps (owner call 19).
Slip: my first revert took the whole file at 17094dc6~1 (2 unrelated failures); redone with `git apply -R` of the hunk only.
File restored, status clean afterwards.
Ruling 33: test renamed Given_A_Second_Call_Only_One_Trace_Stays_Registered, ContainSingle only.
check.sh full: FULL GREEN. summary.txt shows "2 uncommitted": the orchestrator's decisions.md and plans/reports/E5.md.
