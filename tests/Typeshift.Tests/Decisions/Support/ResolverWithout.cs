using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Typeshift.Tests.Decisions.Support;

// A resolver that knows every type its inner one knows but T, as one where reflection is off knows nothing it was
// not generated for
public sealed class ResolverWithout<T>(IJsonTypeInfoResolver inner) : IJsonTypeInfoResolver
{
    public JsonTypeInfo? GetTypeInfo(Type type, JsonSerializerOptions options) =>
        type == typeof(T) ? null : inner.GetTypeInfo(type, options);
}
