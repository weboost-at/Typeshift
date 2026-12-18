---
title: Settings
description: Change what an agent marks configurable, for the whole app, per customer or for one run, and keep it in a store or a file.
---

# Settings

Settings change an agent without a new build: its model, its instructions, a tool's limit. You store them for the
whole app or under an id such as a customer's, or pass them to a single run.

## What you can configure

Settings change only what the agent's code marks `Configurable`. Each agent gets a generated `Settings` record, such as
`SupportAgent.Settings`, with exactly those members: chat and run options, each tool's configurable settings and the
tool switches. Every member is nullable, and `null` means "keep what the layer below says".

[Agents](./defining-agents.md#decide-what-settings-can-change) shows how an agent marks them, and
[Tools](./toolsets.md#tool-settings) how a tool declares its settings.

## Which value wins {#settings-layering}

A run's settings come from four layers, and the highest layer that sets a value wins. Here's the `find_companies`
limit from [Getting started](./getting-started.md):

| Layer | Set by | May set | Limit |
|---|---|---|---|
| 4. The run | The `settings` argument of `RunAsync` and the other runs | Configurable members | 1, for that run |
| 3. Stored | `UpdateSettingsAsync`, `SaveSettingsAsync`: the agent's own settings, then those under the host's settings id | Configurable members | 2, for runs with settings id 42 |
| 2. The agent's code | `ConfigureFindCompanies()`, `WithChatOptions()`, `WithRunOptions()`, `WithInstructions()` | Any member | 3 |
| 1. Defaults | The settings record's initializers, the run options' defaults | Any member | 5 |

- `null` keeps the layer below, so no layer can clear a value. A member that is itself a record is replaced whole,
  never merged.
- The layers resolve once, when a run starts. A save during a run applies from the next one.
- A provider or model your code picks on the host with `WithProvider` or `WithModel` beats all four
  ([Choosing at the call site](./models.md#choosing-at-the-call-site)). A conversation's
  [mode](./tool-approval.md#the-three-modes) beats stored settings, but not the run's.
- Sub-agents and handoffs apply the stored settings of their own kind under the caller's settings id. Run settings
  apply only to the agent the run started on.

## Store settings {#agent-settings}

Three members of the agent's host load and save stored settings. On a host without a settings id they work on the
agent's own settings, and on a host from `WithSettingsId(id)` on the settings under that id.

| Member | Does |
|---|---|
| `LoadSettingsAsync()` | Returns the stored `Settings` with their version, or empty settings at version 0. |
| `SaveSettingsAsync(settings, loadedVersion)` | Saves, or throws a `StoreConflictException` when someone saved since you loaded. |
| `UpdateSettingsAsync(update)` | Loads, applies your change and saves, and tries again on a conflict, ten times in all. |

Typeshift keeps settings in memory until you register a store ([Stores](./implementing-a-store.md)).

### Settings under an id, such as per customer

A settings id stands for whatever you decide: a customer, a team, a user or a profile of your own. Each agent keeps a
document of its own under the id:

<!-- snippet: configure-settings -->
<a id='snippet-configure-settings'></a>
```cs
await support.WithSettingsId(42).UpdateSettingsAsync(settings => settings with
{
    Provider = "anthropic",
    Model = "claude-sonnet-5-5",
    Instructions = "Answer in German.",
    SearchTickets = settings.SearchTickets with { Limit = 20 }
});
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/AgentSettings.cs#L14-L22' title='Snippet source file'>snippet source</a> | <a href='#snippet-configure-settings' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`UpdateSettingsAsync` returns the saved settings with their new version, which a later `SaveSettingsAsync` takes.

### An agent's own settings

An app whose agents need one set of settings each stores them under no id. Every run of the agent applies them, with
a settings id or without one:

<!-- snippet: own-settings -->
<a id='snippet-own-settings'></a>
```cs
await research.UpdateSettingsAsync(settings => settings with { Temperature = 0.3f });

var everyRun = await research.RunAsync("Graz");
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Quickstart/Quickstart.cs#L58-L62' title='Snippet source file'>snippet source</a> | <a href='#snippet-own-settings' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

These are every customer's defaults, and nothing in Typeshift stops a request from changing them. An endpoint that
saves them checks who may, for example by the user's role.

### Keep them in a file

In memory, an agent's own settings are gone when the app stops. `WithFileStore` keeps them in JSON files instead,
which suits a local tool or a service with one agent:

<!-- snippet: file-agent-settings -->
<a id='snippet-file-agent-settings'></a>
```cs
var services = new ServiceCollection();

services.AddTypeshift()
    .WithFileStore(store => store.Folder = folder);
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Quickstart/FileSettings.cs#L29-L34' title='Snippet source file'>snippet source</a> | <a href='#snippet-file-agent-settings' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- Each agent gets a file named after its kind, here `settings/ResearchAgent.json`. You can read, back up and edit it
  by hand, and several processes can share the folder.
- Without a `Folder`, the files go to a `typeshift` folder beside your app's assemblies.
- The file store keeps only agents' own settings. Settings under ids and conversations need another store, such as
  `InMemoryTypeshiftStore<TId>` ([Which store serves a call](./implementing-a-store.md#which-store-serves-a-call)).

::: warning The default folder doesn't survive a deployment
A clean build, a publish to a new folder or a new container image starts with an empty folder, and your agents fall
back to the settings in their code without an error. Set `Folder` to a place your deployment keeps, such as a mounted
volume.
:::

## Let users change settings

### A settings form: load, save and conflicts

A form loads the settings with their version and saves them back with it. When someone saved in between, the save
throws, and the form loads again so the user sees the current values:

<!-- snippet: load-and-save-settings -->
<a id='snippet-load-and-save-settings'></a>
```cs
var host = support.WithSettingsId(42);
var stored = await host.LoadSettingsAsync();

try
{
    await host.SaveSettingsAsync(stored.Data with { Instructions = null }, stored.Version);
}
catch (StoreConflictException)
{
    stored = await host.LoadSettingsAsync();
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Scenarios/AgentSettings.cs#L24-L36' title='Snippet source file'>snippet source</a> | <a href='#snippet-load-and-save-settings' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- Saving `null` for a member removes the stored value, so the layer below applies again. Here the agent's own
  instructions come back.
- A save throws an `ArgumentException` and stores nothing when a value can't work in any run, such as
  `MaxToolIterations = 0` or a blank `Model`. The message names the member, so the form can show it by the field.
- Whether a model exists isn't checked: only its provider knows.

### Settings from a request

`Configurable(...)` is the allow-list of what settings may change. Within it, Typeshift checks that a run can work
with a value, not who chose it.

::: warning Settings from a request are as trusted as their sender
Whoever may post `SupportAgent.Settings` picks the model and the provider your keys pay for, replaces the
instructions and raises the limits. With a configurable `Mode`, they can run in `Auto`, where no call waits for
approval.
:::

Bind the whole record only for your staff. For customers, bind a record of your own with what they may change, and
copy it onto their settings under the id your authentication gives you, never one from the request:

<!-- snippet: settings-endpoint -->
<a id='snippet-settings-endpoint'></a>
```cs
app.MapPut("/settings", async (
    SupportPreferences preferences,
    AgentHost<SupportAgent> support,
    ICurrentCustomer customer,
    CancellationToken ct) =>
{
    await support
        .WithSettingsId(customer.Id)
        .UpdateSettingsAsync(settings => settings with
        {
            SearchArticles = settings.SearchArticles with { Language = preferences.ArticleLanguage }
        }, ct);

    return TypedResults.NoContent();
});
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Docs/Web/SettingsEndpoints.cs#L20-L36' title='Snippet source file'>snippet source</a> | <a href='#snippet-settings-endpoint' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

## Use any type as an id {#ids-of-your-own-types}

Settings ids and conversation ids can be of any type with value equality: a number, a string, a `Guid`, an enum or a
record. The id's type picks the store of that type, so one app can keep settings under `int` ids and conversations
under `Guid` ids.

`WithSettingsId(id)` and `WithConversationId(id)` each return a copy of the host, so
`support.WithSettingsId(42).WithConversationId(chat).RunAsync(input)` runs with both while `support` keeps neither.

- A copy is cheap, so make one wherever you have the ids, such as in each request. A copy you drop unused is
  [TSH041](./diagnostics.md#tsh041).
- Pick one type for each kind of id and stick to it: 5 as an `int` and 5 as a `long` are different ids.
- A nullable id without a value throws an `ArgumentNullException`.

## How settings are stored {#the-stored-json}

A store keeps the `Settings` record as camelCase JSON, with the tools nested under `"tools"` and nulls left out:

```json
{
  "provider": "anthropic",
  "model": "claude-sonnet-5-5",
  "instructions": "Answer in German.",
  "tools": {
    "search_tickets": {
      "limit": 20
    }
  }
}
```

- On load, a member that can't be read, because its name is unknown or its value has the wrong type, counts as
  missing, so the layer below applies. Binding `Settings` from a request is strict instead, and ASP.NET answers 400.
- A tool switch is stored as `"searchTicketsEnabled": false`. An agent whose `WithSchemaVersion(n)` is above 1 writes
  `"$schemaVersion": n` first.
- Text is stored as written, letters outside ASCII included, so a row reads well in a database tool.

Renaming or removing a configurable member drops its stored value, since the old name now reads as missing. When the
value matters, raise the agent's `WithSchemaVersion` and migrate the stored documents
([Migrate older settings](./implementing-a-store.md#migrate-older-settings)). A stored `provider` that your provider
enum no longer has is the exception: it fails the load until you migrate it.

## Related

- [Agents](./defining-agents.md): marking options and tools configurable.
- [Running agents](./running-agents.md): settings for a single run.
- [Stores](./implementing-a-store.md): keeping settings in your database.
- [Conversations](./conversations.md)
