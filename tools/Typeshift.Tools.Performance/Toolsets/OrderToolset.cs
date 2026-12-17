namespace Typeshift.Tools.Performance.Toolsets;

// Three tools of one string parameter each, the toolset every tool scenario offers
internal partial class OrderToolset : Toolset
{
    public OrderToolset()
    {
        WithDisplayName("Orders");

        AddTool(GetOrderStatus)
            .ReadOnly();

        AddTool(GetOrderTotal)
            .ReadOnly();

        AddTool(ListOrderItems)
            .ReadOnly();
    }

    /// <summary>
    /// Gets the status of an order.
    /// </summary>
    /// <param name="orderId">The id of the order.</param>
    public static string GetOrderStatus(string orderId) => $"Order {orderId} has shipped.";

    /// <summary>
    /// Gets the total of an order.
    /// </summary>
    /// <param name="orderId">The id of the order.</param>
    public static string GetOrderTotal(string orderId) => $"Order {orderId} totals 42.00.";

    /// <summary>
    /// Lists the items of an order.
    /// </summary>
    /// <param name="orderId">The id of the order.</param>
    public static string ListOrderItems(string orderId) => $"Order {orderId} holds two items.";
}
