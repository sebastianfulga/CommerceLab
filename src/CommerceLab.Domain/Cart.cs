namespace CommerceLab.Domain;

public sealed record CartItem(int ProductId, int Quantity);

public sealed class Cart(Guid id, IEnumerable<CartItem>? items = null)
{
    public const int MaxQuantityPerItem = 99;

    private readonly Dictionary<int, int> _quantities =
        (items ?? []).ToDictionary(item => item.ProductId, item => item.Quantity);

    public Guid Id { get; } = id;

    public IReadOnlyList<CartItem> Items =>
        [.. _quantities.OrderBy(pair => pair.Key).Select(pair => new CartItem(pair.Key, pair.Value))];

    public bool IsEmpty => _quantities.Count == 0;

    /// <summary>Adds to the current quantity, up to <see cref="MaxQuantityPerItem"/>.</summary>
    public void Add(int productId, int quantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(quantity, MaxQuantityPerItem);

        SetQuantity(productId, Math.Min(MaxQuantityPerItem, _quantities.GetValueOrDefault(productId) + quantity));
    }

    /// <summary>Replaces the quantity. Zero removes the product.</summary>
    public void SetQuantity(int productId, int quantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(productId);
        ArgumentOutOfRangeException.ThrowIfNegative(quantity);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(quantity, MaxQuantityPerItem);

        if (quantity == 0)
        {
            _quantities.Remove(productId);
        }
        else
        {
            _quantities[productId] = quantity;
        }
    }
}
