using System.ClientModel;
using System.Text.RegularExpressions;

namespace Typeshift.Tools.Performance.Guards;

// Every text the tool prints or writes about a failure passes here: the key's value when the tool knows it, and
// anything shaped like a credential or an auth header, whatever the SDK or the provider put into a message
internal static partial class Redaction
{
    private const int MessageLength = 300;
    private const string Hidden = "[redacted]";

    public static string Redact(string text, string? key = null)
    {
        var redacted = key is { Length: > 0 } ? text.Replace(key, Hidden, StringComparison.Ordinal) : text;
        redacted = Header().Replace(redacted, match => $"{match.Groups[1].Value} {Hidden}");

        return SecretKey().Replace(redacted, Hidden);
    }

    // The type, the HTTP status when the exception carries one, and the start of the message, redacted
    public static string Describe(Exception exception, string? key = null)
    {
        var message = Redact(exception.Message, key);
        if (message.Length > MessageLength) message = message[..MessageLength] + "...";

        return Status(exception) is { } status
            ? $"{exception.GetType().Name} ({status}): {message}"
            : $"{exception.GetType().Name}: {message}";
    }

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
