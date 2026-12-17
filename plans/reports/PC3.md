# PC3 report: review fixes of PC1, prices per model, cached input, EUR caps, per-sample usage

Branch `claude/exciting-edison-ez1nds`, 4 commits, nothing pushed, nothing spent, no real provider called.

## Commits

| sha | subject |
|---|---|
| 20809090 | Changed performance Sampler, outcomes are read after the measurement (ruling 18) |
| 5d091b53 | Fixed performance check, plain code holes and parity of unequal runs (rulings 17, 19, 20, 21) |
| bab46ad0 | Changed performance tool budget, EUR caps and prices per model (PC3) |
| 1f9e31d0 | Fixed performance checks, their lines within 120 columns |

## Review fixes (rulings 17-21)

- 17: `Checks/CodeText.cs`, a hand scanner (no Roslyn in the tool) that blanks comments, characters and string text but
  keeps interpolation holes of regular, verbatim (`@$`, `$@`) and raw (`$$"""`) strings; C7 recurses into Plain/
  subfolders. New check `Given_A_Forbidden_Name_In_Any_Shape_Of_Code_The_Plain_Check_Finds_It` writes seven shapes
  into a nested temp folder and expects each forbidden name found, and no other.
- 18: `Variant.Run` returns the raw result (`object?`), `Variant.Read` builds the `RunOutcome` after wall, bytes and
  CPU are read; a streaming variant hands the sampler its stream, which `Sampler.ReadAsync` reads to the end and times
  the first text on the sampler's clock. M11's cancellation variant keeps its own First (time to the exception).
  M1's call count check (C10) unchanged and green.
- 19: `Parity.Of` counts every run one side lacks as a diverged pair ("3 runs against 2"); `Parity.Holding` is the
  scenario check's predicate, so a row with an A and no outcome (null parity) fails it. Two new checks.
- 20: C1's allowances now get the role of the message at the path in Typeshift's request: `name` only on `assistant`,
  M7's quoted `content` only on `tool` (ruling 22, as narrow as its path), `$schema` unchanged.
  `docs/contributing/status.md` now says the values match, not the bytes.
- 21: C1 covers M4 at 1, 4 and 8 rounds.

## PC3

- Caps (`Configuration/Caps.cs`): defaults RunEur 5.00, BudgetEur 21.00, 5,000 requests, 40M/4M tokens per run,
  200M/20M in the ledger; variables still only lower (`Math.Min`). measure live's wall time is 120 minutes.
- Prices per model: `PriceBook` read from `TYPESHIFT_LIVE_PRICE_INPUT|OUTPUT|CACHED` for `TYPESHIFT_LIVE_MODEL` and the
  `_2` set for `TYPESHIFT_LIVE_MODEL_2`, invariant culture with a decimal point; cached falls back to the input price
  (errs high). A price set whose model variable is unset is refused.
- `Caps.Require(models)`: `measure live --spend [--model 2]` needs its one model's prices, `smoke --spend` both models';
  without them a `ConfigurationException` before the ledger read or any client, which `Program` turns into exit 2.
- `BudgetChatClient` names the request's model (`options.ModelId`, else the inner client's `DefaultModelId`);
  `BudgetAccount.Reserve` prices the worst case at that model, refuses a model without prices before the slot, and
  `Settle` charges at the reservation's prices.
- Ledger: an entry names `target.Models` (measure live: its one selected model; smoke: both). Entries with
  `eur: null` are priced at the dearest model (`PriceBook.Dearest`). Missing or corrupt ledger still refuses
  (existing checks green).
- `DryRunCommand` (new, `Budget/`): prints the plan's EUR per model, the caps with prices, the ledger balance; exits
  1 when the worst case passes the run cap or what the ledger has left. `dry-run measure live --model 2` and
  `measure live --spend --model 2` added to `Program.cs` and its usage text.
- Loopback: model `loopback-cached` reports `prompt_tokens_details.cached_tokens` = half the prompt; the OpenAI adapter
  maps it to `CachedInputTokenCount` for replies and streams (C2).
- `UsageTap`: reads streams (last `UsageContent`) and sums usage by the trace of `Activity.Current`; `Sampler` takes an
  optional tap and gives each `Sample` its input, cached and output tokens; `Summary` has their medians (Report
  columns are PC4's).
- `Statistics.MedianInterval` now takes the exact binomial rank (largest k with P(X <= k) <= 2.5%). The normal
  approximation gave (23, 38) at n = 60, where the tables say (22, 39); 10, 15, 20, 40 are unchanged. Offline rows with
  hundreds of pairs get an interval about one rank wider.

New checks (84 in all, from 73 after the fixes, 68 before): C2 `Given_A_Reply_With_Cached_Tokens_The_Usage_Reads_Them`,
C3 `Given_Two_Models_Each_Request_Is_Priced_At_Its_Own_Model`, `Given_An_Unpriced_Model_The_Request_Never_Leaves`,
`Given_A_Eur_Cap_Each_Request_Reserves_At_Its_Own_Model`, C4 `Given_Known_Samples_The_Ci_Ranks_Match_For_15_20_40_60_Pairs`,
C6 `Given_Two_Runs_At_Once_Each_Sample_Holds_Its_Own_Usage`, C8
`Given_The_Caps_Of_Phase_7_A_Plan_Over_5_Eur_Is_Refused_By_Dry_Run`,
`Given_Model_2_Dry_Run_Prices_The_Plan_At_The_Second_Model` (also proves the old entry priced at glm),
`Given_Variables_Above_The_Defaults_The_Defaults_Of_Phase_7_Hold`,
`Given_Prices_Under_A_Culture_With_A_Decimal_Comma_They_Read_With_A_Point` (da-DK),
`Given_No_Prices_For_The_Selected_Model_Spend_Refuses_Before_Sending`. The ledger entry check is renamed
`Given_An_Entry_Without_Eur_It_Is_Priced_At_The_Dearest_Model`.

## Results

- Tool `check`: 84/84, five runs green.
- `check.sh full` at 1f9e31d0: FULL GREEN; suite 2691 passed, 0 failed, three runs and da-DK; slopwatch, docs check,
  AOT and trimmed publishes, demos, the tool's check, smoke --offline and measure --quick all PASS.
- Dry-runs with the owner's prices (output kept under `artifacts/pc3/`): measure live, qwen: 81 requests, 41,000 input
  and 31,104 output tokens, 0.0150 EUR; `--model 2`, glm: 0.0198 EUR; smoke: 0.0042 qwen and 0.0056 glm. Ledger: 4
  entries, 0.0167 EUR at known prices (old entries priced at glm). Exit 0 each.
- Without prices: `measure live --spend` and `--spend --model 2` exit 2 with "Spending needs the prices of model ...",
  before any request.
- Host grep over plans, tools, docs, src, samples and `artifacts/pc3`: empty.

## Deviations and owner calls

- The exact binomial interval replaces the normal approximation (C4 asked for the tables' ranks; the formula missed
  at n = 60). Default taken; it widens offline intervals by about one rank.
- Smoke's wall time stays 15 minutes; only measure live's goes to 120 (the smoke plan is 35 requests).
- The cached price is optional and falls back to the input price, as before (errs high).
- dry-run exits 1 (not 2) for a plan over a EUR cap: 2 stays the configuration exit.
- `--model 2` is fixed words in the argument patterns, not a free-form model argument (plan §8).
- No loopback reply option for cached tokens beyond the `loopback-cached` model: the model covers C2 and C6.

## Process slips and risks

- Commit 20809090's body has two lines of 73 and 74 characters: the lint ran, but the commit was chained with `;`
  instead of `&&`. Not amended (rules).
- The first `check.sh full` failed on three lines over 120 columns in the tool's checks (my awk only covered files
  modified at that moment); fixed in 1f9e31d0.
- `UsageTap` keeps per-trace sums of runs no sampler takes (L1's and L5's own runs, which Typeshift traces); they stay
  in memory for the invocation. Small, but PC4 may want `Take` for them or a clear.
- `Variant.Run` is `object?` so one record holds every result type; `Variant.Reading<T>` keeps call sites typed.
