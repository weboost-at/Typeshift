---
title: Stores
description: Keep settings, conversations and decisions in your own database by implementing and registering a store.
---

# Stores

Typeshift keeps settings, conversations and decisions in memory until you register a store, and loses them when the
app stops. A store is a class over your database that implements a few small interfaces.

## Write a store

Implement the interfaces your app needs, in one class or several. `TId` is the type of your ids.

| Interface | Keeps | Methods |
|---|---|---|
| `IAgentSettingsStore` | Each agent's own settings, under no id | `LoadAsync(kind)`, `SaveAsync(kind, json, loadedVersion)` |
| `ISettingsStore<TId>` | Settings under a settings id | `LoadAsync(id, kind)`, `SaveAsync(id, kind, json, loadedVersion)` |
| `IConversationStore<TId>` | Conversation entries | `AppendConversationAsync`, `LoadConversationAsync`, `LoadConversationSinceCompactionAsync` |
| `IDecisionStore<TId>` | Each conversation's decisions | `LoadDecisionsAsync`, `SaveDecisionsAsync` |
| `ITypeshiftStore<TId>` | The three above it, in one | |

- Typeshift serializes for you, so your store keeps JSON strings and version numbers.
- Key settings by id and kind together, since each agent has a document of its own under an id. The kind is the
  agent's class name, or what its `WithStorageKind` sets.
- Keep an agent's own settings apart from those under an id, for example in a table of their own. A load that forgets
  the id hands one customer's settings to everyone.
- Keep a conversation's decisions where its entries live.

### A minimal store

This store keeps everything in dictionaries, so each method shows only what its interface asks for. A real store puts
a table where each dictionary is:

<!-- snippet: minimal-store -->
<a id='snippet-minimal-store'></a>
```cs
internal sealed class MinimalStore : ITypeshiftStore<int>, IAgentSettingsStore
{
    // One lock around every call, so a save checks the version and writes in one step
    private readonly Lock _gate = new();

    private readonly Dictionary<(int Id, string Kind), StoredDocument> _settings = [];
    private readonly Dictionary<string, StoredDocument> _agentSettings = [];
    private readonly Dictionary<int, StoredDocument> _decisions = [];
    private readonly Dictionary<int, List<string>> _conversations = [];
    private readonly HashSet<(int Conversation, long Sequence)> _sequences = [];

    public Task<StoredDocument?> LoadAsync(int id, string kind, CancellationToken cancellationToken) =>
        Load(_settings, (id, kind));

    public Task<long> SaveAsync(
        int id,
        string kind,
        string json,
        long loadedVersion,
        CancellationToken cancellationToken) =>
        Save(_settings, (id, kind), json, loadedVersion);

    public Task<StoredDocument?> LoadAsync(string kind, CancellationToken cancellationToken) =>
        Load(_agentSettings, kind);

    public Task<long> SaveAsync(string kind, string json, long loadedVersion, CancellationToken cancellationToken) =>
        Save(_agentSettings, kind, json, loadedVersion);

    public Task<StoredDocument?> LoadDecisionsAsync(int conversation, CancellationToken cancellationToken) =>
        Load(_decisions, conversation);

    public Task<long> SaveDecisionsAsync(
        int conversation,
        string json,
        long loadedVersion,
        CancellationToken cancellationToken) =>
        Save(_decisions, conversation, json, loadedVersion);

    public Task AppendConversationAsync(int conversation, ConversationEntry entry, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            // A second run, which loaded the conversation before this number was taken, stops here. 0 is no number
            if (entry.Sequence > 0 && !_sequences.Add((conversation, entry.Sequence)))
                throw new StoreConflictException($"Conversation {conversation} holds entry {entry.Sequence} already.");

            _conversations.TryAdd(conversation, []);
            _conversations[conversation].Add(entry.Serialize());
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ConversationEntry>> LoadConversationAsync(
        int conversation,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            IReadOnlyList<ConversationEntry> entries =
                [.. _conversations.GetValueOrDefault(conversation, []).Select(ConversationEntry.Deserialize)];

            return Task.FromResult(entries);
        }
    }

    // The whole conversation, cut at its last summary
    public async Task<IReadOnlyList<ConversationEntry>> LoadConversationSinceCompactionAsync(
        int conversation,
        CancellationToken cancellationToken) =>
        (await LoadConversationAsync(conversation, cancellationToken)).SinceLastSummary();

    private Task<StoredDocument?> Load<TKey>(Dictionary<TKey, StoredDocument> documents, TKey key)
        where TKey : notnull
    {
        lock (_gate)
        {
            return Task.FromResult(documents.GetValueOrDefault(key));
        }
    }

    private Task<long> Save<TKey>(Dictionary<TKey, StoredDocument> documents, TKey key, string json, long loadedVersion)
        where TKey : notnull
    {
        lock (_gate)
        {
            // 0 when nothing is stored, so a first save inserts and any later one updates the version it loaded
            if ((documents.GetValueOrDefault(key)?.Version ?? 0) != loadedVersion)
                throw new StoreConflictException($"{key} was saved after version {loadedVersion}.");

            documents[key] = new StoredDocument(json, loadedVersion + 1);

            return Task.FromResult(loadedVersion + 1);
        }
    }
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Stores/MinimalStore.cs#L3-L100' title='Snippet source file'>snippet source</a> | <a href='#snippet-minimal-store' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

It passes [`VerifyAsync`](#check-your-store). The sections below go through its rules, with code from the docs'
[EF Core store](https://github.com/weboost-at/Typeshift/tree/main/samples/Typeshift.Samples.Docs/Stores/EfCore).

## Register your store

Add your store to the `AddTypeshift()` chain with `WithStore<T>()`. It's registered as every store interface it
implements, as a singleton:

<!-- snippet: ef-core-registration -->
<a id='snippet-ef-core-registration'></a>
```cs
services.AddTypeshift()
    .WithStore<EfTypeshiftStore>();

services.AddDbContextFactory<TypeshiftDb>(options => options.UseSqlite("Data Source=typeshift.db"));
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/Registration.cs#L51-L56' title='Snippet source file'>snippet source</a> | <a href='#snippet-ef-core-registration' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- A store that needs what the container can't give it, such as a folder, registers with a factory,
  `WithStore(provider => new MyStore(folder))`, or as an instance, `WithStore(store)`.
- Each interface has one store, and a second one throws at registration. A store that's meant to take over says
  `replace: true`, as a test host does that swaps your database for `InMemoryTypeshiftStore<int>`.
- Typeshift creates no tables. Create them as you create your others, for example with EF Core migrations.

::: warning A singleton store can't hold a DbContext
One store serves every run, often several at once, so it can't take scoped services. Take `IDbContextFactory<T>`, as
above, and create a context in each method.
:::

### Which store serves a call

Without any store, everything lives in memory, under ids of every type, and the first save logs a warning. Once you
register a store, only the stores you registered serve:

| You register | Agents' own settings | Settings under an id | Conversations and decisions |
|---|---|---|---|
| Nothing | Memory | Memory | Memory |
| Your store | Your store, if it's an `IAgentSettingsStore` | Your store, for ids of its `TId` | Your store, for ids of its `TId` |
| `WithFileStore()` | [Files](./settings-and-stores.md#keep-them-in-a-file) | Another store | Another store |
| `InMemoryTypeshiftStore<TId>` | Memory, unless another store keeps them | Memory, for ids of `TId` | Memory, for ids of `TId` |

A call that needs a store you didn't register throws an `InvalidOperationException` that names the missing
interface, for example a settings id of `long` beside an `ISettingsStore<int>`. Without an `IDecisionStore<TId>`, a
conversation has no decisions, and the first one it has to keep throws ([TSH036](./diagnostics.md#tsh036) warns you
at build time).

## Save settings and decisions

Settings and decisions are saved with optimistic concurrency.

### Save with a version

A load returns the document with its version, and the save gets it back as `loadedVersion`. Save only while the
stored version still matches:

| Stored | `loadedVersion` | Your store |
|---|---|---|
| Nothing | 0 | Inserts at version 1 and returns 1. |
| Version 1 | 1 | Updates to version 2 and returns 2. |
| Version 2 | 1 or 0 | Throws a `StoreConflictException`: someone saved first. |
| Nothing | 1 | Throws a `StoreConflictException`: the document was deleted. |

Check and write in one statement. A read, a compare and then a write let two saves of the same version both pass,
and the second overwrites the first without an error:

<!-- snippet: ef-core-save -->
<a id='snippet-ef-core-save'></a>
```cs
public async Task<long> SaveAsync(
    int id,
    string kind,
    string json,
    long loadedVersion,
    CancellationToken cancellationToken)
{
    await using var db = await contexts.CreateDbContextAsync(cancellationToken);

    var rows = loadedVersion == 0
        ? await InsertAsync(db, id, kind, json, cancellationToken)
        : await UpdateAsync(db, id, kind, json, loadedVersion, cancellationToken);

    // Each statement checks and writes in one step, so a save that changed no row lost to another save
    return rows == 1
        ? loadedVersion + 1
        : throw new StoreConflictException($"{kind} {id} was saved after version {loadedVersion}.");
}

private static Task<int> InsertAsync(TypeshiftDb db, int id, string kind, string json, CancellationToken ct) =>
    db.Database.ExecuteSqlAsync(
        $"""
        INSERT INTO "Documents" ("Id", "Kind", "Version", "Json")
        VALUES ({id}, {kind}, 1, {json})
        ON CONFLICT ("Id", "Kind") DO NOTHING
        """,
        ct);

private static Task<int> UpdateAsync(
    TypeshiftDb db,
    int id,
    string kind,
    string json,
    long loadedVersion,
    CancellationToken ct) =>
    db.Documents
        .Where(row => row.Id == id && row.Kind == kind && row.Version == loadedVersion)
        .ExecuteUpdateAsync(
            set => set
                .SetProperty(row => row.Json, json)
                .SetProperty(row => row.Version, loadedVersion + 1),
            ct);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Stores/EfCore/EfTypeshiftStore.cs#L19-L62' title='Snippet source file'>snippet source</a> | <a href='#snippet-ef-core-save' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- SQL Server has no `ON CONFLICT`: run a plain `INSERT` and treat the duplicate-key error 2627 as the conflict.
- Throw a `StoreConflictException` only for a lost race. Any other failure, such as a lost connection, goes to the
  caller as it is.
- A new version can be any number that isn't 0 and wasn't this document's before. Counting up is the easy choice.

### Keep decisions

A conversation's decisions are one small JSON document: what the conversation waits for, the tools approved for it,
and its mode. Keep it like a settings document, [with a version](#save-with-a-version), under the conversation's id.

The version matters most here. Two requests may answer the same question at once, and exactly one save must win, so
that an approved call starts once. Keep decisions in a table of their own, or conversation 7's decisions end up among
customer 7's settings.

## Store conversations

### Append to a conversation

A conversation only grows: runs append each step as it happens, and your store never changes or removes an entry.

- Store each entry as `entry.Serialize()`, whole, and read it back with `ConversationEntry.Deserialize(json)`. Later
  runs read members your store never looks at.
- Return the entries in the order they were appended. Let the database number the rows, as an identity column does,
  since timestamps can tie.
- Keep the append cheap, because runs wait for it. A row per entry suits it.

### Start from the last summary

Every run starts with `LoadConversationSinceCompactionAsync`. It returns the latest entry with `IsSummary` set and
everything after it, or the whole conversation when there's no summary. `SinceLastSummary()` does that on a loaded
list, as the minimal store shows. For long conversations, copy `entry.IsSummary` into a column when you append, and
start the query at the last row that has it.

### Refuse a second run

Two instances of your app can run one conversation at once, and your store is where they meet. Each entry carries a
`Sequence` number, and two runs that loaded the same history give their next entries the same one. A unique key on
the conversation and the number refuses whichever appends second:

<!-- snippet: ef-core-append -->
<a id='snippet-ef-core-append'></a>
```cs
public async Task AppendConversationAsync(
    int conversation,
    ConversationEntry entry,
    CancellationToken cancellationToken)
{
    await using var db = await contexts.CreateDbContextAsync(cancellationToken);

    // An entry without a number, as an earlier version wrote it, keeps NULL, which the unique key allows twice
    long? sequence = entry.Sequence > 0 ? entry.Sequence : null;

    var rows = await db.Database.ExecuteSqlAsync(
        $"""
        INSERT INTO "Entries" ("Conversation", "Sequence", "IsSummary", "Json")
        VALUES ({conversation}, {sequence}, {entry.IsSummary}, {entry.Serialize()})
        ON CONFLICT ("Conversation", "Sequence") DO NOTHING
        """,
        cancellationToken);

    // The unique key refused the number: a run of another instance of the app appended under it first
    if (rows == 0)
        throw new StoreConflictException($"Conversation {conversation} holds entry {entry.Sequence} already.");
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Stores/EfCore/EfTypeshiftStore.cs#L136-L159' title='Snippet source file'>snippet source</a> | <a href='#snippet-ef-core-append' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- Refuse in the statement that writes. A check before the insert lets both runs pass.
- Order by your own row number, not by `Sequence`: numbers can skip, and entries from before they had one carry 0.
- Store a `Sequence` of 0 as NULL, which a unique key allows any number of times, and leave older rows NULL.
- A database client that retries an insert that had succeeded finds its own row. Compare the JSON, and return
  without an exception when it's the same.

The refused run stops with a `ConversationBusyException` before its next model or tool call
([Run on several instances](./conversations.md#running-on-several-instances)).

## Check your store

`VerifyAsync` runs this page's rules against your store: keys, versions, the order of entries, the last summary, a
refused second run and decisions. Call it from a test of your own, with two ids nothing else uses:

<!-- snippet: store-check -->
<a id='snippet-store-check'></a>
```cs
var store = new EfTypeshiftStore(contexts);

await store.VerifyAsync(9001, 9002);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/StoreVerification.cs#L14-L18' title='Snippet source file'>snippet source</a> | <a href='#snippet-store-check' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- It checks every interface your store implements, for the id type you pass. With settings ids and conversation ids
  of different types, pass both pairs: `VerifyAsync("tenant-a", "tenant-b", chat, otherChat)`.
- A broken rule throws an `InvalidOperationException` that names the rule and what to change.
- It writes documents and leaves them, so run it against a test database, with fresh ids such as new `Guid`s.
- It makes one call at a time, so it can't catch two saves that race. Save in one statement all the same.

## Migrate older settings

An agent raises its schema version with `WithSchemaVersion(n)` when a configurable member is renamed or removed, and
its stored JSON then starts with `"$schemaVersion": n`. JSON without one is version 1. Migrating older documents is
up to you:

- In `LoadAsync`, where the kind tells you the agent: read `"$schemaVersion"`, rewrite older JSON and return it with
  the version the row holds. The next save writes the current schema version.
- Or with a script over your database.

Typeshift refuses a schema version newer than the code's, so an app rolled back to older code fails loudly. A stored
`provider` that your provider enum no longer has needs the same migration
([How settings are stored](./settings-and-stores.md#the-stored-json)).

## Related

- [Settings](./settings-and-stores.md): the stored JSON and an agent's own settings.
- [Conversations](./conversations.md): what a run stores, resuming and compaction.
- [Approval and modes](./tool-approval.md): the decisions a store keeps.
