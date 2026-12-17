using System.Globalization;

namespace Typeshift.Tools.Performance.Toolsets;

// One tool whose result names the next order to look up until the eighth, so that a model makes eight rounds one
// after the other, as a live tool run of eight rounds needs
internal partial class ChainToolset : Toolset
{
    public const string First = "A-1001";
    public const int Rounds = 8;

    public ChainToolset()
    {
        WithDisplayName("Order chain");

        AddTool(GetOrder)
            .ReadOnly();
    }

    /// <summary>
    /// Gets an order and names the next one to look up.
    /// </summary>
    /// <param name="orderId">The id of the order.</param>
    public static string GetOrder(string orderId) =>
        Number(orderId) is { } number && number < Number(First)!.Value + Rounds - 1
            ? $"Order {orderId} has shipped. Look up A-{(number + 1).ToString(CultureInfo.InvariantCulture)} next."
            : $"Order {orderId} has shipped. Nothing is left to look up.";

    private static int? Number(string orderId) =>
        orderId.StartsWith("A-", StringComparison.Ordinal)
        && int.TryParse(orderId.AsSpan(2), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            ? number
            : null;
}
