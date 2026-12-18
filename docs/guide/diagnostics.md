---
title: Diagnostics
outline: false
description: Every TSH error and warning the analyzer reports, and the exceptions your app can meet at run time, each with its fix.
---

# Diagnostics

The analyzer reports these errors and warnings while you type or when you build. Each ID's section shows the mistake
and the fix. A mistake that only shows when your app runs throws instead, listed under
[Errors at run time](#errors-at-run-time).

| ID | Severity | Title | Reported |
|---|---|---|---|
| [TSH001](#tsh001) | Error | Toolset or agent is not partial | While you type |
| [TSH002](#tsh002) | Error | Declared value is not a constant | While you type |
| [TSH003](#tsh003) | Error | Tool is not a static method group | While you type |
| [TSH004](#tsh004) | Error | Tool parameter or result cannot be bound | While you type |
| [TSH005](#tsh005) | Error | Settings type is not a record with a parameterless constructor | While you type |
| [TSH006](#tsh006) | Error | Settings are less accessible than what exposes them | While you type |
| [TSH007](#tsh007) | Error | Tool name is not unique | Both |
| [TSH008](#tsh008) | Error | Tool name is not lower_snake_case | While you type |
| [TSH009](#tsh009) | Warning | Tool has no description | While you type |
| [TSH010](#tsh010) | Warning | Tool does not take its settings | While you type |
| [TSH011](#tsh011) | Warning | XML docs are not generated | While you type |
| [TSH012](#tsh012) | Error | Configurable member has a type settings cannot store | While you type |
| [TSH013](#tsh013) | Error | Configurable member cannot be set | While you type |
| [TSH014](#tsh014) | Error | Declaration outside the constructor | While you type |
| [TSH015](#tsh015) | Error | Chain the generator cannot read | While you type |
| [TSH016](#tsh016) | Error | Toolset or agent is out of the generated code's reach | While you type |
| [TSH017](#tsh017) | Error | Toolset or agent does not derive from its base directly | While you type |
| [TSH018](#tsh018) | Error | Member clashes with a generated member | While you type |
| [TSH019](#tsh019) | Error | Toolset of a referenced assembly cannot be used | While you type |
| [TSH020](#tsh020) | Warning | Toolsets and agents of a referenced assembly cannot be registered | On build |
| [TSH022](#tsh022) | Error | Two agents share a settings kind | On build |
| [TSH023](#tsh023) | Error | Agent cannot be a tool or a handoff target | On build |
| [TSH024](#tsh024) | Warning | Sub-agent offers tools that need approval | On build |
| [TSH025](#tsh025) | Error | Tool is offered twice | Both |
| [TSH026](#tsh026) | Error | Agents call each other in a circle | On build |
| [TSH027](#tsh027) | Error | Tool type has no JSON metadata for Native AOT or a trimmed app | On build |
| [TSH028](#tsh028) | Error | Type is no store | While you type |
| [TSH029](#tsh029) | Error | Provider id type cannot be used | While you type |
| [TSH031](#tsh031) | Error | C# language version is below 14 | On build |
| [TSH032](#tsh032) | Warning | Generator read the declaration differently | Both |
| [TSH033](#tsh033) | Error | Enum of a tool is a number for Native AOT or a trimmed app | On build |
| [TSH034](#tsh034) | Warning | Sub-agent cannot ask the user | On build |
| [TSH035](#tsh035) | Error | Tool name is reserved | While you type |
| [TSH036](#tsh036) | Warning | Conversation store keeps no decisions | On build |
| [TSH037](#tsh037) | Warning | Configurable mode can turn approval off | On build |
| [TSH038](#tsh038) | Warning | Model fills a settings or service parameter | While you type |
| [TSH039](#tsh039) | Error | Declared value cannot be used | While you type |
| [TSH040](#tsh040) | Error | Call the generator cannot intercept | While you type |
| [TSH041](#tsh041) | Error | Copy of a host is dropped | While you type |
| [TSH042](#tsh042) | Warning | Copy of a host that lives on is disposed | While you type |
| [TSH043](#tsh043) | Error | Use marks a tool it does not offer | While you type |
| [TSH044](#tsh044) | Error | Declaration in a constructor Typeshift never runs | While you type |

"On build" checks compare several classes or projects, so an editor shows them after a build. "Both" has one check of
each kind.

## Severities and suppression

An error fails the build. A warning lets it pass but points at code that doesn't do what it seems to. Suppress one as
usual, with `#pragma warning disable TSH009` or `dotnet_diagnostic.TSH009.severity` in `.editorconfig`.

[TSH020](#tsh020), [TSH031](#tsh031), and a clash of [TSH007](#tsh007) or [TSH022](#tsh022) between two referenced
projects have no source location. Silence those with `<NoWarn>` in the project file.

## Retired IDs

IDs are never reused, so an old `#pragma` or `<NoWarn>` can't silence a new diagnostic. These report nothing any more,
and you can remove their suppressions.

| ID | Was | Retired |
|---|---|---|
| TSH021 | Referenced assembly has another id type | In 0.1.0-alpha.6: ids and providers take their types in code. |
| TSH030 | Type is no chat client provider | In 0.1.0-alpha.8: a provider is the key of a registered client or a provider document. |

## TSH001

**Toolset or agent is not partial.** Typeshift adds members to every toolset and agent, so the class and every class
it's nested in must be `partial`.

<!-- snippet: tsh001 -->
<a id='snippet-tsh001'></a>
```cs
internal class EchoToolset : Toolset
{
    public EchoToolset() => AddTool(Echo).WithDescription("Echoes.");

    public static string Echo(string text) => text;
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/tests/Typeshift.Generators.Tests/Diagnostics/Support/DiagnosticSources.cs#L10-L17' title='Snippet source file'>snippet source</a> | <a href='#snippet-tsh001' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Add the modifier: `internal partial class EchoToolset : Toolset`.

## TSH002

**Declared value is not a constant.** `WithName`, `WithDescription`, `WithStorageKind` and `WithSchemaVersion` are
read when you build, so they take a value the compiler knows.

<!-- snippet: tsh002 -->
<a id='snippet-tsh002'></a>
```cs
internal partial class EchoToolset : Toolset
{
    private static readonly string Prefix = "say_";

    public EchoToolset() => AddTool(Echo).WithName(Prefix + "echo").WithDescription("Echoes.");

    public static string Echo(string text) => text;
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/tests/Typeshift.Generators.Tests/Diagnostics/Support/DiagnosticSources.cs#L24-L33' title='Snippet source file'>snippet source</a> | <a href='#snippet-tsh002' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Prefix` is a field. Pass a literal such as `"say_echo"`, or make `Prefix` a `const`
([Rules for the constructor](./defining-agents.md#rules-for-the-constructor)).

## TSH003

**Tool is not a static method group.** `AddTool` takes a static method that isn't generic. The message says what it
got instead: a lambda, an instance method, a local function or a delegate.

<!-- snippet: tsh003 -->
<a id='snippet-tsh003'></a>
```cs
internal partial class EchoToolset : Toolset
{
    public EchoToolset() => AddTool((Func<string, string>)(text => text)).WithDescription("Echoes.");
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/tests/Typeshift.Generators.Tests/Diagnostics/Support/DiagnosticSources.cs#L41-L46' title='Snippet source file'>snippet source</a> | <a href='#snippet-tsh003' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Move the lambda's body into a static method and pass that: `AddTool(Echo)`.

## TSH004

**Tool parameter or result cannot be bound.** JSON can't fill a `ref` or `out` parameter, a pointer, a ref struct such
as `Span<T>` or `dynamic`, and a tool can't return one either.

<!-- snippet: tsh004 -->
<a id='snippet-tsh004'></a>
```cs
internal partial class CounterToolset : Toolset
{
    public CounterToolset() => AddTool(Bump).WithDescription("Bumps.");

    public static void Bump(ref int value) => value++;
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/tests/Typeshift.Generators.Tests/Diagnostics/Support/DiagnosticSources.cs#L53-L60' title='Snippet source file'>snippet source</a> | <a href='#snippet-tsh004' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Take and return the value's own type, here `int value`. For JSON of any shape, take a `JsonElement`.

## TSH005

**Settings type is not a record with a parameterless constructor.** Every settings layer changes a copy of the code
defaults, which Typeshift creates with `new()`.

<!-- snippet: tsh005 -->
<a id='snippet-tsh005'></a>
```cs
internal class EchoSettings
{
    public int Repeat { get; init; }
}

internal partial class EchoToolset : Toolset
{
    public EchoToolset() => AddTool(Echo).WithDescription("Echoes.").WithSettings<EchoSettings>();

    public static string Echo(string text, EchoSettings settings) => text;
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/tests/Typeshift.Generators.Tests/Diagnostics/Support/DiagnosticSources.cs#L151-L163' title='Snippet source file'>snippet source</a> | <a href='#snippet-tsh005' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Make it a record whose properties carry the defaults. A positional record such as `record EchoSettings(int Repeat)`
has no parameterless constructor ([Tool settings](./toolsets.md#tool-settings)).

## TSH006

**Settings are less accessible than what exposes them.** Generated members name a toolset's settings record, an
agent's toolsets and its provider id type, and they're as accessible as the class they belong to.

<!-- snippet: tsh006 -->
<a id='snippet-tsh006'></a>
```cs
internal record EchoSettings
{
    public int Repeat { get; init; }
}

/// <summary>Echoes.</summary>
public partial class EchoToolset : Toolset
{
    /// <summary>Declares the tool.</summary>
    public EchoToolset() => AddTool(Echo).WithDescription("Echoes.").WithSettings<EchoSettings>();

    internal static string Echo(string text, EchoSettings settings) => text;
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/tests/Typeshift.Generators.Tests/Diagnostics/Support/DiagnosticSources.cs#L210-L224' title='Snippet source file'>snippet source</a> | <a href='#snippet-tsh006' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Here, make `EchoSettings` `public` or the toolset `internal`. A `file` type never works.

## TSH007

**Tool name is not unique.** Tool names are unique across the toolsets of your project and the projects it references.
`get_v2` and `get_v_2` count as the same name.

<!-- snippet: tsh007 -->
<a id='snippet-tsh007'></a>
```cs
internal partial class FirstToolset : Toolset
{
    public FirstToolset() => AddTool(Find).WithDescription("Finds.");

    public static string Find(string query) => query;
}

internal partial class SecondToolset : Toolset
{
    public SecondToolset() => AddTool(Find).WithDescription("Finds.");

    public static string Find(string query) => query;
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/tests/Typeshift.Generators.Tests/Diagnostics/Support/DiagnosticSources.cs#L249-L263' title='Snippet source file'>snippet source</a> | <a href='#snippet-tsh007' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Rename one of the tools with `WithName("...")`.

## TSH008

**Tool name is not lower_snake_case.** Providers' function names follow that convention.

<!-- snippet: tsh008 -->
<a id='snippet-tsh008'></a>
```cs
internal partial class EchoToolset : Toolset
{
    public EchoToolset() => AddTool(Echo).WithName("Echo").WithDescription("Echoes.");

    public static string Echo(string text) => text;
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/tests/Typeshift.Generators.Tests/Diagnostics/Support/DiagnosticSources.cs#L305-L312' title='Snippet source file'>snippet source</a> | <a href='#snippet-tsh008' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Pass a snake_case name, here `WithName("echo")`, or rename the method the tool is named after.

## TSH009

**Tool has no description.** The model picks tools by their descriptions.

<!-- snippet: tsh009 -->
<a id='snippet-tsh009'></a>
```cs
internal partial class EchoToolset : Toolset
{
    public EchoToolset() => AddTool(Echo);

    public static string Echo(string text) => text;
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/tests/Typeshift.Generators.Tests/Diagnostics/Support/DiagnosticSources.cs#L319-L326' title='Snippet source file'>snippet source</a> | <a href='#snippet-tsh009' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Add a `<summary>` to the method, or call `WithDescription`. An empty summary or a blank description counts as none.

## TSH010

**Tool does not take its settings.** The tool declares `WithSettings<T>()` but has no parameter of type `T`, so its
settings reach nothing.

<!-- snippet: tsh010 -->
<a id='snippet-tsh010'></a>
```cs
internal record EchoSettings
{
    public int Repeat { get; init; }
}

internal partial class EchoToolset : Toolset
{
    public EchoToolset() => AddTool(Echo).WithDescription("Echoes.").WithSettings<EchoSettings>();

    public static string Echo(string text) => text;
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/tests/Typeshift.Generators.Tests/Diagnostics/Support/DiagnosticSources.cs#L333-L345' title='Snippet source file'>snippet source</a> | <a href='#snippet-tsh010' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Add the parameter: `Echo(string text, EchoSettings settings)`.

## TSH011

**XML docs are not generated.** A tool takes a type whose XML docs describe it, but your project sets
`GenerateDocumentationFile` to `false`, so those docs never reach the tool's schema.

Remove that setting. The package turns it on for you ([Set up your projects](./dependency-injection.md#set-up-your-projects)).

## TSH012

**Configurable member has a type settings cannot store.** The message names the member and its type.

<!-- snippet: tsh012 -->
<a id='snippet-tsh012'></a>
```cs
internal record EchoSettings
{
    public Func<int> Pick { get; init; } = () => 1;
}

internal partial class EchoToolset : Toolset
{
    public EchoToolset() =>
        AddTool(Echo).WithDescription("Echoes.").WithSettings<EchoSettings>().Configurable(s => s.Pick);

    public static string Echo(string text, EchoSettings settings) => text;
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/tests/Typeshift.Generators.Tests/Diagnostics/Support/DiagnosticSources.cs#L1290-L1303' title='Snippet source file'>snippet source</a> | <a href='#snippet-tsh012' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

A `Func<int>` has no stored form. Remove the pick, give the member a
[storable type](./toolsets.md#storable-types), or leave it out of `WithConfigurableSettings<T>()` with
`NotConfigurable(...)`.

## TSH013

**Configurable member cannot be set.** Settings assign the stored value, so a configurable member needs a public `set`
or `init`.

<!-- snippet: tsh013 -->
<a id='snippet-tsh013'></a>
```cs
internal record EchoSettings
{
    public int Repeat { get; init; } = 1;

    public int Twice => Repeat * 2;
}

internal partial class EchoToolset : Toolset
{
    public EchoToolset()
    {
        AddTool(Echo)
            .WithDescription("Echoes.")
            .WithSettings<EchoSettings>()
            .Configurable(s => s.Twice);
    }

    public static string Echo(string text, EchoSettings settings) => text;
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/tests/Typeshift.Generators.Tests/Diagnostics/Support/DiagnosticSources.cs#L367-L387' title='Snippet source file'>snippet source</a> | <a href='#snippet-tsh013' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

`Twice` is computed. Pick `Repeat` instead, or give the member an accessor.

## TSH014

**Declaration outside the constructor.** Typeshift reads declarations only at the top level of the constructor, not
in a helper method, a lambda, an `if` or a loop.

<!-- snippet: tsh014 -->
<a id='snippet-tsh014'></a>
```cs
internal partial class EchoToolset : Toolset
{
    public EchoToolset() => Declare();

    public static string Echo(string text) => text;

    private void Declare() => AddTool(Echo).WithDescription("Echoes.");
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/tests/Typeshift.Generators.Tests/Diagnostics/Support/DiagnosticSources.cs#L394-L403' title='Snippet source file'>snippet source</a> | <a href='#snippet-tsh014' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Move the chain into the constructor body ([Rules for the constructor](./defining-agents.md#rules-for-the-constructor)).

## TSH015

**Chain the generator cannot read.** Each declaration is one chain, and each pick such as `t => t.SearchTickets` names
one member of the lambda's parameter.

<!-- snippet: tsh015 -->
<a id='snippet-tsh015'></a>
```cs
internal partial class EchoToolset : Toolset
{
    public EchoToolset()
    {
        var tool = AddTool(Echo);
        tool.WithDescription("Echoes.");
    }

    /// <summary>Echoes.</summary>
    public static string Echo(string text) => text;
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/tests/Typeshift.Generators.Tests/Diagnostics/Support/DiagnosticSources.cs#L497-L509' title='Snippet source file'>snippet source</a> | <a href='#snippet-tsh015' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Write it as one chain: `AddTool(Echo).WithDescription("Echoes.")`.

## TSH016

**Toolset or agent is out of the generated code's reach.** Typeshift creates the class with `new()`, so it needs a
public or internal parameterless constructor, and it can't be a `file` class or nested as `private` or `protected`.

<!-- snippet: tsh016 -->
<a id='snippet-tsh016'></a>
```cs
internal partial class EchoAgent : Agent
{
    public EchoAgent(string model) => WithChatOptions().WithProvider("openai").WithModel(model);
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/tests/Typeshift.Generators.Tests/Diagnostics/Support/DiagnosticSources.cs#L967-L972' title='Snippet source file'>snippet source</a> | <a href='#snippet-tsh016' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Drop the constructor's parameters. A model that varies is a
[configurable option](./defining-agents.md#decide-what-settings-can-change), and tools get services per run.

## TSH017

**Toolset or agent does not derive from its base directly.** A toolset derives from `Toolset` and an agent from
`Agent`, directly and by that name, not through a using alias.

<!-- snippet: tsh017 -->
<a id='snippet-tsh017'></a>
```cs
internal partial class EchoToolset : Toolset
{
    public EchoToolset() => AddTool(Echo).WithDescription("Echoes.");

    public static string Echo(string text) => text;
}

internal partial class LoudToolset : EchoToolset
{
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/tests/Typeshift.Generators.Tests/Diagnostics/Support/DiagnosticSources.cs#L632-L643' title='Snippet source file'>snippet source</a> | <a href='#snippet-tsh017' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Derive `LoudToolset` from `Toolset`, and share code through static methods.

## TSH018

**Member clashes with a generated member.** Your member has a name Typeshift writes into the class, such as
`Settings`, `ToolNames` or `{Tool}Overrides`.

<!-- snippet: tsh018 -->
<a id='snippet-tsh018'></a>
```cs
internal partial class EchoToolset : Toolset
{
    public EchoToolset() => AddTool(Echo).WithDescription("Echoes.");

    public static string Echo(string text) => text;

    public static class ToolNames
    {
        public const string Echo = "echo";
    }
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/tests/Typeshift.Generators.Tests/Diagnostics/Support/DiagnosticSources.cs#L662-L674' title='Snippet source file'>snippet source</a> | <a href='#snippet-tsh018' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Remove your `ToolNames` and use the generated one, or rename yours. The [API reference](./reference.md) lists the
generated members.

## TSH019

**Toolset of a referenced assembly cannot be used.** The message names the cause: the toolset's project was built
without the Typeshift generator or with another version of it, or it's referenced under an `extern alias` only.

Reference the package in that project, at the version the rest of the build uses. For an alias, add `global` beside
it.

## TSH020

**Toolsets and agents of a referenced assembly cannot be registered.** `AddTypeshift()` can't register them, for one
of the causes of [TSH019](#tsh019), which the message names.

Fix it the same way as TSH019.

## TSH022

**Two agents share a settings kind.** Their settings would overwrite each other in the store. Two agent classes share
a name across namespaces, or set the same `WithStorageKind`.

<!-- snippet: tsh022 -->
<a id='snippet-tsh022'></a>
```cs
namespace Support
{
    internal partial class HelpAgent : Agent
    {
        public HelpAgent() => WithChatOptions().WithProvider("openai").WithModel("fast-model");
    }
}

namespace Billing
{
    internal partial class HelpAgent : Agent
    {
        public HelpAgent() => WithChatOptions().WithProvider("openai").WithModel("fast-model");
    }
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/tests/Typeshift.Generators.Tests/Diagnostics/Support/DiagnosticSources.cs#L1333-L1349' title='Snippet source file'>snippet source</a> | <a href='#snippet-tsh022' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Give one of them a kind of its own, such as `WithStorageKind("BillingHelp")` ([Settings](./settings-and-stores.md)).

## TSH023

**Agent cannot be a tool or a handoff target.** The model needs the agent's description to know when to call it, and
a lower_snake_case name to call it by.

<!-- snippet: tsh023 -->
<a id='snippet-tsh023'></a>
```cs
internal partial class HelpAgent : Agent
{
    public HelpAgent() => WithChatOptions().WithProvider("openai").WithModel("fast-model");
}

internal partial class LeadAgent : Agent
{
    public LeadAgent() => UseAgent<HelpAgent>();
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/tests/Typeshift.Generators.Tests/Diagnostics/Support/DiagnosticSources.cs#L1378-L1388' title='Snippet source file'>snippet source</a> | <a href='#snippet-tsh023' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Give `HelpAgent` a `<summary>` or a `WithDescription(...)`, or fix its name
([Sub-agents and handoffs](./multi-agent.md)).

## TSH024

**Sub-agent offers tools that need approval.** A sub-agent can't stop to ask your app, so in `Default` mode such calls
are rejected unless a rule or a standing approval decides them.

<!-- snippet: tsh024 -->
<a id='snippet-tsh024'></a>
```cs
internal partial class HelpAgent : Agent
{
    public HelpAgent()
    {
        WithDescription("Helps.");

        AddTool(Close).WithDescription("Closes a ticket.").RequiresApproval();
    }

    private static void Close(int number)
    {
    }
}

internal partial class LeadAgent : Agent
{
    public LeadAgent() => UseAgent<HelpAgent>();
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/tests/Typeshift.Generators.Tests/Diagnostics/Support/DiagnosticSources.cs#L1488-L1507' title='Snippet source file'>snippet source</a> | <a href='#snippet-tsh024' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Add an [approval rule](./tool-approval.md#approval-rules) for `close`, or offer the agent with `UseHandoff<T>()`.

## TSH025

**Tool is offered twice.** An agent gets one tool name twice, for example from one toolset used twice or from two
toolsets with a tool of one name. The message ends with the fix for its case.

<!-- snippet: tsh025 -->
<a id='snippet-tsh025'></a>
```cs
internal partial class EchoAgent : Agent
{
    public EchoAgent()
    {
        UseToolset<EchoToolset>();

        UseToolset<EchoToolset>();
    }
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/tests/Typeshift.Generators.Tests/Diagnostics/Support/DiagnosticSources.cs#L1072-L1082' title='Snippet source file'>snippet source</a> | <a href='#snippet-tsh025' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Remove the second `UseToolset<EchoToolset>()`.

## TSH026

**Agents call each other in a circle.** Agents that offer each other through `UseAgent<T>()` could call each other
forever.

<!-- snippet: tsh026 -->
<a id='snippet-tsh026'></a>
```cs
internal partial class AskAgent : Agent
{
    public AskAgent()
    {
        WithDescription("Asks.");

        UseAgent<TellAgent>();
    }
}

internal partial class TellAgent : Agent
{
    public TellAgent()
    {
        WithDescription("Tells.");

        UseAgent<AskAgent>();
    }
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/tests/Typeshift.Generators.Tests/Diagnostics/Support/DiagnosticSources.cs#L2078-L2098' title='Snippet source file'>snippet source</a> | <a href='#snippet-tsh026' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Remove one of the `UseAgent<T>()` calls, or make it a `UseHandoff<T>()`: handoffs may form circles.

## TSH027

**Tool type has no JSON metadata for Native AOT or a trimmed app.** With JSON reflection off, the types of a tool's
parameters and result need source-generated metadata.

List each type as `[JsonSerializable(typeof(T))]` on a `JsonSerializerContext` in the toolset's assembly
([Native AOT](./native-aot.md#tool-parameter-and-result-types)).

## TSH028

**Type is no store.** `WithStore` takes a type that implements `ISettingsStore<TId>`, `IConversationStore<TId>`,
`IDecisionStore<TId>` or `IAgentSettingsStore`.

<!-- snippet: tsh028 -->
<a id='snippet-tsh028'></a>
```cs
internal sealed class Clock;

internal static class Startup
{
    public static void Register(IServiceCollection services) =>
        services.AddTypeshift().WithStore<Clock>();
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/tests/Typeshift.Generators.Tests/Diagnostics/Support/DiagnosticSources.cs#L2710-L2718' title='Snippet source file'>snippet source</a> | <a href='#snippet-tsh028' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Implement one of them, or pass the store you meant
([Register your store](./implementing-a-store.md#register-your-store)).

## TSH029

**Provider id type cannot be used.** The agent's model is configurable, so its `Settings` store the provider, and they
can't store a record as one value.

<!-- snippet: tsh029 -->
<a id='snippet-tsh029'></a>
```cs
public sealed record ProviderKey(string Name);

public partial class HelpAgent : Agent
{
    public HelpAgent() =>
        WithChatOptions()
            .WithProvider(new ProviderKey("openai"))
            .WithModel("fast-model")
            .Configurable(o => o.ModelId);
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/tests/Typeshift.Generators.Tests/Diagnostics/Support/DiagnosticSources.cs#L2996-L3007' title='Snippet source file'>snippet source</a> | <a href='#snippet-tsh029' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Name providers by a string, a number, a `Guid` or an enum, or don't make the model configurable
([Providers and models](./models.md)).

## TSH031

**C# language version is below 14.** Generated code is C# 14, so the generator writes nothing for a project pinned to
an earlier `<LangVersion>`.

Remove the `<LangVersion>`, often found in a `Directory.Build.props`, or raise it to 14.

## TSH032

**Generator read the declaration differently.** The generator can't see what other source generators write, so it
drops a declaration that names their code, such as a tool method, a constant for `WithName` or another agent's
`Settings`. The message names what it dropped.

Use methods, constants and types of your own code in declarations.

## TSH033

**Enum of a tool is a number for Native AOT or a trimmed app.** A `JsonSerializerContext` writes enums as numbers by
default, so the model has to guess them.

Add `[JsonSourceGenerationOptions(UseStringEnumConverter = true)]` to the context, or put
`[JsonConverter(typeof(JsonStringEnumConverter<TEnum>))]` on the enum
([Native AOT](./native-aot.md#tool-parameter-and-result-types)).

## TSH034

**Sub-agent cannot ask the user.** The agent declares `UseQuestions()`, but as a sub-agent it has no conversation for
a question to wait in, so it isn't offered `ask_user`.

<!-- snippet: tsh034 -->
<a id='snippet-tsh034'></a>
```cs
internal partial class HelpAgent : Agent
{
    public HelpAgent()
    {
        WithDescription("Helps.");

        UseQuestions();
    }
}

internal partial class LeadAgent : Agent
{
    public LeadAgent() => UseAgent<HelpAgent>();
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/tests/Typeshift.Generators.Tests/Diagnostics/Support/DiagnosticSources.cs#L1514-L1529' title='Snippet source file'>snippet source</a> | <a href='#snippet-tsh034' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Declare `UseQuestions()` on the calling agent, or offer this one with `UseHandoff<T>()`
([Asking the user](./tool-approval.md#asking-the-user)).

## TSH035

**Tool name is reserved.** A run offers `ask_user`, `exit_plan_mode` and the `handoff_to_...` tools itself, so your
tools can't take those names.

<!-- snippet: tsh035 -->
<a id='snippet-tsh035'></a>
```cs
internal partial class DeskToolset : Toolset
{
    public DeskToolset() => AddTool(AskUser).WithDescription("Asks the user.");

    public static string AskUser(string question) => question;
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/tests/Typeshift.Generators.Tests/Diagnostics/Support/DiagnosticSources.cs#L1565-L1572' title='Snippet source file'>snippet source</a> | <a href='#snippet-tsh035' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Rename the tool with `WithName("...")`, or rename its method.

## TSH036

**Conversation store keeps no decisions.** You registered a conversation store but no store of decisions, and an agent
can ask your app through approval, plan mode or questions. The first run that asks would throw.

Implement `IDecisionStore<TId>` as well, or `ITypeshiftStore<TId>`, which includes it
([Keep decisions](./implementing-a-store.md#keep-decisions)). If your app registers one elsewhere, suppress the
warning.

## TSH037

**Configurable mode can turn approval off.** With `Configurable(r => r.Mode)`, whoever can store or post the agent's
settings can pick `Auto`, and its tools that require approval then run unasked.

<!-- snippet: tsh037 -->
<a id='snippet-tsh037'></a>
```cs
internal partial class TicketToolset : Toolset
{
    public TicketToolset() => AddTool(Close).WithDescription("Closes a ticket.").RequiresApproval();

    public static void Close(int number)
    {
    }
}

internal partial class DeskAgent : Agent
{
    public DeskAgent()
    {
        UseToolset<TicketToolset>();

        WithRunOptions().Configurable(r => r.Mode);
    }
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/tests/Typeshift.Generators.Tests/Diagnostics/Support/DiagnosticSources.cs#L1818-L1837' title='Snippet source file'>snippet source</a> | <a href='#snippet-tsh037' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Remove the pick and set the mode in code. Calls that must never run unasked need an
[approval rule](./tool-approval.md#approval-rules), which holds in every mode.

## TSH038

**Model fills a settings or service parameter.** The parameter looks like settings or a service, but nothing fills
it, so the model would have to send it.

<!-- snippet: tsh038 -->
<a id='snippet-tsh038'></a>
```cs
internal interface ITicketRepository
{
    string Find(string query);
}

internal partial class TicketToolset : Toolset
{
    public TicketToolset() => AddTool(Search).WithDescription("Searches tickets.");

    public static string Search(string query, ITicketRepository repository) => repository.Find(query);
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/tests/Typeshift.Generators.Tests/Diagnostics/Support/DiagnosticSources.cs#L70-L82' title='Snippet source file'>snippet source</a> | <a href='#snippet-tsh038' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

For a service, take an `IServiceProvider` and resolve it there. For settings, chain `WithSettings<T>()` onto
`AddTool` ([Tools](./toolsets.md)).

## TSH039

**Declared value cannot be used.** It's a constant, but no store can keep settings under it: a `WithSchemaVersion`
below 1, or a blank `WithStorageKind`.

<!-- snippet: tsh039 -->
<a id='snippet-tsh039'></a>
```cs
internal partial class VersionedAgent : Agent
{
    public VersionedAgent()
    {
        WithDescription("Has a version.");
        WithSchemaVersion(0);
    }
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/tests/Typeshift.Generators.Tests/Diagnostics/Support/DiagnosticSources.cs#L783-L792' title='Snippet source file'>snippet source</a> | <a href='#snippet-tsh039' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Start schema versions at 1, the default. Pass a kind that isn't blank, or remove the call.

## TSH040

**Call the generator cannot intercept.** Typeshift replaces `services.AddTypeshift()` and
`TypeshiftRuntime.Create(...)` with generated code, which it finds by that spelling. Any other form, such as
`using static` or a method group, throws when your app starts.

<!-- snippet: tsh040 -->
<a id='snippet-tsh040'></a>
```cs
using static Typeshift.TypeshiftRuntime;

namespace Demo;

internal static class Startup
{
    public static object? Start(IServiceCollection services, IChatClient client) =>
        Create(client);
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/tests/Typeshift.Generators.Tests/Diagnostics/Support/DiagnosticSources.cs#L3679-L3689' title='Snippet source file'>snippet source</a> | <a href='#snippet-tsh040' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Name the class, as in `TypeshiftRuntime.Create(client)`.

## TSH041

**Copy of a host is dropped.** `WithSettingsId`, `WithConversationId`, `WithProvider`, `WithModel` and
`WithModelPolicy` return a copy of the host and leave the host as it was.

<!-- snippet: tsh041 -->
<a id='snippet-tsh041'></a>
```cs
internal sealed class RefundDesk(AgentHost<SupportAgent> support)
{
    public async Task<string> AnswerAsync(string question, int customer)
    {
        support.WithSettingsId(customer);

        var answer = await support.RunAsync(question);
        return answer.Text;
    }
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/tests/Typeshift.Generators.Tests/Diagnostics/Support/DiagnosticSources.cs#L3770-L3781' title='Snippet source file'>snippet source</a> | <a href='#snippet-tsh041' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Run the copy: `support.WithSettingsId(customer).RunAsync(question)` ([The agent host](./reference.md#the-agent-host)).

## TSH042

**Copy of a host that lives on is disposed.** Disposing a copy disposes what its host would, such as the scope of a
host from `runtime.CreateHost<TAgent>()`, so a `using` on a copy ends a host your code still holds.

<!-- snippet: tsh042 -->
<a id='snippet-tsh042'></a>
```cs
internal sealed class TicketFollowUp(ITypeshiftRuntime runtime)
{
    public async Task FollowUpAsync(IEnumerable<string> tickets)
    {
        await using var support = runtime.CreateHost<SupportAgent>();

        foreach (var ticket in tickets)
        {
            await using var chat = support.WithConversationId(ticket);
            await chat.RunAsync("Is the ticket solved?");
        }
    }
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/tests/Typeshift.Generators.Tests/Diagnostics/Support/DiagnosticSources.cs#L3855-L3869' title='Snippet source file'>snippet source</a> | <a href='#snippet-tsh042' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Take the copy without `using`, and dispose the host where its work ends
([Dependency injection](./dependency-injection.md)).

## TSH043

**Use marks a tool it does not offer.** `RequiresApproval(t => t.X)` or `Configurable(t => t.X)` names a tool that the
same `UseToolset<T>()` leaves out, so it does nothing.

<!-- snippet: tsh043 -->
<a id='snippet-tsh043'></a>
```cs
internal partial class DeskAgent : Agent
{
    public DeskAgent()
    {
        UseToolset<TicketToolset>()
            .Exclude(t => t.Close)
            .RequiresApproval(t => t.Close);
    }
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/tests/Typeshift.Generators.Tests/Diagnostics/Support/DiagnosticSources.cs#L4003-L4013' title='Snippet source file'>snippet source</a> | <a href='#snippet-tsh043' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Remove the `Exclude` or the mark ([Requiring approval](./tool-approval.md#requiring-approval)).

## TSH044

**Declaration in a constructor Typeshift never runs.** Typeshift creates toolsets and agents with `new()`, which
runs only the parameterless constructor and those it chains to with `this(...)`.

<!-- snippet: tsh044 -->
<a id='snippet-tsh044'></a>
```cs
internal partial class EchoAgent : Agent
{
    public EchoAgent() => WithDescription("Echoes.");

    public EchoAgent(string instructions)
        : this() => WithInstructions(instructions);
}
```
<sup><a href='https://github.com/weboost-at/Typeshift/blob/main/tests/Typeshift.Generators.Tests/Diagnostics/Support/DiagnosticSources.cs#L4144-L4152' title='Snippet source file'>snippet source</a> | <a href='#snippet-tsh044' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Move the declaration into the parameterless constructor. Instructions that vary per run come from `GetInstructions`
([Instructions built per run](./defining-agents.md#instructions-built-per-run)).

## Errors at run time

Some mistakes only show when your app runs, and the exception's message names the cause and the fix. Search this page
for the words in your log. A word in braces, such as `{agent}`, stands for a value the message fills in.

### Registration and hosts

[Dependency injection](./dependency-injection.md) covers these.

| Exception | Message | Cause | Fix |
|---|---|---|---|
| `InvalidOperationException` | `AddTypeshift() was not intercepted by the Typeshift generator`, `TypeshiftRuntime.Create() was not intercepted by the Typeshift generator` | The project lacks the package, or the call has another form | Reference the package there ([TSH040](#tsh040)) |
| `InvalidOperationException` | `The agent '{agent}' is not registered.` | Only a library you reference calls `AddTypeshift()` | Call `AddTypeshift()` in your app |
| `InvalidOperationException` | `was not compiled with the Typeshift generator` | The agent got no generated code | Fix what the analyzer reports ([TSH001](#tsh001), [TSH017](#tsh017)) |
| `ArgumentException` | `No agent of the kind '{kind}' is registered.`, `The agent '{agent}' is not registered. The agents are those of the runtime's Agents.` | `runtime.CreateHost` got an unknown kind or type | Take one of `runtime.Agents` ([Pick an agent by name](./dependency-injection.md#pick-an-agent-by-name)) |
| `InvalidOperationException` | `AgentHost<{agent}> was resolved from the root provider` | The host came from `app.Services` or went into a singleton | Resolve it in a scope, or call `CreateHost<TAgent>()` on `ITypeshiftRuntime` |

### Providers and models

[Providers and models](./models.md) covers these.

| Exception | Message | Cause | Fix |
|---|---|---|---|
| `InvalidOperationException` | `which names no provider, and no default provider is registered` | The run names no provider, and nothing names a default | Register a client with `AddChatClient`, call `WithDefaultProvider(key)`, or name the run's provider |
| `InvalidOperationException` | `named a provider document without a Kind` | Your default provider resolver returned a document without a `Kind` | Set the document's `Kind` |
| `InvalidOperationException` | `No chat client serves {run} on` | No client is registered under the run's provider, often a typo | Name a registered provider, or register a client under it |
| `InvalidOperationException` | `No model is named for {run}` | Nothing names a model, and the client has none | Name a model in code, in settings or at the call site |
| `InvalidOperationException` | `The IChatProviderConnector returned no client for the provider`, `a document the run was handed, since no IChatProviderConnector is registered` | Your connector returned null, or none is registered | Return a client, or register one with `WithProviderConnector<T>()` |
| `InvalidOperationException` | `names a second default provider`, `names a second provider connector` | Two calls of the chain name different ones | Keep one |
| `ArgumentException` | `An agent names its provider by its key`, `The default provider is the key of a registered client` | A `ChatProvider` document where a key belongs | Name a key, and pass documents with `host.WithProvider(document)` |
| `InvalidOperationException` | `runs a tool loop of its own` | The client is wrapped in `UseFunctionInvocation()` | Register the client without it |
| `TimeoutException` | `sent no answer within` | A model call timed out, and no rule of the model policy handles it | Add a rule for `ModelFailure.Timeout`, or raise the timeout ([Retry or fall back on failure](./models.md#the-model-policy)) |

### Stores

[Stores](./implementing-a-store.md) covers these.

| Exception | Message | Cause | Fix |
|---|---|---|---|
| `InvalidOperationException` | `are both registered as` | Two stores for one interface | Remove one, or pass `replace: true` to the one that takes over ([Register your store](./implementing-a-store.md#register-your-store)) |
| `InvalidOperationException` | `but a store is one instance for every run` | A store registered as scoped or transient | Register it with `WithStore<T>()` or as a singleton |
| `InvalidOperationException` | `No ISettingsStore<{id}> is registered for a settings id of that type`, `No IConversationStore<{id}> is registered for a conversation id of that type`, `No IAgentSettingsStore is registered, so nothing keeps an agent's own settings` | None of your stores keeps that data, or ids of that type | Register a store for it, or use ids of your store's type |
| `InvalidOperationException` | `No IDecisionStore<{id}> is registered for a conversation id of that type` | A conversation has a decision to keep, and no store keeps decisions | Implement `IDecisionStore<TId>` ([TSH036](#tsh036)) |
| `InvalidOperationException` | `is no store: implement` | `WithStore` got a type that is no store | Implement a store interface ([TSH028](#tsh028)) |
| `InvalidOperationException` | `The store broke a rule Typeshift relies on.` | `VerifyAsync` found a rule your store breaks | Change the store as the message says |
| `InvalidOperationException` | `give VerifyAsync a new id`, `give the check a kind nothing is stored under`, `is no IConversationStore<{id}>: pass conversation ids of the type the store keeps` | The check's ids are in use, or of a type the store doesn't keep | Pass unused ids of the store's type |
| `ArgumentException` | `VerifyAsync needs two different ids` | The check's two ids are equal | Pass two different ids |

### Settings

[Settings](./settings-and-stores.md) covers these.

| Exception | Message | Cause | Fix |
|---|---|---|---|
| `StoreConflictException` | `was saved since version`, or your store's own | Another save came first | Load again and repeat the change |
| `ArgumentException` | `No run could go with them, so nothing was saved` | Saved settings hold a value no run takes, such as `MaxToolIterations = 0` | Set a value in range, or null |
| `InvalidOperationException` | `resolved {option} {value} from the settings of` | Two layers together give a value no run takes | Change one of the layers the message names ([Settings layering](./settings-and-stores.md#settings-layering)) |
| `ArgumentOutOfRangeException` | `{option} must {rule}.`, such as `be 1 or more` | The constructor sets a run option out of range, such as `WithMaxToolIterations(0)` | Pass a value in range ([RunOptionsBuilder](./reference.md#runoptionsbuilder)) |
| `InvalidOperationException` | `returned no settings, so nothing was saved` | Your `UpdateSettingsAsync` function returned null | Return the settings, changed or not |
| `InvalidOperationException` | `holds a null {item}, which settings cannot store` | A list or dictionary in the settings holds a null | Leave the null out ([Storable types](./toolsets.md#storable-types)) |
| `JsonException` | `'{member}' is no settings member`, `holds {value}, which is no`, `is null, which an item of settings cannot be` | A request's settings JSON doesn't fit, so ASP.NET answers 400 | Send camelCase members of the right types |
| `JsonException` | `is newer than this code's` | Newer code of the agent stored the settings, such as before a rollback | Deploy the newer code, or migrate the documents |
| `JsonException` | `the type the agent names its providers by`, `Stored data must be a JSON object` | Stored settings Typeshift can't read, such as a renamed enum provider | Fix the stored JSON |
| `TimeoutException` | `has been held by another save or program for` | The file store waited 30 seconds for a settings file | Find the program that holds the file |
| `InvalidDataException` | `the file system ignores case`, `is no settings file: it holds`, `is no JSON: it holds` | Two kinds differ only in case, or a file in the `settings` folder isn't the store's | Give one agent a `WithStorageKind`, or move the file away |
| `ArgumentException` | `makes a file name too long` | The agent's kind is too long for a file name | Set a shorter `WithStorageKind` |

### Conversations and decisions

[Conversations](./conversations.md) and [Approval and modes](./tool-approval.md) cover these.

| Exception | Message | Cause | Fix |
|---|---|---|---|
| `ConversationBusyException` | `A run of conversation {id} is going on in this container`, `The store refused a step of this run of conversation` | Another run of the conversation is going on, here or in another instance | Steer it with `ConversationTracker.TrySteer`, or run again once it ended |
| `ConversationBusyException` | `holds as much steering input as it takes before its next model call` | The model hasn't taken the earlier steering input yet | Tell the user the chat is busy, and steer again later |
| `ConversationBusyException` | `waits for decisions another run asked meanwhile` | Runs in two containers asked at once | Run a conversation in one container at a time ([Running on several instances](./conversations.md#running-on-several-instances)) |
| `NothingToResumeException` | `has no interrupted run to resume and no answered decisions to carry out`, `has no failed run to retry: its last run answered or waits for your app` | Nothing to resume or retry, such as a retry pressed twice | Run it with new input ([Resuming](./conversations.md#resuming)) |
| `ConversationStoreException` | `is missing a step of this run, since the store failed to append it`, `The store failed to keep the decisions this run of conversation {id} asks your app` | Your store failed during the run | Fix the store. `Response` holds what the run answered |
| `InvalidOperationException` | `A resume needs a conversation`, `A conversation's history needs a conversation`, `Decisions belong to a conversation` | The host has no conversation id | Call it on a host from `WithConversationId(id)` |
| `InvalidOperationException` | `The run stored no conversation` | `GetConversationId<TId>()` after a run without a conversation | Give the host a conversation id ([Keeping every conversation](./conversations.md#keeping-every-conversation)) |
| `ArgumentException` | `Steering input is a user message without approval contents`, `Steering input carries the mark of a background sub-agent's answer` | Steering input that isn't the user's own message | Steer with the user's message |
| `DecisionUnavailableException` | `whose calls need a decision of your app, and a run without a conversation has nowhere to keep one`, `which need a decision of your app, and a run without a conversation cannot ask for one` | A call needs a decision, and the run has no conversation | Run with a conversation id, or decide the calls with a rule or auto mode ([Approval rules](./tool-approval.md#approval-rules)) |
| `DecisionClosedException` | `has no open decision for the answers to` | The decision was answered, withdrawn or never asked | Load the open decisions again ([Approving or rejecting](./tool-approval.md#approving-or-rejecting)) |
| `ArgumentException` | `No answer to record`, `is answered twice in one call`, `answers questions, and the decision asks none`, `approves, and the decision is a question`, `and the decision is a tool call`, `and the decision is a plan`, `approves a plan into plan mode` | No answer, two answers to one decision, or an answer of the wrong kind | Answer each decision once, as it asks |
| `ArgumentException` | `answers for {count} questions`, `which the question '{header}' does not offer`, `options of the question '{header}', which takes one`, `leaves the question '{header}' unanswered` | An answer that doesn't fit its questions | Answer each question once, in order ([Asking the user](./tool-approval.md#asking-the-user)) |
| `ArgumentException` | `The input carries an approval request or answer of Microsoft.Extensions.AI` | Input with Microsoft.Extensions.AI's approval contents | Answer decisions by their ids with `AnswerAsync` |
| `ArgumentOutOfRangeException` | `An approved plan continues in the default or the auto mode.` | A plan approved into plan mode | Approve it into `AgentMode.Default` or `AgentMode.Auto` |
| `JsonException` | `is no kind of decision` | An answer's JSON names an unknown kind | Send the kind of the decision you answer ([Chat endpoints](./chat-endpoint.md)) |

### Tools and middleware

[Tools](./toolsets.md) and [Middleware and context](./middleware.md) cover these. A tool's own exception ends the run
once tool calls failed `MaxConsecutiveToolErrors` rounds in a row
([When a tool fails](./toolsets.md#when-a-tool-fails)).

| Exception | Message | Cause | Fix |
|---|---|---|---|
| `ToolException` | `requires the argument`, `does not fit its schema`, `did not answer in the JSON schema it was given` | The model sent bad arguments, or a typed sub-agent skipped its JSON, and reads the message | Nothing, unless it keeps failing |
| `JsonException` | `fits no single case of` | A union's argument fits several cases | Give the union a classifier with `[JsonUnion]` |
| `NotSupportedException` | `of the tool '{tool}' has no schema`, `The model's schema cannot hold` | A tool parameter or a typed run's `T` has a member System.Text.Json can't handle | Mark the member `[JsonIgnore]` ([Get a typed answer](./running-agents.md#structured-output)) |
| `JsonException` | `The answer is no JSON object holding a data property`, `The answer holds no data property` | A typed run's answer lacks its `data` property | Run again, or ask for a record ([Get a typed answer](./running-agents.md#structured-output)) |
| `InvalidOperationException` | `uses MCP servers, and no IMcpToolProvider is registered` | No MCP provider is registered | Call `WithMcpToolProvider<T>()` ([MCP servers](./toolsets.md#mcp-servers)) |
| `InvalidOperationException` | `which the agent '{agent}' already offers`, `and the name is reserved for`, `offers the tool '{tool}' twice, through` | A tool of an MCP server, a context provider or `WithTools` clashes with another or a reserved name | Rename one of them ([TSH035](#tsh035)) |
| `InvalidOperationException` | `A run middleware returned without calling next or setting the run's response`, `The run's response was set after next was called, or outside run middleware` | A run middleware neither called `next` nor answered, or set `run.Response` after the model answered | Call `next`, or set `run.Response` in its place ([Wrap every run](./middleware.md#wrap-every-run)) |
| `InvalidOperationException` | `does not belong to a run of an agent` | A tool middleware read `call.Run` outside a run | Read it only in a run's calls |

### Streams and the raw path

[Running agents](./running-agents.md) covers these.

| Exception | Message | Cause | Fix |
|---|---|---|---|
| `InvalidOperationException` | `A streaming run streams its updates once; start a new run instead.`, `A streaming run has its response once its updates are read to the end.` | A second loop over a stream, or `Response` read before its end | Start a new run, or read the updates to the end |
| `InvalidOperationException` | `A client taken out of the one CreateChatClientAsync created was called on its own`, `This chat client serves {model}, and the call's options were resolved for` | An inner client was called, or options resolved for another model | Call the client `CreateChatClientAsync` returned, with its own options ([Use the agent as an IChatClient](./running-agents.md#the-raw-path)) |
| `ArgumentException` | `The options were not resolved for the agent '{agent}'`, `This chat client continues the conversation '{id}' of the host it was created on` | Options your code made, or options naming another conversation | Use the options `ResolveOptionsAsync` returns |

## Related

- [Agents](./defining-agents.md)
- [Tools](./toolsets.md)
- [Dependency injection](./dependency-injection.md)
- [Native AOT](./native-aot.md)
