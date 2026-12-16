# Plan: the models page, technical

Rulings on this plan's owner calls are in `plans/models-page/decisions.md`; they win over the text below. "F1" below
is `plans/default-provider/plan.md`. Its owner call 7.2 was ruled "keep": a fallback declared in an agent's code
applies on a provider document too, and this page says so in "The model policy".

The user's words: "'Providers your customers brings' is the wrong frame but the right feature, it should be documented
in a more techincal manner. In general, a more technical oriented docs page." Their message is the go-ahead to rework
`docs/guide/models.md` as a whole. Other pages change only where a sentence links to or repeats a fact of models.md
(5.2); everything beyond that is a candidate the owner approves (5.3).

No public API changes here. The page depends on F1 (the runtime-resolved default provider): this plan reserves its
place on the page (2.6) and lands after F1's API slice.

## 1. Code map

### 1.1 The page today

`docs/guide/models.md`, 813 lines. Its sections, by line, for builders who move content:

| Lines | Section | Regions it shows |
|---|---|---|
| 1-12 | Frontmatter, H1, lead | |
| 14-68 | Registering clients (with the "which client a run gets" table at 53-61 and the "never stands in" paragraph at 63-68) | `chat-client`, `keyed-chat-clients` |
| 69-92 | ### The default provider | `default-provider` |
| 94-121 | Choosing at the call site | `call-site-provider` |
| 123-163 | Providers your customers bring | `customer-provider`, `customer-provider-run` |
| 165-235 | ### The connector, and the warning at 229-235 | `provider-connector`, `provider-connector-registration` |
| 237-321 | A real client | `openai-client`, `anthropic-client`, `local-chat-client` |
| 323-375 | Providers from configuration | `providers-from-configuration` |
| 377-414 | Wrapping a client | `wrapped-chat-client` |
| 416-441 | ### Retries | `client-retries` |
| 443-484 | ### Options of a provider's own | `client-request-options`, `agent-request-options` |
| 486-542 | The provider id type | `provider-enum`, `provider-enum-model`, `provider-enum-client` |
| 544-597 | Naming a model | `agent-model`, `configure-settings` (shared with settings-and-stores.md) |
| 599-658 | The summary model | `long-running-options` (shared with conversations.md), `summary-provider` |
| 660-687 | When a provider fails | |
| 689-736 | ### The model policy | `model-policy` |
| 738-761 | ### A policy at the call site | `call-site-model-policy` |
| 763-804 | ### Which failure is which | `classify-model-failure` |
| 806-813 | Related | |

Every region but `configure-settings` and `long-running-options` appears on this page only.

### 1.2 The code the page describes

- `src/Typeshift/Hosting/ChatProvider.cs:17` `ChatProvider`, the open record; `Kind` (22, required), `Name` (27),
  `Endpoint` (32), `ApiKey` (38), `Model` (43); `PrintMembers` (51) leaves `ApiKey` out of `ToString()`. XML summary
  at 6-16 carries the customer frame and the link to `#providers-your-customers-bring`.
- `src/Typeshift/Hosting/IChatProviderConnector.cs:16` the connector; `ConnectAsync` (27). XML at 5-15, link at 13.
- `src/Typeshift/Hosting/ProviderClients.cs:10` the client cache, a runtime singleton: a `Dictionary<ChatProvider,
  Entry>` (15) keyed by record equality; `GetAsync` (20) takes or connects, and connects again when the run that
  connected was cancelled (36-41); `Take` (66) sweeps under the lock; `ConnectAsync` (81) resolves the connector from
  the run's services (90) and throws "since no IChatProviderConnector is registered" (91-94) or "returned no client"
  (96-99); `Keep` (116) disposes a client that connected after the runtime was disposed and fails the run with
  `ObjectDisposedException` (123); `Forget` (128) drops a failed connection; `Sweep` (152) disposes clients no run
  holds and none used for the idle time, at most once a minute (`SweepInterval`, 12); `Hold` (190) is the run's hold,
  released when the run's pipeline is disposed.
- `src/Typeshift/Hosting/ChatClients.cs:15` `GetAsync`: a document goes to `ProviderClients`, a key or none to
  `GetRegistered` (50); a run with no model on a client whose `ChatClientMetadata.DefaultModelId` is null throws
  (28-32). `EnsureServed` (39) checks keys only. Messages: `NoDefault` (59), `NotServed` (68), `NoModel` (85).
  `RegisteredChatClients.Describe` (95) lists the keys from the service collection, skipping `KeyedService.AnyKey`.
- `src/Typeshift/Hosting/ProviderId.cs:27` `ProviderDocument`, internal: a document's text is `Name ?? Kind`.
- `src/Typeshift/Hosting/AgentHost.cs:187` `WithProvider<TProviderId>` (a `ChatProvider` binds here and is
  forwarded, 192); `:214` `WithProvider(ChatProvider)`; `:236` `WithModel`; `:258` `WithModelPolicy`. XML links at
  175, 205 (customer frame at 200), 227, 249.
- `src/Typeshift/Hosting/AgentHost.cs:1336` `ResolveOptionsCoreAsync`: layers in order code, own stored, settings id,
  run (1346-1355); a handed provider replaces the provider and clears `SummaryProvider` (1357-1362); the host's model
  (1370); the default provider when none (1371); a document's `Model` when no model (1374-1375).
- `src/Typeshift/Hosting/AgentHost.cs:1240` `GetClientsAsync`: the run's client, each fallback provider's, and the
  summary provider's when `MaxInputTokens` is set; refuses a client with a `FunctionInvokingChatClient` (1283-1289).
  `:1297` `EnsureServedAsync` → `src/Typeshift/Hosting/ReachableProviders.cs:10`, which resolves each reachable
  agent's provider from its settings under the run's settings id, else its code, else the default (63-85).
- `src/Typeshift/DependencyInjection/TypeshiftBuilder.cs:228` `WithProviderConnector<TConnector>()`, scoped; a
  second class throws "names a second provider connector" (244-247). XML link at 222.
- `src/Typeshift/DependencyInjection/TypeshiftBuilder.cs:284` `WithDefaultProvider<TProviderId>`; a `ChatProvider`
  throws `ArgumentException` "The default provider is the key of a registered client" (290-295); another key throws
  "names a second default provider" (300-305). XML link at 273.
- `src/Typeshift/DependencyInjection/TypeshiftOptions.cs:60` `ProviderClientIdleTime`, 10 minutes (52), negative
  throws `ArgumentOutOfRangeException` (64); `:84` `ClassifyModelFailure`, experimental, "Runs call it at the same
  time, so make it thread-safe" (XML at 72-83, link at 80).
- `src/Typeshift/Agents/ChatOptionsBuilder.cs:33` the agent's `WithProvider`; a document throws "An agent names its
  provider by its key" (42).
- `src/Typeshift/Hosting/ModelPolicy.cs:22` `ModelPolicy`: `None` (39), `Handle` (53), `Or` (62), `Timeout` (88,
  limit `LongestWait` = `uint.MaxValue - 1` ms at 25), `Rule.Retry` (182: `times` ≥ 1, `delay` default zero, `backoff`
  default 2, finite and ≥ 1), `FallbackToModel` (201), `FallbackToProvider` (220), `FallbackTo` (237).
- `src/Typeshift/Hosting/ModelFailure.cs:19` `ModelFailure` flags; `:97` `ExperimentalIds.ModelPolicyUrl` =
  `.../guide/models#the-model-policy`, compiled into the `[Experimental]` attributes of alpha.8: that anchor must stay.

### 1.3 The samples the page shows

- `samples/Typeshift.Samples.Docs/Hosting/CustomerProvider.cs` region `customer-provider` (3-6): `CustomerProvider(Guid
  Id, int Customer)`; `ICustomerProviders` (9-12); `SampleCustomerProviders` (15-25).
- `samples/Typeshift.Samples.Docs/Hosting/Connectors.cs` region `provider-connector` (8-33); `CannedConnector` (36), the
  scenarios' connector, which returns the shared canned client (its `Dispose` does nothing).
- `samples/Typeshift.Samples.Docs/Scenarios/RunningAgents.cs:84-96` region `customer-provider-run` and its check
  "a run on the provider its customer brought answers".
- `samples/Typeshift.Samples.Docs/Scenarios/Registration.cs:41` registers `ICustomerProviders`; `:34` the
  `CannedConnector`.
- `samples/Typeshift.Samples.Docs/Scenarios/ShownRegistrations.cs:179-195` `ConnectorAsync`, which checks the
  connector the page shows against `SampleCustomerProviders`.
- `samples/Typeshift.Samples.Docs/Scenarios/Models.cs` the registration regions; `ModelPolicies.cs` the policy regions.
  `README.md` shows `openai-chat-client` from `Models.cs` (its link names lines 165-169), so a line added above it in
  `Models.cs` changes README.md through `npm run docs:snippets`.

### 1.4 Links into the page

Every inbound anchor, with its count (docs, AGENTS.md, XML docs in `src/`; the generator's snapshots link no anchor of
this page):

| Anchor | Linked from |
|---|---|
| `#registering-clients` | diagnostics (1), generated-members (1), getting-started (1), glossary (1), middleware (1), multi-agent (1), observability (1), registration (3), using-an-agent (1) |
| `#the-default-provider` | diagnostics (3), glossary (1), registration (1), `TypeshiftBuilder.cs:273` |
| `#choosing-at-the-call-site` | conversations, generated-members, multi-agent, settings-and-stores, `AgentHost.cs:175`, `:227` |
| `#providers-your-customers-bring` | chat-endpoint:61, diagnostics:88, :1303, :1304, :1306, generated-members:203, getting-started:287, glossary:23, :40, observability:78, registration:89, what-is-typeshift:156, `ChatProvider.cs:14`, `IChatProviderConnector.cs:13`, `TypeshiftBuilder.cs:222`, `AgentHost.cs:205`; in-page at 58 and 716 |
| `#the-connector` | diagnostics:1305 |
| `#a-real-client` | AGENTS.md (fact map), getting-started, mcp, what-is-typeshift |
| `#wrapping-a-client` | AGENTS.md (fact map), diagnostics, generated-members, middleware, observability (2) |
| `#options-of-a-provider-s-own` | builders |
| `#the-provider-id-type` | builders, diagnostics (2), generated-members, glossary, registration, settings-and-stores, `ChatOptionsBuilder.cs:20` |
| `#naming-a-model` | builders |
| `#the-summary-model` | builders, conversations (2), observability (2) |
| `#when-a-provider-fails` | how-a-run-works, settings-and-stores |
| `#the-model-policy` | builders, conversations, diagnostics, generated-members (2), glossary, how-a-run-works, observability (2), `Agent.cs:35`, `RunOptions.cs:103`, `AgentHost.cs:249`, `ModelFailure.cs:97`, `ModelPolicy.cs:19` |
| `#which-failure-is-which` | glossary, observability, `ModelFailure.cs:14`, `TypeshiftOptions.cs:80` |

No sidebar entry points into the page's sections (`docs/.vitepress/config.mts:50` links the page alone).

## 2. Design

### 2.1 What "technical" means for this page

Rules for the rewrite, each one a check the reviewer can make:

1. **Sections are named after a mechanism or a type**, never a persona or a scenario: "Provider documents", "The
   client cache", not "Providers your customers bring". A use appears as an example in a list ("such as a key per
   tenant, an endpoint per region").
2. **Concepts, then the algorithm, then each input, then construction, then failures.** The page reads like a
   reference in that order (2.5).
3. **Resolution as ranked tables**, one per resolved value: the provider, the model, the summary's pair. Rank 1 wins.
   One Mermaid flow for the provider, at most ten nodes, with a sentence that says what it shows.
4. **Members and calls in tables** with type, default and limit columns, as `writing.md` asks for options
   ("Options get a `Default` column").
5. **Every default and limit with its value and unit:** 10 minutes, at most once a minute, a backoff of 2, three
   retries of the OpenAI client, `uint.MaxValue - 1` milliseconds (about 49.7 days).
6. **Ownership and lifetime per object:** who creates it, its service lifetime, who disposes it and when.
7. **Concurrency where it applies:** what runs once, what may run at the same time, what must be thread-safe.
8. **Failures in one table:** condition, exception type, the words its message holds, and the state of the run's
   conversation. The words are copied verbatim from `docs/guide/diagnostics.md#errors-at-run-time`, which
   `RunTimeErrorTests` checks against the code.
9. **A reason once, in a clause,** where a scenario paragraph stood: "so a typo never reaches another account's
   client".
10. **Only what the code does and a test or a scenario pins.** Section 3 lists each fact with its source and test; a
    fact without one gets a test (4.1) or stays off the page.
11. **The voice stays `writing.md`'s:** whole sentences with "you", present tense, varied length; no spec words
    (MUST, SHALL), no fragments in prose. Cells of a table may be fragments.

### 2.2 Where the request and `writing.md` pull apart

- **"If it sounds like a spec or a slogan, rewrite it."** The user wants precision, not spec voice. Settled: the
  technical content goes into tables, ranked lists and limits; the sentences around them stay a colleague's
  explanation. The `humanizer` pass and the reviewer read the prose against `writing.md`'s Voice.
- **"A guide page teaches the common path and links to the reference for the full catalog."** No reference page
  exists for providers, and a new page needs the owner. Settled: models.md stays a guide page in "Building agents",
  with reference tables inline (owner call 7.2 asks about a split).
- **One fact, one page, for exception messages.** `diagnostics.md#errors-at-run-time` is the canonical index of the
  words. The user asks for "the words of their messages". Settled: models.md quotes the words as search keys in its
  failure table, copied verbatim, and keeps the explanation; the index keeps the fix and links back. The fact map row
  of errors at run time gets `models.md#when-a-provider-fails` in "Also mentioned in" (5.5), so the duplicate is known.
- **Page anatomy.** The new "Providers, clients and models" section is a concept section with facts found nowhere
  else on the page (which registration serves which kind of provider), not a summary box.

### 2.3 The new frame for provider documents

- **Name:** "provider documents", the glossary's existing term, for the mechanism: a `ChatProvider` is a provider
  described as data, resolved at run time into a client by the app's connector, and kept in a cache keyed by record
  equality, with idle disposal.
- **Entry points, as one table:** the call site (`host.WithProvider(document)`, `IAgentHost.WithProvider(document)`),
  a model policy's fallback (`FallbackToProvider(document)`, `FallbackTo(document, model)`), and F1's default
  resolved per run. The agent's code, `WithDefaultProvider` and settings layers take keys only.
- **Uses, as one sentence of examples:** a key per tenant, an endpoint per region, a key your app rotates in its
  database, a local server a user adds on a settings page. "A customer's own account" is one of them, worded as "a
  key per tenant".
- **When to use which:** providers known when the app starts are registered clients; providers the app learns while
  it runs are documents.
- **Sample names:** `CustomerProvider` becomes `StoredProvider(Guid Id, int Owner)`, `ICustomerProviders` becomes
  `IStoredProviders` with `LoadAsync(int owner, CancellationToken ct)`, `SampleCustomerProviders` becomes
  `SampleStoredProviders`. Alternatives weighed: `ProviderAccount` keeps "account" (the vendor frame);
  `ProviderDocument` collides with the library's internal record of that name (`ProviderId.cs:27`) in a reader's
  search; `ModelProvider` reads like the model policy. `StoredProvider` says the one thing that matters: your app
  stores it.

### 2.4 Anchors

- **Kept** (heading text unchanged): every anchor of 1.4 but `#providers-your-customers-bring`. `#the-default-provider`
  and `#the-provider-id-type` change heading level only, which leaves the slug as it is. `#the-model-policy` must keep
  its exact heading, since alpha.8's `[Experimental]` attributes carry it (`ModelFailure.cs:97`).
- **Renamed:** `#providers-your-customers-bring` → `#provider-documents`.
- **New:** `#providers-clients-and-models`, `#how-a-run-finds-its-client-and-model`, `#the-client-cache`,
  `#a-default-provider-per-run` (F1's, 2.6). Slugs computed with VitePress's slugify.
- **The old anchor stays as an explicit anchor**, on the line above the new heading:

  ```html
  <!-- Kept for the links in the XML docs of 0.1.0-alpha.8 -->
  <a id="providers-your-customers-bring"></a>

  ## Provider documents
  ```

  Why: the published alpha.8 package's XML docs, which editors show in tooltips, link it from `ChatProvider`,
  `IChatProviderConnector`, `WithProviderConnector` and `WithProvider(ChatProvider)`, and the site describes `main`
  only. `lint.mjs` (`anchorsOf`, line 144) and `GuideLinks` (`tests/Typeshift.Generators.Tests/Repository/Support/
  GuideLinks.cs:36`) both accept an `id=` anchor, so in-repo links keep passing until slice 2 moves them. Every in-repo
  link still moves to the new anchor (5.2, 5.4), so the explicit one serves outside links only. Owner call 7.3.

### 2.5 The new outline

Section by section, in order. "Moves" names the old lines (1.1). New and renamed regions are in 5.1.

**0. Frontmatter, H1, lead.**
- `title: Models and providers` (unchanged: the sidebar and every whole-page link use it).
- `description:` "Register chat clients, build clients from provider documents at run time, see how a run resolves
  its provider and model, and set what a run does when a model call fails." (169 characters.)
- Lead, three sentences: "A run needs a chat client, the `IChatClient` of the provider that serves it, and a
  model, the name it sends as `ChatOptions.ModelId`. Typeshift resolves both when the run starts: the provider from
  the call site, the agent's settings, its code or the default provider, and the client from what your app registered
  under that key, or from a provider document your connector turns into a client. A provider or a model nothing
  serves fails the run before it stores anything."

**1. `## Providers, clients and models`** (new, `#providers-clients-and-models`). Purpose: the types. Opens "A run's
provider is a key or a provider document, and each reaches its client another way:" then a table:

| Provider | Example | Its client | Set up with |
|---|---|---|---|
| A key | `"openai"`, an enum member, a `Guid` | The `IChatClient` your app registered under that key | `services.AddKeyedChatClient(key, client)` |
| A provider document | A record derived from `ChatProvider` | The client your connector built from it, which Typeshift keeps | `AddTypeshift().WithProviderConnector<T>()` |
| None | | The default provider's | `services.AddChatClient(client)`, `WithDefaultProvider(key)` or F1's call |

Then three bullets: the model is text sent as `ChatOptions.ModelId` in every request, so one client serves every model
of its provider; provider and model are chosen apart, each through its own layers; what the run names alone decides
its client. Moves: the lead's facts (8-12). No region.

**2. `## How a run finds its client and model`** (new, `#how-a-run-finds-its-client-and-model`). Opens "A run
resolves its provider and its model when it starts, each from the first source below that names one." Then:
- The Mermaid flow (draft; finish after F1):

  ```text
  flowchart TD
      start([A run starts]) --> named{What does the first layer name?}
      named -- a key --> keyed{A client under the key?}
      named -- a document --> cache[The cached client, or the connector's]
      named -- nothing --> fallback{The default provider}
      fallback -- a key --> keyed
      fallback -- the default client --> client[The run's client]
      fallback -- none --> fail[InvalidOperationException]
      keyed -- yes --> client
      keyed -- no --> fail
      cache --> client
  ```

  Eight nodes; F1 adds an edge `fallback -- a document --> cache` if its resolver returns documents. The sentence
  under it: a key finds the client registered under it, a document the client the cache holds or the connector
  builds, a run that names neither takes the default provider, and anything nothing serves throws.
- Table "The provider" (Rank, Source, Named with): 1 the call site, `host.WithProvider(key)` or `(document)`; 2 a
  settings layer, the run's settings over those under the settings id over the agent's own stored settings, `Provider`
  with `Configurable(o => o.ModelId)` (link `settings-and-stores.md#precedence` for the layers); 3 the agent's code,
  `WithChatOptions().WithProvider(key)`; 4 the default provider (F1's resolver if 2.6 says so, `WithDefaultProvider(key)`,
  else the client of `AddChatClient`); none of these: `InvalidOperationException`.
- Table "The model": 1 `host.WithModel(model)`; 2 a settings layer's `Model`; 3 `WithModel(model)` in code; 4 the
  `Model` of the run's provider document; 5 the client's own model, `ChatClientMetadata.DefaultModelId`, for which
  Typeshift sends no `ModelId` and the client applies its own; none: `InvalidOperationException`.
- Rules, as a list: keys compare by type and value as the container compares them (`"OpenAI"` is not `"openai"`, an
  enum member is not its name as text), and nothing stands in for a key nothing serves, the default included, so a
  typo never reaches another account's client; a layer that sets only `Model` keeps the provider of the layer below;
  a provider the call site names serves the whole run (sub-agents, handoffs, summary), the call site's model is the
  host's agent's alone, and without a call-site provider each reachable agent resolves its own from its settings
  under the run's settings id, its code, then the default; the run takes its clients before it stores its input and
  before its `invoke_agent` span starts: its own, each fallback provider's, the summary provider's when it can compact
  (`MaxInputTokens`), and it checks that a client is registered under each key the agents it may reach name
  ([When a provider fails](#when-a-provider-fails)).
- Moves: the table at 53-61 (split into the two ranked tables), the paragraph at 63-68, the layering sentences of
  Naming a model (567-570, 572-576), the whole-run bullet of Choosing at the call site (113-116).

**3. `## Registering clients`** (kept). Opens "Register the `IChatClient` of each provider your agents name by key,
with Microsoft.Extensions.AI's registration calls:" Regions `chat-client`, `keyed-chat-clients`. Then a table
(Call, Registers, Serves): `services.AddChatClient(client)`, the default client, runs that resolve no provider unless
a default provider names another; `services.AddKeyedChatClient(key, client)`, a client under a key of any type
([The provider id type](#the-provider-id-type)), runs whose provider is that key; `TypeshiftRuntime.Create(client)`,
the default client of a runtime without a container ([The runtime](./registration.md#the-runtime)). Facts list:
`openAi` and `anthropic` stand for clients your app builds ([A real client](#a-real-client)); Typeshift resolves a
registered client from the run's services and never disposes it, your app's container does; a client must not run a
tool loop of its own ([Wrapping a client](#wrapping-a-client)); the message of a key nothing serves lists the keys of
your `IChatClient` registrations, read from the service collection because a container cannot list its keys, and a
registration for `KeyedService.AnyKey` adds none. Moves: 14-51, without the table and the paragraph that go to 2.

**4. `## Provider documents`** (renamed, `#provider-documents`, with the explicit old anchor of 2.4). Opens: "A
provider document is a `ChatProvider`: a provider described as data, which your app keeps in its own storage and
hands to a run in place of a key. Your connector builds the client from it, and Typeshift keeps that client for every
run handed an equal document." Second paragraph: use documents for providers your app learns about while it runs,
such as a key per tenant, an endpoint per region, a key your app rotates in its database or a local server a user
adds on a settings page; providers known at startup are simpler as registered clients. Then:
- Region `provider-document` (renamed from `customer-provider`).
- Members table (Member, Type, Meaning): `Kind`, `string`, required: which client your connector builds, such as
  `openai`, and blank is refused with an `ArgumentException`; `Name`, `string?`: what spans, entries, log lines and
  messages show, `Kind` when null; `Endpoint`, `Uri?`: the address the client calls, null for the vendor's own;
  `ApiKey`, `string?`: the key or a reference your connector resolves, left out of `ToString()`, spans, logs, entries
  and messages, and written nowhere; `Model`, `string?`: the run's model when no layer names one; your record's
  members: part of its equality and of its `ToString()`.
- Equality list: two documents are one provider when they are of the same record type and every member is equal,
  yours included, so a rotated key or a new endpoint is a new client and the old one is disposed once idle; a member
  that compares by reference, such as an array or a `List<T>`, makes every loaded document a new provider and a new
  connector call, so keep your members to text, numbers, `Guid`s, enums and records of those; Typeshift saves, loads
  and lists no document, so its storage is yours.
- Region `provider-document-run` (renamed from `customer-provider-run`), then "`IStoredProviders` stands for that
  storage."
- Table "Where a run takes a document" (Call, Where): `host.WithProvider(document)` and `IAgentHost.WithProvider
  (document)`, the call site, serving the whole run ([Choosing at the call site](#choosing-at-the-call-site));
  `FallbackToProvider(document)`, `FallbackTo(document, model)`, a model policy's fallback, connected when the run
  starts ([The model policy](#the-model-policy)); F1's row; `WithChatOptions().WithProvider(...)` and
  `WithDefaultProvider(...)` refuse a document with an `ArgumentException`, and a settings layer stores keys only
  ([TSH029](./diagnostics.md#tsh029)).
- `::: danger A document from the request picks the endpoint and the key` (was a warning at 229-235; `danger` is
  `writing.md`'s container for untrusted input): a run handed a document calls the endpoint in it with the key in it,
  so build none from what a request sends; load it from your storage by an id your app derives, such as the owner of
  the authenticated request; keep `ApiKey` plain, encrypted at rest or as a reference such as `vault:providers/42`
  that your connector resolves.
- Moves: 123-163 and 229-235, rewritten.

**5. `### The connector`** (kept). Opens "One class of your app's turns a document into a client: an
`IChatProviderConnector`, registered once on the chain." Regions `provider-connector`,
`provider-connector-registration`. Facts list: registered scoped, the same class again changes nothing and another
throws `InvalidOperationException` ("names a second provider connector"), so one connector switches on `Kind`;
resolved from the scope of the run that needs a client the cache does not hold, so `ConnectAsync` may use that
scope's services, such as a vault client; the client outlives that scope and serves later runs, so build it from the
document alone and keep no scoped service, such as a `DbContext` or the current user, in it; a null client fails the
run with `InvalidOperationException` ("returned no client"), an exception fails it with that exception, both before
the run stores anything, and nothing is kept, so the next run with an equal document calls the connector again;
without a connector, a run handed a document fails with `InvalidOperationException` ("since no
IChatProviderConnector is registered"). Moves: 165-227 (without the cache bullets, which go to 6).

**6. `### The client cache`** (new, `#the-client-cache`). Opens "Typeshift keeps one client per equal document, in a
cache that lives as long as the runtime, and owns every client in it." Table (When, Typeshift):

| When | Typeshift |
|---|---|
| A run takes a document the cache does not hold | Calls the connector and keeps the client under the document |
| Runs take equal documents at the same time | Calls the connector once; the other runs wait for that call |
| The run that calls the connector is cancelled | A waiting run that was not cancelled calls it again (test 4.1) |
| The connector throws or returns null | Keeps nothing, so the next run calls it again |
| A run uses the client | Holds it until the run ends, a streamed run until its stream ends or is disposed; sub-agents on the same document share it |
| No run held the client for `ProviderClientIdleTime` | Disposes it when a later run takes a document's client, looking at most once a minute; no timer runs |
| The runtime is disposed | Disposes every client it kept; a client that connects after that is disposed, and its run fails with an `ObjectDisposedException` (test 4.1) |

Then the option, as a table (Option, Type, Default, Limit): `TypeshiftOptions.ProviderClientIdleTime`, `TimeSpan`,
10 minutes, zero or more (negative throws `ArgumentOutOfRangeException`), set with `WithOptions(options => ...)`.
Facts list: Typeshift disposes the clients your connector returns, so never return one your app registers or shares
elsewhere, and it never disposes the clients your app registered; calls of `ConnectAsync` for equal documents never
overlap, calls for different documents may, on one connector when their runs share a scope; a document stays in
memory while its client is kept and is written nowhere. Moves: bullets 1-2 of 211-216.

**7. `## The default provider`** (kept, H3 → H2, same anchor). Opens "The default provider serves every run that
resolves no provider: the keyed client `WithDefaultProvider(key)` names, or else the client registered with
`AddChatClient`." (F1 adds its source.) Region `default-provider`. Facts list: one per app, the same key again
changes nothing, another throws `InvalidOperationException` ("names a second default provider"); a `ChatProvider`
throws `ArgumentException` ("The default provider is the key of a registered client"); a key nothing serves fails the
runs that take it, and the message says the key is the default provider's; without any default provider a run that
names none fails, which is what you want when every run must name its provider or be handed a document, since it
never runs on a client of your app's by accident. Moves: 69-92; 88-92 rewritten (2.7).

**8. `### A default provider per run`** (F1's, `#a-default-provider-per-run`). See 2.6.

**9. `## Naming a model`** (kept). The agent's code: `WithProvider` and `WithModel` in `WithChatOptions()`, region
`agent-model`; `Configurable(o => o.ModelId)` adds `Provider` and `Model` to `Settings`; leaving both out and keeping
`Configurable` makes the choice the user's, region `configure-settings`; the warning that a provider in settings
picks among the clients your app registered, so a settings page offers only those
([Settings from a request](./settings-and-stores.md#settings-from-a-request)). Drop the layering sentences that moved
to 2 and link there instead. Moves: 544-597.

**10. `## The provider id type`** (kept, content as it is at 486-542, trimmed of nothing but repetition). Place it
after Naming a model, since both are the agent's code.

**11. `## Choosing at the call site`** (kept). Region `call-site-provider`. Facts list: wins over the agent's code and
every settings layer, and the model needs no `Configurable`; the provider serves the whole run, the model the host's
agent alone (link 2, do not repeat); a copy leaves its host as it was and keeps what earlier copies named, a dropped
copy is [TSH041](./diagnostics.md#tsh041); `IAgentHost` has the same copies; signatures in
[`WithProvider` and `WithModel`](./generated-members.md#withprovider-and-withmodel). Moves: 94-121; 96-97 and 115
rewritten (2.7).

**12. `## The summary model`** (kept, 599-658). Add one row to its table: "A provider the call site names | That
provider; a `SummaryProvider` in settings is ignored, a `SummaryModel` still applies" (pinned by `CompactionTests.Given_A_Provider_At_The_Call_Site_It_Serves_The_Summary_Over_A_Summary_Provider`).

**13. `## A real client`**, **14. `## Providers from configuration`**, **15. `## Wrapping a client`** with
`### Retries` and `### Options of a provider's own` (kept, 237-484). Tighten sentences; facts stay. They follow the
selection sections because they are about building the clients that 3 and 5 register or return.

**16. `## When a provider fails`** (kept, 660-687). The table gains two columns, Exception and Message holds, and
three rows (no connector, the connector returns null, a client with a tool loop):

| What fails | Exception | Message holds | The run's conversation |
|---|---|---|---|
| No provider and no default provider | `InvalidOperationException` | `which names no provider, and no default provider is registered` | Unchanged |
| A key nothing serves: the run's, its summary's when it can compact, a fallback's, or that of an agent it may reach | `InvalidOperationException` | `No chat client serves {run} on`, `Name a provider that has a client` | Unchanged |
| No model | `InvalidOperationException` | `No model is named for {run}` | Unchanged |
| A document and no connector | `InvalidOperationException` | `a document the run was handed, since no IChatProviderConnector is registered` | Unchanged |
| The connector returns null | `InvalidOperationException` | `The IChatProviderConnector returned no client for the provider` | Unchanged |
| The connector throws | Your connector's exception | | Unchanged |
| The client runs a tool loop of its own | `InvalidOperationException` | `runs a tool loop of its own` | Unchanged |
| The summary call fails | None: the run goes on | | Goes on |
| A model call fails and no rule of the policy handles it | The client library's exception, or `TimeoutException` for the policy's timeout | `sent no answer within` (the timeout) | Ends with an entry that holds an `ErrorContent` |
| A model call fails and a rule handles it | None | | Holds nothing of the failed attempt |

The words come verbatim from `docs/guide/diagnostics.md:1300-1308`; the builder diffs them before committing. The
bullets at 671-687 stay. Add one closing bullet: "[Errors at run time](./diagnostics.md#errors-at-run-time) lists
each message with its fix."

**17. `### The model policy`** (kept, exact heading). Add a table of the policy's calls after the region (Call, Does,
Limits): `ModelPolicy.None`; `Handle(failures)` and `Or(failures)`; `Retry(times, delay, backoff)` with `times` 1 or
more, `delay` zero unless set and not negative, `backoff` 2 unless set, finite and 1 or more; `FallbackToModel(model)`
(not blank); `FallbackToProvider(provider)` (a key, or a document whose `Kind` is not blank); `FallbackTo(provider,
model)`; `Timeout(untilFirstUpdate)` above zero and at most `uint.MaxValue - 1` milliseconds, about 49.7 days, or
`Timeout.InfiniteTimeSpan`. Each limit throws `ArgumentOutOfRangeException` or `ArgumentException`. The bullets at
709-728 stay, minus what the table now says. Fix the in-page link at 716 to `#provider-documents`.

**18. `### A policy at the call site`** (kept). Rewrite 756-759 (2.7).

**19. `### Which failure is which`** (kept). Add: "Runs call `ClassifyModelFailure` at the same time, so make it
thread-safe."

**20. `## Related`** (kept). Add "[Diagnostics](./diagnostics.md#errors-at-run-time): each error a run can throw,
with its fix." and "[Glossary](./glossary.md): provider, provider document, connector."

Length: the narrative cut (about 60 lines) roughly pays for the new tables; with F1's section the page lands near 850
lines. Over 900 is a sign that a section repeats another page.

### 2.6 The placeholder for F1's default provider per run

F1 designs the API: a resolver on the `AddTypeshift()` chain that returns a `ChatProvider` per run. Its place on this
page is fixed here, so either order of landing works:

- Heading `### A default provider per run` (`#a-default-provider-per-run`), under `## The default provider`. If F1's
  docs section chose another heading, F1's wording wins and this plan's place stays.
- Regions: `default-provider-resolver` (the class of the sample, in `samples/Typeshift.Samples.Docs/Hosting/`) and
  `default-provider-resolver-registration` (the chain call, in `Scenarios/Models.cs`). F1's type name may rename
  them; keep the `default-provider-` prefix.
- The section answers, in a facts list, what F1's section 3 decides: the call and its lifetime; which runs call the
  resolver (a run whose provider no layer names; whether sub-agents, handoffs and the summary that resolve none ask it
  too, and whether `ReachableProviders` checks them); what it returns and what null does, with the exception's words;
  whether it excludes `WithDefaultProvider(key)` or which wins; when it runs relative to storing (before anything);
  that its document goes through the connector and the client cache (6), so it needs a connector; what spans and
  entries name.
- It also changes: row 4 of "The provider" table in 2, the "None" row of the table in 1, the Mermaid edge, the
  "Where a run takes a document" table in 4, the lead of 7 and its last bullet, and the before-you-ship line (5.2).
- The scenario that runs it: F1's slice adds the check (a run that names no provider answers on the resolved
  document); it must not register the resolver in `Scenarios/Registration.cs`'s shared services, where the
  quick start's agent runs on the default client, but on services of its own as `ShownRegistrations` builds them.

### 2.7 Sentences that go

The product frame, by line, with the replacement idea:

| Line | Now | Becomes |
|---|---|---|
| 3 | description "run on providers your customers bring" | 2.5, 0 |
| 58 | table row linking "Providers your customers bring" | the ranked tables of 2 |
| 63-64 | "where they would otherwise send a customer's prompt to another account" | "so a typo never reaches another account's client" |
| 91-92 | "An app whose customers each bring their own provider registers no default provider..." | 2.5, 7, last bullet |
| 96-97 | "from what it knows at that moment: the customer's plan, a choice on a settings page, a test" | cut; the section opens with what the copies do |
| 115 | "A customer who brings a key expects every call of the run on it." | cut; the whole-run rule lives in 2 |
| 125-127 | "When each customer brings their own account..." | 2.5, 4 opening |
| 132 | the region's comment "A provider a customer brings" | "A provider document: a record your app keeps in its own storage, with the members it needs" |
| 146 | "Load the document of the customer the run is for" | "Load the document from your storage, and hand it to the host:" |
| 161-163 | "`ICustomerProviders` stands for your app's storage of the documents its customers entered." | "`IStoredProviders` stands for that storage." |
| 225-227 | "Register no default provider when every run should be on a customer's account." | 7, last bullet |
| 229-235 | the warning "Load only the document of the customer the run is for", `vault:customers/42` | the danger callout of 4, `vault:providers/42` |
| 756-759 | "such as the customer's plan, as in ... `FallbackToProvider("house")` beside the customer's own provider" | "such as a fallback to a key of your app's when the document's account rejects or limits the call: `ModelPolicy.Handle(ModelFailure.Auth \| ModelFailure.RateLimit).FallbackToProvider("house")`" |

"Customers" stays where it means the people your app serves and is not the provider frame, as at 399 ("those are
your customers' data").

### 2.8 Additive check

No public type or member changes; `PublicApi.verified.txt` and `GeneratedContract.verified.txt` stay as they are. XML
docs text changes in four files of `src/Typeshift` (5.4), which the package validation against alpha.8 ignores.

## 3. Facts the page states, with their source and test

Each fact of the new sections, so the builder states nothing the code does not do. Tests are in
`tests/Typeshift.Tests/Hosting/` unless named otherwise.

1. A key finds only the client registered under an equal key; the default never stands in. `ChatClients.cs:50-57`;
   `ChatClientResolutionTests.Given_A_Provider_Nothing_Serves_The_Default_Client_Does_Not_Serve_It`,
   `..._Given_A_Default_Provider_Nothing_Serves_The_Client_For_Every_Agent_Does_Not_Stand_In`.
2. A key in another case fails. `..._Given_Settings_Naming_A_Provider_In_Another_Case_The_Run_Fails_Naming_The_Registered_One`.
3. A key of another type fails. `..._Given_Clients_Under_Keys_Of_Another_Type_The_Run_Fails_Naming_Its_Own_Key`.
4. The message lists the registered keys. `ChatClients.cs:95-110`;
   `..._Given_A_Provider_Nothing_Serves_Beside_Keyed_Clients_The_Run_Fails_Naming_The_Registered_Ones`.
5. Precedence of the provider: call site, run settings, settings id, own stored, code, default.
   `AgentHost.cs:1346-1371`; `HostSelectionTests` (call site) and `ChatClientResolutionTests` (settings, default).
6. Precedence of the model, a document's `Model` at rank 4, the client's own at rank 5. `AgentHost.cs:1370-1375`,
   `ChatClients.cs:28`; `..._Given_A_Document_With_A_Model_A_Run_That_Names_None_Asks_For_It`,
   `..._Given_No_Model_And_A_Chat_Client_The_Client_Receives_No_Model`,
   `..._Given_No_Model_And_A_Client_Without_One_The_Run_Fails_Before_It_Stores_Anything`.
7. A layer that sets only `Model` keeps the provider below.
   `..._Given_A_Model_Named_After_A_Provider_And_Its_Model_The_Provider_Serves_The_Later_Model`.
8. The run's provider failures come before it stores anything. `..._Given_A_Provider_Nothing_Serves_The_Run_Stores_No_Entry_And_Frees_Its_Conversation`.
9. The summary provider is checked at the start only when the run can compact.
   `..._Given_A_Summary_Provider_Nothing_Serves_A_Run_That_Compacts_Fails_Before_Its_First_Call`,
   `..._Given_A_Summary_Provider_Nothing_Serves_A_Run_That_Never_Compacts_Answers`.
10. A client with its own tool loop is refused before a model call. `AgentHost.cs:1283-1289`;
    `..._Given_A_Registered_Client_With_Its_Own_Tool_Loop_The_Run_Throws_Naming_It`,
    `..._The_Run_Calls_No_Model`.
11. A document of the app's own type is taken as a document through the generic overload. `AgentHost.cs:192`;
    `..._Given_A_Document_Of_The_Apps_Own_Type_Passed_As_That_Type_It_Is_Taken_As_A_Document`.
12. Equal documents share one client; a changed key is a new client. `ProviderClients.cs:15`;
    `..._Given_Equal_Documents_Two_Runs_Share_One_Client`, `..._Given_A_Document_Whose_Key_Changed_It_Gets_A_Client_Of_Its_Own`,
    `ChatProviderTests.Given_Two_Documents_That_Differ_Only_In_Their_Key_They_Are_Two_Providers`.
13. One connector call for equal documents at the same time. `..._Given_Equal_Documents_At_The_Same_Time_The_Connector_Is_Called_Once`.
14. A cancelled connecting run does not fail a waiting one. `ProviderClients.cs:36-41`; new test (4.1).
15. A failed connection is forgotten. `ProviderClients.cs:104-112`;
    `..._Given_A_Connector_That_Fails_The_Run_Fails_With_Its_Exception_And_Stores_Nothing`,
    `..._Given_A_Connector_That_Failed_The_Next_Run_Of_The_Document_Connects_Again`.
16. No connector, null client: their messages. `ProviderClients.cs:90-99`;
    `..._Given_A_Document_And_No_Connector_The_Run_Fails_Naming_The_Registration`; null: `RunTimeErrorTests` checks the
    words only, so the new test of 4.1 covers the behavior or the row says only what the message says.
17. Idle disposal on a later take, at most once a minute; a held client stays; the app's idle time.
    `ProviderClients.cs:152-169`; `ProviderClientsTests.Given_A_Client_No_Run_Used_For_The_Idle_Time_The_Next_Run_Of_A_Document_Disposes_It`,
    `..._Given_A_Client_Unused_For_Less_Than_The_Idle_Time_It_Stays`, `..._Given_A_Client_A_Run_Holds_Past_The_Idle_Time_It_Stays`,
    `..._Given_An_Idle_Time_Of_The_Apps_Own_A_Client_Is_Disposed_After_It`.
18. Runtime disposal disposes kept clients; registered clients are never disposed.
    `ProviderClientsTests.Given_A_Runtime_Disposed_The_Clients_It_Kept_Are_Disposed`,
    `..._Given_A_Client_The_App_Registered_Typeshift_Never_Disposes_It`.
19. A client that connects after disposal is disposed and its run fails. `ProviderClients.cs:116-125`; new test (4.1).
20. Sub-agents on the same document share its client. `ProviderClientsTests.Given_A_Run_That_Calls_A_Sub_Agent_On_A_Document_Both_Share_One_Client`.
21. `ApiKey` stays out of `ToString()`, entries. `ChatProviderTests.Given_A_Document_Its_Text_Leaves_The_Key_Out`,
    `..._Given_A_Document_Of_The_Apps_Own_Type_Its_Text_Holds_Its_Own_Members`,
    `ChatClientResolutionTests.Given_A_Document_Its_Response_Entry_Names_Its_Name_And_Not_Its_Key`.
22. The chain refuses a document as default; the agent's code refuses one. `TypeshiftBuilder.cs:290`,
    `ChatOptionsBuilder.cs:42`; `..._Given_A_Document_As_The_Default_Provider_The_Chain_Refuses_It`.
23. A call-site provider serves the summary over a `SummaryProvider`. `AgentHost.cs:1361`;
    `tests/Typeshift.Tests/Compaction/CompactionTests.cs`, `Given_A_Provider_At_The_Call_Site_It_Serves_The_Summary_Over_A_Summary_Provider`.
24. The policy's limits. `ModelPolicy.cs:88-100`, `:182-195`; `ModelPolicyTests`.

A fact the builder cannot pin to a line here stays off the page.

## 4. Tests

### 4.1 Library tests that pin what the page newly states (slice 0)

`tests/Typeshift.Tests/Hosting/Support/Connectors.cs` gets an `Entered` gate on `Connections`, which
`CountingConnector` opens after it adds the client, so a test knows a connection is under way without a delay.

- `ChatClientResolutionTests.Given_A_Run_Cancelled_While_It_Connects_A_Document_Another_Run_Of_It_Answers`: run A
  is handed a document with the gate closed and a token the test cancels once `Entered` opened; run B is handed an
  equal document with `Ct`; the test opens the gate after A failed. B answers, and the connector was called twice.
  The outcome is the same whether B waited on A's call or arrived after it was forgotten, so the test holds in every
  interleaving.
- `ProviderClientsTests.Given_A_Runtime_Disposed_While_A_Document_Connects_Its_Client_Is_Disposed_And_The_Run_Fails`:
  the gate held, `Entered` awaited, the runtime disposed, the gate opened. The run throws `ObjectDisposedException`,
  and the `ConnectedClient` is `Disposed`. Follow `Given_A_Runtime_Disposed_The_Clients_It_Kept_Are_Disposed` for how
  the test disposes a runtime.
- `ChatClientResolutionTests.Given_A_Connector_That_Returns_No_Client_The_Run_Fails_And_Stores_Nothing`, with a
  `NullConnector` in `Support/Connectors.cs`.

If a test cannot be made to hold in every run of the suite within about 15 calls, drop its row from the client cache
table instead, and say so in the hand-back.

### 4.2 Docs-sample checks (slice 1)

- `Scenarios/RunningAgents.cs`: the check under `provider-document-run` reads "a run handed a provider document
  answers".
- `Scenarios/ShownRegistrations.cs` `ConnectorAsync`: loads from `SampleStoredProviders`, checks "the document's
  client", and adds `Expect(!document.ToString().Contains(document.ApiKey!, StringComparison.Ordinal), "a
  document's text leaves its key out")`.

## 5. Docs, samples, changelog

### 5.1 Samples

- `git mv samples/Typeshift.Samples.Docs/Hosting/CustomerProvider.cs .../Hosting/StoredProvider.cs`; region
  `customer-provider` → `provider-document`, comment "A provider document: a record your app keeps in its own storage,
  with the members it needs"; `internal sealed record StoredProvider(Guid Id, int Owner) : ChatProvider;`;
  `IStoredProviders` with `Task<StoredProvider> LoadAsync(int owner, CancellationToken ct)`; `SampleStoredProviders`
  with `Name = $"OpenAI of owner {owner}"` and `ApiKey = $"sk-not-a-key-of-owner-{owner}"`. Update the comments above
  each type to the new frame.
- `Scenarios/RunningAgents.cs:84-96`: `var providers = ...GetRequiredService<IStoredProviders>();`, region
  `customer-provider-run` → `provider-document-run`, `var document = await providers.LoadAsync(customer.Id, ct);` and
  `.WithProvider(document)`. The method's parameter is named `provider`, so the local is `document`.
- `Scenarios/Registration.cs:41`: `services.AddSingleton<IStoredProviders, SampleStoredProviders>();`.
- `Scenarios/ShownRegistrations.cs:179-195`: as 4.2.
- `Hosting/Connectors.cs`: no code change; the `CannedConnector` comment adds that the canned client's `Dispose` does
  nothing, so Typeshift owning it costs nothing (the page now says never to return a shared client).
- Run `npm run docs:snippets` and commit every page it rewrote: the snippet links under `RunningAgents.cs` regions
  move by the lines the rename changes (running-agents.md among them). README.md changes only if `Models.cs` changes,
  which slice 1 avoids.
- `tests/Typeshift.Tests/Hosting/Support/Connectors.cs:53` keeps `CustomerProvider`: the tests are not the docs.

### 5.2 Other pages: the sentences that link to or repeat models.md (slice 2, default scope)

| Page:line | Change |
|---|---|
| `chat-endpoint.md:59-61` | "An endpoint whose runs use a [provider document](./models.md#provider-documents) loads it from your storage by the caller, never from the request, and adds `.WithProvider(document)` to the chain, so the run and its sub-agents run on the client built from it." (F1 may add "or leaves it to the default provider per run".) |
| `observability.md:78-79` | "A run handed a [provider document](./models.md#provider-documents) runs on the client built from it, so its calls show the document's endpoint." |
| `what-is-typeshift.md:154-156` (before you ship) | Rewrite with F1's rule: where runs use [provider documents](./models.md#provider-documents), load each from your storage by the authenticated caller, never from the request, and register no default provider that would serve a run your code forgot to hand one (or F1's per-run default). |
| `getting-started.md:287` | Row: "`IChatProviderConnector` \| Clients built at run time from the `ChatProvider` documents your app hands its runs. \| [The connector](./models.md#the-connector)" |
| `getting-started.md:318` | "real chat clients, local servers and clients built from provider documents." |
| `registration.md:89` | Link label and target → `[The connector](./models.md#the-connector)` |
| `generated-members.md:203` | → `([Provider documents](./models.md#provider-documents))` |
| `diagnostics.md:88` (TSH030, retired) | → `[Provider documents](./models.md#provider-documents)` |
| `diagnostics.md:1302` | The no-model row links `#the-default-provider` by mistake → `[How a run finds its client and model](./models.md#how-a-run-finds-its-client-and-model)` |
| `diagnostics.md:1303`, `:1304` | → `[The connector](./models.md#the-connector)` |
| `diagnostics.md:1306` | → `[Provider documents](./models.md#provider-documents)` |
| `glossary.md:23` (Connector) | "...turns a provider document into the chat client that serves it. Typeshift keeps that client, one per equal document, and disposes it once no run used it for `ProviderClientIdleTime`. See [The connector](./models.md#the-connector)." |
| `glossary.md:40` (Provider document) | "A `ChatProvider`: a provider described as data, a record your app derives from and keeps in its own storage, with a kind, an endpoint, a key and a model. A run handed one, with `host.WithProvider(document)`, runs on the client your connector builds from it. See [Provider documents](./models.md#provider-documents)." |
| `builders.md:105` | "Without it the client registered for every agent serves them" → "Without it the [default provider](./models.md#the-default-provider) serves them" (F1 may already have). |

The lint rule "no link target repeats under one heading" applies to each edit.

### 5.3 Candidates beyond (list only, for the owner)

- `registration.md:113`, `middleware.md:54`, `multi-agent.md:55`: retarget `#registering-clients` to
  `#how-a-run-finds-its-client-and-model`, since each sentence is about which client a run takes. Both anchors work.
- `how-a-run-works.md:52-55` (step 2): name the client cache in one clause ("the client a document's connector built,
  from the cache") and link `#the-client-cache`.
- `README.md` (owner's text, propose in the PR): a row in "What's in the box":
  `| [Models and providers](https://weboost-at.github.io/Typeshift/guide/models) | A provider and a model per agent or per run, clients built from provider documents at run time, retries and fallbacks when a model call fails |`.
- `docs/contributing/writing.md`, Links: "A heading that the XML docs of a released package link keeps its anchor:
  rename it and keep the old one as `<a id="old-anchor"></a>` above the new heading." (owner call 7.3).
- `docs/contributing/writing.md`: a short "Precision" list from 2.1, if the owner wants the technical rules for every
  page (owner call 7.1).
- `mcp.md:85` ("connect each customer with their own credentials"), `middleware.md:254` (the customer's profile),
  README's "Store settings per customer": a different feature, where "customer" means the people your app serves.
  No change proposed.

### 5.4 XML docs in `src/Typeshift` (slice 2)

- `Hosting/ChatProvider.cs:6-16`: summary → "A provider described as data: what a chat client needs to reach one
  vendor account or one endpoint. Derive from it to add what your app needs, such as an id or an owner, keep it in
  your app's storage, and hand it to a run with `host.WithProvider(provider)`. ..." (rest unchanged); link →
  `#provider-documents`, text "Provider documents".
- `Hosting/IChatProviderConnector.cs:12-14`: link → `#the-connector`, text "The connector".
- `DependencyInjection/TypeshiftBuilder.cs:221-223`: link → `#the-connector`.
- `Hosting/AgentHost.cs:199-206`: "Returns a copy of this host whose runs a provider document serves, a provider your
  app keeps as data, and leaves this host as it was. ..."; link → `#provider-documents`, text "Provider documents".
- `IAgentHost.cs:38-42` inherits both summaries with `<inheritdoc>`, so it needs no edit.

Every line stays within 120 columns and every `see href` must reach its anchor
(`PublicApiDocumentationTests.Every_Guide_Link_In_The_Xml_Docs_Reaches_A_Page_And_An_Anchor`).

### 5.5 AGENTS.md, glossary, PACKAGE.md, frontmatter

- `AGENTS.md:161`, the fact map row of models.md (slice 1), the first cell becomes: "Providers and models: how a run
  resolves its provider, client and model (the call site, the settings layers, the agent's code, the default provider
  and the default per run, a provider nothing serves, a run without a model), registered clients, provider documents
  (`ChatProvider`, the connector, the client cache and its idle disposal), client libraries and clients from
  configuration, wrapping clients, retries and a provider's own options, each agent's provider id type (from its
  `WithProvider`), the summary model, provider failures, the model policy and the kinds of failure". Its "Also
  mentioned in" adds `chat-endpoint.md` (`WithProvider(document)` in an endpoint), `what-is-typeshift.md#before-you-ship`
  (where a document comes from), `how-a-run-works.md` (step 2, the policy below compaction), `builders.md`
  (`WithModelPolicy`), `glossary.md`. F1 edits the same row: the later slice merges.
- `AGENTS.md`, the row "Errors at run time": "Also mentioned in" adds `models.md#when-a-provider-fails` (the words of
  the provider errors).
- Glossary: the two rows of 5.2. No new term: "the client cache" is explained where the page first uses it. F1 owns
  the rows "Default client" and "Default provider".
- `src/Typeshift/PACKAGE.md`: no change; it names no provider feature. If F1 changes the first run, F1 owns that.
- Frontmatter: models.md's description (2.5, 0). No other page's frontmatter changes.

### 5.6 Changelog, decisions, status

- `CHANGELOG.md`: none. The docs, the tests and the samples alone get none; the XML docs text is docs. The alpha.8
  line that says "a provider your customers bring" (`CHANGELOG.md:30`) is history and stays.
- Decisions: none. D88 already says "A provider is a document the app owns" and names no guide anchor.
- `docs/contributing/status.md`: no new test class, so no row changes.

## 6. Slices

All three run after F1's API slice. Slice 0 may run any time before slice 1.

### Slice 0: pin the client cache's edge cases

- **Goal:** the three tests of 4.1, so the page may state what they pin.
- **Order:** the `Entered` gate and `NullConnector` in `Support/Connectors.cs`, then each test, then the suite three
  times.
- **Files:** `tests/Typeshift.Tests/Hosting/Support/Connectors.cs`, `tests/Typeshift.Tests/Hosting/ChatClientResolutionTests.cs`,
  `tests/Typeshift.Tests/Hosting/ProviderClientsTests.cs`.
- **Done shows:** the suite green three times; no library change.
- **Tier:** strongest (concurrency, gates).
- **Reviewer looks hardest at:** a test that passes only in one interleaving; a gate awaited without `Ct`; an
  assertion weaker than the test's name.

### Slice 1: rework models.md and its samples

- **Goal:** the page of 2.5, with F1's section in its place, the sample renames, the fact map row.
- **Order:** samples (5.1) and their checks (4.2), `dotnet run --project samples/Typeshift.Samples.Docs -c Release`;
  then write the page with `snippet: <region>` lines (mdsnippets expands them) from the outline, a section at a time;
  `npm run docs:snippets`; the `humanizer` pass with `writing.md`'s Voice; `npm run docs:check`; `npm run docs:dev` to
  look at the Mermaid flow; build and the suite once (the samples are in the solution).
- **Files (about 9):** `docs/guide/models.md`, `samples/Typeshift.Samples.Docs/Hosting/StoredProvider.cs` (renamed),
  `Hosting/Connectors.cs`, `Scenarios/RunningAgents.cs`, `Scenarios/Registration.cs`, `Scenarios/ShownRegistrations.cs`,
  `AGENTS.md`, and the pages `npm run docs:snippets` rewrote (running-agents.md and others under `RunningAgents.cs`).
- **Done shows:** `docs:check` green; the docs program runs to its end; the old anchor present as `id=`; every
  section of 2.5 in order; no "bring" or "customer's own account" left on the page but at 399's sense; the page under
  about 900 lines.
- **Tier:** mid-tier; the strongest if the orchestrator has it to spare, since the page states concurrency and
  lifetime facts.
- **Reviewer looks hardest at:** each fact against section 3 (a claim without a source line); the ranked tables
  against `AgentHost.cs:1346-1375`; the exception words against `diagnostics.md:1300-1308`; the leads and the
  description (the owner reads them first); spec voice or fragments in prose; a callout without a title; a link
  target repeated under one heading.

### Slice 2: the links and sentences elsewhere

- **Goal:** 5.2 and 5.4, plus the candidates of 5.3 the owner approved.
- **Order:** the docs pages; the glossary; the XML docs in `src`; `npm run docs:check`; build with `-warnaserror`;
  the suite three times (the XML link test and `RunTimeErrorTests` read these files).
- **Files (about 14):** `docs/guide/chat-endpoint.md`, `observability.md`, `what-is-typeshift.md`, `getting-started.md`,
  `registration.md`, `generated-members.md`, `diagnostics.md`, `glossary.md`, `builders.md`,
  `src/Typeshift/Hosting/ChatProvider.cs`, `IChatProviderConnector.cs`, `AgentHost.cs`,
  `src/Typeshift/DependencyInjection/TypeshiftBuilder.cs`.
- **Done shows:** no link in the repository to `#providers-your-customers-bring` but the explicit anchor itself
  (`grep -rn 'customers-bring'` finds only models.md and CHANGELOG.md's history); the suite green three times.
- **Tier:** mid-tier.
- **Reviewer looks hardest at:** the before-you-ship line against F1's rule; a diagnostics row whose quoted words
  changed (they must not); XML lines past 120 columns; a link label that names a page by another title.

## 7. Owner calls

1. **Does "in general" mean every guide page?** Safe default: models.md only, and the rules of 2.1 offered as a
   "Precision" list for `writing.md` once the owner has read the reworked page. Alternative: a technical pass over the
   whole guide, one agent per sidebar group as AGENTS.md describes, after this page sets the pattern.
2. **One page, or the model policy on a page of its own?** Safe default: one page, about 850 lines with F1's section.
   Alternative: "Model failures" as a new page (When a provider fails, the model policy, which failure is which), with
   its sidebar entry, fact map row and the `TYPESHIFT001` URL kept by an explicit anchor on models.md.
3. **Keep `#providers-your-customers-bring` as an explicit anchor?** Safe default: keep it, with its comment, and add
   the sentence of 5.3 to `writing.md`, so a later docs pass does not delete it. Alternative: drop it, and tooltips of
   alpha.8 land at the top of the page.

Decided without asking: the name "provider documents" for the frame; `StoredProvider` for the sample; `danger` for the
document-from-request callout; the exception words quoted on models.md beside the index; the title "Models and
providers" kept.

## 8. Risks

- **F1's rules decide four parts of the page** (2.6). Guard: slice 1 starts after F1's API slice, reads F1's section 3,
  and the reviewer checks the ranked tables against F1's code.
- **mdsnippets rewrites every Markdown file**, README.md included. Guard: `npm run docs:snippets` only, and slice 1
  leaves `Models.cs` alone, so README.md does not change.
- **The old anchor removed by a later pass**, breaking alpha.8's tooltips. Guard: the HTML comment beside it and the
  `writing.md` sentence (owner call 3).
- **`#the-model-policy` renamed**, breaking the `TYPESHIFT001` link compiled into alpha.8. Guard: 2.4 names it, and
  the reviewer checks the heading text.
- **Quoted exception words drift** from the code, since `RunTimeErrorTests` reads diagnostics.md only. Guard: copied
  from diagnostics.md; the reviewer diffs the two tables.
- **Spec voice**, the opposite of `writing.md`. Guard: the humanizer pass and the reviewer's read of the leads.
- **The page grows**. Guard: the cut list of 2.7 and the 900-line sign in slice 1's "done".
- **The connector advice ("never return a shared client") contradicts the sample's `CannedConnector`.** Guard: its
  comment says why it is safe there (its `Dispose` does nothing).
- **Concurrency tests that flake.** Guard: slice 0 on the strongest tier, outcome-only assertions, gates with `Ct`, and
  the rule to drop a row rather than ship a flaky test.
