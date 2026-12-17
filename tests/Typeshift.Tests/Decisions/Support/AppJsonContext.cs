using System.Text.Json.Serialization;

namespace Typeshift.Tests.Decisions.Support;

// An app's own context, generated for its types only, as an app published with Native AOT puts in its options
[JsonSerializable(typeof(string))]
public sealed partial class AppJsonContext : JsonSerializerContext;
