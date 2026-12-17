using System.Text;

namespace Typeshift.Tools.Performance.Checks;

// C# source without its comments, the text of its strings and its characters, for the identifiers it names. The holes
// of an interpolated string are code and stay, in regular, verbatim and raw strings alike. The tool has no Roslyn, so
// this reads the few shapes of literal the language has by hand
internal static class CodeText
{
    public static string Of(string source)
    {
        var code = new StringBuilder(source.Length);
        var index = 0;
        Code(source, ref index, code, hole: false);
        return code.ToString();
    }

    // Copies code up to the end, or in a hole up to the brace that closes it, which it leaves unread
    private static void Code(string source, ref int index, StringBuilder code, bool hole)
    {
        var depth = 0;
        while (index < source.Length)
        {
            var c = source[index];
            if (c == '/' && At(source, index + 1, '/'))
                index = End(source, index, "\n");
            else if (c == '/' && At(source, index + 1, '*'))
                index = End(source, index + 2, "*/");
            else if (c == '\'')
                index = Character(source, index);
            else if (StringStart(source, index) is { } start)
                index = String(source, start, code);
            else
            {
                if (c == '{') depth++;
                if (c == '}' && hole && depth-- == 0) return;
                code.Append(c);
                index++;
                continue;
            }

            code.Append(' ');
        }
    }

    // The literal a quote at the index, or a $ or @ before it, starts: how many $, whether it is verbatim, how many
    // quotes open it (three or more for a raw string) and where its text begins
    private static (int Dollars, bool Verbatim, int Quotes, int Text)? StringStart(string source, int index)
    {
        var at = index;
        var dollars = 0;
        var verbatim = false;
        while (at < source.Length && (source[at] == '$' || source[at] == '@'))
        {
            if (source[at] == '$') dollars++;
            else verbatim = true;
            at++;
        }

        if (!At(source, at, '"')) return null;

        var quotes = 0;
        while (At(source, at + quotes, '"')) quotes++;

        // Two quotes alone are an empty string, not the start of a raw one, and a verbatim string opens with one
        return quotes is 1 or 2 || verbatim ? (dollars, verbatim, 1, at + 1) : (dollars, verbatim, quotes, at + quotes);
    }

    private static int String(
        string source,
        (int Dollars, bool Verbatim, int Quotes, int Text) start,
        StringBuilder code)
    {
        var (dollars, verbatim, quotes, index) = start;
        var raw = quotes >= 3;
        var closing = new string('"', quotes);
        var opening = new string('{', Math.Max(dollars, 1));

        while (index < source.Length)
        {
            if (!raw && !verbatim && source[index] == '\\')
                index += 2;
            else if (!raw && verbatim && source[index] == '"' && At(source, index + 1, '"'))
                index += 2;
            else if (string.CompareOrdinal(source, index, closing, 0, quotes) == 0)
                return index + quotes;
            else if (dollars > 0 && !raw && source[index] == '{' && At(source, index + 1, '{'))
                index += 2;
            else if (dollars > 0 && string.CompareOrdinal(source, index, opening, 0, opening.Length) == 0)
            {
                // A raw string's run of braces longer than its dollars opens the hole with its last ones
                while (At(source, index + opening.Length, '{')) index++;
                index += opening.Length;
                code.Append(' ');
                Code(source, ref index, code, hole: true);
                index += raw ? dollars : 1;
            }
            else
                index++;
        }

        return index;
    }

    private static int Character(string source, int index)
    {
        index++;
        while (index < source.Length && source[index] != '\'')
            index += source[index] == '\\' ? 2 : 1;

        return index + 1;
    }

    private static int End(string source, int index, string end)
    {
        var found = source.IndexOf(end, index, StringComparison.Ordinal);
        return found < 0 ? source.Length : found + end.Length;
    }

    private static bool At(string source, int index, char c) => index < source.Length && source[index] == c;
}
