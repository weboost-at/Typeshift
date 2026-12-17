using System.ComponentModel;
using Microsoft.Extensions.AI;
using Typeshift.Tools.Performance.Toolsets;

namespace Typeshift.Tools.Performance.Plain;

// The order tools as an app declares them for Microsoft.Extensions.AI: the same static methods, with names and
// descriptions the app writes itself. The tool check compares them with the toolset's declarations
internal static class PlainTools
{
    private const string OrderIdDescription = "The id of the order.";

    public static IReadOnlyList<AITool> Orders { get; } =
    [
        AIFunctionFactory.Create(
            ([Description(OrderIdDescription)] string orderId) => OrderToolset.GetOrderStatus(orderId),
            name: "get_order_status",
            description: "Gets the status of an order."),
        AIFunctionFactory.Create(
            ([Description(OrderIdDescription)] string orderId) => OrderToolset.GetOrderTotal(orderId),
            name: "get_order_total",
            description: "Gets the total of an order."),
        AIFunctionFactory.Create(
            ([Description(OrderIdDescription)] string orderId) => OrderToolset.ListOrderItems(orderId),
            name: "list_order_items",
            description: "Lists the items of an order.")
    ];

    public static IReadOnlyList<AITool> Chain { get; } =
    [
        AIFunctionFactory.Create(
            ([Description(OrderIdDescription)] string orderId) => ChainToolset.GetOrder(orderId),
            name: "get_order",
            description: "Gets an order and names the next one to look up.")
    ];
}
