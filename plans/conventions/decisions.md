# Decisions: the code-structure rules a test can hold

Rulings on reviews, newest section last.

## C1 review (ruled 2026-12-16, phase 1 session)

Range `f4ef857..770c404`, reviewer on sonnet: no high or medium findings.

1. **Accepted (low): the namespace check reads the name without trivia.** `SourceConventionTests.cs` ~line 106
   compares `declaration.Name.ToString()`, whose trailing trivia makes a block-scoped `namespace X` read as `"X\n"`
   and print a misleading hint. Fix: compare `declaration.Name.ToString().Trim()` (or the name without trivia). No new
   test: the existing test covers the comparison, and IDE0161 already bans block scopes. Rides at the front of DP1a.
2. **Rejected (low): the `\\` split in `NamespaceOf`.** Harmless, and `RepositoryFiles.Find` already returns `/`
   paths; the green Windows leg is the check. Not worth a commit.
3. **Rejected (low): no planted-violation proof in the commit.** Plan §4 asks for the proof in the report, not the
   commit; `plans/reports/C1.md` and the hand-back state it (a planted `#region` and a wrong namespace in
   `TrackingNames.cs` each failed with a path:line message).

Later note (DP1a review): item 1's premise does not hold, since `SyntaxNode.ToString()` leaves trivia out; `8a82f70`
is kept as harmless (`default-provider/decisions.md` 10).
