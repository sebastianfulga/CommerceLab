using CommerceLab.Application;
using CommerceLab.Application.Carts;
using CommerceLab.Application.Catalog;
using CommerceLab.Application.Checkout;
using CommerceLab.Application.Messaging;
using CommerceLab.Application.Payments;
using CommerceLab.Application.Search;
using CommerceLab.Domain;
using CommerceLab.Infrastructure;
using CommerceLab.Infrastructure.Integrations.Local;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace CommerceLab.UnitTests;

public sealed class CheckoutTests
{
    private readonly FakeCatalogRepository _repository = new();
    private readonly FakeOrderRepository _orders = new();
    private readonly LocalMessageBus _bus = new(TimeProvider.System, NullLogger<LocalMessageBus>.Instance);
    private readonly Mock<IPaymentGateway> _payments = new();
    private readonly DistributedCartStore _store =
        new(new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions())));

    public CheckoutTests() => _payments
        .Setup(gateway => gateway.ChargeAsync(It.IsAny<PaymentRequest>(), It.IsAny<CancellationToken>()))
        .ReturnsAsync(PaymentResult.Success("transaction-1"));

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_paid_order_is_saved_counted_and_announced()
    {
        Guid cartId = await SaveCartAsync(new CartItem(1, 2), new CartItem(2, 1));

        CheckoutResult result = await PlaceOrderAsync(cartId);

        Assert.Equal(CheckoutOutcome.Placed, result.Outcome);
        Assert.Equal((62.50m, 5.00m, 67.50m), (result.Order!.Subtotal, result.Order.Tax, result.Order.Total));
        Assert.Equal(OrderStatus.Paid, result.Order.Status);
        Assert.Equal("transaction-1", result.Order.PaymentTransactionId);
        Assert.Equal([new ProductSale(1, 2), new ProductSale(2, 1)], _repository.Sales);
        Assert.Null(await _store.FindAsync(cartId, Token));

        string message = Assert.Single(await _bus.PeekAsync(QueueNames.Orders, 10, Token));
        Assert.Equal(result.Order.Id, OrderPlaced.FromJson(message).OrderId);
        Assert.DoesNotContain("example.com", message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_charged_amount_comes_from_the_order()
    {
        CheckoutResult result = await PlaceOrderAsync(await SaveCartAsync(new CartItem(3, 1)));

        _payments.Verify(gateway => gateway.ChargeAsync(
            It.Is<PaymentRequest>(request => request.Amount == 58.32m && request.TaxAmount == 4.32m && request.OrderId == result.Order!.Id),
            It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task Tax_is_rounded_to_cents()
    {
        // 18.50 * 0.0875 = 1.61875
        CheckoutResult result = await PlaceOrderAsync(await SaveCartAsync(new CartItem(2, 1)), taxRate: 0.0875m);

        Assert.Equal(1.62m, result.Order!.Tax);
    }

    [Fact]
    public async Task An_empty_or_unknown_cart_is_never_charged()
    {
        Assert.Equal(CheckoutOutcome.EmptyCart, (await PlaceOrderAsync(await SaveCartAsync())).Outcome);
        Assert.Equal(CheckoutOutcome.EmptyCart, (await PlaceOrderAsync(Guid.NewGuid())).Outcome);
        AssertNeverCharged();
    }

    [Fact]
    public async Task An_invalid_address_is_never_charged()
    {
        CheckoutResult result = await PlaceOrderAsync(
            await SaveCartAsync(new CartItem(1, 1)), TestData.Address with { PostalCode = "ABC" });

        Assert.Equal(CheckoutOutcome.InvalidAddress, result.Outcome);
        Assert.NotEmpty(result.Messages!);
        AssertNeverCharged();
    }

    [Fact]
    public async Task A_cart_is_charged_only_once()
    {
        Guid cartId = await SaveCartAsync(new CartItem(1, 1));
        await PlaceOrderAsync(cartId);
        await _store.SaveAsync(new Cart(cartId, [new CartItem(1, 1)]), Token);

        Assert.Equal(CheckoutOutcome.AlreadySubmitted, (await PlaceOrderAsync(cartId)).Outcome);
        _payments.Verify(
            gateway => gateway.ChargeAsync(It.IsAny<PaymentRequest>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task A_declined_payment_keeps_the_cart_for_another_try()
    {
        Guid cartId = await SaveCartAsync(new CartItem(1, 1));
        _payments
            .SetupSequence(gateway => gateway.ChargeAsync(It.IsAny<PaymentRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(PaymentResult.Declined("Declined"))
            .ReturnsAsync(PaymentResult.Success("transaction-2"));

        Assert.Equal(CheckoutOutcome.PaymentDeclined, (await PlaceOrderAsync(cartId)).Outcome);
        Assert.Empty(_repository.Sales);
        Assert.Equal(CheckoutOutcome.Placed, (await PlaceOrderAsync(cartId)).Outcome);
    }

    [Fact]
    public async Task An_unanswered_charge_blocks_a_second_one()
    {
        Guid cartId = await SaveCartAsync(new CartItem(1, 1));
        _payments
            .Setup(gateway => gateway.ChargeAsync(It.IsAny<PaymentRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TimeoutException());

        Assert.Equal(CheckoutOutcome.PaymentUnconfirmed, (await PlaceOrderAsync(cartId)).Outcome);
        Assert.Equal(CheckoutOutcome.AlreadySubmitted, (await PlaceOrderAsync(cartId)).Outcome);
    }

    [Fact]
    public async Task A_failing_message_bus_does_not_fail_a_paid_order()
    {
        var bus = new Mock<IMessageBus>();
        bus.Setup(b => b.SendAsync(
                It.IsAny<string>(), It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>(), It.IsAny<DateTimeOffset?>()))
            .ThrowsAsync(new InvalidOperationException());

        CheckoutResult result = await PlaceOrderAsync(await SaveCartAsync(new CartItem(1, 1)), bus: bus.Object);

        Assert.Equal(CheckoutOutcome.Placed, result.Outcome);
    }

    private void AssertNeverCharged() => _payments.Verify(
        gateway => gateway.ChargeAsync(It.IsAny<PaymentRequest>(), It.IsAny<CancellationToken>()), Times.Never);

    private async Task<Guid> SaveCartAsync(params CartItem[] items)
    {
        var cart = new Cart(Guid.NewGuid(), items);
        await _store.SaveAsync(cart, Token);
        return cart.Id;
    }

    private Task<CheckoutResult> PlaceOrderAsync(
        Guid cartId, Address? address = null, IMessageBus? bus = null, decimal taxRate = 0.08m)
    {
        var mapping = ServiceCollectionExtensions.CreateMappingConfiguration();
        IProductSearch search = new LocalProductSearch(_repository, mapping);
        var catalog = new CatalogService(
            _repository, search, new LocalCustomerSearch(_repository, mapping), TestData.CreateCache(), mapping);
        var checkout = new CheckoutService(
            _store, new CartService(_store, catalog), new AddressVerifier(new LocalAddressValidator(), TestData.CreateCache()),
            _payments.Object, _orders, _repository, search, bus ?? _bus, Options.Create(new CheckoutOptions { TaxRate = taxRate }),
            TimeProvider.System, NullLogger<CheckoutService>.Instance);

        return checkout.PlaceOrderAsync(
            cartId,
            new CheckoutRequest("avery@example.com", "Avery", "Stone", address ?? TestData.Address, "nonce"),
            Token);
    }

    private sealed class FakeOrderRepository : IOrderRepository
    {
        private readonly List<Order> _orders = [];

        public Task<bool> TryAddAsync(Order order, CancellationToken cancellationToken)
        {
            if (_orders.Any(other => other.CartId == order.CartId && other.Status != OrderStatus.PaymentFailed))
            {
                return Task.FromResult(false);
            }

            _orders.Add(order);
            return Task.FromResult(true);
        }

        public Task UpdateAsync(Order order, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<Order?> FindAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(_orders.Find(order => order.Id == id));
    }
}
