using Braintree;
using Braintree.Exceptions;
using CommerceLab.Application.Payments;
using Microsoft.Extensions.Logging;

namespace CommerceLab.Infrastructure.Integrations.Braintree;

public sealed class BraintreePaymentGateway(IBraintreeGateway gateway, ILogger<BraintreePaymentGateway> logger) : IPaymentGateway
{
    public Task<string> CreateClientTokenAsync(CancellationToken cancellationToken) =>
        gateway.ClientToken.GenerateAsync(null).WaitAsync(cancellationToken);

    public async Task<PaymentResult> ChargeAsync(PaymentRequest request, CancellationToken cancellationToken)
    {
        Result<Transaction> result = await gateway.Transaction.SaleAsync(new TransactionRequest
        {
            Amount = request.Amount,
            TaxAmount = request.TaxAmount,
            OrderId = request.OrderId.ToString("N"),
            PaymentMethodNonce = request.Nonce,
            Customer = new CustomerRequest
            {
                FirstName = request.FirstName,
                LastName = request.LastName,
                Email = request.Email,
            },
            ShippingAddress = new AddressRequest
            {
                FirstName = request.FirstName,
                LastName = request.LastName,
                StreetAddress = request.ShippingAddress.Line1,
                ExtendedAddress = request.ShippingAddress.Line2,
                Locality = request.ShippingAddress.City,
                Region = request.ShippingAddress.State,
                PostalCode = request.ShippingAddress.PostalCode,
                CountryCodeAlpha2 = request.ShippingAddress.CountryCode,
            },
            Options = new TransactionOptionsRequest { SubmitForSettlement = true },
        });

        if (result.IsSuccess())
        {
            return PaymentResult.Success(result.Target.Id);
        }

        LogRefusal("charge", result.Errors);
        return PaymentResult.Declined("The payment was declined. Try another payment method.");
    }

    public async Task<string?> CreateCustomerAsync(PaymentCustomer customer, CancellationToken cancellationToken)
    {
        Result<Customer> result = await gateway.Customer.CreateAsync(new CustomerRequest
        {
            FirstName = customer.FirstName,
            LastName = customer.LastName,
            Email = customer.Email,
        });

        return ReadTarget("create customer", result)?.Id;
    }

    public async Task<PaymentCustomer?> FindCustomerAsync(string customerId, CancellationToken cancellationToken)
    {
        try
        {
            Customer customer = await gateway.Customer.FindAsync(customerId).WaitAsync(cancellationToken);
            return new PaymentCustomer(customer.Id, customer.FirstName, customer.LastName, customer.Email);
        }
        catch (NotFoundException)
        {
            return null;
        }
    }

    public async Task<string?> SavePaymentMethodAsync(string customerId, string nonce, CancellationToken cancellationToken)
    {
        Result<PaymentMethod> result = await gateway.PaymentMethod.CreateAsync(new PaymentMethodRequest
        {
            CustomerId = customerId,
            PaymentMethodNonce = nonce,
            Options = new PaymentMethodOptionsRequest { FailOnDuplicatePaymentMethod = true },
        });

        return ReadTarget("save payment method", result)?.Token;
    }

    public PaymentNotification? ParseWebhook(string signature, string payload)
    {
        try
        {
            WebhookNotification notification = gateway.WebhookNotification.Parse(signature, payload);
            return new PaymentNotification(
                notification.Kind.ToString(),
                notification.Timestamp is { } timestamp
                    ? new DateTimeOffset(DateTime.SpecifyKind(timestamp, DateTimeKind.Utc))
                    : null);
        }
        catch (Exception exception) when (exception is InvalidSignatureException or FormatException)
        {
            logger.LogWarning("Rejected a payment webhook with an invalid signature");
            return null;
        }
    }

    private T? ReadTarget<T>(string operation, Result<T> result)
        where T : class
    {
        if (result.IsSuccess())
        {
            return result.Target;
        }

        LogRefusal(operation, result.Errors);
        return null;
    }

    private void LogRefusal(string operation, ValidationErrors? errors) => logger.LogWarning(
        "Braintree refused to {Operation}. Codes: {Codes}",
        operation,
        string.Join(", ", errors?.DeepAll().Select(error => error.Code.ToString()) ?? []));
}
