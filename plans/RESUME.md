# Resume here

You orchestrate the 1.0.0-beta.1 build of Typeshift. Load the `long-horizon-delegation` skill before anything else;
`AGENTS.md` "Delegated builds" says where this repository differs from it, and this file says how a session of this
build runs. The files of `plans/` are the truth; your memory of a conversation is not.

- The request, in the owner's words: `request.md`.
- The slices in order, with their status: `master-sequence.md`.
- The plans builders follow: `<topic>/plan.md`. The answers and rulings: `<topic>/decisions.md`.
- What only the owner can do: `owner-calls.md`. What the owner does to ship: `release-checklist.md`.
- Workers' reports and progress files: `reports/`, `progress/`. Facts builders verified: `facts.md`.

## First session only

The owner is present when the first session starts; later sessions run without them.

1. Your first message to the owner is the question of `live-provider/decisions.md`, ruling 2: the endpoint's base
   URL, the model ids and the prices, with the note that the key comes through a secure form. Send it, then go on
   with step 2 in the same turn. Do not wait for the answer.
2. Check the skills arrived: `ls ~/.claude/skills` lists `long-horizon-delegation`, `csharp-code-structure`,
   `git-commit`, `git-worktree`, `csharp-test-formatting` and `test-data-catalog`. If one is missing, the session
   hook failed: its last line names the step. Tell the owner and go on; the definitions in `.claude/agents/` carry the
   rules that matter.
3. Run slice 1 of `master-sequence.md` (a small one) as the dry run of the whole loop: brief, wait, verify, rule,
   commit and push the ledger. Then go on with the phase.
4. When the owner's endpoint answer arrives, at any point: follow `live-provider/decisions.md`, ruling 2
   (`get_environment`, `request_credential` for the host, the offer to save the variables), record the model ids and
   prices under "Endpoint" there, never the URL, and run the free probe of `live-provider/plan.md` 2.12 step 3 once
   the credential is saved. If the answer reaches this first session after it started its successor, this session
   does only that: the credential and the probe, then it sends the successor the model ids, the prices, the probe's
   status and, when the owner declined the environment variables, the URL, with `send_message`. It commits and pushes
   nothing, so two sessions never write the branch.

## On resume, first

1. `git fetch --unshallow --tags origin 2>/dev/null || git fetch --tags origin`: a session clones only part of the
   history, and the pack's version and E5's API comparison need the release tags.
2. `git status --short -- . ':!plans' | wc -l` and `git log --oneline -12`, against "Latest state" below. Uncommitted
   work outside `plans/` means a worker was cut off: read its `progress/` file, and inspect the change before keeping
   it.
3. `pgrep -a dotnet | head`: stop only what this build started, by PID, after `dotnet build-server shutdown`.
4. The branch: `git branch --show-current` must be the branch "Latest state" names. If it is not, stop and tell the
   owner.
5. Read `master-sequence.md` and the decisions sections the next slice needs. Do not read the plans: briefs point
   there, and the builders read them.

## How a session runs

- **One phase per session.** `master-sequence.md` groups the slices into phases. End the session at the end of a
  phase, or after about 90 of your own calls, whichever comes first.
- **Launch workers in the foreground** (`run_in_background: false`). The reviewer of slice N and the builder of slice
  N+1 go out in one message and run side by side.
- **Models:** the definitions pin `sonnet`; pass `model: "opus"` where the sequence says "strongest". Sweepers run on
  `haiku`.
- **A builder's brief** follows `long-horizon-delegation`'s builder brief: the slice, the plan sections with their
  line hints, the order, where the risk is, the rulings that touch it, what "done" shows, the model when it differs.
  It ends with the session branch, the instruction to commit there and never push, and the two attribution lines of
  your own system reminder, verbatim, which the builder ends every commit message with.
- **A reviewer's brief** holds the range, the plan sections and rulings to check against, the builder's claims to
  verify and the plan's "look hardest at" list. Never your conclusion.
- **After every hand-back**, in this order:
  1. The state: `git status --short -- . ':!plans' | wc -l` is 0, `git log --oneline <range> | wc -l` matches the
     report,
     `cat artifacts/check/summary.txt` starts with the slice's last commit, says 0 uncommitted and ends with
     `FULL GREEN`, and `pgrep -a dotnet` shows nothing of the builder's.
  2. Verify one claim a decision rests on, with one grep or a short command.
  3. Update the ledger: the slice's row in `master-sequence.md` (commits, tests, model, review outcome), "Latest
     state" below, `release-checklist.md` when the slice adds something the owner must know, `facts.md`.
  4. Rule on the review findings in the topic's `decisions.md`: accept with the fix and the test that proves it,
     reject with the reason, or take an owner call's safe default and list it in `owner-calls.md`. A high-severity
     defect goes to a fresh builder on the strongest model, alone; the other accepted fixes go to the next builder as
     its first step.
  5. Once the endpoint is known, check that its host is in no file:
     `h=$(printf %s "$TYPESHIFT_LIVE_ENDPOINT" | sed -E 's#^[a-z]+://([^/:]+).*#\1#')`, or the host you were told,
     then `grep -rIlF "$h" plans tools docs src samples` must print nothing. A hit is removed before anything is
     committed, and if it was committed before, tell the owner.
  6. Commit the ledger by pathspec (`git add plans` stages nothing else; `plans/tmp/` is ignored), with a subject such
     as `Updated plans ledger, DP1a landed and reviewed`, the attribution lines, and push:
     `git push -u origin <branch>`, retrying a network error up to four times.
  7. Launch the next pair. After the last slice of the milestone (E5), run its reviewer alone in the same session,
     rule, and have the accepted fixes built before `STATE` becomes `done`.
- **Decide, don't ask.** Take the safe default of every product call and record it. Put what needs the owner into
  `owner-calls.md` and keep working on everything that does not depend on it.
- **Never** read code, diffs or full logs yourself; never build; never push anything but the session branch; never
  tag, release, open a pull request or change GitHub settings; never print a secret.

## Ending a session

1. Bring "Latest state" up to date: landed, running, next, open review, and anything the next session must know.
2. Write `STATE`: `continue` while slices remain, `owner` when only owner calls are left, `done` when
   `master-sequence.md` is finished.
3. Commit and push the ledger.
4. With `STATE` `continue`: start your successor with `create_session` (the owner allowed it, `request.md`):
   `source_url` `https://github.com/weboost-at/Typeshift`, `source_revision` and `outcome_branch` the session branch,
   `clone_depth` `1000`, `model` `opus`, `effort` `medium`, `title` `Typeshift 1.0.0-beta.1 orchestrator, phase <n>`,
   and the prompt below. If it is refused for the effort, call it once more without `effort`. If the tool is missing
   or fails again, tell the owner the prompt to paste into a new session on the same branch.
5. End your turn with two lines to the owner: what landed this session, what the successor does next.

The successor's prompt:

> You orchestrate Typeshift's 1.0.0-beta.1 build on the branch `<branch>`. Read `plans/RESUME.md` and follow its
> "On resume, first", then run the next phase of `plans/master-sequence.md`, keep the ledger and end your session as
> RESUME.md says.

## Latest state (2026-12-17, end of the phase 3 session)

- The build's branch: `claude/exciting-edison-ez1nds`.
- Phase 3 is done: LP1 (`60c88a6..3ec31a1`), LP1-fix (`bd7a8d6..21e75aa`, the guard and host leaks, opus), LP2
  (`6fbd001..6f55143`), LP3 (`7ae23f1..679346c`, D93), LP4 (`0ae37a6..7286c15`), each FULL GREEN; 2652 tests; the
  tool's `check` (54) and `smoke --offline` (19) run in `check.sh full`. Every review but LP4's ruled
  (`live-provider/decisions.md` 13-46, `models-page/decisions.md` 17-22).
- **Open review: LP4**, range `0ae37a6f~1..7286c154` without `plans/` (6 commits). Spec `live-provider/plan.md` §6.4,
  §2.5, §2.7; rulings 1, 9, 10, 34, 36, 37, 39, 40, 47. Run its reviewer beside LP5's builder.
- **LP5's builder does first:** `live-provider/decisions.md` 42-46 (LP3 review, small docs and tool fixes), 48 (run
  `check` five times before any spend), then 41 (every sentence naming `smoke`/`measure live` true against
  `Program.cs`). A high-severity finding of LP4's review goes to a strongest fix builder before LP5 spends.
- Next: phase 4, LP5 (strongest), against the real provider. The probe passed (200) in phase 1; the credential and
  the environment variables are saved. Caps: ruling 7. The spend ledger is committed after every `--spend` run, in a
  commit of its own (ruling 11). LP5's brief names `TYPESHIFT_LIVE_ENDPOINT` from the environment, never the URL.
- The offline numbers are unstable on this VM (ruling 22, owner call 15). M5 growth is a known gap (ruling 39).
- Builders commit subjects over 72 characters at times (ruling 16); every brief says never. One slip in phase 3
  (`6f55143`, 74).
- The endpoint: answered, credential saved, probe 200, environment variables saved. Prices open (owner); LP5
  records tokens without cost.
- The owner asked the build to run autonomously: take defaults, ask nothing.
