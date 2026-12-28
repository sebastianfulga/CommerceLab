using CommerceLab.Application.Catalog;
using CommerceLab.Domain;

namespace CommerceLab.Application.Carts;

public interface ICartStore
{
    Task<Cart?> FindAsync(Guid id, CancellationToken cancellationToken);

    Task SaveAsync(Cart cart, CancellationToken cancellationToken);

    Task RemoveAsync(Guid id, CancellationToken cancellationToken);
}

public sealed record CartLineDto(int ProductId, string Name, string Color, string ColorHex, decimal UnitPrice, int Quantity, decimal LineTotal);

public sealed record CartDto(Guid Id, IReadOnlyList<CartLineDto> Lines, decimal Subtotal);

public enum CartUpdateOutcome
{
    Updated,
    CartNotFound,
    ProductNotFound,
    InvalidQuantity,
}

public sealed record CartUpdateResult(CartUpdateOutcome Outcome, CartDto? Cart = null);

public sealed class CartService(ICartStore store, CatalogService catalog)
{
    public async Task<CartDto> CreateAsync(CancellationToken cancellationToken)
    {
        var cart = new Cart(Guid.NewGuid());
        await store.SaveAsync(cart, cancellationToken);
        return new CartDto(cart.Id, [], 0);
    }

    public async Task<CartDto?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await store.FindAsync(id, cancellationToken) is { } cart ? await PriceAsync(cart, cancellationToken) : null;

    public Task<CartUpdateResult> AddAsync(Guid cartId, int productId, int quantity, CancellationToken cancellationToken) =>
        UpdateAsync(cartId, productId, quantity, minimum: 1, cart => cart.Add(productId, quantity), cancellationToken);

    public Task<CartUpdateResult> SetQuantityAsync(Guid cartId, int productId, int quantity, CancellationToken cancellationToken) =>
        UpdateAsync(cartId, productId, quantity, minimum: 0, cart => cart.SetQuantity(productId, quantity), cancellationToken);

    /// <summary>Prices always come from the catalog, never from the client.</summary>
    public async Task<CartDto> PriceAsync(Cart cart, CancellationToken cancellationToken)
    {
        var products = (await catalog.GetProductsAsync(cancellationToken)).ToDictionary(product => product.Id);
        var lines = new List<CartLineDto>();

        // A product removed from the catalog after it was added is left out.
        foreach (CartItem item in cart.Items)
        {
            if (products.TryGetValue(item.ProductId, out ProductDto? product))
            {
                lines.Add(new CartLineDto(
                    product.Id, product.Name, product.Color, product.ColorHex, product.Price, item.Quantity, product.Price * item.Quantity));
            }
        }

        return new CartDto(cart.Id, lines, lines.Sum(line => line.LineTotal));
    }

    private async Task<CartUpdateResult> UpdateAsync(
        Guid cartId, int productId, int quantity, int minimum, Action<Cart> update, CancellationToken cancellationToken)
    {
        if (quantity < minimum || quantity > Cart.MaxQuantityPerItem)
        {
            return new CartUpdateResult(CartUpdateOutcome.InvalidQuantity);
        }

        if (await catalog.FindProductAsync(productId, cancellationToken) is null)
        {
            return new CartUpdateResult(CartUpdateOutcome.ProductNotFound);
        }

        if (await store.FindAsync(cartId, cancellationToken) is not { } cart)
        {
            return new CartUpdateResult(CartUpdateOutcome.CartNotFound);
        }

        update(cart);
        await store.SaveAsync(cart, cancellationToken);
        return new CartUpdateResult(CartUpdateOutcome.Updated, await PriceAsync(cart, cancellationToken));
    }
}
