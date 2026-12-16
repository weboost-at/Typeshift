# Plan: the three extras and the 1.0.0-beta.1 release

Rulings on this plan's owner calls are in `plans/extras-and-release/decisions.md`; they win over the text below. E0
(5.1) was built in the planning session: `check.sh full` packs with package validation and runs the package consumer.
"The default-provider plan" is `plans/default-provider/plan.md`. The release checklist of 4.4 lives in
`plans/release-checklist.md`, which the build keeps current.

Planned at `d05279f` (main, 0.1.0-alpha.8 released, `PackageValidationBaselineVersion` 0.1.0-alpha.8). Read-only
research; the experiments named below ran in a throwaway folder outside the repository.

**At a glance**

- A: `options.AddTypeshiftContentTypes()`, an extension on `JsonSerializerOptions`, brings `DecisionRequestContent`
  into any options of the app's with Typeshift's own source-generated contract, so it serializes under Native AOT too.
  Microsoft.Extensions.AI offers no global registration: its `DefaultOptions` is read-only. Slice E1.
- B: `DecisionRequestContent.CallId` (library, additive) plus a new interrupt mapping in the docs sample: an approval or
  a plan asks as AG-UI's own tool approval (`reason: tool_call`, `toolCallId`, a `{"approved": boolean}` schema),
  questions as `input_required`. The library takes no AG-UI dependency. Slices E1 (library) and E2 (sample).
- C: `AddTypeshift().WithConsoleTrace(TextWriter? writer = null)`: an `ActivityListener` over the run's existing spans,
  sampling `AllData` only, printing one whole line per step, only its own runtime's runs, content only where the spans
  carry it. Slices E3 (library, docs, docs sample) and E4 (AOT sample, demos).
- D: the release. Agents prepare steps 1 to 5 of `docs/contributing/releasing.md` in slice E5, the last slice of the
  milestone; the owner merges, tags `v1.0.0-beta.1` and approves the `release` environment. Recommended E0 first: the
  pack (package validation) and the package consumer join `.claude/scripts/check.sh full`, since CI never runs on the
  build branch.
- Decisions: D93 (A and B) and D94 (C), drafted in section 6. D92 is taken by the default-provider plan; number them
  after the highest at build time.

**Facts verified for this plan** (copy to `plans/facts.md`):

- (E, planning) Microsoft.Extensions.AI 10.11.1: `AIJsonUtilities.DefaultOptions` is built once and made read-only
  (`CreateDefaultOptions` ends in `MakeReadOnly()`); `AddAIContentType<T>(options, id)` throws
  `InvalidOperationException` on read-only options and registers `T` as a derived type of every base up to `AIContent`
  (`AddAIContentTypeChain`), here `InputRequestContent` and `AIContent`.
- (E, planning) Serializing a response that holds an unregistered `AIContent` subclass with MEAI's defaults throws
  `NotSupportedException`: "Runtime type '...' is not supported by polymorphic type
  'Microsoft.Extensions.AI.AIContent'".
- (E, planning) With JSON reflection off (as under Native AOT), `AddAIContentType` alone, today's docs sample, throws
  `NotSupportedException`: "JsonTypeInfo metadata for type '...' was not provided". A source-generated context for the
  content, combined into the options' resolvers before `AddAIContentType`, writes and reads it, camel case under
  MEAI's Web defaults: `{"$type":"decisionRequest","decision":{...},"callId":"c1","requestId":"d1"}`.
- (E, planning) A second `AddAIContentType` of the same type makes the options' first use throw
  `InvalidOperationException`: "The polymorphic type 'Microsoft.Extensions.AI.InputRequestContent' has already
  specified derived type '...'".
- (E, planning) AGUI.Server 1.0.1 maps MEAI's `ToolApprovalRequestContent` itself: TOOL_CALL_START/ARGS/END for the
  call, then an interrupt `{id: RequestId, reason: "tool_call", toolCallId, message: "Approval required for tool call:
  <name>", responseSchema: {"type":"object","properties":{"approved":{"type":"boolean"}},"required":["approved"]}}`.
  It emits TOOL_CALL events for every `FunctionCallContent` it sees, informational or not.
- (E, planning) MinVer 7.0.0 with this repository's settings: tag `v1.0.0-beta.1` packs `1.0.0-beta.1`; two commits
  later packs `1.0.0-beta.1.2`; one commit after `v0.1.0-alpha.8` packs `0.1.0-alpha.8.1`.
- (E, planning) A NuGet float of `0.1.0-*` with only `1.0.0-beta.1` in the feed resolves `1.0.0-beta.1` without a
  warning (TreatWarningsAsErrors on), but with a stale `0.1.0-alpha.8.5` beside it resolves the stale one. A float of
  `*-*` resolves `1.0.0-beta.1` in both cases.
- (E, planning) `ci.yml` runs on pushes to `main` and on pull requests only, so the build branch is never packed,
  package-validated or run on Windows and macOS until the owner merges or opens a pull request.

## 1. A. DecisionRequestContent in Microsoft.Extensions.AI's JSON

### 1.1 Code map

- `src/Typeshift/Decisions/DecisionRequestContent.cs:5-27` the content, derived from `InputRequestContent` (D81),
  `RequestId` = the decision's id. Its summary (`:5-10`) tells readers to serialize a `Decision` rather than a whole
  response, "since Microsoft.Extensions.AI's JSON contract does not know this content".
- `src/Typeshift/Conversations/ConversationChatClient.cs:498-506` the only place the content is made (`Asking`,
  `AsContent`); `:515-530` the streamed last update; `:236-239` a run that returns decisions still open.
- `src/Typeshift/Hosting/TypeshiftExtensions.cs:10-149` the one class of extension members (blocks on `ChatResponse`,
  `ChatResponseUpdate`, `ChatMessage`, `FunctionInvocationContext`, `ModelFailure`); `:144-145` `DecisionsIn`.
- `src/Typeshift/Generated/ToolJsonContext.cs:7-9` the pattern of an internal source-generated context
  (`[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]`).
- `src/Typeshift/Generated/ToolJson.cs:27-53` Typeshift's own options: tool arguments and results only; no response
  ever goes through them.
- `src/Typeshift/Generated/StorableJsonConverter.cs:16-33` the converter `Decision` names by attribute
  (`Decisions/Decision.cs:14`), which a source-generated contract instantiates.
- `samples/Typeshift.Samples.Docs/Web/ChatEndpoints.AgUi.cs:16-29` today's extra step:
  `AIJsonUtilities.AddAIContentType<DecisionRequestContent>(json, "decision")`, which fails under Native AOT.
- `docs/guide/chat-endpoint.md:508-552` the AG-UI options snippet and the bullet that explains the step
  (`:546-547`); `docs/guide/native-aot.md:129-156` "Everything else" (decisions and answers in an endpoint context).
- `samples/Typeshift.Samples.Console/Program.cs:97-115` the AOT sample's round of decisions (`asking`).
- Precedent outside: AG-UI's `AGUIJsonUtilities.RegisterInterruptContentTypes(options)` calls `AddAIContentType`
  for its own two content types, a documented call on the app's options.

### 1.2 Design

Weighed:

1. **A module initializer that registers globally.** Impossible: MEAI keeps no registry, `DefaultOptions` is
   read-only, and a static registry of Typeshift's own would be static mutable state (AGENTS.md). Rejected.
2. **Registering on the runtime's own options** (`ToolJson.SerializerOptions`). They serialize tool arguments and
   results; no serializer outside Typeshift ever sees them, and the conversation layer, which adds the content, is the
   outermost layer, so no MEAI layer inside a run (instrumented clients, the tool loop) meets the content. Rejected as
   useless.
3. **A ready-made read-only options instance** (`TypeshiftJson.Options`). An app cannot add AG-UI's resolvers or its
   own contexts to a read-only instance, and ASP.NET Core hands out its own mutable options. Rejected.
4. **A documented call on the app's mutable options**, the shape MEAI (`AddAIContentType`) and AG-UI
   (`RegisterInterruptContentTypes`) use. It brings Typeshift's own contract of the content, so it works where
   reflection is off. **Chosen.**

The call:

1. `ArgumentNullException.ThrowIfNull(options)`.
2. `options.TypeInfoResolver = JsonTypeInfoResolver.Combine(options.TypeInfoResolver ??
   AIJsonUtilities.DefaultOptions.TypeInfoResolver, DecisionContentJsonContext.Default)`: the app's resolvers keep
   precedence for every type, Typeshift's context comes last and answers for `DecisionRequestContent` (and the types
   of its members, which earlier resolvers answer first). On read-only options this setter throws
   `InvalidOperationException` before anything changes.
3. `options.AddAIContentType<DecisionRequestContent>(DecisionRequestContent.TypeDiscriminator)`, the supported API.

New internal type, `src/Typeshift/Decisions/DecisionContentJsonContext.cs`:

```csharp
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(DecisionRequestContent))]
internal sealed partial class DecisionContentJsonContext : JsonSerializerContext;
```

The discriminator is `decisionRequest`: MEAI names its own contents by the type name in camel case without
`Content` (`toolApprovalRequest`, `inputRequest`), and AG-UI does the same (`interruptRequest`). It is a wire contract
from beta.1 on, so it is an `internal const string TypeDiscriminator = "decisionRequest"` on
`DecisionRequestContent`, used in one place. Deserialization uses the public constructor `(Decision decision)`, whose
parameter matches the `Decision` property; `RequestId` follows from the decision; `CallId` (section 2) is
`init`-settable, so it reads back too. The experiment above passed this exact shape with
`JsonSerializerIsReflectionEnabledByDefault=false` and `-warnaserror` (no source-generator warning).

No idempotence: a second call on the same options fails at their first use with STJ's message (fact above). Checking
for an earlier call is not possible once `AddAIContentType` wraps the resolver, and the call belongs once at startup.
The XML docs say "once for each options instance".

### 1.3 Public API (exact)

In `src/Typeshift/Hosting/TypeshiftExtensions.cs`, a new block after the `ChatMessage` block:

```csharp
extension(JsonSerializerOptions options)
{
    /// <summary>
    /// Adds <see cref="DecisionRequestContent"/>, the content a run's response and its last update carry decisions
    /// in, to the <see cref="AIContent"/> types these options write and read, with a contract of its own, so a whole
    /// <see cref="ChatResponse"/> or update that waits serializes, in an app published with Native AOT too. Call it
    /// once on options of your own, such as a copy of <see cref="AIJsonUtilities.DefaultOptions"/> for an AG-UI
    /// endpoint or the options of <c>ConfigureHttpJsonOptions</c>, before their first use.
    /// More in the guide:
    /// <see href="https://weboost-at.github.io/Typeshift/guide/chat-endpoint#serialize-a-whole-response">Serialize a
    /// whole response</see>.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    /// The options are read-only: made so, or used already.
    /// </exception>
    public void AddTypeshiftContentTypes()
}
```

(`paramref` to the receiver: check how `PublicApiDocumentationTests` treats an extension receiver; if it rejects
`paramref`, write "The options are null." The builder runs the test.)

`DecisionRequestContent.cs` summary changes to: "... It exists in memory only: it is never stored with the
conversation and never sent to a provider. Read the decisions with `response.Decisions`. To write a whole response as
JSON, add this content to your options with `AddTypeshiftContentTypes()`, since Microsoft.Extensions.AI's own options
do not know it." (keep the `D81` comment).

Lines added to `tests/Typeshift.Generators.Tests/Snapshots/PublicApi.verified.txt` (exact spelling is what the
snapshot writes; the builder accepts the received file after reading it):

```text
public static Typeshift.TypeshiftExtensions.extension(System.Text.Json.JsonSerializerOptions)
public static void Typeshift.TypeshiftExtensions.AddTypeshiftContentTypes(System.Text.Json.JsonSerializerOptions options)
public void Typeshift.TypeshiftExtensions.extension(System.Text.Json.JsonSerializerOptions).AddTypeshiftContentTypes()
```

**Additive against alpha.8:** a new member of an existing static class; no existing line changes; nothing in
`Typeshift.Generated`, so `GeneratedContract.verified.txt` and the stamp (25) stay; no stored document changes (the
content is never stored).

### 1.4 Behavior rules (each a test)

- A1. Options from `new JsonSerializerOptions(AIJsonUtilities.DefaultOptions)` plus `AddTypeshiftContentTypes()`
  write a response that waits with each decision as an object with `"$type":"decisionRequest"`, a `decision` member
  holding the decision's own JSON (`kind`, `id`, `tool`, `arguments`, ...), `callId` and `requestId`.
- A2. The same options read that JSON back into a `ChatResponse` whose `Decisions` have the same ids, kinds and tools,
  and whose contents have the same `CallId`s.
- A3. A streamed last update writes and reads the same way.
- A4. Where no resolver of the options knows `DecisionRequestContent` (Native AOT), it is written from Typeshift's
  contract.
- A5. Every other type keeps the resolver it had: a resolver the app inserted first still answers for its types.
- A6. Read-only options throw `InvalidOperationException` (STJ: "This JsonSerializerOptions instance is read-only or
  has already been used in serialization or deserialization.") and stay as they were.
- A7. Null options throw `ArgumentNullException` naming `options`.
- A8. Without the call, MEAI's defaults throw `NotSupportedException` "Runtime type 'Typeshift.DecisionRequestContent'
  is not supported by polymorphic type 'Microsoft.Extensions.AI.AIContent'" (pins the behavior of MEAI the call rests
  on, as `Decisions/ToolLoopGuardTests` pins the loop's).
- A9. Called twice on one options instance, their first use throws `InvalidOperationException` naming
  `InputRequestContent` and the content (pins what the docs say).

No new exception type, no message of Typeshift's own, so no row of `diagnostics.md#errors-at-run-time`.

### 1.5 Tests

New `tests/Typeshift.Tests/Decisions/DecisionContentJsonTests.cs`, `: ApprovalTestBase` (a real run that waits; the
base is `tests/Typeshift.Tests/Approval/Support/ApprovalTestBase.cs:8`), namespace `Typeshift.Tests.Decisions`:

- `Given_Typeshift_Content_Added_A_Waiting_Response_Writes_Each_Decision` (A1)
- `Given_A_Written_Waiting_Response_It_Reads_Back_With_Its_Decisions` (A2; compare ids, kinds, tools and the
  arguments' raw text, never the `JsonElement`s, which compare by reference)
- `Given_A_Streamed_Decision_Its_Last_Update_Writes_And_Reads_Back` (A3)
- `Given_A_Resolver_That_Does_Not_Know_The_Content_It_Is_Written_From_Typeshifts_Contract` (A4: options whose
  resolver wraps MEAI's defaults and returns null for `DecisionRequestContent`)
- `Given_A_Resolver_Of_The_App_Added_First_It_Keeps_Answering_For_Its_Types` (A5)
- `Given_Read_Only_Options_Adding_The_Content_Throws` (A6)
- `Given_Null_Options_Adding_The_Content_Throws` (A7)
- `Given_Microsoft_Extensions_AI_Defaults_A_Waiting_Response_Does_Not_Write` (A8)
- `Given_The_Content_Added_Twice_The_First_Write_Throws` (A9)

The AOT proof is the console sample (section 1.6): CI and `check.sh full` publish it with Native AOT and trimmed, with
warnings as errors, and run it.

### 1.6 Docs, samples, changelog

- `docs/guide/chat-endpoint.md`: a new section `## Serialize a whole response` right before `## Serve an AG-UI client`.
  Lead: the endpoints of this page answer with records of your own; code that writes Microsoft.Extensions.AI's types
  as they are (AG-UI's conversion, an endpoint that returns a `ChatResponse`, `LoggingChatClient` at trace level with
  its `JsonSerializerOptions`) meets the content that carries decisions. Facts as a list: the content and its members
  (`decision`, `callId`, `requestId`, the discriminator `decisionRequest`); MEAI's own options are read-only and do not
  know it, so call `AddTypeshiftContentTypes()` once on options of your own, for example
  `builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.AddTypeshiftContentTypes())`
  (inline code; C# blocks come from samples only, and the AG-UI snippet below shows the call in use); it works under
  Native AOT; a second call on the same options fails at their first use; `CallId` names the model's call the
  decision waits for, the id its `FunctionCallContent` carries in the same response, for a UI that shows the call and
  its prompt together, and is never the id to answer by.
- `docs/guide/chat-endpoint.md:546-547`, the AG-UI bullet: "The options add it with `AddTypeshiftContentTypes()`, or
  that run ends in `RUN_ERROR` too."
- `samples/Typeshift.Samples.Docs/Web/ChatEndpoints.AgUi.cs:26`: `json.AddTypeshiftContentTypes();` in place of the
  `AddAIContentType` line; then `npm run docs:snippets` (never `dotnet mdsnippets`).
- `docs/guide/native-aot.md`, "Everything else" (after `:145`): one sentence: a whole response that holds decisions,
  as AG-UI's conversion writes one, needs `AddTypeshiftContentTypes()` on its options, which brings the content's
  contract, with a link to `./chat-endpoint.md#serialize-a-whole-response`.
- `samples/Typeshift.Samples.Console/Program.cs` after `:103`: options from `AIJsonUtilities.DefaultOptions` plus
  `AddTypeshiftContentTypes()`, write `asking` and read it back with
  `options.GetTypeInfo(typeof(ChatResponse))` (the `JsonTypeInfo` overloads; the options overloads warn IL2026 and
  IL3050 under AOT), `Expect` the text holds `decisionRequest` and the read response's first decision has `asking`'s
  first decision's id.
- `AGENTS.md:182` (fact map, chat endpoint row): add "a whole response as JSON (`AddTypeshiftContentTypes`)" to the
  facts, and `native-aot.md#everything-else` (the contract under Native AOT) to "Also mentioned in".
- `CHANGELOG.md`, `## [Unreleased]`, `### Added`:
  - "`options.AddTypeshiftContentTypes()`, on `JsonSerializerOptions` of your own, adds `DecisionRequestContent`, the
    content a response that waits carries its decisions in, with a contract of its own, so a whole `ChatResponse` or
    update serializes, as AG-UI's conversion or an endpoint that returns one writes it, under Native AOT too.
    `AIJsonUtilities.AddAIContentType<DecisionRequestContent>(...)` alone, as the docs showed, failed under Native AOT
    for want of the type's contract. Microsoft.Extensions.AI's own `DefaultOptions` cannot take it: they are
    read-only."
- Decision D93 (section 6.1). D81's "Details" sentence "In a response, a decision is a `DecisionRequestContent`,
  derived from `InputRequestContent`; it is never stored and never sent to a provider" gains "; it names the call it
  waits for in `CallId`, and a call on an app's options writes it as JSON (D93)". Edit D81 in the same commit.
- Glossary: no new term.

## 2. B. AG-UI's own approval payload

### 2.1 Code map

- `samples/Typeshift.Samples.Docs/Web/ChatEndpoints.AgUi.cs:20` `AgUiStream = new AGUIStreamOptions().MapInterrupt
  (Interrupt)`; `:31-40` `Interrupt`: every decision as `{Id = decision.Id, Reason = "decision", Metadata = decision
  JSON}`, no `ToolCallId`, no `Message`, no `ResponseSchema`; `:45-76` the endpoint (conversation from the chat's
  route, `input.Resume` turned into answers, `DecisionClosedException` as 409); `:79-90` `Answer(AGUIResume)`: a
  resolved payload is `DecisionAnswer` JSON without the id, so `{"approved":true}` already approves.
- `samples/Typeshift.Samples.Docs/Scenarios/AgUi.cs:27-76` checks: TOOL_CALL_START of `close_ticket`, interrupt
  outcome, metadata kind and id; resume approves; a second answer is 409; questions answered by `answers`.
- `docs/guide/chat-endpoint.md:456-585` "Serve an AG-UI client", with the callout "What the endpoint leaves out"
  (`:578-584`), which says the interrupts are not AG-UI's tool approval.
- `src/Typeshift/Decisions/DecisionDocument.cs:133-147` `DecisionBatch` (`Unanswered` at `:143-144`), `:208-226`
  `BatchCall(CallId, Tool, Arguments)` with its `Ask` and `ToDecision`: the batch knows each decision's call id; the
  public `Decision` does not carry it (D80: ids are made when the run asks, never from call ids).
- `src/Typeshift/Conversations/ConversationChatClient.cs:498-506` `Asking`/`AsContent` (where `CallId` gets set).
- AGUI.Server 1.0.1 (decompiled, facts above): built-in mapping of `ToolApprovalRequestContent`, `InterruptRequestContent`
  (`reason ?? "input_required"`), then `MapInterrupt` mappers for any other content; resume decoding in
  `RunAgentInputExtensions.TryDecodeToolApprovalResume` reads a payload `{"approved": bool, "toolCall": {...}}` into
  MEAI approval contents, any other payload into an `InterruptResponseContent`; neither matters here, since the
  endpoint reads `input.Resume` itself.
- D81's alternatives already name this item: "translating Microsoft.Extensions.AI's approval answers in a run's input,
  which fits a bridge for clients that speak that protocol, if one is built".

### 2.2 Design

Where it lives:

- **Library, by emitting MEAI's `ToolApprovalRequestContent`** beside or in place of the decision: AG-UI would map it
  by itself, but the tool loop reads that content as a pause (D81), AG-UI would emit the call's TOOL_CALL events a
  second time (it already emitted them for the response's `FunctionCallContent`), and it covers approvals only.
  Rejected.
- **Library, mapping to AG-UI's types**: every app would depend on an AG-UI package (a community package at 1.0.1)
  for one endpoint shape. Rejected; the owner's plan puts new packages in later betas, one per beta, and a
  `Typeshift.AgUi` package could lift this mapping then.
- **The docs sample maps, the library adds what only it knows.** The only fact the sample cannot get is the model's
  call id of each decision, which AG-UI's `toolCallId` binds the prompt to. **Chosen:** `DecisionRequestContent`
  gains `CallId`; the sample's `Interrupt` mapper builds AG-UI's own interrupt from it.

Library addition, `src/Typeshift/Decisions/DecisionRequestContent.cs`:

```csharp
/// <summary>
/// The id of the model's call the decision waits for, as the call's <see cref="FunctionCallContent"/> carries it in
/// the same response: the tool call, <c>exit_plan_mode</c> for a plan or <c>ask_user</c> for questions. A UI uses it
/// to show the prompt beside the call, as AG-UI's <c>toolCallId</c> does. Answer by the decision's id, never by this
/// one. Null for a content your app made.
/// </summary>
public string? CallId { get; init; }
```

PublicApi line: `public string? Typeshift.DecisionRequestContent.CallId { get; init; }`. **Additive** (a new member of
a sealed class); it is in-memory only, never stored, so no schema version moves.

Setting it: `ConversationChatClient.Asking` (`:499-503`) makes each content from the batch's unanswered calls rather
than from `batch.Unanswered`: `new DecisionRequestContent(call.ToDecision(batch)!) { CallId = call.CallId }` for each
`call` of `batch.Calls` with `Ask is { Answer: null }`. If that filter is needed twice, add
`DecisionBatch.UnansweredCalls` next to `Unanswered` (`DecisionDocument.cs:143`) and build `Unanswered` from it. The
batch holds the call id after D59's renaming, which is the id the response's `FunctionCallContent` carries.

The mapping in `ChatEndpoints.AgUi.cs` (replaces `:31-40`):

| Decision | `Reason` | `ToolCallId` | `Message` | `ResponseSchema` | `Metadata` |
|---|---|---|---|---|---|
| `ApprovalDecision` | `tool_call` | `CallId` | `Approval required for tool call: {Tool}` (AG-UI's own words) | `{"type":"object","properties":{"approved":{"type":"boolean"}},"required":["approved"]}` | the decision's JSON |
| `PlanDecision` | `tool_call` | `CallId` (the `exit_plan_mode` call) | `Approval required for the plan` | the same approval schema | the decision's JSON |
| `QuestionDecision` | `input_required` | `CallId` (the `ask_user` call) | the questions' `Text`s, one per line | `{"type":"object","properties":{"answers":{"type":"array","items":{"type":"object","properties":{"selected":{"type":"array","items":{"type":"string"}},"text":{"type":"string"}}}}},"required":["answers"]}` | the decision's JSON |

`Id` stays the decision's id. The two schemas are `static readonly JsonElement`s parsed once in the sample. The
metadata keeps a UI that knows Typeshift working (it reads `kind`, the arguments, or offers "approve for the
conversation" by posting `{"approved":true,"forConversation":true}`).

The answer side needs no change: AG-UI's approval payload `{"approved":true}` or `{"approved":false}` is already the
answer endpoint's body without the id, and the SDK's fuller `{"approved":true,"toolCall":{...}}` reads the same, since
`DecisionAnswer` skips members it does not know. A cancelled interrupt rejects, as today. Keep the conversation from
the chat's route (the alpha.8 rule), never `input.ThreadId`.

### 2.3 Behavior rules (each a test or a scenario check)

- B1. Each `DecisionRequestContent` of a response that waits has the `CallId` of the `FunctionCallContent` it waits
  for in that response: approval, plan, questions.
- B2. A streamed run's last update carries the same `CallId`s as the calls the stream carried.
- B3. With a provider that reuses call ids, `CallId` is the renamed id the response carries (D59).
- B4. A run that returns decisions still open (an answer that leaves one open, `ConversationChatClient.cs:236-239`)
  names their calls too.
- B5. A content your app constructs has `CallId` null.
- S1. AG-UI: an approval ends the run with an interrupt whose `reason` is `tool_call`, whose `toolCallId` equals the
  TOOL_CALL_START's `toolCallId`, with AG-UI's message and approval schema, and the decision's JSON as `metadata`.
- S2. AG-UI: questions end it with `input_required`, the `ask_user` call's id and the answers schema.
- S3. AG-UI: a resume `{"approved":true,"toolCall":{"callId":"...","name":"close_ticket"}}` approves as
  `{"approved":true}` does; an interrupt answered twice is 409, as today.

### 2.4 Tests

- `tests/Typeshift.Tests/Approval/ToolApprovalTests.cs` (`: ApprovalTestBase`):
  - `Given_A_Call_That_Needs_Approval_Its_Decision_Names_The_Call` (B1)
  - `Given_A_Streamed_Decision_It_Names_The_Call_The_Stream_Carried` (B2)
  - `Given_A_Provider_That_Reuses_Call_Ids_A_Decision_Names_The_Renamed_Call` (B3, next to
    `Given_A_Provider_That_Reuses_Call_Ids_Across_Runs_A_Later_Approval_Runs_Its_Call`, `:642`)
  - `Given_An_Answer_That_Leaves_A_Decision_Open_The_Open_Decision_Names_Its_Call` (B4)
  - `Given_A_Content_Your_App_Made_It_Names_No_Call` (B5, a plain `[Fact]` on the constructor)
- `tests/Typeshift.Tests/Decisions/QuestionTests.cs`: `Given_Questions_Their_Decision_Names_The_Ask_User_Call` (B1)
- `tests/Typeshift.Tests/Approval/ModeTests.cs`: `Given_A_Plan_Its_Decision_Names_The_Exit_Plan_Mode_Call` (B1)
- `samples/Typeshift.Samples.Docs/Scenarios/AgUi.cs`: S1 after `:32` (reason, `toolCallId` against `call`'s, message,
  schema present, metadata as today); S3 by changing the approval's payload (`:45`) to the SDK's fuller shape with
  `toolCall`; S2 after `:60` (reason `input_required`, `toolCallId` present). The resume of questions stays.

### 2.5 Docs, changelog

- `docs/guide/chat-endpoint.md`, "Serve an AG-UI client": the `MapInterrupt` bullet (`:548-550`) says an approval and
  a plan become AG-UI's own tool approval, bound to the call by `toolCallId` with AG-UI's schema `{"approved":
  boolean}`, so a generic AG-UI frontend shows the prompt beside the call; questions become `input_required` with a
  schema of the answers; the metadata holds the decision's JSON either way. A JSON block may show one approval
  interrupt. The answer bullets (`:570-574`) add that AG-UI's own approval payload is that body. The callout
  "What the endpoint leaves out" (`:578-584`) drops the sentence about metadata instead of AG-UI's payload. Then
  `npm run docs:snippets` and `npm run docs:check`.
- `CHANGELOG.md`, `### Added`: "`DecisionRequestContent.CallId` names the model's call a decision waits for, the id
  its `FunctionCallContent` carries in the same response, so a UI shows the prompt beside the call. The docs' AG-UI
  endpoint uses it to ask with AG-UI's own tool approval, which a generic AG-UI frontend shows by itself."
- The sample's wire change (reason `decision` to `tool_call` and `input_required`) is docs only: no changelog line of
  its own beyond the sentence above.
- Decision: part of D93 (section 6.1).

## 3. C. WithConsoleTrace()

### 3.1 Code map

- `src/Typeshift/Telemetry/Telemetry.cs:9-39` the `Typeshift` `ActivitySource` and `StartRun` (the `invoke_agent`
  span, its tags `gen_ai.agent.name`, `gen_ai.request.model`, `typeshift.provider`, `gen_ai.conversation.id`, and
  MEAI's content marker `__EnableSensitiveData__`); `:41-63` usage and failure; `:67-134` decision events
  (`typeshift.decision.asked`, `typeshift.decision.settled`, tags `gen_ai.tool.name`, `gen_ai.tool.call.id`,
  `typeshift.decision.id`, `typeshift.decision.kind`, `typeshift.decision.outcome`, content tags only under capture).
- `src/Typeshift/Telemetry/InstrumentedClients.cs:53-54` MEAI's `OpenTelemetryChatClient` with source name
  `Typeshift`: the `chat {model}` spans and the metrics. The tool loop (MEAI's `FunctionInvokingChatClient`) takes that
  client's `ActivitySource` (`GetService<ActivitySource>()`, through `ModelPolicyChatClient.GetService`, `:88-89`) and
  writes `execute_tool {tool}` spans under the run; `orchestrate_tools` is skipped under an `invoke_agent` span.
- `src/Typeshift/Hosting/ModelPolicyChatClient.cs:376-415` retry and fallback events with
  `typeshift.model.failure`, `typeshift.model.retries`, `typeshift.model.from.*`, `typeshift.model.to.*`.
- `src/Typeshift/Conversations/ConversationChatClient.cs:16-21` (it holds `services`), `:39` and `:73`, the only two
  `Telemetry.StartRun` calls (every run, the raw path, sub-agents and handoffs pass here).
- `src/Typeshift/Telemetry/LogEvents.cs` 17 events of notable failures and Debug explanations; no per-step event.
- `src/Typeshift/DependencyInjection/TypeshiftBuilder.cs:10-21` the chain, `:257-262` `WithOptions`, `:312-322` the
  options instance, `:361-394` the scoped `With...` calls.
- `src/Typeshift/Generated/ModuleRegistration.cs:21-49` core singletons (`InstrumentedClients` at `:32`).
- `demos/Typeshift.Demos.Shared/Hosting/ConsoleSpans.cs:8-46` the demos' own process-wide listener
  (`AllDataAndRecorded`, every span of the process, `Console.Error`), used by `--trace` in
  `demos/Typeshift.Demos.{Coder,MultiProvider,Support}/Program.cs:20-22`; `check.sh full` runs two demos with `--trace`.
- `tests/Typeshift.Tests/Telemetry/Support/RecordedActivities.cs:9-49` the tests' listener; the content switch for one
  host is copied twice: `TelemetryTests.cs:848-856`, `DecisionTelemetryTests.cs:317-325`.
- `docs/guide/observability.md` sections Spans `:29`, Retries `:83`, Decisions `:99`, Logs `:129`, Message content
  `:195` (the one switch, `OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT`; an exception's message is no content),
  See a run locally `:222`.

### 3.2 Design

Where it hooks in:

1. **Log events per step, written by a console logger.** Adds new events and cost to every run, needs
   Microsoft.Extensions.Logging.Console or a provider of Typeshift's own, and repeats what the spans record. Model and
   tool calls are MEAI's spans, which logs do not see. Rejected.
2. **A run middleware.** Sees runs but neither model calls nor tool calls, sits below the conversation layer (no
   decisions), and adds a layer to every run that has it. Rejected.
3. **An `ActivityListener` over the spans every run records already** (D36), as the demos' `ConsoleSpans` does.
   **Chosen**, with three corrections of `ConsoleSpans`: it samples `AllData`, never `AllDataAndRecorded`; it prints
   only its own runtime's runs; it lives and dies with the container.

The parts:

- `src/Typeshift/Telemetry/ConsoleTrace.cs`, `internal sealed class ConsoleTrace : IDisposable`:
  - constructor `ConsoleTrace(TextWriter writer)`: keeps `TextWriter.Synchronized(writer)`, creates the listener
    (`ShouldListenTo = source => source.Name == Telemetry.SourceName`, `Sample = ConsoleTrace.Sample`,
    `ActivityStopped = Stopped`) and adds it with `ActivitySource.AddActivityListener`.
  - `internal static ActivitySamplingResult Sample(ref ActivityCreationOptions<ActivityContext> options) =>
    ActivitySamplingResult.AllData;` (a static, so a unit test reads it without racing other listeners).
  - `public void Started(Activity? run)`: sets the custom property `typeshift.console_trace` of `run` to `this` and
    writes the start line. Called by `Telemetry.StartRun` after it set the tags.
  - `Stopped(Activity span)`: finds the nearest ancestor-or-self `invoke_agent` span whose custom property is `this`
    (walking `Parent`); none means another runtime's or no run's span: write nothing. Writes the line of a `chat`,
    an `execute_tool` or an `invoke_agent` span (by `gen_ai.operation.name`); for `invoke_agent`, first one line per
    event in `span.Events` order, then the end line. Ignores every other operation.
  - `Dispose()`: disposes the listener.
  - A write that throws `IOException` or `ObjectDisposedException` disposes the listener, so the trace stops and the
    run goes on (a catch with a statement, never empty: slopwatch SW003).
- `Telemetry.StartRun(Agent agent, ResolvedChatOptions options, IChatClient client, ConsoleTrace? trace)`: as today,
  then `trace?.Started(activity)` as its last step.
- `ConversationChatClient` `:38-39` and `:72-73`: `var trace = services.GetService<ConsoleTrace>();` before
  `Telemetry.StartRun(agent, resolved, InnerClient, trace)`. Resolving first matters: the first resolution builds the
  trace and adds its listener, so that run's own span exists.
- `TypeshiftBuilder.WithConsoleTrace(TextWriter? writer = null)`: `_services.RemoveAll<ConsoleTrace>();` then
  `_services.AddSingleton(_ => new ConsoleTrace(writer ?? Console.Out));` (a factory, so the container builds it lazily
  and disposes it). The last call's writer wins.

What it costs when not called: no listener of Typeshift's; spans exist only where something else listens, as today;
one `GetService<ConsoleTrace>()` per run, a lookup that allocates nothing. `AllocationBudgetTests` must stay green with
unchanged budgets.

Interplay with OpenTelemetry: both listeners see the same spans. `AllData` creates spans the app's sampler dropped but
never records them, so an exporter skips them and the `traceparent` sampled flag stays the sampler's. One visible
effect without OpenTelemetry: with the trace on, `Activity.Current` is set during runs, so HttpClient sends a
`traceparent` header (sampled `00`) to the provider. Harmless; the docs say it.

Thread safety: callbacks come on the threads that stop spans, concurrently across runs; each line is built whole and
written with one `WriteLine` on a synchronized writer; the only shared state is the writer and immutable span data;
custom properties are set before any child span exists and only read afterwards (Activity locks them).

Native AOT: an `ActivityListener`, a `TextWriter` and invariant formatting; no reflection, no JSON. The AOT console
sample proves it (E4).

Message content: the trace prints only what the spans hold, so tool arguments, results and question texts appear only
when `OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT` is `true` (D36's switch, the observability page's rule).
Chat spans' `gen_ai.input.messages` and `gen_ai.output.messages` are never printed: too long for a line, and the app
has the answer itself. An exception's message is printed, as the spans' status carries it whatever the switch says.

Not `[Experimental]`: the call's shape is settled; the lines are for people, and the docs and D94 say their wording may
change in any release, so they are no API under D91.

### 3.3 Public API (exact)

```csharp
/// <summary>
/// Writes each run's steps to the console while you develop, one line each: the run's start and end with its model,
/// provider, duration and tokens, each model call and tool call, and the run's retries, fallbacks and decisions. Every
/// line names its run, so lines of concurrent runs stay apart. Messages and tool arguments appear only where the spans
/// carry them, when <c>OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT</c> is <c>true</c>. What OpenTelemetry
/// records stays as it is. The lines are for people and may change in any release. A later call replaces the writer.
/// More in the guide:
/// <see href="https://weboost-at.github.io/Typeshift/guide/observability#runs-in-the-console">Runs in the
/// console</see>.
/// </summary>
/// <param name="writer">Where the lines go; null for <see cref="Console.Out"/>, such as <c>Console.Error</c> to keep
/// standard output for your app.</param>
/// <returns>The same chain.</returns>
public TypeshiftBuilder WithConsoleTrace(TextWriter? writer = null)
```

PublicApi line: `public Typeshift.TypeshiftBuilder Typeshift.TypeshiftBuilder.WithConsoleTrace(System.IO.TextWriter?
writer = null)` (one line in the file). **Additive** (a new member of a sealed class; `TypeshiftBuilder` appears in
`GeneratedContract.verified.txt` only as a parameter type of `ModuleRegistration`, whose lines do not change). No
exception: no `<exception>` tag.

### 3.4 What it prints (the line contract tests check)

Every line: `[typeshift <tag>] <indent><agent>: <step>`

- `<tag>`: the first six hex digits of the `SpanId` of the outermost traced run span above the line's span (the run
  itself for its own lines). Sub-agents and handoffs share their caller's tag.
- `<indent>`: two spaces per traced `invoke_agent` span between the line's run span and the outermost one (0 for the
  outermost run's lines).
- `<agent>`: `gen_ai.agent.name` of the line's run span (for a chat or tool span, its nearest traced run span).
- `<d>`: `Duration.TotalSeconds` with two decimals, `CultureInfo.InvariantCulture`.
- `<cut x>`: `x` with CR and LF as spaces, at most 200 characters, then `...` when cut.

| When | `<step>` |
|---|---|
| A run starts (`Started`) | `run started` + `, <model>` when `gen_ai.request.model` + ` on <provider>` when `typeshift.provider` + `, conversation <id>` when `gen_ai.conversation.id` |
| A `chat` span ends | `chat <gen_ai.response.model ?? gen_ai.request.model>, <d> s` + `, <in> in / <out> out tokens` when both usage tags + `, failed: <error.type>` when the status is an error |
| An `execute_tool` span ends | `tool <gen_ai.tool.name>, <d> s` + `, failed: <error.type>: <StatusDescription>` on error + `, arguments <cut gen_ai.tool.call.arguments>` and `, result <cut gen_ai.tool.call.result>` when the tags are present |
| The run ends, each `typeshift.model.retry` event | `retry <from.model>` + ` on <from.provider>` + ` after <typeshift.model.failure>` |
| each `typeshift.model.fallback` event | `fallback from <from.model>[ on <from.provider>] to <to.model>[ on <to.provider>] after <failure>` |
| each `typeshift.decision.asked` event | `asks approval of <tool>` / `asks approval of the plan` / `asks questions` (by kind) + `, decision <id>` + `, arguments <cut>` when present |
| each `typeshift.decision.settled` event | `<tool> <outcome>` + `, decision <id>` when it has one + `, result <cut>` when present |
| The run ends | on error: `run failed, <d> s, <error.type>: <StatusDescription>`; otherwise `run ended` + ` waiting for <n> decision(s)` when `typeshift.decisions.asked` (`decision` for 1) + `, <d> s` + the tokens as for chat |

Example (no content capture):

```text
[typeshift 3fa2c1] support: run started, gpt-4o-mini on openai, conversation 42
[typeshift 3fa2c1] support: chat gpt-4o-mini, 1.24 s, 812 in / 64 out tokens
[typeshift 3fa2c1]   billing: run started, gpt-4o-mini
[typeshift 3fa2c1]   billing: chat gpt-4o-mini, 0.61 s, 402 in / 30 out tokens
[typeshift 3fa2c1]   billing: run ended, 0.70 s, 402 in / 30 out tokens
[typeshift 3fa2c1] support: tool billing_agent, 0.71 s
[typeshift 3fa2c1] support: chat gpt-4o-mini, 0.90 s, 1310 in / 41 out tokens
[typeshift 3fa2c1] support: asks approval of close_ticket, decision 0196f2a1c3d84e5f9a0b
[typeshift 3fa2c1] support: run ended waiting for 1 decision, 2.95 s, 2122 in / 105 out tokens
```

A stream the caller leaves early ends its span without usage or error, so it reads `run ended, <d> s`. No new span
tag or event is added for the trace.

### 3.5 Behavior rules (each a test)

- C1. A run writes its start line, a line per model call and tool call in the order they end, then its end line.
- C2. The chat line holds the model, the duration as `\d+\.\d{2} s` (under any culture) and the tokens.
- C3. Without content capture no line holds a tool's arguments or result; with it the tool line holds both.
- C4. A result longer than 200 characters is cut and ends in `...`.
- C5. A tool that throws writes `failed:` with the exception's type and message; the run goes on.
- C6. A run that asks writes `asks ...` with the decision's id, and ends `waiting for 1 decision`.
- C7. A run that fails ends with `run failed` and the exception's type.
- C8. A retry under a model policy writes its `retry ... after ...` line before the run's end line.
- C9. A sub-agent's lines are indented under its caller's and share its tag.
- C10. Two runs at once: every line is whole (matches the line pattern) and carries its own run's tag.
- C11. A run of another container in the same process, with or without a trace of its own, writes nothing to this
  trace's writer.
- C12. The trace samples `AllData`, never recording.
- C13. A writer that throws stops the trace; the run answers.
- C14. A second `WithConsoleTrace(writer)` replaces the first writer.

### 3.6 Tests

New `tests/Typeshift.Tests/Telemetry/ConsoleTraceTests.cs`, `: AgentTestBase`, overriding `ConfigureServices` to
add `.WithConsoleTrace(Trace)` (a `StringWriter` of the test) to the base's chain (`AgentTestBase.cs:30-41`); lines
read with a small helper in `Telemetry/Support` (for example `TraceLines`). Move the duplicated content switch
(`TelemetryTests.cs:848-856`, `DecisionTelemetryTests.cs:317-325`) into `Telemetry/Support` and use it from all three
(no duplicated helper). A throwing writer fake goes in `Testing/Fakes` or `Telemetry/Support`.

- `Given_A_Run_The_Trace_Writes_Its_Start_Each_Call_And_Its_End_In_Order` (C1)
- `Given_A_Model_Call_Its_Line_Holds_The_Model_The_Duration_And_The_Tokens` (C2)
- `Given_No_Content_Capture_No_Line_Holds_A_Tools_Arguments_Or_Result` (C3)
- `Given_Content_Capture_The_Tool_Line_Holds_Its_Arguments_And_Result` (C3)
- `Given_A_Long_Result_The_Tool_Line_Cuts_It` (C4)
- `Given_A_Tool_That_Throws_Its_Line_Says_It_Failed_With_The_Exception` (C5)
- `Given_A_Run_That_Asks_It_Writes_The_Decision_And_Ends_Waiting` (C6)
- `Given_A_Run_That_Fails_Its_End_Line_Names_The_Exception` (C7)
- `Given_A_Retry_Under_A_Model_Policy_It_Writes_The_Retry_Before_The_End` (C8; `#pragma warning disable TYPESHIFT001`
  with its reason, as `TelemetryTests.cs:1`)
- `Given_A_Sub_Agent_Its_Lines_Are_Indented_Under_The_Callers_Tag` (C9)
- `Given_Two_Runs_At_Once_Each_Line_Is_Whole_And_Names_Its_Run` (C10; two conversations held at a gate with
  `TaskCompletionSource`, awaited with `.WaitAsync(Ct)`)
- `Given_A_Run_Of_Another_Container_It_Writes_Nothing_Here` (C11)
- `Given_The_Trace_It_Samples_Spans_Without_Recording_Them` (C12, reads `ConsoleTrace.Sample`)
- `Given_A_Writer_That_Throws_The_Run_Answers_And_The_Trace_Stops` (C13)
- `Given_A_Second_Call_The_Last_Writer_Gets_The_Lines` (C14)

Assertions on durations use the pattern, never a value: spans measure real time, which the tests do not control.
CI's da-DK run covers the invariant decimal point.

### 3.7 Docs, samples, demos, changelog

- `docs/guide/observability.md`: a new `## Runs in the console` before `## See a run locally` (anchor
  `runs-in-the-console`, which the XML docs link). Lead: while you develop, `WithConsoleTrace()` prints each run's
  steps, with no OpenTelemetry setup and no dashboard. A snippet from the docs sample (region `console-trace`), then a
  list: what a line holds (the run's tag, the agent, the step), the example above as a `text` block, content only with
  the capture variable (link `#message-content`), `WithConsoleTrace(Console.Error)` for a console app whose output
  is its product, it leaves what OpenTelemetry records unchanged, the `traceparent` note, works in a runtime from
  `TypeshiftRuntime.Create` without a logger, lines may change in any release. A `::: warning` callout titled for
  production: the lines go wherever the app's console goes, and with capture on they hold customers' data, so the
  trace belongs to development. The page's lead names the console trace in its last sentence only if it reads
  naturally (reread the lead; the owner reads leads first).
- `docs/guide/registration.md:96`, a row after `WithMcpToolProvider`: `` | `WithConsoleTrace(writer)` | A trace of
  each run's steps, one line each, to the console or to `writer`, while you develop ([Runs in the
  console](./observability.md#runs-in-the-console)) | Singleton | ``.
- `AGENTS.md:184` (fact map, observability row): add "each run's steps in the console (`WithConsoleTrace`)" to the
  facts and `registration.md#the-chain` (the row) to "Also mentioned in".
- Docs sample: region `console-trace` in `samples/Typeshift.Samples.Docs/Scenarios/Observability.cs`, showing the
  plain call in a console app's runtime, `TypeshiftRuntime.Create(client, typeshift => typeshift.WithConsoleTrace())`;
  a scenario method `RunConsoleTraceAsync(IChatClient client)`, called from `Program.cs` beside `NoContainer` (`:24`),
  that builds the same runtime with a `StringWriter`, runs the research agent once on the canned client and checks a
  `chat` line, a `tool find_companies` line and the end line, and that no line holds the tool's arguments.
- AOT sample (E4), `samples/Typeshift.Samples.Console/Program.cs`: a second runtime from
  `TypeshiftRuntime.Create(new ScriptedChatClient(), typeshift => typeshift.WithConsoleTrace(trace))` with a
  `StringWriter`, one run, `Expect` a `chat` line and the end line. Never inside the `aot-tracker` region (`:15-20`),
  which `native-aot.md` shows.
- Demos (E4): `demos/Typeshift.Demos.{Coder,MultiProvider,Support}/Program.cs:20-22` call
  `.WithConsoleTrace(Console.Error)` on their chain when `--trace` is given (a variable for the chain, then an `if`);
  delete `demos/Typeshift.Demos.Shared/Hosting/ConsoleSpans.cs`; grep the demos' READMEs for `--trace` and keep their
  wording true.
- `CHANGELOG.md`, `### Added`: "`AddTypeshift().WithConsoleTrace()` writes each run's steps to the console while you
  develop, one line each: the run's start and end with its model, provider, duration and tokens, each model call and
  tool call, and its retries, fallbacks and decisions. Every line names its run, so concurrent runs stay apart. Tool
  arguments and results appear only when `OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT` is `true`, as on the
  spans, and what OpenTelemetry records stays as it is. `WithConsoleTrace(Console.Error)` writes to another writer."
- Decision D94 (section 6.2). Glossary: no new term. `what-is-typeshift.md#before-you-ship`: no line (the trace is
  off unless called; the observability callout covers it).

## 4. D. The 1.0.0-beta.1 release

### 4.1 What changes for a beta (verified where marked)

- **Version and tag.** The tag is `v1.0.0-beta.1`: `vMAJOR.MINOR.PATCH-PRERELEASE`, which MinVer reads and the release
  workflow expects (`release.yml:64-71` checks `Typeshift.1.0.0-beta.1.nupkg`). Keep the dot in `beta.N`, so `beta.10`
  sorts after `beta.9` (numeric identifiers compare as numbers).
- **MinVer** needs no setting (verified): the tag packs `1.0.0-beta.1`, a later commit `1.0.0-beta.1.<height>`.
  `MinVerMinimumMajorMinor` stays 0.1 (it only matters without tags; CI fetches them, `ci.yml:49,64`).
  `releasing.md`'s "Versions" paragraph describes only a stable tag's next version; E5 adds the prerelease case.
- **NuGet ordering.** `1.0.0-beta.1` > `0.1.0-alpha.8` (major first), so `dotnet add package Typeshift --prerelease`
  takes it; `--prerelease` stays on every page (`getting-started.md:18`, `registration.md:15`, `index.md:65`,
  `PACKAGE.md:11`, `README.md:33`). nuget.org marks it prerelease by its version; the workflow passes `--prerelease` to
  GitHub for a tag with a hyphen (`release.yml:99`).
- **Analyzer releases.** Step 2 is skipped for a prerelease (`## Release <version>` takes a plain version, RS2007), so
  `AnalyzerReleases.Unshipped.md` keeps its rows until 1.0.0. No plan of this milestone adds a diagnostic; if one
  does, its row goes to Unshipped as usual and its number counts as taken (D49).
- **API comparison.** Step 3 becomes two checks: `git diff v0.1.0-alpha.8 -U0 --
  tests/Typeshift.Generators.Tests/Snapshots/PublicApi.verified.txt` shows no removed or changed line, except lines
  of `[Experimental]` members, each with its line under Changed; and `dotnet pack` passes package validation against
  0.1.0-alpha.8 (`Typeshift.csproj:18-19`). A pack downloads the baseline from nuget.org. Removing an
  `[Experimental]` attribute (the live-provider plan's lift) does not trip validation; changing an experimental
  member's signature does, and needs `src/Typeshift/CompatibilitySuppressions.xml` (`dotnet pack
  -p:GenerateCompatibilitySuppressionFile=true`), reviewed line by line. None exists today.
- **The stamp and the generated contract.** `KnownTypes.StampVersion` stays 25 (`src/Typeshift.Generators/Naming/
  KnownTypes.cs:9`) and `git diff --exit-code v0.1.0-alpha.8 --
  tests/Typeshift.Generators.Tests/Snapshots/GeneratedContract.verified.txt` is empty: the guard test ties any change
  there to a stamp raise, which D91 forbids.
- **CI never ran on the build branch** (fact above): the pack, package validation, the package consumer, the Windows
  and macOS legs and the docs build run first when the owner opens a pull request or merges. E0 brings the pack and
  the consumer into `check.sh full`; the OS legs need the pull request.
- **The package consumer's float.** `samples/Typeshift.Samples.PackageConsumer/Directory.Packages.props` floats
  `0.1.0-*`. CI's feed is fresh, so the tag's run resolves `1.0.0-beta.1` (verified), but a local feed with an old
  0.1.0 pack silently tests the old package after the tag. E5 changes the float to `*-*` (verified to pick the
  newest), keeping the comment's intent ("whatever CI just packed").
- **"Alpha" wording.** `docs/guide/what-is-typeshift.md:13-19` (callout "Typeshift is in alpha"),
  `src/Typeshift/PACKAGE.md:6` ("**Alpha:** the API may change between releases."), `README.md:26-28` (the owner's
  text: a proposal only), `AGENTS.md:152` (fact map: "that it is in alpha"), `AGENTS.md:16` (Start here row "Remove or
  change public API" points to `#breaking-changes-during-the-alpha`) and `AGENTS.md:196` (the change checklist row
  still says the stamp is raised when the contract changes). The docs site's version beside the logo and in
  `llms.txt` comes from the newest changelog heading (`docs/.vitepress/config.mts:15`), so it reads `1.0.0-beta.1`
  from the release commit on, without an edit.
- **The baseline after the release.** `releasing.md:113-115` keeps 0.1.0-alpha.8 as the baseline until 1.0, which lets
  beta.2 remove what beta.1 added, against D91 ("every 1.0.0-beta.N only adds"). Owner call 7.2: move the baseline to
  each published release.

### 4.2 What the agents prepare (slice E5, the last of the milestone)

1. **Changelog (step 1).** Rename `## [Unreleased]` to `## [1.0.0-beta.1] - <YYYY-MM-DD>` (the day of the slice), open
   an empty `## [Unreleased]` above it, and write the lead under the new heading (draft; the owner reads it):

   > The first beta. From this release on, every release only adds, as
   > [Compatibility from the first beta](https://weboost-at.github.io/Typeshift/contributing/releasing#compatibility-from-the-first-beta)
   > says: no public member of 0.1.0-alpha.8 is removed or changed, module stamps stay at version 25, so a referenced
   > project built with alpha.8 keeps working, and everything alpha.8 stored still reads. Members marked experimental,
   > the model policy among them, may still change, each with a line under Changed.

   Then check every line of the section: under Added, Changed, Removed or Fixed only; a **Breaking:** line only for an
   `[Experimental]` member; no Removed line at all (grep `### Removed` in the section must find nothing or only
   experimental members).
2. **Analyzer releases (step 2).** Nothing to move (prerelease). Check: `git diff v0.1.0-alpha.8 --
   src/Typeshift.Generators/AnalyzerReleases.Unshipped.md` adds rows only and changes no severity.
3. **API comparison (step 3).** In the slice report, paste the output of
   `git diff v0.1.0-alpha.8 -U0 -- tests/Typeshift.Generators.Tests/Snapshots/PublicApi.verified.txt | grep -E '^-[^-]'`
   (expected empty, or experimental members only, each named with its Changed line); the exit code of the
   `GeneratedContract` diff (0); `StampVersion = 25`; every interface member the API diff adds (`Typeshift.I...`) has a
   default body in source. Then `rm -rf artifacts/packages artifacts/consumer-packages`, `dotnet pack src/Typeshift -c
   Release --no-build -o artifacts/packages` (package validation passes), and a simulated release pack,
   `dotnet pack src/Typeshift -c Release --no-build -o artifacts/beta-check -p:MinVerVersionOverride=1.0.0-beta.1`,
   which must produce `Typeshift.1.0.0-beta.1.nupkg` and pass validation too. Run the consumer against the regular
   pack as `ci.yml:134-160` does (run, publish without XML docs, CS1591 with `-p:ChooseDocs=true`).
4. **Demos (step 4).** `check.sh full` builds them with warnings as errors and runs the three offline. The owner checks
   the `demos` workflow on `main` after the merge (4.3).
5. **Measurements (step 5).** `dotnet run --project tools/Typeshift.Tools.Generators -c Release -- measure` and
   `-- fuzz 4`; compare `measure` with `docs/contributing/status.md:70-81`; update the table and "Measured for" only
   when a number moved for a reason the changelog names; a cut that throws in `fuzz` stops the release for a fix slice
   (`HalfTypedSources`). If the live-provider plan's `tools/Typeshift.Tools.Performance` landed, run its offline
   `measure` too and compare with `status.md#measurements`; `smoke --spend` only as that plan budgets.
6. **Wording.** `docs/guide/what-is-typeshift.md:13-19`, the callout becomes (draft):

   ```markdown
   ::: warning Typeshift is in beta
   From 1.0.0-beta.1 on, each release only adds: no member is removed or changed, and what your stores keep still
   reads. Members marked experimental, such as the model policy, may still change, and the
   [changelog](https://github.com/weboost-at/Typeshift/blob/main/CHANGELOG.md) says so. [Known
   gaps](../contributing/status.md#known-gaps) lists what is open.

   These pages describe the `main` branch, so they can be ahead of the package you installed. The version beside the
   Typeshift logo is the newest package.
   :::
   ```

   `src/Typeshift/PACKAGE.md:6`: "**Beta:** each release only adds to the API; members marked experimental may still
   change." `AGENTS.md:152`: "that it is in beta and what the beta promises". `AGENTS.md:16`: the row reads "Remove or
   change public API | Only an `[Experimental]` member, from the first beta (D91): `docs/contributing/releasing.md#compatibility-from-the-first-beta`;
   "Removed or changed public API" in the change checklist" (the playbook column stays). `AGENTS.md:196`: "... the
   reviewed `PublicApi.verified.txt`; from the first beta only an `[Experimental]` member changes, and
   `GeneratedContract.verified.txt` and `KnownTypes.StampVersion` stay (D91); ...". `releasing.md` "Versions": one
   sentence on a commit after a prerelease tag (`1.0.0-beta.1.2`); "Compatibility from the first beta", first bullet:
   per owner call 7.2. Reread every lead and pitch line touched.
7. **The consumer's float**: `0.1.0-*` to `*-*` in
   `samples/Typeshift.Samples.PackageConsumer/Directory.Packages.props:10`, comment kept true.
8. **README proposal** (never an edit): the text of 4.4 item 9, in the slice report and in
   `plans/release-checklist.md`.
9. `npm run docs:check`, then `.claude/scripts/check.sh full`, FULL GREEN; the release-prep commit is the branch's last.

### 4.3 What only the owner does

- Merge the build branch into `main`, preferably through a pull request so CI runs its full matrix (Windows, macOS,
  the pack with package validation, the consumer, the docs build). Keep the commits (merge commit or rebase, not
  squash): each is one change by AGENTS.md's commit rules.
- Run the `demos` workflow by hand on `main` (Actions > demos > Run workflow) and wait for green, since no pull request
  waits for it.
- Read the changelog lead, the API diff in E5's report, and the beta wording of `what-is-typeshift.md` and
  `PACKAGE.md`; decide the README text.
- Tag and push: `git tag -a v1.0.0-beta.1 -m "Typeshift 1.0.0-beta.1"` on `main`'s head after CI is green, then
  `git push origin v1.0.0-beta.1`.
- Approve the `release` environment; check nuget.org and the GitHub release.
- Owner calls 7.1 to 7.4.

### 4.4 The release checklist (copy into `plans/release-checklist.md`)

**At a glance**

1. E5 landed and reviewed: changelog section `[1.0.0-beta.1]` with its lead, wording, API diff clean, pack and
   consumer green, measurements compared, FULL GREEN.
2. Merge the branch into `main` (pull request recommended); CI green on `main`, including the pack and the consumer.
3. Run the `demos` workflow on `main`; green.
4. Date in `CHANGELOG.md` is the tag's day (fix it on `main` if not).
5. `git tag -a v1.0.0-beta.1 -m "Typeshift 1.0.0-beta.1"` on `main`, `git push origin v1.0.0-beta.1`.
6. Approve the `release` environment.
7. Check nuget.org (1.0.0-beta.1, prerelease), the GitHub release (prerelease, the section as notes, packages
   attached) and the docs site (version beside the logo).
8. README: apply or decline the proposed text.
9. Next session's first commit: `PackageValidationBaselineVersion` to `1.0.0-beta.1` (owner call 7.2).

**In detail**

1. **Before merging.** Read E5's report: the changelog lead and lines, `PublicApi` diff (no `-` lines but experimental
   members, each with its Changed line), the generated contract unchanged, stamp 25, package validation passed for
   both the branch pack and the simulated `1.0.0-beta.1` pack, the consumer ran, `measure` and `fuzz` results.
   Nothing may land after E5's commit.
2. **Merge.** Open a pull request from the build branch to `main` (or ask the orchestrator to open one); wait for
   `ci` (Linux, Windows, macOS; the second run of the suite on `main` after the merge) and `docs`; merge without
   squashing.
3. **Demos.** Actions > `demos` > Run workflow on `main`; a red demo is fixed before the tag, or the release notes say
   so.
4. **Changelog date.** If the tag's day differs from the heading's date, change the date in one commit on `main` and
   wait for CI. The docs site shows `1.0.0-beta.1` from the merge on; that is by design (`releasing.md` step 1).
5. **Tag.** `git checkout main && git pull`, then `git tag -a v1.0.0-beta.1 -m "Typeshift 1.0.0-beta.1"` and
   `git push origin v1.0.0-beta.1`. Never `v1.0.0-beta1` or `v1.0`: MinVer and the workflow read only
   `vMAJOR.MINOR.PATCH[-prerelease]`, and the dot keeps betas in numeric order.
6. **Release workflow.** `tag` checks the tag is on `main` and the changelog has `## [1.0.0-beta.1]`; `build` runs CI
   on the tag and packs `1.0.0-beta.1` (package validation against 0.1.0-alpha.8 again); `publish` waits for your
   approval of `release`, pushes the package and symbols by trusted publishing (`NUGET_USER`, unchanged since the
   alphas) and creates the GitHub release marked prerelease. A failed GitHub release step is rerun alone; the push
   skips what nuget.org has.
7. **Check.** nuget.org lists 1.0.0-beta.1 as the newest prerelease; `dotnet add package Typeshift --prerelease` in an
   empty project takes it; the GitHub release holds the section's text and the packages; the docs site's version
   reads 1.0.0-beta.1.
8. **Nothing to do** for MinVer, trusted publishing, the analyzer release files (prerelease) or the stamp.
9. **README** (`README.md:26-28`), proposed text, yours to apply or decline:

   ```markdown
   > [!NOTE]
   > Typeshift is in beta: from 1.0.0-beta.1 on, each release only adds to the API, and members marked experimental
   > may still change. [Status](docs/contributing/status.md) lists what is open.
   ```

### 4.5 After the release

- First commit of the next build session (owner call 7.2 default): `PackageValidationBaselineVersion` in
  `src/Typeshift/Typeshift.csproj` to `1.0.0-beta.1`, and `releasing.md:113-115` says the baseline names the latest
  release (after 1.0, the latest stable one). Needs the package on nuget.org.
- The changelog's `[Unreleased]` takes the next beta's lines.

## 5. Slices

Order: E0 early (any phase-1 slot), then E1, E2, E3, E4 in any phase after the default-provider slices that touch
the same files (`TypeshiftBuilder.cs`, `registration.md`, `CHANGELOG.md`, `AGENTS.md`), and E5 last of all. Each
builder runs `.claude/scripts/check.sh full` before it hands back.

### 5.1 E0. Pack and consumer in `check.sh full` (sweeper or mid tier, about 15 tool calls)

- Goal: package validation against 0.1.0-alpha.8 and the package consumer run in every full check, since CI never
  runs on the branch.
- Order: in `.claude/scripts/check.sh`, after the three test runs: `rm -rf artifacts/packages
  artifacts/consumer-packages`, `step "pack (package validation)" dotnet pack src/Typeshift -c Release --no-build -o
  artifacts/packages`, `step "package consumer" dotnet run --project samples/Typeshift.Samples.PackageConsumer -c
  Release`. Run it once.
- Files: `.claude/scripts/check.sh`.
- Done: `artifacts/check/summary.txt` shows both steps PASS and FULL GREEN.
- Reviewer looks hardest at: the `rm` runs before the pack (a stale pack in the feed wins the consumer's float); the
  steps fail the script on a validation error (try a planted break in a scratch copy, not committed).

### 5.2 E1. Decision content outside Typeshift: JSON and the call id (strongest model: public API, a wire contract)

- Goal: sections 1 and 2.2 library part: `AddTypeshiftContentTypes()`, `DecisionContentJsonContext`,
  `DecisionRequestContent.CallId`.
- Order: (1) `DecisionRequestContent.CallId`, set in `ConversationChatClient.Asking`, with the B1 to B5 tests; (2) the
  context, the discriminator constant and the extension, with `DecisionContentJsonTests`; (3) `PublicApi` snapshot
  (read the received diff, accept with `ACCEPT_SNAPSHOTS=1`, then `git diff` the snapshots folder: three plus one
  added lines, nothing removed); (4) the AOT console sample check (1.6); (5) docs: `chat-endpoint.md` new section and
  the AG-UI bullet, the one-line sample change, `native-aot.md`, `npm run docs:snippets`, `npm run docs:check`;
  (6) `CHANGELOG.md` (two Added lines), D93 with its index row, D81's amended sentence, `AGENTS.md:182`.
- Files (about 16): `src/Typeshift/Decisions/DecisionRequestContent.cs`,
  `src/Typeshift/Decisions/DecisionContentJsonContext.cs` (new), `src/Typeshift/Hosting/TypeshiftExtensions.cs`,
  `src/Typeshift/Conversations/ConversationChatClient.cs`, `src/Typeshift/Decisions/DecisionDocument.cs` (if a helper
  is needed), `tests/Typeshift.Tests/Decisions/DecisionContentJsonTests.cs` (new),
  `tests/Typeshift.Tests/Approval/ToolApprovalTests.cs`, `tests/Typeshift.Tests/Decisions/QuestionTests.cs`,
  `tests/Typeshift.Tests/Approval/ModeTests.cs`, `tests/Typeshift.Generators.Tests/Snapshots/PublicApi.verified.txt`,
  `samples/Typeshift.Samples.Console/Program.cs`, `samples/Typeshift.Samples.Docs/Web/ChatEndpoints.AgUi.cs`,
  `docs/guide/chat-endpoint.md`, `docs/guide/native-aot.md`, `CHANGELOG.md`, `docs/contributing/decisions.md`,
  `AGENTS.md`.
- Done shows: the 9 JSON tests and 7 call-id tests green; the AOT and trimmed publishes and runs pass with the new
  check; snapshot diff adds only; `GeneratedContract.verified.txt` untouched; FULL GREEN.
- Reviewer looks hardest at: the app's resolvers keep precedence (`Combine(existing, ours)`, never ours first); the
  read-only case changes nothing before it throws; the discriminator is exactly `decisionRequest` and a constant;
  `CallId` comes from the batch's call after D59's renaming, for approvals, plans and questions, and in the waiting
  branch (`:236-239`); the AOT sample uses `JsonTypeInfo` overloads (no IL2026 or IL3050); no test compares
  `JsonElement`s by equality; D93 cites only decisions in force.

### 5.3 E2. AG-UI's own approval in the docs sample (mid tier, about 40 tool calls)

- Goal: section 2's mapping in the sample, its scenario checks and the docs.
- Order: the two schemas and `Interrupt` in `ChatEndpoints.AgUi.cs`; the scenario checks S1 to S3 in
  `Scenarios/AgUi.cs`; `dotnet run --project samples/Typeshift.Samples.Docs -c Release`; the AG-UI section of
  `chat-endpoint.md` (bullets, an interrupt JSON block, the callout); `npm run docs:snippets`, `npm run docs:check`.
- Files: `samples/Typeshift.Samples.Docs/Web/ChatEndpoints.AgUi.cs`, `samples/Typeshift.Samples.Docs/Scenarios/AgUi.cs`,
  `docs/guide/chat-endpoint.md`.
- Done shows: the docs scenarios pass with the new checks; the snippet on the page matches the sample; FULL GREEN.
- Reviewer looks hardest at: `toolCallId` equals the TOOL_CALL_START's id the same stream carried (not the decision
  id); the approval schema is byte-equal in meaning to AG-UI's; the conversation still comes from the route, not
  `input.ThreadId`; the snippet regions' line anchors were refreshed (`npm run docs:snippets` run and committed with
  the page); the page states nothing the scenario does not check.

### 5.4 E3. WithConsoleTrace: library, tests, docs (strongest model: concurrency, a listener's lifetime, public API)

- Goal: section 3 except the AOT sample and the demos.
- Order: (1) `ConsoleTrace` and the `StartRun` parameter, the two `ConversationChatClient` call sites; (2)
  `WithConsoleTrace`; (3) `ConsoleTraceTests` with the moved content switch; (4) `PublicApi` snapshot; (5) the docs
  sample region and scenario; (6) `observability.md` section, `registration.md` row, `AGENTS.md:184`; (7)
  `CHANGELOG.md`, D94 with its index row.
- Files (about 14): `src/Typeshift/Telemetry/ConsoleTrace.cs` (new), `src/Typeshift/Telemetry/Telemetry.cs`,
  `src/Typeshift/Conversations/ConversationChatClient.cs`, `src/Typeshift/DependencyInjection/TypeshiftBuilder.cs`,
  `tests/Typeshift.Tests/Telemetry/ConsoleTraceTests.cs` (new), `tests/Typeshift.Tests/Telemetry/Support/*` (the
  lines helper, the moved capture helper, a throwing writer), `tests/Typeshift.Tests/Telemetry/TelemetryTests.cs` and
  `DecisionTelemetryTests.cs` (use the moved helper), `tests/Typeshift.Generators.Tests/Snapshots/PublicApi.verified.txt`,
  `samples/Typeshift.Samples.Docs/Scenarios/Observability.cs`, `samples/Typeshift.Samples.Docs/Program.cs`,
  `docs/guide/observability.md`, `docs/guide/registration.md`, `AGENTS.md`, `CHANGELOG.md`,
  `docs/contributing/decisions.md`.
- Done shows: 15 tests green three times and under da-DK; `AllocationBudgetTests` green with unchanged budgets; the
  docs scenario's trace check passes; FULL GREEN.
- Reviewer looks hardest at: `Sample` returns `AllData`, never `AllDataAndRecorded`; the trace is resolved before
  `StartRun` and the mark set before any child span; a span with no traced run above it writes nothing; every line is
  one `WriteLine` on a synchronized writer; a throwing writer can never fail a run (no exception escapes
  `ActivityStopped` or `Started`); the listener is disposed with the container (factory registration, not an
  instance); no content tag printed unless present; durations invariant; no new span tag, event or log event; the
  page's rules on content match the observability page word for word in substance.

### 5.5 E4. WithConsoleTrace in the AOT sample and the demos (mid tier, about 35 tool calls)

- Goal: prove the trace under Native AOT and trimmed; replace the demos' `ConsoleSpans`.
- Order: the AOT sample's second runtime and its `Expect`s; the three demos' `--trace` through `WithConsoleTrace
  (Console.Error)`; delete `ConsoleSpans.cs`; the demos' READMEs; `check.sh full` (it runs two demos with `--trace`).
- Files: `samples/Typeshift.Samples.Console/Program.cs`, `demos/Typeshift.Demos.Coder/Program.cs`,
  `demos/Typeshift.Demos.MultiProvider/Program.cs`, `demos/Typeshift.Demos.Support/Program.cs`,
  `demos/Typeshift.Demos.Shared/Hosting/ConsoleSpans.cs` (deleted), demos READMEs if they describe the output.
- Done shows: AOT and trimmed publishes with `-warnaserror` and their runs pass; demos build and run offline; FULL
  GREEN.
- Reviewer looks hardest at: nothing inside the `aot-tracker` region changed; the demos print to standard error as
  before; no demo still names `ConsoleSpans`.

### 5.6 E5. Prepare the 1.0.0-beta.1 release (mid tier; strongest if the API diff shows any `-` line)

- Goal: section 4.2, steps 1 to 9; the owner gets a branch that only needs merging and a tag.
- Order: as 4.2. The changelog rename is in the last commit of the branch.
- Files: `CHANGELOG.md`, `docs/guide/what-is-typeshift.md`, `src/Typeshift/PACKAGE.md`, `AGENTS.md`,
  `docs/contributing/releasing.md`, `docs/contributing/status.md` (only if a measurement moved),
  `samples/Typeshift.Samples.PackageConsumer/Directory.Packages.props`, and the ledger's
  `plans/release-checklist.md` (the orchestrator's file).
- Done shows: the report holds the API diff output, the contract and stamp checks, both packs and the consumer, the
  `measure` and `fuzz` results, and the README proposal; FULL GREEN.
- Reviewer looks hardest at: the lead claims nothing the diff contradicts; no **Breaking:** or Removed line but for
  experimental members; the `[Unreleased]` heading is back and empty; the simulated `1.0.0-beta.1` pack exists and
  validated; `README.md` untouched; the AGENTS rows and `releasing.md` agree with D91.

## 6. Decisions (drafts; number after the highest at build time, D92 being the default-provider plan's)

### 6.1 D93. A decision's content leaves Typeshift by a call on your JSON options, and names its call {#d93}

- **Status:** agent, for 1.0.0-beta.1, from the owner's extras.
- **Context:** a response that waits carries each decision as a `DecisionRequestContent` (D81). A serializer of
  Microsoft.Extensions.AI's types, such as AG-UI's conversion, an endpoint that returns a `ChatResponse` or a
  `LoggingChatClient` at trace level, writes `AIContent` by its derived types and throws on one it does not know.
  Microsoft.Extensions.AI 10.11 adds a type only to options that are not read-only (`AddAIContentType`), and its
  `DefaultOptions` are read-only from the start. That call alone fails under Native AOT too, where no resolver has the
  type's contract. AG-UI's own approval binds a prompt to the call it shows by the model's call id, which a decision
  does not carry (D80).
- **Decision:** `options.AddTypeshiftContentTypes()` on options of the app's. It appends Typeshift's source-generated
  contract of the content after the options' resolvers (Microsoft.Extensions.AI's defaults when they have none) and
  adds the content to the derived types of `InputRequestContent` and `AIContent` under `decisionRequest`, through
  `AddAIContentType`. Each content also carries `CallId`, the id of the model's call it waits for as the response
  names it; the decision's id stays the one to answer by. The mapping to AG-UI lives in the docs sample: an approval
  and a plan as AG-UI's tool approval (`tool_call`, `toolCallId`, `{"approved": boolean}`), questions as
  `input_required`, the decision's JSON as metadata.
- **Details:** call it once for each options instance; a second call fails at their first use, with
  System.Text.Json's message. The discriminator follows Microsoft.Extensions.AI's names for its own contents. The
  content is still never stored and never sent to a provider.
- **Where:** `Hosting/TypeshiftExtensions.cs`, `Decisions/DecisionContentJsonContext.cs`,
  `Decisions/DecisionRequestContent.cs`, `Conversations/ConversationChatClient.cs`;
  `samples/Typeshift.Samples.Docs/Web/ChatEndpoints.AgUi.cs`.
- **Alternatives:** a module initializer, which finds no options to change and would be static mutable state;
  Typeshift's own tool options, which never serialize a response; a ready-made read-only options instance, which an
  app cannot combine with AG-UI's resolvers or its own contexts; Microsoft.Extensions.AI's `ToolApprovalRequestContent`
  beside or in place of the decision, which the tool loop reads as a pause (D81), makes AG-UI repeat the call's events
  and covers approvals only; the AG-UI mapping in the library, which would make every app depend on an AG-UI package
  (a package of its own may follow in a later beta).

### 6.2 D94. The console trace prints the run's spans {#d94}

- **Status:** agent, for 1.0.0-beta.1, from the owner's extras.
- **Decision:** `WithConsoleTrace(writer)` registers a singleton that listens to the `Typeshift` source and writes a
  line when a run starts and when each run, model call and tool call ends, with the run's retry, fallback and decision
  events before its end. It reads only what the spans hold, so content appears only where the spans carry it (D36).
  It samples `AllData`, never `AllDataAndRecorded`, so what an exporter receives and the sampled flag a request carries
  stay as the app's sampler set them. A run's span carries the trace that prints it, set as the run starts, so a trace
  prints its own runtime's runs and, by their parents, the spans under them.
- **Details:** the trace starts with the first run that resolves it and stops when the container is disposed. A run
  without one looks it up once and finds nothing. Each line is one `WriteLine` on a synchronized writer, tagged with
  six hex digits of the outermost run's span id. A writer that throws stops the trace and the run goes on. The lines
  are for people: their wording may change in any release.
- **Where:** `Telemetry/ConsoleTrace.cs`, `Telemetry/Telemetry.cs` (`StartRun`), `DependencyInjection/TypeshiftBuilder.cs`,
  `Conversations/ConversationChatClient.cs`.
- **Alternatives:** a log event for each step, printed by a console logger, which adds events and cost to every run, a
  logging provider to depend on and a second account of what the spans record; a run middleware, which sees no model
  or tool call and sits below the conversation; a listener for the whole process, as the demos had, which prints other
  runtimes' runs and, recording, makes an exporter send spans its sampler dropped.

Both go in the index with their section (D93 Conversations, next to D81; D94 Runtime, next to D36) and "In force".
`DecisionCitationTests` requires the entry in the same commit as the first comment that cites it.

## 7. Owner calls

### 7.1 The README's beta wording

The README is the owner's text. Safe default: E5 edits `what-is-typeshift.md` and `PACKAGE.md` (facts of the
compatibility promise, reviewed as pitch lines) and only proposes the README text of 4.4 item 9. Alternative: the
owner writes all three.

### 7.2 The package validation baseline after beta.1

`releasing.md` keeps 0.1.0-alpha.8 until 1.0, which would let beta.2 remove a beta.1 addition. Safe default: after
each release, the next session sets the baseline to that release (`1.0.0-beta.1` first) and `releasing.md` says so.
Alternative: keep alpha.8 until 1.0 and accept that betas may take back their own additions.

### 7.3 Merging the build branch

Safe default: a pull request to `main` (CI's Windows and macOS legs and the pack run there), merged without squashing.
Alternative: a direct merge, after which CI runs on `main` and a failure is fixed on `main` before the tag. The
repository's rule "no pull request unless the owner asks" means the orchestrator opens one only on the owner's word.

### 7.4 The release date

Safe default: E5 dates the changelog heading with its own day; the owner changes the date on `main` if the tag comes
later. Alternative: E5 leaves `[Unreleased]` and the owner renames it in the release commit, as `releasing.md` step 1
describes; the lead then waits in E5's report.

Decided without the owner: the discriminator `decisionRequest`; the AG-UI mapping in the sample, not the library;
plans as AG-UI tool approvals and questions as `input_required` with a fixed answers schema; `CallId` on the content,
not on the stored `Decision`; the trace's content switch is the existing environment variable alone; the trace is not
`[Experimental]`; the last `WithConsoleTrace` call wins; no idempotence for `AddTypeshiftContentTypes`; the consumer
floats `*-*`; E0 adds the pack and the consumer to `check.sh full`.

## 8. Risks

| Risk | Guard |
|---|---|
| The source-generated contract of the content pulls MEAI types into Typeshift's context and an AOT or trim warning fails the publish. | Verified clean with `-warnaserror` and reflection off; E1 extends the AOT console sample, which CI and `check.sh full` publish AOT and trimmed with warnings as errors. |
| Typeshift's context answers for MEAI's member types (`AdditionalPropertiesDictionary`, annotations) differently from MEAI's. | Combined last, so the app's and MEAI's resolvers answer first; A5 tests the order. |
| An app calls `AddTypeshiftContentTypes()` twice (once directly, once in a shared helper) and gets a late `InvalidOperationException`. | XML docs and the page say once per options instance; A9 pins the message the docs quote. |
| The discriminator collides with another library's. | Named after the type as MEAI names its own; a collision fails at the options' first use, loudly. |
| `CallId` names an id the stream did not carry (renamed ids, a run that returns open decisions). | B2 to B4 test the renamed id and the waiting branch. |
| A generic AG-UI frontend shows the call twice or not at all. | The mapping adds no TOOL_CALL events (the stream already carries the call); S1 checks the interrupt's `toolCallId` against the TOOL_CALL_START of the same stream. |
| The trace changes OpenTelemetry's sampling or exports. | `AllData` only (C12); D94 and the page say so. |
| The trace prints other runtimes' runs, or tests running beside each other see each other's lines. | The per-runtime mark (C11); each test has its own writer and container; no `Console.SetOut`. |
| A writer that throws (closed pipe, disposed writer) fails a run from inside `Activity.Stop`. | The trace stops itself on `IOException` and `ObjectDisposedException` (C13). |
| The trace costs every run something when off. | One service lookup, no allocation; `AllocationBudgetTests` with unchanged budgets is E3's done condition. |
| Durations print with a comma under da-DK. | Invariant formatting; CI's and `check.sh full`'s da-DK run; tests match the pattern. |
| A break of public API ships in beta.1 unnoticed, since the branch is never packed. | E0 (pack in `check.sh full`), E5's diff and two packs, CI on the pull request, the release workflow's pack. |
| The consumer tests a stale 0.1.0 package after the tag. | `*-*` float (verified) and the `rm` in E0. |
| An experimental member's change trips package validation at release. | E5 reports it; a reviewed `CompatibilitySuppressions.xml` entry with its Changed line, never a disabled validation. |
| The docs site names 1.0.0-beta.1 before the package exists. | By design of `releasing.md` step 1; the tag follows the merge the same day (checklist item 4). |
| Other plans touch `TypeshiftBuilder.cs`, `registration.md`, `CHANGELOG.md`, `AGENTS.md` in the same milestone. | Slices run one at a time; E1 to E4 come after the default-provider slices that touch those files, and each builder rereads the file before editing. |
