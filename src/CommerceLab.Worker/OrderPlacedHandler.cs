using CommerceLab.Application.Checkout;
using CommerceLab.Application.Messaging;
using CommerceLab.Domain;

namespace CommerceLab.Worker;

/// <summary>Where fulfilment starts: warehouse, invoice, email. This sample only writes a log line.</summary>
public sealed class OrderPlacedHandler(IServiceScopeFactory scopes, ILogger<OrderPlacedHandler> logger)
{
    public async Task HandleAsync(string message, CancellationToken cancellationToken)
    {
        OrderPlaced placed = OrderPlaced.FromJson(message);

        await using AsyncServiceScope scope = scopes.CreateAsyncScope();
        var orders = scope.ServiceProvider.GetRequiredService<IOrderRepository>();
        Order order = await orders.FindAsync(placed.OrderId, cancellationToken)
            ?? throw new InvalidOperationException($"The order {placed.OrderId} does not exist.");

        logger.LogInformation("Order {OrderId} with {LineCount} lines is ready for fulfilment", order.Id, order.Lines.Count);
    }
}
