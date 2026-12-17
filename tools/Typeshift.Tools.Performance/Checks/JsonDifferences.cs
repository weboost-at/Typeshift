using System.Text.Json;

namespace Typeshift.Tools.Performance.Checks;

// The paths at which two JSON documents differ, each with the value on either side or "absent" where a side has none.
// A path names an array's items by their index, so that a list of allowed paths can name the one message it means
internal static class JsonDifferences
{
    public static IReadOnlyList<JsonDifference> Of(JsonElement a, JsonElement b)
    {
        var found = new List<JsonDifference>();
        Walk("$", a, b, found);

        return found;
    }

    private static void Walk(string path, JsonElement? a, JsonElement? b, List<JsonDifference> found)
    {
        if (a is { } left && b is { } right && left.ValueKind == right.ValueKind)
        {
            switch (left.ValueKind)
            {
                case JsonValueKind.Object:
                    var names = left.EnumerateObject().Select(property => property.Name)
                        .Concat(right.EnumerateObject().Select(property => property.Name))
                        .Distinct(StringComparer.Ordinal);
                    foreach (var name in names)
                        Walk($"{path}.{name}", Property(left, name), Property(right, name), found);
                    return;

                case JsonValueKind.Array:
                    var count = Math.Max(left.GetArrayLength(), right.GetArrayLength());
                    for (var index = 0; index < count; index++)
                        Walk($"{path}[{index}]", Item(left, index), Item(right, index), found);
                    return;

                default:
                    if (left.GetRawText() == right.GetRawText()) return;
                    break;
            }
        }

        found.Add(new JsonDifference(path, Text(a), Text(b)));
    }

    private static JsonElement? Property(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) ? value : null;

    private static JsonElement? Item(JsonElement element, int index) =>
        index < element.GetArrayLength() ? element[index] : null;

    private static string Text(JsonElement? element) => element?.GetRawText() ?? "absent";
}

internal sealed record JsonDifference(string Path, string A, string B);

// Where a difference was found: the comparison it belongs to, the agent that ran, and the role of the message it is in
internal sealed record DifferenceSite(string Shape, string Agent, string? Role);
