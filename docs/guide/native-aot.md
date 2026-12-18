---
title: Native AOT
description: Publish your app with Native AOT or trimmed, with JSON metadata for your tool types and trackers for value-type ids.
---

# Native AOT

Typeshift works in apps published with Native AOT or trimmed. Tool bindings and settings are written when you build,
so nothing reflects over your types at run time. You add JSON metadata for the types your tools take and return, and
the analyzer tells you which ones are missing.

## Set up the project

<!-- snippet: aot-project -->
<a id='snippet-aot-project'></a>
```csproj
<PropertyGroup>
  <OutputType>Exe</OutputType>
  <PublishAot>true</PublishAot>
  <InvariantGlobalization>true</InvariantGlobalization>
</PropertyGroup>
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Console/Typeshift.Samples.Console.csproj#L5-L11' title='Snippet source file'>snippet source</a> | <a href='#snippet-aot-project' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A trimmed app sets `PublishTrimmed` instead. Both turn off System.Text.Json's reflection, so the rest of this page
applies to both. Keep XML docs on, as the package does, so your tool types keep their descriptions.

## Add JSON metadata for tool types {#tool-parameter-and-result-types}

List every type your tools take or return in a `JsonSerializerContext` in the toolset's assembly:

<!-- snippet: json-context -->
<a id='snippet-json-context'></a>
```cs
[JsonSourceGenerationOptions(UseStringEnumConverter = true)]
[JsonSerializable(typeof(IReadOnlyList<Company>))]
[JsonSerializable(typeof(CompanyCount))]
[JsonSerializable(typeof(Sector))]
[JsonSerializable(typeof(SectorCount))]
internal partial class AppJsonContext : JsonSerializerContext;
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Console/AppJsonContext.cs#L7-L14' title='Snippet source file'>snippet source</a> | <a href='#snippet-json-context' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- You don't register the context. `AddTypeshift()` picks up every context with `[JsonSerializable]` in your project
  and the projects it references, `internal` ones included.
- Keep `UseStringEnumConverter = true`. Without it an enum is a number, the model has to guess what each number means,
  and the build fails with [TSH033](./diagnostics.md#tsh033).
- `string`, `char`, `bool`, `short`, `int`, `long` and their unsigned forms, `float`, `double`, `decimal`,
  `DateTime`, `DateTimeOffset`, `TimeSpan`, `IEnumerable<string>` and the JSON DOM types need no entry. Nullable
  value types such as `int?`, enums, arrays, lists, `byte`, `Guid` and `DateOnly` do.
- A tool returning `IAsyncEnumerable<T>` needs `List<T>`. A tool returning `AIContent` needs nothing.

The analyzer reports [TSH027](./diagnostics.md#tsh027) for each tool type no context lists, in any project that
publishes with Native AOT or trimmed. In a toolset library, set `IsAotCompatible` or `IsTrimmable` so it checks there
too. Without the metadata the app builds and publishes fine, and the tool fails when the model calls it.

## Register trackers for value-type ids {#trackers-of-value-type-ids}

Under Native AOT the container can't close the open-generic `ConversationTracker<TId>` over a value type such as
`Guid` or `int`, and resolving it throws. Register each one you inject in the chain:

<!-- snippet: aot-tracker -->
<a id='snippet-aot-tracker'></a>
```cs
services.AddTypeshift()
    .WithStore<InMemoryTypeshiftStore<Guid>>()
    .WithConversationTracker<Guid>()
    .WithProviderConnector<ScriptedConnector>();
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/samples/Typeshift.Samples.Console/Program.cs#L16-L21' title='Snippet source file'>snippet source</a> | <a href='#snippet-aot-tracker' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

- Trackers of `string` or other reference-type ids need no call.
- Inject `ConversationTracker<Guid>` itself, never `IEnumerable<ConversationTracker<Guid>>`, which throws under AOT.
- Outside Native AOT the call does no harm, so keep it in an app that runs both ways.

## Other things to know {#everything-else}

- `Settings`, `{Tool}Overrides`, conversations and stored decisions need no context from you.
- `RunAsync<T>`, `RunStreamingAsync<T>` and a sub-agent's `WithResult<T>()` need `T` in a context too. No diagnostic
  checks these: a missing `T` throws a `NotSupportedException` at run time.
- An endpoint of yours that returns a `Decision` or takes a `DecisionAnswer` lists both in your web app's context. A
  whole response holding decisions needs `AddTypeshiftContentTypes()`
  ([Serialize a whole response](./chat-endpoint.md#serialize-a-whole-response)).

## Related

- [Tools](./toolsets.md): parameters and results.
- [Running agents](./running-agents.md#structured-output): typed runs with `RunAsync<T>`.
- [Conversations](./conversations.md#live-runs): what the tracker lists.
- [Diagnostics](./diagnostics.md#tsh027): TSH027 and its fix.
