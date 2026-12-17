# LP1-fix: rulings 13, 14 and 15 (the guard and the host)

Branch `claude/exciting-edison-ez1nds`, all in `tools/Typeshift.Tools.Performance`. Offline only: no request to a
real provider, no TYPESHIFT_LIVE_* value read or printed.

## Commits

- bd7a8d62 Updated ClientFactory.cs, no handler under the guard follows a redirect (13)
- 1f74e9ff Updated HostGuard.cs, the refusal names no host (15)
- 21e75aa2 Updated Redaction.cs, the endpoint's host is hidden in every exception (14)

## What changed

- 13: `AllowAutoRedirect = false` on both inner `SocketsHttpHandler`s (live and loopback). `LoopbackProvider` got
  `RedirectTo`, which answers a completion with 302 to that location. New check
  `Given_A_Redirect_To_Another_Host_No_Second_Request_Leaves`: the loopback redirects to
  `http://localhost:<port>/v1/models` (another host to the guard, the same listener to the loopback, which counts a
  followed request); the client throws `ClientResultException` with 302, the loopback saw 1 request, the guard let 1
  through.
- 15: the refusal reads "Refused a request: this run only calls the configured endpoint and the loopback." with no
  host. `Given_Http_To_A_Remote_Host_The_Guard_Refuses_It` asserts the configured host is absent;
  `Given_Another_Host_The_Guard_Refuses_Before_Sending` now matches the prefix "Refused a request".
- 14: `Redaction.Redact` and `Describe` take the `LiveTarget?` (key and endpoint) instead of the key alone. The
  endpoint's `host:port` (IDN and Unicode spellings), authority and host are replaced with `[endpoint]`, ignoring
  case. `Describe` now describes the exception and up to two inner ones, joined by ` <- `, each redacted and cut at
  300 characters. New check `Given_The_Host_In_An_Inner_Exception_It_Is_Redacted` plants the endpoint URL in the
  outer message, `(HOST:443)` in an `HttpRequestException` and the authority in an inner `IOException`, asserts no
  host remains (ignoring case) and that the innermost message is described.

## Proven failing with the fix reverted

- 13: `AllowAutoRedirect = true` made the new check fail (the redirect was followed to localhost and the SDK failed
  parsing the models list: `ArgumentOutOfRangeException` instead of a 302 `ClientResultException`).
- 15: the old `uri.Host` message failed `Given_Http_To_A_Remote_Host_The_Guard_Refuses_It` ("the refusal names the
  endpoint").
- 14: skipping the endpoint replacement failed the new check ("it holds the host").
- Each restored; `check` passes 31 of 31, exit 0.

## Checks

- `dotnet build tools/Typeshift.Tools.Performance -c Release -warnaserror`: succeeded.
- `check`: all 31 passed (was 29; two new checks).
- `.claude/scripts/check.sh full`: FULL GREEN at 21e75aa2; suite 2652/0 in each of three runs and da-DK, check step 31 of 31.

## Deviations, owner calls

- None from the rulings. Choice: `Describe` takes the whole `LiveTarget` rather than the key and the endpoint
  separately, so a caller cannot pass the key and forget the endpoint. No live command calls `Describe` yet; LP3+
  must pass the target wherever it describes a live failure.
- No CHANGELOG line (tooling only), no docs change.

## Not checked, risks

- No live run, so the real wording of a .NET socket or DNS error is assumed from `SocketsHttpHandler`'s
  `(host:port)` form; the replacement covers any spelling of the host, whatever surrounds it.
- An exception deeper than three levels is not described at all (so it cannot leak either).
- Process slip: the first `check` run after the Redaction edit was killed when the session restarted; it was rerun.
  Meanwhile the orchestrator committed 5bab0c36 (plans ledger) between my second and third commits.
