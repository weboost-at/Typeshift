# Plan: the code-structure rules a test can hold

The owner's skills now include `csharp-code-structure`, whose rules a pattern can check run as convention tests
(`~/.claude/skills/csharp-code-structure/references/convention-tests.md`). The planning session compared each with this
repository (counts over src, samples, tools and demos at `d05279f`). Most collide with the repository's own rules or
with public types that may no longer move (D91), so only two become tests. No public API, no changelog line.

## 1. What is checked today

`tests/Typeshift.Generators.Tests/Repository/SourceConventionTests.cs` reads the syntax trees of `Code` (`:16`: src,
samples, tests, tools, demos) and asserts with `violations.Should().BeEmpty(Listing.Of(violations))` (`:42-130`):
the clock in generated code, parser and emitter apart, null by pattern, extension blocks, 120 columns, no TODO, no
decision number and no trailing "say" in XML docs. `#region` is refused only in test projects
(`tests/Typeshift.Tests/Testing/Conventions/ConventionViolations.cs:18`).

## 2. What to add

### 2.1 No `#region` anywhere

- Test: `SourceConventionTests.The_Code_Holds_No_Region`, over every tree of `Code`, a violation per
  `#region` directive trivia as `path:line`. Zero violations today, so no exemption.
- Why: the skill and the test rules already ban it in tests; a region in production code hides a member a reader skims
  for.

### 2.2 The generator's namespaces follow its folders

- Test: `SourceConventionTests.Given_The_Generator_Its_Namespaces_Follow_Its_Folders`, over the trees under
  `src/Typeshift.Generators`: a file-scoped namespace must equal `Typeshift.Generators` plus the folder path, dots for
  slashes. One file differs by necessity, `src/Typeshift.Generators/Polyfills.cs`, whose types must sit in
  `System.Runtime.CompilerServices`: exclude it by name in the test with that reason as a comment.
- Not for `src/Typeshift`: its public types ship in `Typeshift` and `Typeshift.Generated` whatever their folder (D10),
  100 of its 113 files differ, and moving a public type breaks the betas (D91). Not for samples, demos and tools,
  whose namespaces follow the docs pages and the projects.

### 2.3 Not added, with the reason (the AGENTS.md "Code style" bullet already says it)

Comment blocks of two lines (161 files; AGENTS allows a few lines), `Program.cs` within 15 lines (7 of 7 are scenario
scripts), no static method taking a service (`Telemetry/LogEvents.cs` takes an `ILogger` by design), at most four
parameters (30, several public), methods over 60 and types over 300 lines (72 and 16, `AgentHost.cs` among them).
These stay review advice for new code.

## 3. Docs

The guard-tests table of `AGENTS.md` gets the two tests in the existing `Repository/SourceConventionTests` row's text:
"no `#region`, and the generator's namespaces follow its folders". `npm run docs:check` (the docs rules check the test
names AGENTS.md cites).

## 4. Slice C1 (sweeper-sized, mid tier for the test code)

- Order: the two tests; the AGENTS.md row; `.claude/scripts/check.sh full`.
- Files: `SourceConventionTests.cs`, `AGENTS.md`.
- Done shows: both tests green and listed in the suite; nothing else changed.
- Reviewer looks hardest at: the test fails for a planted `#region` and a planted wrong namespace (the builder shows
  it in its report by a temporary edit it does not commit); `Polyfills.cs` excluded by name, not by a broad pattern;
  the test reads trees the generator project compiles, generated `obj/` files excluded as the other tests do.
