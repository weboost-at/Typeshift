using System.ClientModel;
using System.Globalization;
using System.Text.RegularExpressions;
using Typeshift.Tools.Performance.Configuration;

namespace Typeshift.Tools.Performance.Guards;

// Every text the tool prints or writes about a failure passes here: the key's value and the endpoint's host when the
// tool knows them, and anything shaped like a credential or an auth header, whatever the SDK or the provider put into
// a message. A socket or DNS error names the host it tried, as (host:443), on the exception and on its inner ones
internal static partial class Redaction
{
    private const int MessageLength = 300;
    private const int Depth = 3;
    private const string Hidden = "[redacted]";
    private const string HiddenEndpoint = "[endpoint]";

    public static string Redact(string text, LiveTarget? target = null)
    {
        var redacted = target?.ApiKey is { Length: > 0 } key
            ? text.Replace(key, Hidden, StringComparison.Ordinal)
            : text;
        redacted = target is null ? redacted : Spellings(target.Endpoint).Aggregate(redacted, HideEndpoint);
        redacted = Header().Replace(redacted, match => $"{match.Groups[1].Value} {Hidden}");

        return SecretKey().Replace(redacted, Hidden);
    }

    // The type, the HTTP status when the exception carries one, and the start of the message, redacted, for the
    // exception and up to two of its inner ones
    public static string Describe(Exception exception, LiveTarget? target = null) =>
        string.Join(" <- ", Chain(exception).Take(Depth).Select(each => DescribeOne(each, target)));

    private static string DescribeOne(Exception exception, LiveTarget? target)
    {
        var message = Redact(exception.Message, target);
        if (message.Length > MessageLength) message = message[..MessageLength] + "...";

        return Status(exception) is { } status
            ? $"{exception.GetType().Name} ({status}): {message}"
            : $"{exception.GetType().Name}: {message}";
    }

    private static IEnumerable<Exception> Chain(Exception exception)
    {
        for (var each = exception; each is not null; each = each.InnerException)
            yield return each;
    }

    // The authority with its port, which a socket error spells out even when it is the default, before the host alone
    private static string[] Spellings(Uri endpoint) =>
    [
        $"{endpoint.IdnHost}:{endpoint.Port.ToString(CultureInfo.InvariantCulture)}",
        $"{endpoint.Host}:{endpoint.Port.ToString(CultureInfo.InvariantCulture)}",
        endpoint.Authority,
        endpoint.IdnHost,
        endpoint.Host
    ];

    private static string HideEndpoint(string text, string spelling) =>
        text.Replace(spelling, HiddenEndpoint, StringComparison.OrdinalIgnoreCase);

    private static int? Status(Exception exception) =>
        exception switch
        {
            ClientResultException { Status: > 0 } result => result.Status,
            HttpRequestException { StatusCode: { } code } => (int)code,
            _ => null
        };

    [GeneratedRegex(@"(?i)(bearer|x-api-key|api-key)\s*[:=]?\s*\S+")]
    private static partial Regex Header();

    [GeneratedRegex("sk-[A-Za-z0-9_-]{8,}")]
    private static partial Regex SecretKey();
}
