using CommerceLab.Domain;

namespace CommerceLab.Application.Payments;

public interface IPaymentGateway
{
    /// <summary>Token that lets the browser SDK turn card details into a nonce.</summary>
    Task<string> CreateClientTokenAsync(CancellationToken cancellationToken);

    Task<PaymentResult> ChargeAsync(PaymentRequest request, CancellationToken cancellationToken);

    /// <returns>The provider's customer id, or null when the provider refused.</returns>
    Task<string?> CreateCustomerAsync(PaymentCustomer customer, CancellationToken cancellationToken);

    Task<PaymentCustomer?> FindCustomerAsync(string customerId, CancellationToken cancellationToken);

    /// <summary>Stores the payment method behind a nonce for later use.</summary>
    /// <returns>A reusable token, or null when the provider refused.</returns>
    Task<string?> SavePaymentMethodAsync(string customerId, string nonce, CancellationToken cancellationToken);

    /// <summary>Checks the signature and reads the notification.</summary>
    /// <returns>Null when the signature or the payload is not genuine.</returns>
    PaymentNotification? ParseWebhook(string signature, string payload);
}

public sealed record PaymentRequest(
    Guid OrderId,
    decimal Amount,
    decimal TaxAmount,
    string Nonce,
    string Email,
    string FirstName,
    string LastName,
    Address ShippingAddress);

public sealed record PaymentResult(bool Succeeded, string? TransactionId, IReadOnlyList<string> Errors)
{
    public static PaymentResult Success(string transactionId) => new(true, transactionId, []);

    public static PaymentResult Declined(params IReadOnlyList<string> errors) => new(false, null, errors);
}

public sealed record PaymentCustomer(string? Id, string FirstName, string LastName, string Email);

public sealed record PaymentNotification(string Kind, DateTimeOffset? Timestamp);
