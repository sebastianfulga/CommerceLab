using Braintree;
using Braintree.Exceptions;
using CommerceLab.Application.Payments;
using CommerceLab.Infrastructure.Integrations.Braintree;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace CommerceLab.UnitTests;

public sealed class BraintreeTests
{
    private static readonly PaymentRequest Charge = new(
        Guid.NewGuid(), 67.50m, 5.00m, "nonce", "avery@example.com", "Avery", "Stone", TestData.Address);

    private readonly Mock<IBraintreeGateway> _gateway = new() { DefaultValue = DefaultValue.Mock };
    private readonly BraintreePaymentGateway _payments;

    public BraintreeTests() =>
        _payments = new BraintreePaymentGateway(_gateway.Object, NullLogger<BraintreePaymentGateway>.Instance);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Returns_the_client_token()
    {
        _gateway.Setup(g => g.ClientToken.GenerateAsync(null)).ReturnsAsync("token");

        Assert.Equal("token", await _payments.CreateClientTokenAsync(Token));
    }

    [Fact]
    public async Task A_successful_sale_returns_the_transaction()
    {
        var transaction = new Mock<Transaction>();
        transaction.Setup(t => t.Id).Returns("transaction-1");
        _gateway.Setup(g => g.Transaction.SaleAsync(It.IsAny<TransactionRequest>())).ReturnsAsync(Succeeded(transaction.Object));

        PaymentResult result = await _payments.ChargeAsync(Charge, Token);

        Assert.True(result.Succeeded);
        Assert.Equal("transaction-1", result.TransactionId);
        _gateway.Verify(g => g.Transaction.SaleAsync(It.Is<TransactionRequest>(request =>
            request.Amount == 67.50m && request.TaxAmount == 5.00m && request.PaymentMethodNonce == "nonce"
            && request.Options.SubmitForSettlement == true)));
    }

    [Fact]
    public async Task A_refused_sale_hides_the_reason_from_the_customer()
    {
        _gateway.Setup(g => g.Transaction.SaleAsync(It.IsAny<TransactionRequest>())).ReturnsAsync(Refused<Transaction>());

        PaymentResult result = await _payments.ChargeAsync(Charge, Token);

        Assert.False(result.Succeeded);
        Assert.DoesNotContain("internal detail", string.Concat(result.Errors), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Creates_a_customer_or_returns_null()
    {
        var customer = new Mock<Customer>();
        customer.Setup(c => c.Id).Returns("customer-1");
        _gateway.SetupSequence(g => g.Customer.CreateAsync(It.IsAny<CustomerRequest>()))
            .ReturnsAsync(Succeeded(customer.Object))
            .ReturnsAsync(Refused<Customer>());

        var request = new PaymentCustomer(null, "Avery", "Stone", "avery@example.com");
        Assert.Equal("customer-1", await _payments.CreateCustomerAsync(request, Token));
        Assert.Null(await _payments.CreateCustomerAsync(request, Token));
    }

    [Fact]
    public async Task An_unknown_customer_is_null()
    {
        _gateway.Setup(g => g.Customer.FindAsync("missing")).ThrowsAsync(new NotFoundException());

        Assert.Null(await _payments.FindCustomerAsync("missing", Token));
    }

    [Fact]
    public async Task Saves_a_payment_method_or_returns_null()
    {
        var method = new Mock<PaymentMethod>();
        method.Setup(m => m.Token).Returns("method-1");
        _gateway.SetupSequence(g => g.PaymentMethod.CreateAsync(It.IsAny<PaymentMethodRequest>()))
            .ReturnsAsync(Succeeded(method.Object))
            .ReturnsAsync(Refused<PaymentMethod>());

        Assert.Equal("method-1", await _payments.SavePaymentMethodAsync("customer-1", "nonce", Token));
        Assert.Null(await _payments.SavePaymentMethodAsync("customer-1", "nonce", Token));
    }

    [Fact]
    public void Only_a_genuine_webhook_is_accepted()
    {
        // The real gateway checks the signature offline, so no call leaves this machine.
        var gateway = new BraintreeGateway("sandbox", "merchant", "public", "private");
        var payments = new BraintreePaymentGateway(gateway, NullLogger<BraintreePaymentGateway>.Instance);
        Dictionary<string, string> sample = gateway.WebhookTesting.SampleNotification(WebhookKind.CHECK, "id");

        Assert.NotNull(payments.ParseWebhook(sample["bt_signature"], sample["bt_payload"]));
        Assert.Null(payments.ParseWebhook(sample["bt_signature"], sample["bt_payload"] + "tampered"));
        Assert.Null(payments.ParseWebhook("public|forged", sample["bt_payload"]));
        Assert.Null(payments.ParseWebhook("", ""));
    }

    private static Result<T> Succeeded<T>(T target)
        where T : class
    {
        var result = new Mock<Result<T>>();
        result.Setup(r => r.IsSuccess()).Returns(true);
        result.Setup(r => r.Target).Returns(target);
        return result.Object;
    }

    private static Result<T> Refused<T>()
        where T : class
    {
        var errors = new Mock<ValidationErrors>();
        errors.Setup(e => e.DeepAll()).Returns([new ValidationError("field", "81501", "internal detail")]);
        var result = new Mock<Result<T>>();
        result.Setup(r => r.IsSuccess()).Returns(false);
        result.Setup(r => r.Errors).Returns(errors.Object);
        return result.Object;
    }
}
