using System.ComponentModel.DataAnnotations;
using CommerceLab.Application.Carts;
using CommerceLab.Application.Checkout;
using CommerceLab.Domain;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CommerceLab.Api.Endpoints;

public sealed record CartItemRequest([Range(0, Cart.MaxQuantityPerItem)] int Quantity);

public sealed record AddressRequest(
    [Required, StringLength(200)] string Line1,
    [StringLength(200)] string? Line2,
    [Required, StringLength(100)] string City,
    [StringLength(50)] string? State,
    [Required, StringLength(20)] string PostalCode,
    [Required, StringLength(2, MinimumLength = 2)] string CountryCode);

public sealed record PlaceOrderRequest(
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(100)] string FirstName,
    [Required, StringLength(100)] string LastName,
    [Required] AddressRequest ShippingAddress,
    [Required, StringLength(200)] string PaymentNonce);

public sealed record OrderResponse(Guid OrderId, string Status, decimal Subtotal, decimal Tax, decimal Total);

internal static class CartEndpoints
{
    public static void MapCartEndpoints(this RouteGroupBuilder api)
    {
        // The random cart id is the only thing that gives access to a cart, as in an anonymous web shop.
        RouteGroupBuilder carts = api.MapGroup("/carts").WithTags("Carts").AllowAnonymous();
        carts.MapPost("/", CreateAsync).WithSummary("Start a cart");
        carts.MapGet("/{cartId:guid}", FindAsync).WithSummary("Get a cart with current prices");
        carts.MapPut("/{cartId:guid}/items/{productId:int}", SetQuantityAsync).WithSummary("Set a quantity; 0 removes the product");
        carts.MapPost("/{cartId:guid}/checkout", CheckoutAsync).WithSummary("Check the address, charge the payment and place the order");
    }

    private static async Task<Created<CartDto>> CreateAsync(CartService carts, CancellationToken cancellationToken)
    {
        CartDto cart = await carts.CreateAsync(cancellationToken);
        return TypedResults.Created($"/api/carts/{cart.Id}", cart);
    }

    private static async Task<Results<Ok<CartDto>, NotFound>> FindAsync(
        Guid cartId, CartService carts, CancellationToken cancellationToken) =>
        await carts.FindAsync(cartId, cancellationToken) is { } cart ? TypedResults.Ok(cart) : TypedResults.NotFound();

    private static async Task<Results<Ok<CartDto>, NotFound, BadRequest>> SetQuantityAsync(
        Guid cartId, int productId, CartItemRequest request, CartService carts, CancellationToken cancellationToken)
    {
        CartUpdateResult result = await carts.SetQuantityAsync(cartId, productId, request.Quantity, cancellationToken);
        return result.Outcome switch
        {
            CartUpdateOutcome.Updated => TypedResults.Ok(result.Cart!),
            CartUpdateOutcome.InvalidQuantity => TypedResults.BadRequest(),
            _ => TypedResults.NotFound(),
        };
    }

    private static async Task<Results<Ok<OrderResponse>, ProblemHttpResult>> CheckoutAsync(
        Guid cartId, PlaceOrderRequest request, CheckoutService checkout, CancellationToken cancellationToken)
    {
        AddressRequest address = request.ShippingAddress;
        CheckoutResult result = await checkout.PlaceOrderAsync(
            cartId,
            new CheckoutRequest(
                request.Email, request.FirstName, request.LastName,
                new Address(address.Line1, address.Line2, address.City, address.State, address.PostalCode, address.CountryCode),
                request.PaymentNonce),
            cancellationToken);

        return result.Outcome switch
        {
            CheckoutOutcome.Placed => TypedResults.Ok(new OrderResponse(
                result.Order!.Id, result.Order.Status.ToString(), result.Order.Subtotal, result.Order.Tax, result.Order.Total)),
            CheckoutOutcome.EmptyCart => Problem(StatusCodes.Status409Conflict, "The cart is empty."),
            CheckoutOutcome.AlreadySubmitted => Problem(StatusCodes.Status409Conflict, "This cart was already submitted."),
            CheckoutOutcome.InvalidAddress => Problem(StatusCodes.Status422UnprocessableEntity, string.Join(" ", result.Messages!)),
            CheckoutOutcome.PaymentDeclined => Problem(StatusCodes.Status402PaymentRequired, string.Join(" ", result.Messages!)),
            _ => Problem(
                StatusCodes.Status502BadGateway,
                $"The payment for order {result.Order!.Id} was not confirmed. Do not pay again before it is checked."),
        };
    }

    private static ProblemHttpResult Problem(int status, string detail) => TypedResults.Problem(detail, statusCode: status);
}
