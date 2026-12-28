using System.Collections.Concurrent;
using CommerceLab.Application.Payments;

namespace CommerceLab.Infrastructure.Integrations.Local;

/// <summary>
/// Pretends to charge. It understands the same test values as the Braintree sandbox, so switching to the sandbox
/// needs no change in the user interface.
/// </summary>
public sealed class LocalPaymentGateway : IPaymentGateway
{
    public const string ValidNonce = "fake-valid-nonce";

    private readonly ConcurrentDictionary<string, PaymentCustomer> _customers = new();

    public Task<string> CreateClientTokenAsync(CancellationToken cancellationToken) =>
        Task.FromResult("local-client-token");

    public Task<PaymentResult> ChargeAsync(PaymentRequest request, CancellationToken cancellationToken) =>
        Task.FromResult(request.Nonce == ValidNonce
            ? PaymentResult.Success("local-" + Guid.NewGuid().ToString("N"))
            : PaymentResult.Declined("The payment was declined. Try another payment method."));

    public Task<string?> CreateCustomerAsync(PaymentCustomer customer, CancellationToken cancellationToken)
    {
        string id = Guid.NewGuid().ToString("N");
        _customers[id] = customer with { Id = id };
        return Task.FromResult<string?>(id);
    }

    public Task<PaymentCustomer?> FindCustomerAsync(string customerId, CancellationToken cancellationToken) =>
        Task.FromResult(_customers.GetValueOrDefault(customerId));

    public Task<string?> SavePaymentMethodAsync(string customerId, string nonce, CancellationToken cancellationToken) =>
        Task.FromResult(_customers.ContainsKey(customerId) && nonce == ValidNonce ? "local-" + Guid.NewGuid().ToString("N") : null);

    // There is no provider that could have signed a notification.
    public PaymentNotification? ParseWebhook(string signature, string payload) => null;
}
