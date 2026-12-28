using CommerceLab.Application.Carts;
using CommerceLab.Application.Catalog;
using CommerceLab.Application.Messaging;
using CommerceLab.Application.Payments;
using CommerceLab.Application.Search;
using CommerceLab.Domain;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CommerceLab.Application.Checkout;

public sealed record CheckoutRequest(
    string Email, string FirstName, string LastName, Address ShippingAddress, string PaymentNonce);

public enum CheckoutOutcome
{
    Placed,
    EmptyCart,
    InvalidAddress,
    PaymentDeclined,

    /// <summary>The provider did not answer. The customer may have been charged, so the order stays open.</summary>
    PaymentUnconfirmed,
    AlreadySubmitted,
}

public sealed record CheckoutResult(CheckoutOutcome Outcome, Order? Order = null, IReadOnlyList<string>? Messages = null);

public sealed class CheckoutService(
    ICartStore carts,
    CartService cartService,
    AddressVerifier addressVerifier,
    IPaymentGateway payments,
    IOrderRepository orders,
    ICatalogRepository catalog,
    IProductSearch productSearch,
    IMessageBus messageBus,
    IOptions<CheckoutOptions> options,
    TimeProvider timeProvider,
    ILogger<CheckoutService> logger)
{
    public async Task<CheckoutResult> PlaceOrderAsync(Guid cartId, CheckoutRequest request, CancellationToken cancellationToken)
    {
        if (await carts.FindAsync(cartId, cancellationToken) is not { IsEmpty: false } cart)
        {
            return new CheckoutResult(CheckoutOutcome.EmptyCart);
        }

        CartDto priced = await cartService.PriceAsync(cart, cancellationToken);
        if (priced.Lines.Count == 0)
        {
            return new CheckoutResult(CheckoutOutcome.EmptyCart);
        }

        AddressValidationResult address = await addressVerifier.VerifyAsync(request.ShippingAddress, cancellationToken);
        if (!address.IsValid)
        {
            return new CheckoutResult(CheckoutOutcome.InvalidAddress, Messages: address.Messages);
        }

        Order order = CreateOrder(cartId, request, priced);

        // Saving first reserves the cart: a second submit of the same cart stops here, before it is charged.
        if (!await orders.TryAddAsync(order, cancellationToken))
        {
            return new CheckoutResult(CheckoutOutcome.AlreadySubmitted);
        }

        PaymentResult payment;
        try
        {
            payment = await payments.ChargeAsync(
                new PaymentRequest(
                    order.Id, order.Total, order.Tax, request.PaymentNonce,
                    order.Email, order.FirstName, order.LastName, order.ShippingAddress),
                CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "The charge for order {OrderId} was not confirmed", order.Id);
            return new CheckoutResult(CheckoutOutcome.PaymentUnconfirmed, order);
        }

        if (!payment.Succeeded)
        {
            order.MarkPaymentFailed();
            await orders.UpdateAsync(order, CancellationToken.None);
            return new CheckoutResult(CheckoutOutcome.PaymentDeclined, Messages: payment.Errors);
        }

        // From here on the customer has paid, so a disconnecting client must not cancel the rest.
        order.MarkPaid(payment.TransactionId!);
        await orders.UpdateAsync(order, CancellationToken.None);
        await FollowUpAsync(order);
        return new CheckoutResult(CheckoutOutcome.Placed, order);
    }

    private Order CreateOrder(Guid cartId, CheckoutRequest request, CartDto cart)
    {
        decimal tax = decimal.Round(cart.Subtotal * options.Value.TaxRate, 2, MidpointRounding.AwayFromZero);
        return new Order
        {
            Id = Guid.NewGuid(),
            CartId = cartId,
            Email = request.Email.Trim(),
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            ShippingAddress = request.ShippingAddress.Normalize(),
            Lines =
            [
                .. cart.Lines.Select(line => new OrderLine
                {
                    ProductId = line.ProductId,
                    ProductName = $"{line.Name}, {line.Color}",
                    UnitPrice = line.UnitPrice,
                    Quantity = line.Quantity,
                }),
            ],
            Subtotal = cart.Subtotal,
            Tax = tax,
            Total = cart.Subtotal + tax,
            CreatedAt = timeProvider.GetUtcNow(),
        };
    }

    /// <summary>Steps that must not fail an order that is already paid.</summary>
    private async Task FollowUpAsync(Order order)
    {
        ProductSale[] sales = [.. order.Lines.Select(line => new ProductSale(line.ProductId, line.Quantity))];

        await TryAsync("empty the cart", () => carts.RemoveAsync(order.CartId, CancellationToken.None));
        await TryAsync("record the sales", () => catalog.RecordSalesAsync(sales, CancellationToken.None));
        await TryAsync("update the search ranking", () => productSearch.RecordSalesAsync(sales, CancellationToken.None));
        await TryAsync("announce the order", () => messageBus.SendAsync(
            QueueNames.Orders, [new OrderPlaced(order.Id, order.Total, order.CreatedAt).ToJson()], CancellationToken.None));

        async Task TryAsync(string step, Func<Task> action)
        {
            try
            {
                await action();
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Order {OrderId} is paid, but could not {Step}", order.Id, step);
            }
        }
    }
}
