namespace Typeshift.Tools.Performance.Toolsets;

// One tool that asks first, for the smoke's approval check
internal partial class RefundToolset : Toolset
{
    public RefundToolset()
    {
        WithDisplayName("Refunds");

        AddTool(RefundOrder)
            .RequiresApproval();
    }

    /// <summary>
    /// Refunds an order.
    /// </summary>
    /// <param name="orderId">The id of the order.</param>
    public static string RefundOrder(string orderId) => $"Order {orderId} is refunded.";
}
