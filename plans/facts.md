# Facts builders verified

What a builder checked about a library, the provider or the machine, one fact per line with the slice it came from.
Not history: `master-sequence.md` holds what landed. A fact a user or a later contributor needs goes to `docs/` too.

- (planning) The session hook installs the skills from Maxi10022/agent-skills at f328ccf: csharp-test-formatting,
  test-data-catalog, git-commit, git-worktree, csharp-code-structure, long-horizon-delegation.
- (planning) This container sets `ANTHROPIC_BASE_URL` for Claude Code itself; a tool that builds an Anthropic client
  must set its endpoint and key explicitly. The live tool builds the OpenAI-compatible shape only.
- (planning, extras) Microsoft.Extensions.AI 10.11.1: `AIJsonUtilities.DefaultOptions` is built once and made read-only
  (`CreateDefaultOptions` ends in `MakeReadOnly()`); `AddAIContentType<T>(options, id)` throws
  `InvalidOperationException` on read-only options and registers `T` as a derived type of every base up to `AIContent`
  (`AddAIContentTypeChain`), here `InputRequestContent` and `AIContent`.
- (planning, extras) Serializing a response that holds an unregistered `AIContent` subclass with MEAI's defaults throws
  `NotSupportedException`: "Runtime type '...' is not supported by polymorphic type
  'Microsoft.Extensions.AI.AIContent'".
- (planning, extras) With JSON reflection off (as under Native AOT), `AddAIContentType` alone, today's docs sample, throws
  `NotSupportedException`: "JsonTypeInfo metadata for type '...' was not provided". A source-generated context for the
  content, combined into the options' resolvers before `AddAIContentType`, writes and reads it, camel case under
  MEAI's Web defaults: `{"$type":"decisionRequest","decision":{...},"callId":"c1","requestId":"d1"}`.
- (planning, extras) A second `AddAIContentType` of the same type makes the options' first use throw
  `InvalidOperationException`: "The polymorphic type 'Microsoft.Extensions.AI.InputRequestContent' has already
  specified derived type '...'".
- (planning, extras) AGUI.Server 1.0.1 maps MEAI's `ToolApprovalRequestContent` itself: TOOL_CALL_START/ARGS/END for the
  call, then an interrupt `{id: RequestId, reason: "tool_call", toolCallId, message: "Approval required for tool call:
  <name>", responseSchema: {"type":"object","properties":{"approved":{"type":"boolean"}},"required":["approved"]}}`.
  It emits TOOL_CALL events for every `FunctionCallContent` it sees, informational or not.
- (planning, extras) MinVer 7.0.0 with this repository's settings: tag `v1.0.0-beta.1` packs `1.0.0-beta.1`; two commits
  later packs `1.0.0-beta.1.2`; one commit after `v0.1.0-alpha.8` packs `0.1.0-alpha.8.1`.
- (planning, extras) A NuGet float of `0.1.0-*` with only `1.0.0-beta.1` in the feed resolves `1.0.0-beta.1` without a
  warning (TreatWarningsAsErrors on), but with a stale `0.1.0-alpha.8.5` beside it resolves the stale one. A float of
  `*-*` resolves `1.0.0-beta.1` in both cases.
- (planning, extras) `ci.yml` runs on pushes to `main` and on pull requests only, so the build branch is never packed,
  package-validated or run on Windows and macOS until the owner merges or opens a pull request.
- The live provider (OpenAI shape) answers an unknown model id with 401, not 404 (LP5). `qwen/qwen4-35b-a3b` is a
  reasoning model: 16 or 64 output tokens end before any text.
- E1: `ApprovalDecision`'s constructor is internal, so a test of a decision's JSON wraps one from a run. A type the
  library's JSON context does not know serializes the same with either resolver order; only the app's own contract
  for `DecisionRequestContent` shows the order (test A5).
- E3-fix: on .NET 11.0.0, disposing an `ActivityListener` inside its own `ActivityStopped` gives no second stop to an
  earlier listener and skips no later one (test and a standalone probe). The trace still leaves disposal to the
  container (extras decisions 18).
- E3-fix: `ConsoleTraceTests` runs in the non-parallel collection `SpanListeners` (about 2 s more per suite run).
