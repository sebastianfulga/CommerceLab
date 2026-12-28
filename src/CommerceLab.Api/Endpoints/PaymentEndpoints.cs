using System.ComponentModel.DataAnnotations;
using CommerceLab.Application.Payments;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace CommerceLab.Api.Endpoints;

public sealed record ClientTokenResponse(string ClientToken);

public sealed record PaymentCustomerRequest(
    [Required, StringLength(100)] string FirstName,
    [Required, StringLength(100)] string LastName,
    [Required, EmailAddress, StringLength(254)] string Email);

public sealed record PaymentMethodRequest([Required, StringLength(200)] string Nonce);

internal static class PaymentEndpoints
{
    public static void MapPaymentEndpoints(this RouteGroupBuilder api)
    {
        RouteGroupBuilder payments = api.MapGroup("/payments").WithTags("Payments");
        payments.MapPost("/client-token", CreateClientTokenAsync)
            .WithSummary("Token for the payment form in the browser").AllowAnonymous();
        payments.MapPost("/customers", CreateCustomerAsync).WithSummary("Create a customer at the payment provider");
        payments.MapGet("/customers/{customerId}", FindCustomerAsync).WithSummary("Get a customer from the payment provider");
        payments.MapPost("/customers/{customerId}/payment-methods", SavePaymentMethodAsync)
            .WithSummary("Store a payment method for later use");

        // Anonymous, because the provider calls it. The signature proves where it comes from.
        payments.MapPost("/webhook", ReceiveWebhook)
            .WithSummary("Receives signed notifications from Braintree").AllowAnonymous().DisableAntiforgery();
    }

    private static async Task<Ok<ClientTokenResponse>> CreateClientTokenAsync(
        IPaymentGateway payments, CancellationToken cancellationToken) =>
        TypedResults.Ok(new ClientTokenResponse(await payments.CreateClientTokenAsync(cancellationToken)));

    private static async Task<Results<Created<PaymentCustomer>, UnprocessableEntity>> CreateCustomerAsync(
        PaymentCustomerRequest request, IPaymentGateway payments, CancellationToken cancellationToken)
    {
        var customer = new PaymentCustomer(null, request.FirstName, request.LastName, request.Email);
        return await payments.CreateCustomerAsync(customer, cancellationToken) is { } id
            ? TypedResults.Created($"/api/payments/customers/{Uri.EscapeDataString(id)}", customer with { Id = id })
            : TypedResults.UnprocessableEntity();
    }

    private static async Task<Results<Ok<PaymentCustomer>, NotFound>> FindCustomerAsync(
        [StringLength(36)] string customerId, IPaymentGateway payments, CancellationToken cancellationToken) =>
        await payments.FindCustomerAsync(customerId, cancellationToken) is { } customer
            ? TypedResults.Ok(customer)
            : TypedResults.NotFound();

    private static async Task<Results<NoContent, UnprocessableEntity>> SavePaymentMethodAsync(
        [StringLength(36)] string customerId, PaymentMethodRequest request, IPaymentGateway payments, CancellationToken cancellationToken) =>
        await payments.SavePaymentMethodAsync(customerId, request.Nonce, cancellationToken) is not null
            ? TypedResults.NoContent()
            : TypedResults.UnprocessableEntity();

    private static Results<NoContent, BadRequest> ReceiveWebhook(
        [FromForm(Name = "bt_signature")] string signature,
        [FromForm(Name = "bt_payload")] string payload,
        IPaymentGateway payments,
        ILogger<IPaymentGateway> logger)
    {
        if (payments.ParseWebhook(signature, payload) is not { } notification)
        {
            return TypedResults.BadRequest();
        }

        logger.LogInformation("Received payment notification {Kind}", notification.Kind);
        return TypedResults.NoContent();
    }
}
