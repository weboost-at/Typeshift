# R1b: file store save on Windows survives a concurrent reader

## Commits
- 03112d9f Fixed FileAgentSettingsStore, a save waits out a reader on Windows

## Cause (verified by reading)
`ReplaceAsync` did `File.Move(written, path, overwrite: true)`, which is `MoveFileEx(MOVEFILE_REPLACE_EXISTING)` on
Windows. NTFS refuses a replace of a file with any open handle, even one that shares deletion, with
ERROR_ACCESS_DENIED (UnauthorizedAccessException). `LoadAsync` reads the file outside the kind's lock (by design,
D67), so in the test the other store's `SaveUntilWonAsync` load held the file while this store moved. The read inside
the save is closed before the move, so only loads and outside programs hit it. Linux rename replaces an open file, so
it never showed there. D67's sentence "Loads share deletion with that move, which Windows needs" was wrong in effect.

## Fix
`MoveAsync` tries the move again every 5 ms on the store's `TimeProvider` while it throws
`UnauthorizedAccessException` or an `IOException` with a sharing or lock violation HResult (0x80070020/21), under the
lock the save already holds, bounded by `LockWait` (30 s), then throws the same `TimeoutException` as the lock wait
(shared helper `Held`), naming the settings file; the `.saving` file is removed by the existing catch. Not taken:
loads under the lock (would serialize readers and change D67's "a load reads without waiting").
Seam: `internal Action<string, string> Move { private get; init; }` (defaults to `File.Move(..., overwrite: true)`).

## Tests
- New: `Given_A_Settings_File_Held_Open_By_A_Reader_The_Save_Waits_Until_It_Lets_Go`,
  `Given_A_Settings_File_Held_Open_Past_The_Bound_The_Save_Fails_Naming_It` (support `Persistence/Support/HeldSettingsFile.cs`,
  reuses `Hosting/Support/WatchedClock` so time moves only after the retry's timer exists).
- Both fail without the fix (checked by disabling the retry: both time out on `Ct`), on Linux too, through the seam.
  The real Windows condition stays covered by the existing concurrent test on CI's Windows leg; not run here (Linux).
- `FileAgentSettingsStoreTests` alone 20 times: 20 x 34/34 passed. (A first 20-run loop ran a stale binary left
  from the mutation check and failed 2/34 each run; rebuilt and reran.)
- check.sh full: see below.

## Docs and changelog
- CHANGELOG `## [1.0.0-beta.1]` gets a `### Fixed` section with the line.
- D67 text updated; `settings-and-stores.md` "Keep them in a file" bullet; `diagnostics.md` errors-at-run-time row of
  the `TimeoutException` (cause and fix widened; quoted words unchanged).
- No public API change, no new exception type, no Known gaps entry existed.

## Risks / not checked
- On Windows, a persistent access-denied on the settings file (read-only attribute, ACL) now takes 30 s and surfaces
  as `TimeoutException` with the original exception as inner, instead of at once.
- Not run on Windows.

## check.sh full
FULL GREEN at 03112d9f: build -warnaserror, suite 3 runs and da-DK 2694/0 each, pack vs baseline, consumer, docs scenarios, AOT and trimmed publish+run, slopwatch, docs check, demos build and run, performance tool.
