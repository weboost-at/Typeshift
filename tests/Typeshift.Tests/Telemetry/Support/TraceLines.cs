using System.Text.RegularExpressions;

namespace Typeshift.Tests.Telemetry.Support;

// What a console trace wrote, line by line, as a reader of the console sees it
public sealed partial class TraceLines : StringWriter
{
    public IReadOnlyList<string> Lines => ToString().Split(NewLine, StringSplitOptions.RemoveEmptyEntries);

    // Each line without its run's tag and indent: the agent and the step
    public IReadOnlyList<string> Steps => [.. Lines.Select(line => Line().Match(line).Groups["step"].Value)];

    public static string TagOf(string line) => Line().Match(line).Groups["tag"].Value;

    public static bool IsWhole(string line) => Line().IsMatch(line);

    [GeneratedRegex(@"^\[typeshift (?<tag>[0-9a-f]{6})\] (?:  )*[a-z_]+: (?<step>.+)$")]
    private static partial Regex Line();
}
