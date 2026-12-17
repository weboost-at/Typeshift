# PC5 report

## Commits
- 7004b6c2 Fixed performance tool prices and checks, the accepted fixes of PC3's review (subject is 76 characters,
  over the 72 limit: a slip, not amended since the rules forbid it)
- fbb75336 Added performance page, the measured comparison moves out of status

## Fixes of PC3's review (rulings 36-39, 41-43)
Prices of input and output at least 0.001 EUR per million, cached above 0; duplicate model ids throw; the smoke's
`fallback-unknown-model` priced at the dearest model through `PriceBook.For`, only for that id; dry run calls
`Require(target.Models)` and prices `SmokeCatalog.WorstCase` (retries added); an entry without EUR naming a model the
book lacks costs 1 / 4 EUR per million; C7 reads a verbatim opening as one quote; `UsageTap.Seen` in a `finally`.
New `Checks/PriceChecks.cs` (8 cases) plus a changed ledger check. Tool `check`: 93 passed, five times in a row.

## Checks
`check.sh full` FULL GREEN at fbb75336, 0 uncommitted: suite 2691/0 three times, da-DK, docs scenarios, AOT and trimmed
publishes, slopwatch, docs:check, demos, tool check, smoke --offline, measure --quick.

## Measure
One `measure` run, 3.5 minutes, exit 1: 13 of 20 rows `unstable`, recorded with flags. Tool at 7004b6c2, library
0.1.0-alpha.8.172. Raw output kept in `plans/tmp/pc5-measure.txt`.
Headline: M1 B - A 128.1 µs [124.8, 132.7]; M4 1 round 145.5; M5 slope 6.05 µs per entry; M12 -29.8.

## Docs
New `docs/guide/performance.md` (Concepts, after How a run works). Status keeps the smoke's verdicts and the ledger's
balance; the 11.9 ms / 9.4 µs numbers of "Known gaps" were removed to a link (no number on two pages). D93 edited in
place. AGENTS.md: fact-map row, how-a-run row, change-table row, Layout row. releasing.md step 5, how-a-run-works
(numbers dropped, link), observability Related. Links to `status.md#measurements`, `#offline` and
`#against-a-real-provider` were grepped: the first still exists; the other two were repointed or removed.
Rulings 7, 8, 9, 10, 15, 22, 24, 28, 40, 46 are on the page (40: stated as the ledger is written when a request
settles; 46: not yet stated, since M12 live is PC6's).

## Open
- `.claude/skills/add-runtime-feature/SKILL.md:46` still says to compare with `status.md#measurements`; it is off
  limits for this slice. Proposal: point it at `docs/guide/performance.md`.
- README proposal: none.
- The live section has no EUR; PC6 replaces it. Ruling 46's note (M12 live stops on invalid JSON) goes in with PC6.
- Not in the page: approvals and `ask_user` have no row; the page says so.
